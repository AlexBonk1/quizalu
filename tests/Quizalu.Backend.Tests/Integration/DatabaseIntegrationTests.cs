using Dapper;
using ErrorOr;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Quizalu.Backend.Tests.Helpers;
using Quizalu.Server;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Features.Auth;
using Quizalu.Server.Infrastructure;
using Quizalu.Server.Services;
using StackExchange.Redis;

namespace Quizalu.Backend.Tests.Integration;

public class DatabaseIntegrationTests : IDisposable
{
    private readonly SqliteTestDbService _db = new();
    private readonly TokenService _tokenService = new("SuperSecretKeyForQuizaluIntegrationTests12345!", TimeSpan.FromHours(1));

    [Fact]
    public async Task RegisterAndLogin_WithRealSqliteDb_PersistsUserAndAuthenticates()
    {
        // Arrange
        var registerSlice = new Register();
        var loginSlice = new Login();
        var regLogger = Substitute.For<ILogger<Register>>();
        var loginLogger = Substitute.For<ILogger<Login>>();
        var provider = new PasswordAuthProvider(_db);

        // Act 1: Register a brand-new user via Register.HandleAsync
        var regResult = await registerSlice.HandleAsync(
            new Register.Request("bob", "bob@quizalu.test", "SecretPass123!", "default"),
            _tokenService,
            _db,
            regLogger,
            CancellationToken.None);

        // Act 2: Seed user with explicit UUID and authenticate via PasswordAuthProvider + Login
        var userId = Guid.NewGuid();
        var passwordHash = PasswordHasher.HashPassword("SecretPass123!");
        using (var conn = await _db.CreateConnectionAsync())
        {
            await conn.ExecuteAsync(
                "INSERT INTO users (id, username, email, password_hash, avatar, roles) VALUES (@Id, @Username, @Email, @Hash, 'default', 'player')",
                new { Id = userId.ToString(), Username = "alice", Email = "alice@quizalu.test", Hash = passwordHash });
        }

        var loginResult = await loginSlice.HandleAsync(
            new Login.Request("password", "alice", null, "SecretPass123!"),
            [provider],
            _tokenService,
            _db,
            loginLogger,
            CancellationToken.None);

        // Assert
        Assert.False(regResult.IsError);
        Assert.False(string.IsNullOrWhiteSpace(regResult.Value));
        Assert.False(loginResult.IsError);
        Assert.False(string.IsNullOrWhiteSpace(loginResult.Value));
    }

    [Theory]
    [InlineData("password", "alice", "WrongPass123!", "Password")]
    [InlineData("password", "ghost", "SecretPass123!", "User")]
    [InlineData("unknown_provider", "alice", "SecretPass123!", "Provider")]
    public async Task Login_WithInvalidCredentialsOrProvider_ReturnsExpectedValidationError(
        string providerName, string username, string password, string expectedErrorCode)
    {
        // Arrange
        var userId = Guid.NewGuid();
        using (var conn = await _db.CreateConnectionAsync())
        {
            await conn.ExecuteAsync(
                "INSERT INTO users (id, username, email, password_hash, avatar, roles) VALUES (@Id, 'alice', 'alice@test.com', @Hash, 'default', 'player')",
                new { Id = userId.ToString(), Hash = PasswordHasher.HashPassword("SecretPass123!") });
        }

        var loginSlice = new Login();
        var provider = new PasswordAuthProvider(_db);
        var logger = Substitute.For<ILogger<Login>>();

        // Act
        var result = await loginSlice.HandleAsync(
            new Login.Request(providerName, username, null, password),
            [provider],
            _tokenService,
            _db,
            logger,
            CancellationToken.None);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(expectedErrorCode, result.FirstError.Code);
    }

    [Fact]
    public async Task MatchStatsSyncService_SyncGameAsync_UpsertsMatchAndResultsWithoutDuplicates()
    {
        // Arrange
        var redis = new InMemoryRedisFake();
        var gameId = Guid.NewGuid();
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();

        await redis.Database.SetAddAsync(RedisKeys.Lobbies, gameId.ToString());
        await redis.Database.HashSetAsync(RedisKeys.LobbySettings(gameId), [new HashEntry("status", "InProgress")]);
        await redis.Database.SortedSetAddAsync(RedisKeys.Scores(gameId), p1.ToString(), 12);
        await redis.Database.SortedSetAddAsync(RedisKeys.Scores(gameId), p2.ToString(), 6);

        // Act: sync once, increase p1 score, sync again via SyncAllActiveGamesAsync
        await MatchStatsSyncService.SyncGameAsync(gameId, redis.Multiplexer, _db);
        await redis.Database.SortedSetIncrementAsync(RedisKeys.Scores(gameId), p1.ToString(), 5);
        await MatchStatsSyncService.SyncAllActiveGamesAsync(redis.Multiplexer, _db);

        // Assert
        using var conn = await _db.CreateConnectionAsync();
        var matchCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM matches");
        var p1Score = await conn.ExecuteScalarAsync<int>("SELECT score FROM match_results WHERE user_id = @Uid", new { Uid = p1.ToString() });
        var p1Rank = await conn.ExecuteScalarAsync<int>("SELECT rank FROM match_results WHERE user_id = @Uid", new { Uid = p1.ToString() });
        var p2Rank = await conn.ExecuteScalarAsync<int>("SELECT rank FROM match_results WHERE user_id = @Uid", new { Uid = p2.ToString() });

        Assert.Equal(1, matchCount);
        Assert.Equal(17, p1Score);
        Assert.Equal(1, p1Rank);
        Assert.Equal(2, p2Rank);
    }

    public void Dispose()
    {
        _db.Dispose();
    }
}
