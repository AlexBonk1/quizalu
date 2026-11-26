using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ErrorOr;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Domain;
using Quizalu.Server.Extensions;
using Quizalu.Server.Features.Auth;
using Quizalu.Server.Features.Games;
using Quizalu.Server.Infrastructure;

namespace Quizalu.Backend.Tests.Unit;

public class SecurityAndStorageUnitTests : IDisposable
{
    private readonly string _tempDir;

    public SecurityAndStorageUnitTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"quizalu_avatars_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void PasswordHasher_HashAndVerify_ReturnsTrueForMatchingAndFalseForWrong()
    {
        // Arrange
        const string password = "StrongPassword123!";

        // Act
        var hash = PasswordHasher.HashPassword(password);

        // Assert
        Assert.StartsWith("$argon2id$v=19$", hash);
        Assert.True(PasswordHasher.VerifyPassword(password, hash));
        Assert.False(PasswordHasher.VerifyPassword("WrongPassword123!", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("$argon2id$v=19$only4parts")]
    public void PasswordHasher_VerifyPassword_MalformedHash_ReturnsFalse(string malformedHash)
    {
        // Arrange & Act
        var valid = PasswordHasher.VerifyPassword("Password123!", malformedHash);

        // Assert
        Assert.False(valid);
    }

    [Fact]
    public void TokenService_GenerateToken_EmbedsClaimsAndRoles()
    {
        // Arrange
        var service = new TokenService("SuperSecretKeyForQuizaluTesting1234567890!", TimeSpan.FromMinutes(30));
        var userId = Guid.NewGuid();
        var auth = new ProviderAuthResult
        {
            ExternalUserId = userId,
            Email = "user@quizalu.test",
            Name = "QuizPlayer"
        };

        // Act
        var tokenStr = service.GenerateToken(auth, ["player", "admin"]);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokenStr);

        // Assert
        Assert.Equal(userId.ToString(), jwt.Claims.First(c => c.Type == "nameid").Value);
        Assert.Equal("user@quizalu.test", jwt.Claims.First(c => c.Type == "email").Value);
        Assert.Equal("QuizPlayer", jwt.Claims.First(c => c.Type == "unique_name").Value);
        var roles = jwt.Claims.Where(c => c.Type == "role").Select(c => c.Value).ToList();
        Assert.Contains("player", roles);
        Assert.Contains("admin", roles);
    }

    [Fact]
    public async Task LocalAvatarStorageService_SaveAndGetImage_RoundTripsBytes()
    {
        // Arrange
        var storage = new LocalAvatarStorageService(_tempDir);
        var payload = Encoding.UTF8.GetBytes("fake-png-bytes");
        using var input = new MemoryStream(payload);

        // Act
        var savedPath = await storage.SaveImageAsync(input, "avatar.png");
        await using var readStream = await storage.GetImageAsync("avatar.png");
        using var copy = new MemoryStream();
        await readStream.CopyToAsync(copy);

        // Assert
        Assert.True(File.Exists(savedPath));
        Assert.Equal(payload, copy.ToArray());
    }

    [Fact]
    public async Task LocalAvatarStorageService_MissingFile_ThrowsFileNotFoundException()
    {
        // Arrange
        var storage = new LocalAvatarStorageService(_tempDir);

        // Act & Assert
        await Assert.ThrowsAsync<FileNotFoundException>(() => storage.GetImageAsync("missing.png"));
    }

    [Fact]
    public async Task ExternalAuthProviders_Unimplemented_ThrowNotImplementedException()
    {
        // Arrange
        var google = new GoogleAuthProvider();
        var telegram = new TelegramAuthProvider();

        // Act & Assert
        Assert.Equal("google", google.ProviderName);
        Assert.Equal("telegram", telegram.ProviderName);
        await Assert.ThrowsAsync<NotImplementedException>(() => google.AuthenticateAsync("{}"));
        await Assert.ThrowsAsync<NotImplementedException>(() => telegram.AuthenticateAsync("{}"));
    }

    [Theory]
    [InlineData("password", "12345678", true)]
    [InlineData("", "12345678", false)]
    [InlineData("password", "short", false)]
    public void LoginValidator_ValidatesProviderAndPassword(string provider, string password, bool expectedValid)
    {
        // Arrange
        var validator = new Login.Validator();
        var request = new Login.Request(provider, "user", null, password);

        // Act
        var result = validator.Validate(request);

        // Assert
        Assert.Equal(expectedValid, result.IsValid);
    }

    [Theory]
    [InlineData("Alice", "alice@test.com", "Password123", "default", true)]
    [InlineData("", "alice@test.com", "Password123", "default", false)]
    [InlineData("Alice", "not-an-email", "Password123", "default", false)]
    [InlineData("Alice", "alice@test.com", "123", "default", false)]
    [InlineData("Alice", "alice@test.com", "Password123", "", false)]
    public void RegisterValidator_ValidatesFields(string name, string email, string password, string avatar, bool expectedValid)
    {
        // Arrange
        var validator = new Register.Validator();
        var request = new Register.Request(name, email, password, avatar);

        // Act
        var result = validator.Validate(request);

        // Assert
        Assert.Equal(expectedValid, result.IsValid);
    }

    [Theory]
    [InlineData("Room", 10, 30, 5, true)]
    [InlineData("", 10, 30, 5, false)]
    [InlineData("Room", 0, 30, 5, false)]
    [InlineData("Room", 101, 30, 5, false)]
    [InlineData("Room", 10, 0, 5, false)]
    [InlineData("Room", 10, 30, 0, false)]
    public void CreateGameValidator_ValidatesRoomParameters(string title, int maxPlayers, int timeLimit, int chunkSize, bool expectedValid)
    {
        // Arrange
        var validator = new CreateGameSlice.RequestValidator();
        var req = new CreateGameSlice.Request(title, new RoomOptions
        {
            MaxPlayers = maxPlayers,
            QuestionTimeLimit = timeLimit,
            QuestionChunkSize = chunkSize
        });

        // Act
        var result = validator.Validate(req);

        // Assert
        Assert.Equal(expectedValid, result.IsValid);
    }

    [Fact]
    public void ErrorOrAndSignalRExtensions_MapErrorsAndThrowHubException()
    {
        // Arrange
        var validationResult = new ValidationResult([new ValidationFailure("Email", "Invalid email")]);
        ErrorOr<string> okVal = "token";
        ErrorOr<string> notFoundVal = Error.NotFound("Item.Missing", "Missing");
        ErrorOr<Success> successVal = Result.Success;
        ErrorOr<Created> createdVal = Result.Created;
        ErrorOr<Updated> updatedVal = Result.Updated;
        ErrorOr<Deleted> deletedVal = Result.Deleted;

        // Act
        var errorList = validationResult.ToErrorOr();
        var okRes = okVal.ToResult(v => Results.Ok(v));
        var nfRes = notFoundVal.ToResult(v => Results.Ok(v));
        var sRes = successVal.ToResult();
        var cRes = createdVal.ToResult("/items/1");
        var uRes = updatedVal.ToResult();
        var dRes = deletedVal.ToResult();
        var valProblem = errorList.ToProblemDetails();
        var conflictProblem = new List<Error> { Error.Conflict("C", "Conflict") }.ToProblemDetails();
        var unauthProblem = new List<Error> { Error.Unauthorized("U", "Unauth") }.ToProblemDetails();
        var forbProblem = new List<Error> { Error.Forbidden("F", "Forbidden") }.ToProblemDetails();
        var failProblem = new List<Error> { Error.Failure("E", "Fail") }.ToProblemDetails();
        var emptyProblem = new List<Error>().ToProblemDetails();

        // Assert
        Assert.Single(errorList);
        Assert.NotNull(okRes);
        Assert.NotNull(nfRes);
        Assert.NotNull(sRes);
        Assert.NotNull(cRes);
        Assert.NotNull(uRes);
        Assert.NotNull(dRes);
        Assert.NotNull(valProblem);
        Assert.NotNull(conflictProblem);
        Assert.NotNull(unauthProblem);
        Assert.NotNull(forbProblem);
        Assert.NotNull(failProblem);
        Assert.NotNull(emptyProblem);
        Assert.Equal("token", okVal.ValueOrThrowHubException());
        Assert.Throws<HubException>(() => notFoundVal.ThrowIfError());
        Assert.Throws<HubException>(() => notFoundVal.ValueOrThrowHubException());
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
