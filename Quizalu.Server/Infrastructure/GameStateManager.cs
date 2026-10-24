using Quizalu.Server.Abstractions;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Infrastructure;

public class GameStateManager : IGameStateManager
{
    private readonly ILogger<GameStateManager> _logger;

    public GameStateManager(ILogger<GameStateManager> logger)
    {
        _logger = logger;
    }
    public Task<GameState?> GetCurrentStateAsync(string roomId, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public Task StartGameAsync(string roomId, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public Task SubmitAnswerAsync(string roomId, Guid userId, string answer, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    // Add methods to manage game state
}