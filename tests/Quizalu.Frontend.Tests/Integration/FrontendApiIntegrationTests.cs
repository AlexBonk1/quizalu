using System.Net;
using Quizalu.Frontend.Models;
using Quizalu.Frontend.Services;
using Quizalu.Frontend.Tests.Helpers;

namespace Quizalu.Frontend.Tests.Integration;

public class FrontendApiIntegrationTests
{
    [Theory]
    [InlineData("", "12345678")]
    [InlineData("alice", "short")]
    public async Task AuthService_Login_InvalidInputs_FailsBeforeHttpCall(string login, string password)
    {
        // Arrange
        var stub = new StubHttpMessageHandler((_, _) => throw new InvalidOperationException("HTTP should not be called"));
        using var http = new HttpClient(stub) { BaseAddress = new Uri("http://localhost:5000/api/") };
        var storage = new InMemoryLocalStorage();
        var auth = new AuthService(http, storage, new CustomAuthStateProvider(storage, http));

        // Act
        var res = await auth.LoginAsync(login, password);

        // Assert
        Assert.False(res.Success);
        Assert.Empty(stub.SentRequests);
    }

    [Fact]
    public async Task AuthService_LoginAndLogout_UsesHttpStubAndUpdatesSession()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var jwt = JwtTestHelper.CreateJwt(userId, "alice", "alice@test.com", ["player"], DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());
        var stub = new StubHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/auth/login"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new { token = jwt }));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        using var http = new HttpClient(stub) { BaseAddress = new Uri("http://localhost:5000/api/") };
        var storage = new InMemoryLocalStorage();
        var provider = new CustomAuthStateProvider(storage, http);
        var auth = new AuthService(http, storage, provider);

        // Act
        var loginRes = await auth.LoginAsync("alice@test.com", "Password123!");
        var session = await auth.GetSessionAsync();
        await auth.LogoutAsync();
        var afterLogout = await auth.GetSessionAsync();

        // Assert
        Assert.True(loginRes.Success);
        Assert.True(session.IsAuthenticated);
        Assert.Equal("alice", session.Username);
        Assert.False(afterLogout.IsAuthenticated);
        Assert.False(storage.ContainsKey("token"));
    }

    [Fact]
    public async Task AuthService_Login_Http401_ReturnsErrorDetail()
    {
        // Arrange
        var stub = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.Unauthorized, new { title = "Invalid password." })));
        using var http = new HttpClient(stub) { BaseAddress = new Uri("http://localhost:5000/api/") };
        var storage = new InMemoryLocalStorage();
        var auth = new AuthService(http, storage, new CustomAuthStateProvider(storage, http));

        // Act
        var res = await auth.LoginAsync("alice", "WrongPass123!");

        // Assert
        Assert.False(res.Success);
        Assert.Equal("Invalid password.", res.ErrorMessage);
    }

    [Fact]
    public async Task AuthService_RegisterAndGuestLogin_WorkWithStubbedEndpoints()
    {
        // Arrange
        var jwt = JwtTestHelper.CreateJwt(Guid.NewGuid(), "guest_1", "guest@quizalu.local", ["player"], DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());
        var stub = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new { token = jwt })));
        using var http = new HttpClient(stub) { BaseAddress = new Uri("http://localhost:5000/api/") };
        var storage = new InMemoryLocalStorage();
        var auth = new AuthService(http, storage, new CustomAuthStateProvider(storage, http));

        // Act
        var shortGuest = await auth.LoginAsGuestAsync("a");
        var guestRes = await auth.LoginAsGuestAsync("Viktor");
        var session = await auth.GetSessionAsync();

        // Assert
        Assert.False(shortGuest.Success);
        Assert.True(guestRes.Success);
        Assert.True(session.IsGuest);
        Assert.Equal("Viktor", session.Username);
    }

    [Fact]
    public async Task QuizApiService_CrudAndStatsMethods_CallExpectedEndpointsAndHandleErrors()
    {
        // Arrange
        var gameId = Guid.NewGuid();
        var catId = Guid.NewGuid();
        var qId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var stub = new StubHttpMessageHandler((req, _) =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (req.Method == HttpMethod.Get && path.EndsWith("/categories"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new[] { new CategoryDto { Id = catId, Name = "IT" } }));
            if (req.Method == HttpMethod.Post && path.EndsWith("/categories"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created));
            if (req.Method == HttpMethod.Delete && path.Contains("/categories/"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            if (req.Method == HttpMethod.Get && path.Contains("/games?"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new[] { new GameSummaryDto { Id = gameId, Title = "Room1" } }));
            if (req.Method == HttpMethod.Get && path.Contains($"/games/{gameId}"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new GameDetailsDto { Id = gameId, Title = "Room1" }));
            if (req.Method == HttpMethod.Post && path.EndsWith("/games"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new GameCreatedResponse { GameId = gameId }));
            if (req.Method == HttpMethod.Put && path.Contains("/settings"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            if (req.Method == HttpMethod.Delete && path.Contains($"/games/{gameId}"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            if (req.Method == HttpMethod.Post && path.Contains("/vote"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            if (req.Method == HttpMethod.Post && path.Contains("/status"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            if (req.Method == HttpMethod.Get && path.EndsWith("/leaderboard"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new[] { new LeaderboardEntryDto { Rank = 1, UserId = userId, Username = "alice", TotalScore = 50 } }));
            if (req.Method == HttpMethod.Get && path.EndsWith("/users/me/profile"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new UserProfileDto { UserId = userId, Username = "alice", TotalScore = 50 }));
            if (req.Method == HttpMethod.Get && path.Contains("/questions?"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new PagedResult<AdminQuestionItem> { TotalCount = 1, Items = [new AdminQuestionItem { Id = qId, Text = "Q?" }] }));
            if (req.Method == HttpMethod.Post && path.EndsWith("/questions"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new AdminQuestionItem { Id = qId, Text = "Q?" }));
            if (req.Method == HttpMethod.Put && path.Contains($"/questions/{qId}"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new AdminQuestionItem { Id = qId, Text = "Q2?" }));
            if (req.Method == HttpMethod.Delete && path.Contains($"/questions/{qId}"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            if (req.Method == HttpMethod.Post && path.EndsWith("/questions/import"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new { imported = 3 }));
            if (req.Method == HttpMethod.Post && path.EndsWith("/users/ban"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            if (req.Method == HttpMethod.Get && path.Contains("/users?"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new PagedResult<AdminUserItem> { TotalCount = 1, Items = [new AdminUserItem { Id = userId, Username = "alice" }] }));
            if (req.Method == HttpMethod.Post && path.Contains("/role"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        using var http = new HttpClient(stub) { BaseAddress = new Uri("http://localhost:5000/api/") };
        var storage = new InMemoryLocalStorage();
        var api = new QuizApiService(http, storage);

        // Act & Assert
        Assert.Single(await api.GetCategoriesAsync());
        Assert.True(await api.CreateCategoryAsync("Science"));
        Assert.True(await api.DeleteCategoryAsync(catId));
        Assert.Single(await api.GetGamesAsync(1, 10, "Room"));
        Assert.Equal("Room1", (await api.GetGameByIdAsync(gameId))?.Title);
        var (createdId, err) = await api.CreateGameAsync(new CreateGameRequest { Title = "Room1" });
        Assert.Equal(gameId, createdId);
        Assert.Null(err);
        Assert.True(await api.UpdateRoomSettingsAsync(gameId, new CreateGameRequest { Title = "Room2" }));
        Assert.True(await api.DeleteGameAsync(gameId));
        Assert.True(await api.VoteQuestionAsync(qId, 1));
        Assert.True(await api.SetQuestionStatusAsync(qId, "approved"));
        Assert.Single(await api.GetLeaderboardAsync());
        Assert.Equal("alice", (await api.GetMyProfileAsync())?.Username);
        Assert.Single((await api.GetQuestionsPagedAsync(catId, "Q", 1, 10)).Items);
        Assert.NotNull(await api.CreateQuestionAsync(new SaveQuestionRequest { CategoryId = catId, Text = "Q?", Answer = "A" }));
        Assert.Equal("Q2?", (await api.UpdateQuestionAsync(qId, new SaveQuestionRequest { CategoryId = catId, Text = "Q2?", Answer = "A" }))?.Text);
        Assert.True(await api.DeleteQuestionAsync(qId));
        Assert.Equal(3, await api.ImportQuestionsAsync([new SaveQuestionRequest { CategoryId = catId, Text = "Q", Answer = "A" }]));
        Assert.True(await api.BanUserAsync(userId, "spam"));
        Assert.Single((await api.GetUsersPagedAsync("alice", 1, 25)).Items);
        Assert.True(await api.SetUserAdminRoleAsync(userId, true));
    }

    [Fact]
    public async Task QuizApiService_WhenServerThrows_ReturnsSafeFallbacks()
    {
        // Arrange
        var stub = new StubHttpMessageHandler((_, _) => throw new HttpRequestException("offline"));
        using var http = new HttpClient(stub) { BaseAddress = new Uri("http://localhost:5000/api/") };
        var api = new QuizApiService(http, new InMemoryLocalStorage());

        // Act & Assert
        Assert.Empty(await api.GetCategoriesAsync());
        Assert.Empty(await api.GetGamesAsync());
        Assert.Null(await api.GetGameByIdAsync(Guid.NewGuid()));
        var (id, error) = await api.CreateGameAsync(new CreateGameRequest { Title = "Fail" });
        Assert.Null(id);
        Assert.NotNull(error);
        Assert.False(await api.DeleteGameAsync(Guid.NewGuid()));
        Assert.False(await api.UpdateRoomSettingsAsync(Guid.NewGuid(), new CreateGameRequest()));
        Assert.False(await api.VoteQuestionAsync(Guid.NewGuid(), -1));
        Assert.False(await api.SetQuestionStatusAsync(Guid.NewGuid(), "rejected"));
        Assert.Empty(await api.GetLeaderboardAsync());
        Assert.Null(await api.GetMyProfileAsync());
        Assert.Empty((await api.GetQuestionsPagedAsync()).Items);
        Assert.Null(await api.CreateQuestionAsync(new SaveQuestionRequest()));
        Assert.Null(await api.UpdateQuestionAsync(Guid.NewGuid(), new SaveQuestionRequest()));
        Assert.False(await api.DeleteQuestionAsync(Guid.NewGuid()));
        Assert.Equal(0, await api.ImportQuestionsAsync([]));
        Assert.False(await api.BanUserAsync(Guid.NewGuid(), "r"));
        Assert.Empty((await api.GetUsersPagedAsync()).Items);
        Assert.False(await api.SetUserAdminRoleAsync(Guid.NewGuid(), false));
    }
}
