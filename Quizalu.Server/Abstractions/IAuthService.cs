using ErrorOr;

namespace Quizalu.Server.Abstractions;

public interface IAuthService
{
   Task<ErrorOr<bool>> IsUserAuthenticatedAsync(Guid userId);
   Task<ErrorOr<string>> RegisterUserAsync(string username, string password);
   Task<ErrorOr<string>> LoginUserAsync(string username, string password);
   Task<ErrorOr<Success>> LogoutUserAsync(Guid userId);
}