using ErrorOr;
using Quizalu.Server.Abstractions.Repositories;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Repositories;

public class UserRepository : IUserRepository
{
    private readonly List<User> _users = new();

    public Task<ErrorOr<User>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = _users.FirstOrDefault(u => u.Id == id);
        if (user == null)
            return Task.FromResult<ErrorOr<User>>(Error.NotFound("User.NotFound", "User not found."));
        return Task.FromResult<ErrorOr<User>>(user);
    }

    public Task<ErrorOr<User>> CreateAsync(User user, CancellationToken cancellationToken = default)
    {
        _users.Add(user);
        return Task.FromResult<ErrorOr<User>>(user);
    }

    public Task<ErrorOr<Updated>> UpdateStatsAsync(Guid id, bool won, int scoreDelta, CancellationToken cancellationToken = default)
    {
        var user = _users.FirstOrDefault(u => u.Id == id);
        if (user == null)
            return Task.FromResult<ErrorOr<Updated>>(Error.NotFound("User.NotFound", "User not found."));
        
        return Task.FromResult<ErrorOr<Updated>>(Result.Updated);
    }

    public Task<ErrorOr<Deleted>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = _users.FirstOrDefault(u => u.Id == id);
        if (user == null)
            return Task.FromResult<ErrorOr<Deleted>>(Error.NotFound("User.NotFound", "User not found."));
        
        _users.Remove(user);
        return Task.FromResult<ErrorOr<Deleted>>(Result.Deleted);
    }
}
