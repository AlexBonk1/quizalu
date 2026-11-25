using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Quizalu.Server.Extensions;

namespace Quizalu.Server.Features.Gameplay;

[Authorize]
public class GameHub : Hub
{
    private readonly IServiceProvider _serviceProvider;
    private static readonly ConcurrentDictionary<string, (Guid GameId, Guid UserId)> ConnectionRooms = new();
    private static readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, byte>> ReadyPlayers = new();

    public GameHub(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    private Guid GetUserId()
    {
        var userIdStr = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                        ?? Context.User?.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(userIdStr))
        {
            throw new InvalidOperationException("User ID not found in claims.");
        }
        return Guid.Parse(userIdStr);
    }

    private string GetUsername()
    {
        return Context.User?.FindFirst(ClaimTypes.Name)?.Value
               ?? Context.User?.FindFirst("unique_name")?.Value
               ?? "Игрок";
    }

    public async Task<JoinGame.QuestionDto?> JoinGame(Guid gameId)
    {
        var handler = _serviceProvider.GetRequiredService<JoinGame.Handler>();
        var userId = GetUserId();
        var result = await handler.HandleAsync(new JoinGame.Request(gameId), userId, Context.ConnectionAborted);
        result.ThrowIfError();

        ConnectionRooms[Context.ConnectionId] = (gameId, userId);

        await Groups.AddToGroupAsync(Context.ConnectionId, gameId.ToString(), Context.ConnectionAborted);
        await Clients.Group(gameId.ToString()).SendAsync("UserJoined", Context.ConnectionId, cancellationToken: Context.ConnectionAborted);
        await Clients.Group(gameId.ToString()).SendAsync("PlayerReconnected", userId, cancellationToken: Context.ConnectionAborted);

        if (ReadyPlayers.TryGetValue(gameId, out var readySet))
        {
            await Clients.Caller.SendAsync("ReadyStateSync", readySet.Keys.ToArray(), cancellationToken: Context.ConnectionAborted);
        }

        return result.Value;
    }

    public async Task LeaveGame(Guid gameId)
    {
        var userId = GetUserId();
        var username = GetUsername();
        ConnectionRooms.TryRemove(Context.ConnectionId, out _);
        if (ReadyPlayers.TryGetValue(gameId, out var rMap)) rMap.TryRemove(userId, out _);
        if (ReadyPlayers.TryGetValue(gameId, out var readySet))
            readySet.TryRemove(userId, out _);

        // Persist current game scores to global stats BEFORE removing the leaving player
        var redis = _serviceProvider.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();
        var db = _serviceProvider.GetRequiredService<Quizalu.Server.Abstractions.IDbConnectionService>();
        try { await Services.MatchStatsSyncService.SyncGameAsync(gameId, redis, db); } catch { }

        // Explicit leave: remove player's score and free up their slot in the room
        var redisDb = redis.GetDatabase();
        var scoresKey = RedisKeys.Scores(gameId);
        var settingsKey = RedisKeys.LobbySettings(gameId);

        if (await redisDb.SortedSetRemoveAsync(scoresKey, userId.ToString()))
        {
            var newCount = await redisDb.HashDecrementAsync(settingsKey, "current_players", 1);
            if (newCount < 0)
            {
                await redisDb.HashSetAsync(settingsKey, [new StackExchange.Redis.HashEntry("current_players", 0)]);
            }
        }

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, gameId.ToString(), Context.ConnectionAborted);
        await Clients.Group(gameId.ToString()).SendAsync("UserLeft", new { UserId = userId, Username = username }, cancellationToken: Context.ConnectionAborted);
        await CleanupRoomIfFinishedAndEmptyAsync(gameId);
    }

    public async Task SkipQuestion(Guid gameId)
    {
        var userId = GetUserId();
        var redis = _serviceProvider.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();
        var db = _serviceProvider.GetRequiredService<Quizalu.Server.Abstractions.IDbConnectionService>();
        var redisDb = redis.GetDatabase();
        var settingsKey = RedisKeys.LobbySettings(gameId);

        var hashEntries = await redisDb.HashGetAllAsync(settingsKey);
        if (hashEntries.Length == 0)
            throw new HubException("Комната не найдена.");

        var dict = hashEntries.ToDictionary(x => x.Name.ToString(), x => x.Value.ToString(), StringComparer.OrdinalIgnoreCase);

        if (!dict.TryGetValue("owner_id", out var ownerStr) || !Guid.TryParse(ownerStr, out var ownerId) || ownerId != userId)
            throw new HubException("Только владелец комнаты может пропустить вопрос.");

        if (!dict.TryGetValue("status", out var status) || !string.Equals(status, "InProgress", StringComparison.OrdinalIgnoreCase))
            throw new HubException("Игра сейчас не идёт.");

        dict.TryGetValue("question_id", out var qIdStr);
        int currentIndex = dict.TryGetValue("current_question_index", out var ciStr) && int.TryParse(ciStr, out var ciVal) ? ciVal : 0;
        int questionTimeLimit = dict.TryGetValue("question_time_limit", out var tlStr) && int.TryParse(tlStr, out var tlVal) && tlVal > 0 ? tlVal : 45;
        int globalRound = dict.TryGetValue("global_round_number", out var grStr) && int.TryParse(grStr, out var grVal) && grVal > 0 ? grVal + 1 : currentIndex + 2;
        bool isFinite = !dict.TryGetValue("is_finite", out var finStr) || (!string.Equals(finStr, "false", StringComparison.OrdinalIgnoreCase) && finStr != "0");
        int chunkSize = dict.TryGetValue("question_chunk_size", out var csStr) && int.TryParse(csStr, out var csVal) && csVal > 0 ? csVal : 10;
        int difficulty = dict.TryGetValue("difficulty", out var dStr) && int.TryParse(dStr, out var dVal) ? dVal : 0;
        dict.TryGetValue("category_id", out var categoryIdStr);

        using var connection = await db.CreateConnectionAsync();
        const string sql = @"SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE id = @Id";
        string correctAnswer = string.Empty;
        Guid currentQId = Guid.Empty;
        if (Guid.TryParse(qIdStr, out currentQId))
        {
            var curQ = await Dapper.SqlMapper.QueryFirstOrDefaultAsync<Quizalu.Server.Domain.Question>(connection, sql, new { Id = currentQId });
            correctAnswer = curQ?.Answer ?? string.Empty;
        }

        await Clients.Group(gameId.ToString()).SendAsync("RoundEnded", new
        {
            CorrectAnswer = correctAnswer,
            WinnerUserId = (Guid?)null,
            PointsAwarded = 0,
            TimedOut = true
        }, cancellationToken: Context.ConnectionAborted);

        var questionsKey = RedisKeys.Questions(gameId);
        long totalQuestions = await redisDb.ListLengthAsync(questionsKey);
        int nextIndex = currentIndex + 1;

        if (nextIndex >= totalQuestions && !isFinite)
        {
            var chunkSql = "SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE status = 'approved'";
            var dp = new Dapper.DynamicParameters();
            if (Guid.TryParse(categoryIdStr, out var catId) && catId != Guid.Empty)
            {
                chunkSql += " AND category_id = @CategoryId";
                dp.Add("CategoryId", catId);
            }
            if (difficulty == 1) chunkSql += " AND difficulty BETWEEN 1 AND 3";
            else if (difficulty == 2) chunkSql += " AND difficulty BETWEEN 4 AND 7";
            else if (difficulty == 3) chunkSql += " AND difficulty BETWEEN 8 AND 10";

            var pool = (await Dapper.SqlMapper.QueryAsync<Quizalu.Server.Domain.Question>(connection, chunkSql, dp)).ToList();
            if (pool.Count > 1 && currentQId != Guid.Empty)
                pool = pool.Where(q => q.Id != currentQId).ToList();

            var nextChunk = pool.OrderBy(_ => Random.Shared.Next()).Take(Math.Max(1, chunkSize)).ToList();
            if (nextChunk.Any())
            {
                await redisDb.KeyDeleteAsync(questionsKey);
                foreach (var q in nextChunk)
                    await redisDb.ListRightPushAsync(questionsKey, q.Id.ToString());
                nextIndex = 0;
                totalQuestions = nextChunk.Count;
            }
        }

        if (nextIndex >= totalQuestions)
        {
            await redisDb.HashSetAsync(settingsKey, [
                new StackExchange.Redis.HashEntry("status", "Finished"),
                new StackExchange.Redis.HashEntry("current_question_index", nextIndex),
                new StackExchange.Redis.HashEntry("global_round_number", globalRound),
                new StackExchange.Redis.HashEntry("question_id", string.Empty)
            ]);
            await Clients.Group(gameId.ToString()).SendAsync("GameEnded", cancellationToken: Context.ConnectionAborted);
        }
        else
        {
            var nextQVal = await redisDb.ListGetByIndexAsync(questionsKey, nextIndex);
            if (nextQVal.HasValue && Guid.TryParse(nextQVal.ToString(), out var nextQId))
            {
                var nextQuestion = await Dapper.SqlMapper.QueryFirstOrDefaultAsync<Quizalu.Server.Domain.Question>(connection, sql, new { Id = nextQId });
                if (nextQuestion != null)
                {
                    var nextStartedAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 4000;
                    await redisDb.HashSetAsync(settingsKey, [
                        new StackExchange.Redis.HashEntry("current_question_index", nextIndex),
                        new StackExchange.Redis.HashEntry("global_round_number", globalRound),
                        new StackExchange.Redis.HashEntry("question_id", nextQId.ToString()),
                        new StackExchange.Redis.HashEntry("question_started_at", nextStartedAtMs),
                        new StackExchange.Redis.HashEntry("hint_sent_count", 0)
                    ]);

                    await Clients.Group(gameId.ToString()).SendAsync("QuestionReceived",
                        new JoinGame.QuestionDto(
                            globalRound,
                            nextQuestion.Text,
                            null,
                            isFinite ? (int)totalQuestions : 0,
                            nextStartedAtMs,
                            questionTimeLimit,
                            null,
                            nextQuestion.Id), cancellationToken: Context.ConnectionAborted);
                }
            }
        }
    }

    public async Task RestartLobby(Guid gameId)
    {
        var redis = _serviceProvider.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();
        var userId = GetUserId();
        var redisDb = redis.GetDatabase();
        var settingsKey = RedisKeys.LobbySettings(gameId);

        if (!await redisDb.KeyExistsAsync(settingsKey))
            throw new HubException("Комната не найдена.");

        var ownerIdStr = await redisDb.HashGetAsync(settingsKey, "owner_id");
        if (!ownerIdStr.HasValue || !Guid.TryParse(ownerIdStr.ToString(), out var ownerId) || ownerId != userId)
            throw new HubException("Только создатель комнаты может начать новую игру.");

        // Reset room state back to Lobby
        await redisDb.HashSetAsync(settingsKey, [
            new StackExchange.Redis.HashEntry("status", "Lobby"),
            new StackExchange.Redis.HashEntry("match_id", string.Empty),
            new StackExchange.Redis.HashEntry("current_question_index", 0),
            new StackExchange.Redis.HashEntry("global_round_number", 0),
            new StackExchange.Redis.HashEntry("question_id", string.Empty),
            new StackExchange.Redis.HashEntry("hint_sent_count", 0)
        ]);
        await redisDb.KeyExpireAsync(settingsKey, TimeSpan.FromHours(4));
        await redisDb.KeyDeleteAsync(RedisKeys.Questions(gameId));

        // Reset all player scores to 0
        var scoresKey = RedisKeys.Scores(gameId);
        var members = await redisDb.SortedSetRangeByRankAsync(scoresKey);
        foreach (var member in members)
        {
            await redisDb.SortedSetAddAsync(scoresKey, member, 0);
        }
        await redisDb.KeyExpireAsync(scoresKey, TimeSpan.FromHours(4));
        ReadyPlayers.TryRemove(gameId, out _);

        await Clients.Group(gameId.ToString()).SendAsync("LobbyReset", cancellationToken: Context.ConnectionAborted);
    }

    public async Task ToggleReady(Guid gameId, bool isReady)
    {
        var userId = GetUserId();
        var set = ReadyPlayers.GetOrAdd(gameId, _ => new ConcurrentDictionary<Guid, byte>());
        if (isReady)
            set[userId] = 1;
        else
            set.TryRemove(userId, out _);

        await Clients.Group(gameId.ToString()).SendAsync("PlayerReadyChanged", new { UserId = userId, IsReady = isReady }, cancellationToken: Context.ConnectionAborted);
    }

    public async Task StartGame(Guid gameId)
    {
        var handler = _serviceProvider.GetRequiredService<StartGame.Handler>();
        var redis = _serviceProvider.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();
        var userId = GetUserId();

        var redisDbCheck = redis.GetDatabase();
        var scoreMembers = await redisDbCheck.SortedSetRangeByRankAsync(RedisKeys.Scores(gameId));
        var readyMap = ReadyPlayers.GetOrAdd(gameId, _ => new ConcurrentDictionary<Guid, byte>());
        foreach (var member in scoreMembers)
        {
            if (Guid.TryParse(member.ToString(), out var pid) && !readyMap.ContainsKey(pid))
            {
                throw new HubException("Нельзя начать игру, пока все игроки не нажмут «Готов».");
            }
        }

        var resp = await handler.HandleAsync(new StartGame.Request(gameId), userId, Context.ConnectionAborted);
        resp.ThrowIfError();
        ReadyPlayers.TryRemove(gameId, out _);

        var redisDb = redis.GetDatabase();
        var hash = await redisDb.HashGetAllAsync(RedisKeys.LobbySettings(gameId));
        var dict = hash.ToDictionary(x => x.Name.ToString(), x => x.Value.ToString(), StringComparer.OrdinalIgnoreCase);

        int timeLimit = dict.TryGetValue("question_time_limit", out var tl) && int.TryParse(tl, out var tlVal) && tlVal > 0 ? tlVal : 45;
        bool isFinite = !dict.TryGetValue("is_finite", out var finStr)
            || (!string.Equals(finStr, "false", StringComparison.OrdinalIgnoreCase) && finStr != "0");
        int totalQ = isFinite
            ? (dict.TryGetValue("total_questions", out var tq) && int.TryParse(tq, out var tqVal) && tqVal > 0 ? tqVal : 10)
            : 0; // 0 = endless (∞)
        long startedAt = dict.TryGetValue("question_started_at", out var sa) && long.TryParse(sa, out var saVal) ? saVal : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        ReadyPlayers.TryRemove(gameId, out _);
        var q = resp.Value;
        var questionDto = new JoinGame.QuestionDto(1, q.Text, null, totalQ, startedAt, timeLimit, null, q.Id);

        await Clients.Group(gameId.ToString()).SendAsync("QuestionReceived", questionDto, cancellationToken: Context.ConnectionAborted);
        await Clients.Group(gameId.ToString()).SendAsync("GameStarted", cancellationToken: Context.ConnectionAborted);
    }

    public async Task SendChatMessage(Guid gameId, string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        var userId = GetUserId();
        var username = GetUsername();
        await Clients.Group(gameId.ToString()).SendAsync("ChatMessageReceived", new
        {
            UserId = userId,
            Username = username,
            Message = message.Trim()
        }, cancellationToken: Context.ConnectionAborted);
    }

    public async Task SubmitAnswer(Guid gameId, string answer)
    {
        var handler = _serviceProvider.GetRequiredService<SubmitAnswer.Handler>();
        var userId = GetUserId();
        var username = GetUsername();
        var resp = await handler.HandleAsync(new SubmitAnswer.Request(gameId, answer), userId, Context.ConnectionAborted);
        resp.ThrowIfError();
        await Clients.Group(gameId.ToString()).SendAsync("ScoreUpdated", new
        {
            ConnectionId = Context.ConnectionId,
            UserId = userId,
            Username = username,
            Answer = answer
        }, cancellationToken: Context.ConnectionAborted);
    }

    public async Task EndGame(Guid gameId)
    {
        var handler = _serviceProvider.GetRequiredService<EndGame.Handler>();
        var userId = GetUserId();
        var result = await handler.HandleAsync(new EndGame.Request(gameId), userId, Context.ConnectionAborted);
        result.ThrowIfError();
        await Clients.Group(gameId.ToString()).SendAsync("GameEnded", cancellationToken: Context.ConnectionAborted);
    }

    public async Task KickUser(Guid gameId, Guid targetUserId)
    {
        // Persist current game scores to global stats BEFORE kicking and removing from Redis
        var redis = _serviceProvider.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();
        var db = _serviceProvider.GetRequiredService<Quizalu.Server.Abstractions.IDbConnectionService>();
        try { await Services.MatchStatsSyncService.SyncGameAsync(gameId, redis, db); } catch { }

        var handler = _serviceProvider.GetRequiredService<KickUser.Handler>();
        var userId = GetUserId();
        var result = await handler.HandleAsync(new KickUser.Request(gameId, targetUserId), userId, Context.ConnectionAborted);
        result.ThrowIfError();

        // Remove kicked user's active connections from room tracking
        if (ReadyPlayers.TryGetValue(gameId, out var rMap)) rMap.TryRemove(targetUserId, out _);
        foreach (var kv in ConnectionRooms.Where(kv => kv.Value.GameId == gameId && kv.Value.UserId == targetUserId).ToList())
        {
            ConnectionRooms.TryRemove(kv.Key, out _);
        }

        await Clients.Group(gameId.ToString()).SendAsync("UserKicked", targetUserId, cancellationToken: Context.ConnectionAborted);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (ConnectionRooms.TryRemove(Context.ConnectionId, out var info))
        {
            await Clients.Group(info.GameId.ToString()).SendAsync("PlayerDisconnected", info.UserId);
            await CleanupRoomIfFinishedAndEmptyAsync(info.GameId);
        }

        await base.OnDisconnectedAsync(exception);
    }

    private async Task CleanupRoomIfFinishedAndEmptyAsync(Guid gameId)
    {
        bool anyRemaining = ConnectionRooms.Values.Any(x => x.GameId == gameId);
        if (anyRemaining) return;

        var redis = _serviceProvider.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();
        var redisDb = redis.GetDatabase();
        var settingsKey = RedisKeys.LobbySettings(gameId);
        if (!await redisDb.KeyExistsAsync(settingsKey)) return;

        var status = await redisDb.HashGetAsync(settingsKey, "status");
        if (status.HasValue && (
            string.Equals(status.ToString(), "Finished", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status.ToString(), "Closed", StringComparison.OrdinalIgnoreCase)))
        {
            await redisDb.SetRemoveAsync(RedisKeys.Lobbies, gameId.ToString());
            await redisDb.KeyDeleteAsync(settingsKey);
            await redisDb.KeyDeleteAsync(RedisKeys.Scores(gameId));
            await redisDb.KeyDeleteAsync(RedisKeys.Questions(gameId));
        }
    }
}
