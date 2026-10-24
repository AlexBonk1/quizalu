using Microsoft.AspNetCore.SignalR;

namespace Quizalu.Server.Hubs;

public class GameHub : Hub
{
    public async Task JoinGame(string gameId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, gameId);
        await Clients.Group(gameId).SendAsync("UserJoined", Context.ConnectionId);
    }

    public async Task LeaveGame(string gameId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, gameId);
        await Clients.Group(gameId).SendAsync("UserLeft", Context.ConnectionId);
    }

    public async Task StartGame(string gameId)
    {
        await Clients.Group(gameId).SendAsync("GameStarted");
    }

    public async Task SubmitAnswer(string gameId, string answer)
    {
        // Logic for checking answer and broadcasting score updates
        await Clients.Group(gameId).SendAsync("ScoreUpdated", new { ConnectionId = Context.ConnectionId, Answer = answer });
    }
}
