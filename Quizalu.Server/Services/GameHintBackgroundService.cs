using System.Text;
using Dapper;
using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Domain;
using Quizalu.Server.Features.Gameplay;
using StackExchange.Redis;

namespace Quizalu.Server.Services;

public class GameHintBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<GameHintBackgroundService> _logger;

    public GameHintBackgroundService(IServiceScopeFactory scopeFactory, ILogger<GameHintBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("GameHintBackgroundService запущен.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckAndSendHintsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при проверке и отправке подсказок.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), stoppingToken);
        }
    }

    public static string BuildDeterministicHint(Guid gameId, Guid questionId, string answer, int hintStage)
    {
        if (string.IsNullOrEmpty(answer)) return string.Empty;

        var letterIndices = new List<int>();
        for (int i = 0; i < answer.Length; i++)
        {
            if (!char.IsWhiteSpace(answer[i]) && !char.IsPunctuation(answer[i]))
            {
                letterIndices.Add(i);
            }
        }

        // Deterministic shuffle per (gameId, questionId) so revealed letters stay revealed
        var rng = new Random(HashCode.Combine(gameId, questionId));
        for (int i = letterIndices.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (letterIndices[i], letterIndices[j]) = (letterIndices[j], letterIndices[i]);
        }

        // Stage 1: only dashes (reveals word length)
        // Stage 2: reveal ~33% of letters
        // Stage 3: reveal ~62% of letters
        int revealCount = hintStage switch
        {
            <= 1 => 0,
            2 => Math.Max(1, (int)Math.Ceiling(letterIndices.Count * 0.33)),
            _ => Math.Max(2, (int)Math.Ceiling(letterIndices.Count * 0.62))
        };
        revealCount = Math.Min(revealCount, Math.Max(0, letterIndices.Count - 1));

        var opened = new HashSet<int>(letterIndices.Take(revealCount));
        var sb = new StringBuilder(answer.Length);
        for (int i = 0; i < answer.Length; i++)
        {
            if (opened.Contains(i) || char.IsWhiteSpace(answer[i]) || char.IsPunctuation(answer[i]))
            {
                sb.Append(answer[i]);
            }
            else
            {
                sb.Append('_');
            }
        }

        return sb.ToString();
    }

    private async Task CheckAndSendHintsAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var redis = scope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>();
        var db = scope.ServiceProvider.GetRequiredService<IDbConnectionService>();
        var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<GameHub>>();

        var redisDb = redis.GetDatabase();
        var lobbyIds = await redisDb.SetMembersAsync(RedisKeys.Lobbies);

        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        foreach (var lobbyIdVal in lobbyIds)
        {
            if (!Guid.TryParse(lobbyIdVal.ToString(), out var gameId)) continue;

            var settingsKey = RedisKeys.LobbySettings(gameId);
            var hashEntries = await redisDb.HashGetAllAsync(settingsKey);
            if (hashEntries.Length == 0) continue;

            var dict = hashEntries.ToDictionary(x => x.Name.ToString(), x => x.Value.ToString(), StringComparer.OrdinalIgnoreCase);

            if (!dict.TryGetValue("status", out var status) || !string.Equals(status, "InProgress", StringComparison.OrdinalIgnoreCase)) continue;
            if (!dict.TryGetValue("question_id", out var qIdStr) || !Guid.TryParse(qIdStr, out var questionId)) continue;
            if (!dict.TryGetValue("question_started_at", out var startedAtStr) || !long.TryParse(startedAtStr, out var startedAtMs)) continue;
            if (!dict.TryGetValue("question_time_limit", out var timeLimitStr) || !int.TryParse(timeLimitStr, out var questionTimeLimit) || questionTimeLimit <= 0) questionTimeLimit = 45;
            if (!dict.TryGetValue("hint_sent_count", out var hintCountStr) || !int.TryParse(hintCountStr, out var hintCount)) hintCount = 0;
            if (!dict.TryGetValue("current_question_index", out var ciStr) || !int.TryParse(ciStr, out var currentIndex)) currentIndex = 0;

            var elapsedSeconds = (nowMs - startedAtMs) / 1000.0;
            if (elapsedSeconds < 0) continue; // Currently in 4-second round summary pause

            // Handle round timeout -> reveal answer and advance to next question
            if (elapsedSeconds >= questionTimeLimit)
            {
                using var connection = await db.CreateConnectionAsync();
                const string sql = @"SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE id = @Id";
                var currentQuestion = await connection.QueryFirstOrDefaultAsync<Question>(sql, new { Id = questionId });

                await hubContext.Clients.Group(gameId.ToString()).SendAsync("RoundEnded", new
                {
                    CorrectAnswer = currentQuestion?.Answer ?? string.Empty,
                    WinnerUserId = (Guid?)null,
                    PointsAwarded = 0,
                    TimedOut = true
                }, ct);

                var questionsKey = RedisKeys.Questions(gameId);
                long totalQuestions = await redisDb.ListLengthAsync(questionsKey);
                int nextIndex = currentIndex + 1;
                int globalRound = dict.TryGetValue("global_round_number", out var grStr) && int.TryParse(grStr, out var grVal) && grVal > 0
                    ? grVal + 1
                    : nextIndex + 1;
                bool isFinite = !dict.TryGetValue("is_finite", out var finStr)
                    || (!string.Equals(finStr, "false", StringComparison.OrdinalIgnoreCase) && finStr != "0");
                int chunkSize = dict.TryGetValue("question_chunk_size", out var csStr) && int.TryParse(csStr, out var csVal) && csVal > 0 ? csVal : 10;
                int difficulty = dict.TryGetValue("difficulty", out var dStr) && int.TryParse(dStr, out var dVal) ? dVal : 0;
                dict.TryGetValue("category_id", out var categoryIdStr);

                if (nextIndex >= totalQuestions && !isFinite)
                {
                    // Endless mode: reload a fresh shuffled chunk from PostgreSQL
                    var chunkSql = "SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE status = 'approved'";
                    var dp = new DynamicParameters();
                    if (Guid.TryParse(categoryIdStr, out var catId) && catId != Guid.Empty)
                    {
                        chunkSql += " AND category_id = @CategoryId";
                        dp.Add("CategoryId", catId);
                    }
                    if (difficulty == 1) chunkSql += " AND difficulty BETWEEN 1 AND 3";
                    else if (difficulty == 2) chunkSql += " AND difficulty BETWEEN 4 AND 7";
                    else if (difficulty == 3) chunkSql += " AND difficulty BETWEEN 8 AND 10";

                    var pool = (await connection.QueryAsync<Question>(chunkSql, dp)).ToList();
                    if (pool.Count > 1)
                    {
                        pool = pool.Where(q => q.Id != questionId).ToList();
                    }

                    var nextChunk = pool.OrderBy(_ => Random.Shared.Next()).Take(Math.Max(1, chunkSize)).ToList();
                    if (nextChunk.Any())
                    {
                        await redisDb.KeyDeleteAsync(questionsKey);
                        foreach (var q in nextChunk)
                        {
                            await redisDb.ListRightPushAsync(questionsKey, q.Id.ToString());
                        }
                        nextIndex = 0;
                        totalQuestions = nextChunk.Count;
                    }
                }

                if (nextIndex >= totalQuestions)
                {
                    await MatchStatsSyncService.SyncGameAsync(gameId, redis, db);
                    await redisDb.HashSetAsync(settingsKey, [
                        new HashEntry("status", "Finished"),
                        new HashEntry("current_question_index", nextIndex),
                        new HashEntry("global_round_number", globalRound),
                        new HashEntry("question_id", string.Empty)
                    ]);
                    await hubContext.Clients.Group(gameId.ToString()).SendAsync("GameEnded", ct);
                }
                else
                {
                    var nextQVal = await redisDb.ListGetByIndexAsync(questionsKey, nextIndex);
                    if (nextQVal.HasValue && Guid.TryParse(nextQVal.ToString(), out var nextQId))
                    {
                        var nextQuestion = await connection.QueryFirstOrDefaultAsync<Question>(sql, new { Id = nextQId });
                        if (nextQuestion != null)
                        {
                            var nextStartedAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 4000;
                            await redisDb.HashSetAsync(settingsKey, [
                                new HashEntry("current_question_index", nextIndex),
                                new HashEntry("global_round_number", globalRound),
                                new HashEntry("question_id", nextQId.ToString()),
                                new HashEntry("question_started_at", nextStartedAtMs),
                                new HashEntry("hint_sent_count", 0)
                            ]);

                            await hubContext.Clients.Group(gameId.ToString()).SendAsync("QuestionReceived",
                                new JoinGame.QuestionDto(
                                    globalRound,
                                    nextQuestion.Text,
                                    null,
                                    isFinite ? (int)totalQuestions : 0,
                                    nextStartedAtMs,
                                    questionTimeLimit,
                                    null,
                                    nextQuestion.Id), ct);
                        }
                    }
                }
                continue;
            }

            // Hints aligned with the 70%, 45%, 20% remaining time marks (30%, 55%, 80% elapsed)
            double elapsedRatio = elapsedSeconds / questionTimeLimit;
            int expectedHints = elapsedRatio >= 0.80 ? 3
                              : elapsedRatio >= 0.55 ? 2
                              : elapsedRatio >= 0.30 ? 1
                              : 0;

            if (expectedHints > hintCount)
            {
                using var connection = await db.CreateConnectionAsync();
                const string sql = @"SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE id = @Id";
                var question = await connection.QueryFirstOrDefaultAsync<Question>(sql, new { Id = questionId });

                if (question != null)
                {
                    var currentHint = BuildDeterministicHint(gameId, questionId, question.Answer, expectedHints);

                    await redisDb.HashSetAsync(settingsKey, [new HashEntry("hint_sent_count", expectedHints)]);

                    await hubContext.Clients.Group(gameId.ToString()).SendAsync("HintReceived", new
                    {
                        HintNumber = expectedHints,
                        HintText = currentHint
                    }, ct);
                }
            }
        }
    }
}
