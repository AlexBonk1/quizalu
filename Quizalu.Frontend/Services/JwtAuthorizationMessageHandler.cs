using System.Net.Http.Headers;

namespace Quizalu.Frontend.Services;

public class JwtAuthorizationMessageHandler : DelegatingHandler
{
    private readonly IBrowserLocalStorage _localStorage;

    public JwtAuthorizationMessageHandler(IBrowserLocalStorage localStorage)
    {
        _localStorage = localStorage;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await _localStorage.GetAsync<string>("token");
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim().Trim('"'));
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
