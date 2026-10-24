public class ProviderAuthResult
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
    
    // Унифицированные данные, которые отдал провайдер
    public string? ExternalUserId { get; set; } // ID в телеграме или гугле
    public string? Email { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? AvatarUrl { get; set; }
}

public interface IAuthProvider
{
    string ProviderName { get; }
    Task<ProviderAuthResult> AuthenticateAsync(string credentials, CancellationToken cancellationToken = default);
}