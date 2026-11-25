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

        return result.Value;
    }

    public async Task LeaveGame(Guid gameId)
    {
        ConnectionRooms.TryRemove(Context.ConnectionId, out _);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, gameId.ToString(), Context.ConnectionAborted);
        await Clients.Group(gameId.ToString()).SendAsync("UserLeft", Context.ConnectionId, cancellationToken: Context.ConnectionAborted);
    }

    public async Task ToggleReady(Guid gameId, bool isReady)
    {
        var userId = GetUserId();
        await Clients.Group(gameId.ToString()).SendAsync("PlayerReadyChanged", new { UserId = userId, IsReady = isReady }, cancellationToken: Context.ConnectionAborted);
    }

    public async Task StartGame(Guid gameId)
    {
        var handler = _serviceProvider.GetRequiredService<StartGame.Handler>();
        var redis = _serviceProvider.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();
        var userId = GetUserId();
        var resp = await handler.HandleAsync(new StartGame.Request(gameId), userId, Context.ConnectionAborted);
        resp.ThrowIfError();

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

        var q = resp.Value;
        var questionDto = new JoinGame.QuestionDto(1, q.Text, null, totalQ, startedAt, timeLimit, null, q.Id);

        await Clients.Group(gameId.ToString()).SendAsync("QuestionReceived", questionDto, cancellationToken: Context.ConnectionAborted);
        await Clients.Group(gameId.ToString()).SendAsync("GameStarted", cancellationToken: Context.ConnectionAborted);
    }

    public async Task SubmitAnswer(Guid gameId, string answer)
    {
        var handler = _serviceProvider.GetRequiredService<SubmitAnswer.Handler>();
        var userId = GetUserId();
        var resp = await handler.HandleAsync(new SubmitAnswer.Request(gameId, answer), userId, Context.ConnectionAborted);
        resp.ThrowIfError();
        await Clients.Group(gameId.ToString()).SendAsync("ScoreUpdated", new { ConnectionId = Context.ConnectionId, Answer = answer }, cancellationToken: Context.ConnectionAborted);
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
        var handler = _serviceProvider.GetRequiredService<KickUser.Handler>();
        var userId = GetUserId();
        var result = await handler.HandleAsync(new KickUser.Request(gameId, targetUserId), userId, Context.ConnectionAborted);
        result.ThrowIfError();
        await Clients.Group(gameId.ToString()).SendAsync("UserKicked", targetUserId, cancellationToken: Context.ConnectionAborted);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (ConnectionRooms.TryRemove(Context.ConnectionId, out var info))
        {
            await Clients.Group(info.GameId.ToString()).SendAsync("PlayerDisconnected", info.UserId);
        }

        await base.OnDisconnectedAsync(exception);
    }
}
