using ErrorOr;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Abstractions.Repositories;

public interface IUserRepository
{
    Task<ErrorOr<User>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ErrorOr<User>> CreateAsync(User user, CancellationToken cancellationToken = default);
    Task<ErrorOr<Updated>> UpdateStatsAsync(Guid id, bool won, int scoreDelta, CancellationToken cancellationToken = default);
    Task<ErrorOr<Deleted>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}