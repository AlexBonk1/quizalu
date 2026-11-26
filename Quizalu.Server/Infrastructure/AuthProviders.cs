using System.Security.Cryptography;
using System.Text;
using Dapper;
using ErrorOr;
using Konscious.Security.Cryptography;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Infrastructure;

public class PasswordAuthProvider : IAuthProvider
{
    private readonly IDbConnectionService _dbConnectionService;
    public PasswordAuthProvider(IDbConnectionService dbConnectionService)
    {
        _dbConnectionService = dbConnectionService;
    }
    public string ProviderName => "password";

    /// <summary>
    /// Authenticates a user with a password.
    /// </summary>
    /// <param name="credentials">JSON username or email and password</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    const string sqlGetUser = "SELECT id, username, email, password_hash FROM Users WHERE 1=1";
    private sealed record UserAuthData(Guid Id, string Username, string Email, string PasswordHash);
    private sealed record AuthCredentials(string Email, string Name, string Password);
    public async Task<ErrorOr<ProviderAuthResult>> AuthenticateAsync(string credentials, CancellationToken cancellationToken = default)
{
    var credentialsObj = System.Text.Json.JsonSerializer.Deserialize<AuthCredentials>(credentials);
    
    string? providedPassword = credentialsObj?.Password;
    if (string.IsNullOrEmpty(providedPassword))
    {
        return Error.Validation("Password", "Password is required.");
    }

    string? providedEmail = credentialsObj?.Email;
    string? providedName = credentialsObj?.Name;

    if (string.IsNullOrEmpty(providedEmail) && string.IsNullOrEmpty(providedName))
    {
        return Error.Validation("Email/Name", "Email or Username is required.");
    }

    var sql = "SELECT id AS Id, username AS Username, email AS Email, password_hash AS PasswordHash FROM Users WHERE 1=1";
    var parameters = new DynamicParameters();

    if (!string.IsNullOrEmpty(providedEmail))
    {
        sql += " AND email = @Email";
        parameters.Add("Email", providedEmail);
    }

    if (!string.IsNullOrEmpty(providedName))
    {
        sql += " AND username = @Name";
        parameters.Add("Name", providedName);
    }

    using var connection = await _dbConnectionService.CreateConnectionAsync();
    var user = await connection.QuerySingleOrDefaultAsync<UserAuthData>(sql, parameters);
    
    if (user == null || string.IsNullOrEmpty(user.PasswordHash))
    {
        return Error.Validation("User", "User not found.");
    }

    if (PasswordHasher.VerifyPassword(providedPassword, user.PasswordHash))
    {
        var result = new ProviderAuthResult
        {
            ExternalUserId = user.Id, 
            Email = user.Email,
            Name = user.Username
        };
        return result;
    }

    return Error.Validation("Password", "Invalid password.");
}
}

public class GoogleAuthProvider : IAuthProvider
{
    public string ProviderName => "google";

    public Task<ErrorOr<ProviderAuthResult>> AuthenticateAsync(string credentials, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }
}

public class TelegramAuthProvider : IAuthProvider
{
    public string ProviderName => "telegram";
    public Task<ErrorOr<ProviderAuthResult>> AuthenticateAsync(string credentials, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }
}