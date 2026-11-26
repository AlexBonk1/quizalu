using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Quizalu.Frontend.Models;

namespace Quizalu.Frontend.Services;

public class AuthService
{
    private readonly HttpClient _http;
    private readonly IBrowserLocalStorage _localStorage;
    private readonly AuthenticationStateProvider _authStateProvider;

    public AuthService(
        HttpClient http,
        IBrowserLocalStorage localStorage,
        AuthenticationStateProvider authStateProvider)
    {
        _http = http;
        _localStorage = localStorage;
        _authStateProvider = authStateProvider;
    }

    public async Task<AuthResult> LoginAsync(string loginOrEmail, string password)
    {
        var trimmed = loginOrEmail.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return new AuthResult { Success = false, ErrorMessage = "Введите логин или email." };

        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            return new AuthResult { Success = false, ErrorMessage = "Пароль должен содержать минимум 8 символов." };

        var payload = new UserLoginDto
        {
            Provider = "password",
            Email = trimmed.Contains('@') ? trimmed : null,
            Username = trimmed.Contains('@') ? null : trimmed,
            Password = password
        };

        try
        {
            var response = await _http.PostAsJsonAsync("auth/login", payload);
            if (!response.IsSuccessStatusCode)
            {
                var err = await ExtractErrorMessageAsync(response, "Неверный логин или пароль.");
                return new AuthResult { Success = false, ErrorMessage = err };
            }

            var result = await response.Content.ReadFromJsonAsync<AuthTokenResponse>();
            if (string.IsNullOrWhiteSpace(result?.Token))
                return new AuthResult { Success = false, ErrorMessage = "Сервер не вернул токен авторизации." };

            await _localStorage.SetAsync("token", result.Token);
            await _localStorage.SetAsync("is_guest", false);
            await _localStorage.RemoveAsync("guest_display_name");
            await _authStateProvider.GetAuthenticationStateAsync();

            return new AuthResult { Success = true };
        }
        catch (Exception ex)
        {
            return new AuthResult { Success = false, ErrorMessage = $"Не удалось подключиться к серверу: {ex.Message}" };
        }
    }

    public async Task<AuthResult> RegisterAsync(string username, string email, string password)
    {
        var trimmedName = username.Trim();
        var trimmedEmail = email.Trim();

        if (string.IsNullOrWhiteSpace(trimmedName))
            return new AuthResult { Success = false, ErrorMessage = "Введите никнейм." };

        if (string.IsNullOrWhiteSpace(trimmedEmail) || !trimmedEmail.Contains('@'))
            return new AuthResult { Success = false, ErrorMessage = "Введите корректный email." };

        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            return new AuthResult { Success = false, ErrorMessage = "Пароль должен быть не короче 8 символов." };

        var payload = new UserRegisterDto
        {
            Name = trimmedName,
            Email = trimmedEmail,
            Password = password,
            AvatarUrl = "default"
        };

        try
        {
            var response = await _http.PostAsJsonAsync("auth/register", payload);
            if (!response.IsSuccessStatusCode)
            {
                var err = await ExtractErrorMessageAsync(response, "Не удалось создать аккаунт.");
                return new AuthResult { Success = false, ErrorMessage = err };
            }

            // Immediately sign in via /api/auth/login so the JWT contains the persisted UserId from PostgreSQL
            var loginRes = await LoginAsync(trimmedName, password);
            if (loginRes.Success)
                return loginRes;

            // Fallback to registration token if login somehow fails
            var regResult = await response.Content.ReadFromJsonAsync<AuthTokenResponse>();
            if (!string.IsNullOrWhiteSpace(regResult?.Token))
            {
                await _localStorage.SetAsync("token", regResult.Token);
                await _localStorage.SetAsync("is_guest", false);
                await _authStateProvider.GetAuthenticationStateAsync();
                return new AuthResult { Success = true };
            }

            return new AuthResult { Success = false, ErrorMessage = loginRes.ErrorMessage ?? "Ошибка входа после регистрации." };
        }
        catch (Exception ex)
        {
            return new AuthResult { Success = false, ErrorMessage = $"Не удалось подключиться к серверу: {ex.Message}" };
        }
    }

    public async Task<AuthResult> LoginAsGuestAsync(string nickname)
    {
        var trimmed = nickname.Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length < 2)
            return new AuthResult { Success = false, ErrorMessage = "Никнейм должен содержать минимум 2 символа." };

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var uniqueUsername = $"{trimmed}_{suffix}";
        var guestEmail = $"guest_{suffix}@quizalu.local";
        var guestPassword = $"Guest_{Guid.NewGuid():N}!";

        var regResult = await RegisterAsync(uniqueUsername, guestEmail, guestPassword);
        if (!regResult.Success)
        {
            return new AuthResult { Success = false, ErrorMessage = regResult.ErrorMessage ?? "Не удалось войти как гость." };
        }

        await _localStorage.SetAsync("is_guest", true);
        await _localStorage.SetAsync("guest_display_name", trimmed);
        await _authStateProvider.GetAuthenticationStateAsync();
        return new AuthResult { Success = true };
    }

    public async Task LogoutAsync()
    {
        await _localStorage.RemoveAsync("token");
        await _localStorage.RemoveAsync("is_guest");
        await _localStorage.RemoveAsync("guest_display_name");
        await _authStateProvider.GetAuthenticationStateAsync();
    }

    public async Task<UserSession> GetSessionAsync()
    {
        var state = await _authStateProvider.GetAuthenticationStateAsync();
        var user = state.User;

        if (user.Identity?.IsAuthenticated != true)
            return new UserSession();

        var idStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var userId = Guid.TryParse(idStr, out var parsedId) ? parsedId : Guid.Empty;

        var isGuest = await _localStorage.GetAsync<bool>("is_guest");
        var guestDisplayName = await _localStorage.GetAsync<string>("guest_display_name");
        var claimName = user.FindFirst(ClaimTypes.Name)?.Value ?? "Игрок";

        var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct().ToList();

        return new UserSession
        {
            UserId = userId,
            Username = isGuest && !string.IsNullOrWhiteSpace(guestDisplayName) ? guestDisplayName : claimName,
            Email = user.FindFirst(ClaimTypes.Email)?.Value ?? string.Empty,
            Roles = roles,
            IsGuest = isGuest
        };
    }

    public Task<string?> GetTokenAsync() => _localStorage.GetAsync<string>("token").AsTask();

    private static async Task<string> ExtractErrorMessageAsync(HttpResponseMessage response, string fallback)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(body)) return fallback;

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            if (root.TryGetProperty("detail", out var detail) && !string.IsNullOrWhiteSpace(detail.GetString()))
                return detail.GetString()!;

            if (root.TryGetProperty("title", out var title) && !string.IsNullOrWhiteSpace(title.GetString()))
                return title.GetString()!;

            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in errors.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.Array && prop.Value.GetArrayLength() > 0)
                        return prop.Value[0].GetString() ?? fallback;
                }
            }

            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
            {
                var first = root[0];
                if (first.TryGetProperty("description", out var desc) && !string.IsNullOrWhiteSpace(desc.GetString()))
                    return desc.GetString()!;
            }
        }
        catch
        {
            // ignore parse errors
        }

        return fallback;
    }
}
