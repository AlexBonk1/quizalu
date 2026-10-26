using ErrorOr;

namespace Quizalu.Server.Abstractions;
public class ProviderAuthResult
{   
    public Guid ExternalUserId { get; set; } // ID в телеграме или гугле
    public string? Email { get; set; }
    public string? Name { get; set; }
    public string? Password { get; set; } // Для PasswordAuthProvider
}

public interface IAuthProvider
{
    string ProviderName { get; }
    Task<ErrorOr<ProviderAuthResult>> AuthenticateAsync(string credentials, CancellationToken cancellationToken = default);
}