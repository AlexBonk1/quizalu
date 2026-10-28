using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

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
        await handler.HandleAsync(new JoinGame.Request(gameId), userId, ct);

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
        await handler.HandleAsync(new StartGame.Request(gameId), userId, ct);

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
        await handler.HandleAsync(new SubmitAnswer.Request(gameId, questionId, answer), userId, ct);

        await Clients.Group(gameId.ToString()).SendAsync("ScoreUpdated", new { ConnectionId = Context.ConnectionId, Answer = answer }, cancellationToken: ct);
    }

    public async Task EndGame(
        [FromServices] EndGame.Handler handler, 
        Guid gameId, 
        CancellationToken ct)
    {
        var userId = GetUserId();
        await handler.HandleAsync(new EndGame.Request(gameId), userId, ct);

        await Clients.Group(gameId.ToString()).SendAsync("GameEnded", cancellationToken: ct);
    }
}
