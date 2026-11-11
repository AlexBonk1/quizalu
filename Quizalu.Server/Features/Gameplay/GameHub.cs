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

    public GameHub(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    private Guid GetUserId()
    {
        var userIdStr = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value 
                        ?? Context.User?.FindFirst("sub")?.Value;
        if(string.IsNullOrEmpty(userIdStr))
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

        await Groups.AddToGroupAsync(Context.ConnectionId, gameId.ToString(), Context.ConnectionAborted);
        await Clients.Group(gameId.ToString()).SendAsync("UserJoined", Context.ConnectionId, cancellationToken: Context.ConnectionAborted);

        return result.Value;
    }

    public async Task LeaveGame(Guid gameId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, gameId.ToString(), Context.ConnectionAborted);
        await Clients.Group(gameId.ToString()).SendAsync("UserLeft", Context.ConnectionId, cancellationToken: Context.ConnectionAborted);
    }

            public async Task StartGame(Guid gameId)
    {
        var handler = _serviceProvider.GetRequiredService<StartGame.Handler>();
        var userId = GetUserId();
        var resp = await handler.HandleAsync(new StartGame.Request(gameId), userId, Context.ConnectionAborted);
        resp.ThrowIfError();
        
        var q = resp.Value;
        var questionDto = new JoinGame.QuestionDto(1, q.Text, null);
        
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
}
