namespace Quizalu.Server.Abstractions;

using Quizalu.Server.Domain;

public interface ITokenService
{
    string GenerateToken(ProviderAuthResult user, string[] roles);
}