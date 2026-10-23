namespace Quizalu.Server.Abstractions;

public interface IAuthService
{
   Task<bool> IsUserAuthenticatedAsync(Guid userId);
   Task RegisterUserAsync(string username, string password);
   Task LoginUserAsync(string username, string password);
   Task LogoutUserAsync(Guid userId);
}