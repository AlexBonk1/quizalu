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
    public string ProviderName => "Password";

    /// <summary>
    /// Authenticates a user with a password.
    /// </summary>
    /// <param name="credentials">JSON username or email and password</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    const string sqlGetUser = "SELECT id, username, email, password_hash FROM Users WHERE 1=1";
    private record AuthCredentials(string Email, string Name, string Password);
    public async Task<ErrorOr<ProviderAuthResult>> AuthenticateAsync(string credentials, CancellationToken cancellationToken = default)
    {
        var credentialsObj = System.Text.Json.JsonSerializer.Deserialize<AuthCredentials>(credentials);
        var sql = sqlGetUser;
        string providedPassword = credentialsObj?.Password;
        if (providedPassword == null)
        {
            return Error.Validation("Password", "Password is required.");
        }
        string providedEmail = credentialsObj?.Email;
        if (providedEmail != null)
        {
            sql += " AND email = @Email";
        }
        string providedName = credentialsObj?.Name;
        if(providedName != null)
        {
            sql += " AND username = @Name";
        }
        if(providedEmail == null || providedName == null)
        {
            return Error.Validation("Email/Name", "Email and Name are required.");
        }

        using var connection = await _dbConnectionService.CreateConnectionAsync();
        var user = await connection.QuerySingleOrDefaultAsync<User>(sql, new { Email = providedEmail, Name = providedName });
        if(user == null || string.IsNullOrEmpty(user.PasswordHash))
        {
            return Error.Validation("User", "User not found.");
        }
        if (PasswordHasher.VerifyPassword(providedPassword, user.PasswordHash))
        {
            var result = new ProviderAuthResult
            {
                ExternalUserId = Guid.CreateVersion7(), 
                Email = providedEmail,
                Name = providedName
            };
            return result;
        }
        return Error.Validation("Password", "Invalid password.");
    }

}