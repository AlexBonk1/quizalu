using System.Net;
using System.Security.Claims;
using Microsoft.JSInterop;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Quizalu.Frontend.Models;
using Quizalu.Frontend.Services;
using Quizalu.Frontend.Tests.Helpers;

namespace Quizalu.Frontend.Tests.Unit;

public class AuthAndStorageUnitTests
{
    [Fact]
    public async Task CustomAuthStateProvider_ValidTokenWithRoles_AuthenticatesUserAndSetsHeader()
    {
        // Arrange
        var storage = new InMemoryLocalStorage();
        var userId = Guid.NewGuid();
        var futureExp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds();
        var jwt = JwtTestHelper.CreateJwt(userId, "adminUser", "admin@test.com", ["player", "admin"], futureExp);
        await storage.SetAsync("token", jwt);
        using var http = new HttpClient { BaseAddress = new Uri("http://localhost:5000/api/") };
        var provider = new CustomAuthStateProvider(storage, http);

        // Act
        var state = await provider.GetAuthenticationStateAsync();

        // Assert
        Assert.True(state.User.Identity?.IsAuthenticated);
        Assert.Equal(userId.ToString(), state.User.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.True(state.User.IsInRole("admin"));
        Assert.Equal("Bearer", http.DefaultRequestHeaders.Authorization?.Scheme);
        Assert.Equal(jwt, http.DefaultRequestHeaders.Authorization?.Parameter);
    }

    [Fact]
    public async Task CustomAuthStateProvider_ExpiredToken_ClearsStorageAndReturnsAnonymous()
    {
        // Arrange
        var storage = new InMemoryLocalStorage();
        var expired = DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeSeconds();
        var jwt = JwtTestHelper.CreateJwt(Guid.NewGuid(), "old", "old@test.com", ["player"], expired);
        await storage.SetAsync("token", jwt);
        using var http = new HttpClient();
        var provider = new CustomAuthStateProvider(storage, http);

        // Act
        var state = await provider.GetAuthenticationStateAsync();

        // Assert
        Assert.False(state.User.Identity?.IsAuthenticated ?? false);
        Assert.False(storage.ContainsKey("token"));
        Assert.Null(http.DefaultRequestHeaders.Authorization);
    }

    [Theory]
    [InlineData("a.bm90LWpzb24.c")]
    [InlineData("a.!!!invalid-base64!!!.c")]
    public async Task CustomAuthStateProvider_MalformedToken_ReturnsAnonymousWithoutThrowing(string badToken)
    {
        // Arrange
        var storage = new InMemoryLocalStorage();
        await storage.SetAsync("token", badToken);
        using var http = new HttpClient();
        var provider = new CustomAuthStateProvider(storage, http);

        // Act
        var state = await provider.GetAuthenticationStateAsync();

        // Assert
        Assert.False(state.User.Identity?.IsAuthenticated ?? false);
    }

    [Fact]
    public async Task JwtAuthorizationMessageHandler_AttachesBearerTokenFromMockedStorage()
    {
        // Arrange
        var mockStorage = Substitute.For<IBrowserLocalStorage>();
        mockStorage.GetAsync<string>("token").Returns(new ValueTask<string?>("\"my-jwt-token\""));
        var stubInner = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var handler = new JwtAuthorizationMessageHandler(mockStorage) { InnerHandler = stubInner };
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5000/api/") };

        // Act
        await client.GetAsync("games");

        // Assert
        var sent = Assert.Single(stubInner.SentRequests);
        Assert.Equal("Bearer", sent.Headers.Authorization?.Scheme);
        Assert.Equal("my-jwt-token", sent.Headers.Authorization?.Parameter);
    }

    [Fact]
    public async Task JwtAuthorizationMessageHandler_WithoutToken_DoesNotAttachAuthorizationHeader()
    {
        // Arrange
        var mockStorage = Substitute.For<IBrowserLocalStorage>();
        mockStorage.GetAsync<string>("token").Returns(new ValueTask<string?>((string?)null));
        var stubInner = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var handler = new JwtAuthorizationMessageHandler(mockStorage) { InnerHandler = stubInner };
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5000/api/") };

        // Act
        await client.GetAsync("games");

        // Assert
        var sent = Assert.Single(stubInner.SentRequests);
        Assert.Null(sent.Headers.Authorization);
    }

    [Fact]
    public async Task SoundService_RespectsMuteToggleAndSwallowsJsErrors()
    {
        // Arrange
        var js = Substitute.For<IJSRuntime>();
        var storage = new InMemoryLocalStorage();
        await storage.SetAsync("quizalu_sound_muted", false);
        var sound = new SoundService(js, storage);

        // Act
        await sound.InitializeAsync();
        await sound.PlayHintClickAsync();
        await sound.PlayCorrectChordAsync();
        await sound.ToggleMuteAsync();
        await sound.PlayHintClickAsync();
        await sound.PlayCorrectChordAsync();

        // Assert
        Assert.True(sound.IsMuted);
        Assert.True(await storage.GetAsync<bool>("quizalu_sound_muted"));
    }

    [Fact]
    public async Task LocalStorageService_DelegatesToJsRuntimeAndHandlesInvalidJson()
    {
        // Arrange
        var js = Substitute.For<IJSRuntime>();
        js.InvokeAsync<string?>("localStorage.getItem", Arg.Any<object?[]>())
            .Returns(new ValueTask<string?>("{\"name\":\"Science\"}"), new ValueTask<string?>("{bad-json"), new ValueTask<string?>(""));
        var ls = new LocalStorageService(js);

        // Act
        await ls.SetAsync("cat", new CategoryDto { Name = "Science" });
        await ls.SetAsync<CategoryDto?>("nullKey", null);
        var valid = await ls.GetAsync<CategoryDto>("cat");
        var invalid = await ls.GetAsync<CategoryDto>("bad");
        var empty = await ls.GetAsync<CategoryDto>("empty");
        await ls.RemoveAsync("cat");
        await ls.ClearAsync();

        // Assert
        Assert.Equal("Science", valid?.Name);
        Assert.Null(invalid);
        Assert.Null(empty);
    }

    [Theory]
    [InlineData("admin", true, "admin")]
    [InlineData("ADMIN", true, "admin")]
    [InlineData("player", false, "player")]
    public void AdminUserItem_AndUserSession_ResolveRolesCorrectly(string role, bool expectedAdmin, string expectedDisplay)
    {
        // Arrange
        var user = new AdminUserItem { Username = "u", Roles = [role] };
        var session = new UserSession { UserId = Guid.NewGuid(), Username = "u", Roles = [role] };
        var qId = Guid.NewGuid();
        var q1 = new QuestionDto { QuestionId = qId };
        var q2 = new QuestionDto { Id = qId };

        // Act & Assert
        Assert.Equal(expectedAdmin, user.IsAdmin);
        Assert.Equal(expectedDisplay, user.RoleDisplay);
        Assert.True(session.IsAuthenticated);
        Assert.Equal(expectedAdmin, session.IsAdmin);
        Assert.Equal(qId, q1.ResolvedId);
        Assert.Equal(qId, q2.ResolvedId);
    }
}
