using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Extensions;

namespace Quizalu.Server.Features.Gameplay;

public class GameHub : Hub
{
    private Guid GetUserId()
    {
        var userIdStr = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value 
                        ?? Context.User?.FindFirst("sub")?.Value;
        return Guid.TryParse(userIdStr, out var userId) ? userId : Guid.Empty;
    }

        public async Task JoinGame(
        [FromServices] JoinGame.Handler handler, 
        Guid gameId, 
        CancellationToken ct)
    {
        var userId = GetUserId();
        var result = await handler.HandleAsync(new JoinGame.Request(gameId), userId, ct);
        result.ThrowIfError();

        await Groups.AddToGroupAsync(Context.ConnectionId, gameId.ToString(), ct);
        await Clients.Group(gameId.ToString()).SendAsync("UserJoined", Context.ConnectionId, cancellationToken: ct);
    }

    public async Task LeaveGame(Guid gameId, CancellationToken ct)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, gameId.ToString(), ct);
        await Clients.Group(gameId.ToString()).SendAsync("UserLeft", Context.ConnectionId, cancellationToken: ct);
    }

    public async Task StartGame(
        [FromServices] StartGame.Handler handler, 
        Guid gameId, 
        CancellationToken ct)
    {
        var userId = GetUserId();
        var resp = await handler.HandleAsync(new StartGame.Request(gameId), userId, ct);
        resp.ThrowIfError();
        await Clients.Group(gameId.ToString()).SendAsync("GameStarted", cancellationToken: ct);
    }

    public async Task SubmitAnswer(
        [FromServices] SubmitAnswer.Handler handler, 
        Guid gameId, 
        Guid questionId, 
        string answer, 
        CancellationToken ct)
    {
        var userId = GetUserId();
        var resp = await handler.HandleAsync(new SubmitAnswer.Request(gameId, questionId, answer), userId, ct);
        resp.ThrowIfError();
        await Clients.Group(gameId.ToString()).SendAsync("ScoreUpdated", new { ConnectionId = Context.ConnectionId, Answer = answer }, cancellationToken: ct);
    }

        public async Task EndGame(
        [FromServices] EndGame.Handler handler, 
        Guid gameId, 
        CancellationToken ct)
    {
        var userId = GetUserId();
        var resp = await handler.HandleAsync(new EndGame.Request(gameId), userId, ct);
        resp.ThrowIfError();
        await Clients.Group(gameId.ToString()).SendAsync("GameEnded", cancellationToken: ct);
    }

    public async Task KickUser(
        [FromServices] KickUser.Handler handler,
        Guid gameId,
        Guid targetUserId,
        CancellationToken ct)
    {
        var userId = GetUserId();
        var result = await handler.HandleAsync(new KickUser.Request(gameId, targetUserId), userId, ct);
        result.ThrowIfError();

        await Clients.Group(gameId.ToString()).SendAsync("UserKicked", targetUserId, cancellationToken: ct);
    }
}
