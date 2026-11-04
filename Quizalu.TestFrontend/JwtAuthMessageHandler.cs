using System.Net.Http.Headers;

public class JwtAuthorizationMessageHandler : DelegatingHandler
{
    private readonly IBrowserLocalStorage _localStorage;
    private readonly ILogger<JwtAuthorizationMessageHandler> Logger;
    public JwtAuthorizationMessageHandler(IBrowserLocalStorage localStorage, ILogger<JwtAuthorizationMessageHandler> logger)
    {
        _localStorage = localStorage;
        Logger = logger;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await _localStorage.GetAsync<string>("token");
        Logger.LogInformation($"Token from local storage: {token}");
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}