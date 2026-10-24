namespace Quizalu.Server.Abstractions;

using Quizalu.Server.Domain;

public interface ITokenService
{
    string GenerateToken(User user);
    Guid? ValidateToken(string token);
}