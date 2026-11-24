using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;

namespace Quizalu.Frontend.Services;

public class CustomAuthStateProvider : AuthenticationStateProvider
{
    private readonly IBrowserLocalStorage _localStorage;
    private readonly HttpClient _http;

    public CustomAuthStateProvider(IBrowserLocalStorage localStorage, HttpClient http)
    {
        _localStorage = localStorage;
        _http = http;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await _localStorage.GetAsync<string>("token");

        var identity = new ClaimsIdentity();
        _http.DefaultRequestHeaders.Authorization = null;

        if (!string.IsNullOrWhiteSpace(token))
        {
            var cleanToken = token.Trim().Trim('"');
            try
            {
                var claims = ParseClaimsFromJwt(cleanToken).ToList();
                var expClaim = claims.FirstOrDefault(c => c.Type == "exp");
                bool isExpired = false;
                if (expClaim != null && long.TryParse(expClaim.Value, out var expUnix))
                {
                    var expTime = DateTimeOffset.FromUnixTimeSeconds(expUnix);
                    if (expTime <= DateTimeOffset.UtcNow)
                    {
                        isExpired = true;
                    }
                }

                if (!isExpired)
                {
                    identity = new ClaimsIdentity(claims, "jwt");
                    _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", cleanToken);
                }
                else
                {
                    await _localStorage.RemoveAsync("token");
                }
            }
            catch
            {
                await _localStorage.RemoveAsync("token");
            }
        }

        var user = new ClaimsPrincipal(identity);
        var state = new AuthenticationState(user);

        NotifyAuthenticationStateChanged(Task.FromResult(state));
        return state;
    }

    public void NotifyAuthChanged()
    {
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    public static IEnumerable<Claim> ParseClaimsFromJwt(string jwt)
    {
        var claims = new List<Claim>();
        var parts = jwt.Split('.');
        if (parts.Length < 2) return claims;

        var payload = parts[1];
        var jsonBytes = ParseBase64WithoutPadding(payload);
        var keyValuePairs = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(jsonBytes);
        if (keyValuePairs is null) return claims;

        foreach (var kvp in keyValuePairs)
        {
            var claimType = kvp.Key switch
            {
                "nameid" or "sub" => ClaimTypes.NameIdentifier,
                "unique_name" or "name" => ClaimTypes.Name,
                "email" => ClaimTypes.Email,
                "role" => ClaimTypes.Role,
                _ => kvp.Key
            };

            if (kvp.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in kvp.Value.EnumerateArray())
                {
                    var val = item.ToString();
                    claims.Add(new Claim(claimType, val));
                    if (claimType != kvp.Key)
                        claims.Add(new Claim(kvp.Key, val));
                }
            }
            else
            {
                var val = kvp.Value.ToString();
                claims.Add(new Claim(claimType, val));
                if (claimType != kvp.Key)
                    claims.Add(new Claim(kvp.Key, val));
            }
        }

        return claims;
    }

    private static byte[] ParseBase64WithoutPadding(string base64)
    {
        base64 = base64.Replace('-', '+').Replace('_', '/');
        switch (base64.Length % 4)
        {
            case 2: base64 += "=="; break;
            case 3: base64 += "="; break;
        }
        return Convert.FromBase64String(base64);
    }
}
