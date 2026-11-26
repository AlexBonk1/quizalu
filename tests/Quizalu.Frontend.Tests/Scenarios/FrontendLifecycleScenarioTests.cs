using System.Net;
using Quizalu.Frontend.Models;
using Quizalu.Frontend.Services;
using Quizalu.Frontend.Tests.Helpers;

namespace Quizalu.Frontend.Tests.Scenarios;

public class FrontendLifecycleScenarioTests
{
    [Fact]
    public async Task PlayerSessionScenario_GuestToLoginToRoomCreationToProfileToLogout()
    {
        // Arrange
        var storage = new InMemoryLocalStorage();
        var userId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var qId = Guid.NewGuid();
        var jwt = JwtTestHelper.CreateJwt(userId, "player1", "p1@test.com", ["player"], DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());

        var stubBackend = new StubHttpMessageHandler((req, _) =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path.EndsWith("/auth/login"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new { token = jwt }));

            // All protected endpoints require Bearer token attached by JwtAuthorizationMessageHandler
            if (req.Headers.Authorization?.Scheme != "Bearer" || req.Headers.Authorization.Parameter != jwt)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));

            if (req.Method == HttpMethod.Post && path.EndsWith("/games"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new GameCreatedResponse { GameId = gameId }));
            if (req.Method == HttpMethod.Put && path.EndsWith($"/games/{gameId}/settings"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            if (req.Method == HttpMethod.Post && path.EndsWith($"/questions/{qId}/vote"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            if (req.Method == HttpMethod.Get && path.EndsWith("/users/me/profile"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new UserProfileDto { UserId = userId, Username = "player1", TotalScore = 18 }));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        var jwtHandler = new JwtAuthorizationMessageHandler(storage) { InnerHandler = stubBackend };
        using var http = new HttpClient(jwtHandler) { BaseAddress = new Uri("http://localhost:5000/api/") };
        var authState = new CustomAuthStateProvider(storage, http);
        var authService = new AuthService(http, storage, authState);
        var apiService = new QuizApiService(http, storage);

        // Act 1: Initial anonymous state
        var initialSession = await authService.GetSessionAsync();
        Assert.False(initialSession.IsAuthenticated);

        // Act 2: Login -> Authenticated
        var login = await authService.LoginAsync("player1", "Password123!");
        Assert.True(login.Success);
        var activeSession = await authService.GetSessionAsync();
        Assert.True(activeSession.IsAuthenticated);
        Assert.False(activeSession.IsAdmin);

        // Act 3: Create room -> Save private room code -> Find by code -> Update settings
        var (createdGameId, error) = await apiService.CreateGameAsync(new CreateGameRequest { Title = "Приватная" });
        Assert.Equal(gameId, createdGameId);
        Assert.Null(error);

        await apiService.SaveRoomMetaAsync(new PrivateRoomMeta { GameId = gameId, Code = "AB12", RoundTimeSeconds = 45, TotalRounds = 10 });
        var foundByCode = await apiService.FindRoomByCodeAsync(" ab12 ");
        var metaById = await apiService.GetRoomMetaAsync(gameId);
        Assert.Equal(gameId, foundByCode?.GameId);
        Assert.Equal("AB12", metaById?.Code);

        Assert.True(await apiService.UpdateRoomSettingsAsync(gameId, new CreateGameRequest { Title = "Приватная 2" }));
        Assert.True(await apiService.VoteQuestionAsync(qId, 1));

        // Act 4: Fetch profile after match
        var profile = await apiService.GetMyProfileAsync();
        Assert.Equal(18, profile?.TotalScore);

        // Act 5: Logout -> Anonymous, subsequent protected call fails with 401
        await authService.LogoutAsync();
        Assert.False((await authService.GetSessionAsync()).IsAuthenticated);
        Assert.Null(await apiService.GetMyProfileAsync());
    }

    [Fact]
    public async Task AdminModerationScenario_LoginAsAdminAndManageContent()
    {
        // Arrange
        var storage = new InMemoryLocalStorage();
        var adminId = Guid.NewGuid();
        var qId = Guid.NewGuid();
        var jwt = JwtTestHelper.CreateJwt(adminId, "root", "root@test.com", ["admin"], DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());

        var stub = new StubHttpMessageHandler((req, _) =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path.EndsWith("/auth/login"))
                return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, new { token = jwt }));
            if (path.EndsWith("/categories"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created));
            if (path.EndsWith($"/questions/{qId}/status"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        var jwtHandler = new JwtAuthorizationMessageHandler(storage) { InnerHandler = stub };
        using var http = new HttpClient(jwtHandler) { BaseAddress = new Uri("http://localhost:5000/api/") };
        var authState = new CustomAuthStateProvider(storage, http);
        var auth = new AuthService(http, storage, authState);
        var api = new QuizApiService(http, storage);

        // Act
        await auth.LoginAsync("root", "AdminPass123!");
        var session = await auth.GetSessionAsync();
        var catCreated = await api.CreateCategoryAsync("География");
        var approved = await api.SetQuestionStatusAsync(qId, "approved");

        // Assert
        Assert.True(session.IsAuthenticated);
        Assert.True(session.IsAdmin);
        Assert.True(catCreated);
        Assert.True(approved);
    }
}
