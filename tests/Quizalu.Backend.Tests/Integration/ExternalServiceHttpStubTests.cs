using System.Net;
using System.Net.Http.Json;
using Quizalu.Backend.Tests.Helpers;

namespace Quizalu.Backend.Tests.Integration;

public class ExternalServiceHttpStubTests
{
    private record ExternalUserPayload(string Sub, string Email, string Name);

    [Fact]
    public async Task ExternalOAuthClient_WhenStubReturns200_ParsesExternalIdentity()
    {
        // Arrange
        var stubHandler = new StubHttpMessageHandler((req, _) =>
        {
            Assert.Equal(HttpMethod.Get, req.Method);
            Assert.Equal("Bearer", req.Headers.Authorization?.Scheme);
            return Task.FromResult(StubHttpMessageHandler.JsonResponse(
                HttpStatusCode.OK,
                """{"sub":"ext-42","email":"ext@quizalu.test","name":"ExternalUser"}"""));
        });

        using var httpClient = new HttpClient(stubHandler) { BaseAddress = new Uri("https://oauth.external.test/") };
        httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "ext-token");

        // Act
        var user = await httpClient.GetFromJsonAsync<ExternalUserPayload>("userinfo");

        // Assert
        Assert.NotNull(user);
        Assert.Equal("ext-42", user!.Sub);
        Assert.Equal("ext@quizalu.test", user.Email);
        Assert.Single(stubHandler.SentRequests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task ExternalOAuthClient_WhenStubReturnsErrorStatus_ReportsFailure(HttpStatusCode statusCode)
    {
        // Arrange
        var stubHandler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(statusCode)));
        using var httpClient = new HttpClient(stubHandler) { BaseAddress = new Uri("https://oauth.external.test/") };

        // Act
        var response = await httpClient.GetAsync("userinfo");

        // Assert
        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal(statusCode, response.StatusCode);
    }

    [Fact]
    public async Task ExternalWebhookClient_WhenStubThrowsNetworkError_PropagatesHttpRequestException()
    {
        // Arrange
        var stubHandler = new StubHttpMessageHandler((_, _) =>
            throw new HttpRequestException("External Telegram API unreachable"));
        using var httpClient = new HttpClient(stubHandler) { BaseAddress = new Uri("https://api.telegram.org/") };

        // Act & Assert
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            httpClient.PostAsJsonAsync("bot123/sendMessage", new { chat_id = 1, text = "ping" }));
    }
}
