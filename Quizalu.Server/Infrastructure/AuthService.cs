using ErrorOr;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Infrastructure;

public enum AuthFlow
{
    Standard,
    Google,
    Telegram
}

public class AuthService : IAuthService
{
    private readonly IEnumerable<IAuthProvider> _providers;
    public AuthService()
    {
    }

    public Task<ErrorOr<bool>> IsUserAuthenticatedAsync(Guid userId)
    {
        throw new NotImplementedException();
    }

    public Task<ErrorOr<string>> LoginUserAsync(string username, string password)
    {
        throw new NotImplementedException();
    }

    public Task<ErrorOr<Success>> LogoutUserAsync(Guid userId)
    {
        throw new NotImplementedException();
    }

    public Task<ErrorOr<string>> RegisterUserAsync(string username, string password)
    {
        throw new NotImplementedException();
    }
}