namespace Quizalu.Server.Abstractions;


/// <summary>
/// Logic for managing the state of the game, including starting the game, submitting answers, and retrieving the current state.
/// </summary>
public interface IGameStateManager
{
    Task StartGameAsync(string roomId, CancellationToken cancellationToken = default);
    Task SubmitAnswerAsync(string roomId, Guid userId, string answer, CancellationToken cancellationToken = default);
    Task<Domain.GameState?> GetCurrentStateAsync(string roomId, CancellationToken cancellationToken = default);
}