using System.Net;
using System.Text;
using System.Text.Json;
using Quizalu.Frontend.Services;

namespace Quizalu.Frontend.Tests.Helpers;

public sealed class InMemoryLocalStorage : IBrowserLocalStorage
{
    private readonly Dictionary<string, string> _store = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public ValueTask<T?> GetAsync<T>(string key)
    {
        if (!_store.TryGetValue(key, out var json) || string.IsNullOrWhiteSpace(json))
            return ValueTask.FromResult<T?>(default);

        return ValueTask.FromResult(JsonSerializer.Deserialize<T>(json, JsonOptions));
    }

    public ValueTask SetAsync<T>(string key, T value)
    {
        if (value is null)
        {
            _store.Remove(key);
        }
        else
        {
            _store[key] = JsonSerializer.Serialize(value, JsonOptions);
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask RemoveAsync(string key)
    {
        _store.Remove(key);
        return ValueTask.CompletedTask;
    }

    public ValueTask ClearAsync()
    {
        _store.Clear();
        return ValueTask.CompletedTask;
    }

    public bool ContainsKey(string key) => _store.ContainsKey(key);
}

public sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;
    public List<HttpRequestMessage> SentRequests { get; } = new();

    public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        _responder = responder;
    }

    public static HttpResponseMessage Json(HttpStatusCode status, object payload) =>
        new(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };

    public static HttpResponseMessage Raw(HttpStatusCode status, string text) =>
        new(status)
        {
            Content = new StringContent(text, Encoding.UTF8, "application/json")
        };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        SentRequests.Add(request);
        return await _responder(request, cancellationToken);
    }
}

public static class JwtTestHelper
{
    public static string CreateJwt(Guid userId, string username, string email, string[] roles, long expUnixSeconds)
    {
        var headerJson = """{"alg":"HS256","typ":"JWT"}""";
        object roleValue = roles.Length == 1 ? roles[0] : roles;
        var payloadObj = new Dictionary<string, object>
        {
            ["nameid"] = userId.ToString(),
            ["unique_name"] = username,
            ["email"] = email,
            ["role"] = roleValue,
            ["exp"] = expUnixSeconds
        };
        var payloadJson = JsonSerializer.Serialize(payloadObj);

        static string Base64Url(string s) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(s))
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');

        return $"{Base64Url(headerJson)}.{Base64Url(payloadJson)}.test_signature";
    }
}
