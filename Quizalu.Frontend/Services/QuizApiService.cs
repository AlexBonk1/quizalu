using System.Net.Http.Json;
using Quizalu.Frontend.Models;

namespace Quizalu.Frontend.Services;

public class QuizApiService
{
    private readonly HttpClient _http;
    private readonly IBrowserLocalStorage _localStorage;
    private const string PrivateRoomsKey = "quizalu_private_rooms";

    public QuizApiService(HttpClient http, IBrowserLocalStorage localStorage)
    {
        _http = http;
        _localStorage = localStorage;
    }

    public async Task<List<CategoryDto>> GetCategoriesAsync()
    {
        try
        {
            var result = await _http.GetFromJsonAsync<List<CategoryDto>>("categories");
            return result ?? new List<CategoryDto>();
        }
        catch
        {
            return new List<CategoryDto>();
        }
    }

    public async Task<bool> CreateCategoryAsync(string name)
    {
        var resp = await _http.PostAsJsonAsync("categories", new { Name = name });
        return resp.IsSuccessStatusCode;
    }

    public async Task<bool> DeleteCategoryAsync(Guid id)
    {
        var resp = await _http.DeleteAsync($"categories/{id}");
        return resp.IsSuccessStatusCode;
    }

    public async Task<List<GameSummaryDto>> GetGamesAsync(int page = 1, int pageSize = 50, string? filter = null)
    {
        try
        {
            var url = $"games?page={page}&pageSize={pageSize}";
            if (!string.IsNullOrWhiteSpace(filter))
                url += $"&filter={Uri.EscapeDataString(filter)}";

            var result = await _http.GetFromJsonAsync<List<GameSummaryDto>>(url);
            return result ?? new List<GameSummaryDto>();
        }
        catch
        {
            return new List<GameSummaryDto>();
        }
    }

    public async Task<GameDetailsDto?> GetGameByIdAsync(Guid id)
    {
        try
        {
            return await _http.GetFromJsonAsync<GameDetailsDto>($"games/{id}");
        }
        catch
        {
            return null;
        }
    }

    public async Task<(Guid? GameId, string? Error)> CreateGameAsync(CreateGameRequest request)
    {
        try
        {
            var response = await _http.PostAsJsonAsync("games", request);
            if (response.IsSuccessStatusCode)
            {
                var created = await response.Content.ReadFromJsonAsync<GameCreatedResponse>();
                return (created?.GameId, null);
            }

            var errText = await response.Content.ReadAsStringAsync();
            return (null, string.IsNullOrWhiteSpace(errText) ? "Не удалось создать комнату." : errText);
        }
        catch (Exception ex)
        {
            return (null, ex.Message);
        }
    }

    public async Task<bool> DeleteGameAsync(Guid id)
    {
        try
        {
            var resp = await _http.DeleteAsync($"games/{id}");
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> UpdateRoomSettingsAsync(Guid gameId, CreateGameRequest req)
    {
        try
        {
            var resp = await _http.PutAsJsonAsync($"games/{gameId}/settings", new
            {
                GameId = gameId,
                req.Title,
                req.Options
            });
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> VoteQuestionAsync(Guid questionId, int voteValue)
    {
        try
        {
            var resp = await _http.PostAsJsonAsync($"questions/{questionId}/vote", new { VoteValue = voteValue });
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> SetQuestionStatusAsync(Guid questionId, string status)
    {
        try
        {
            var resp = await _http.PostAsJsonAsync($"questions/{questionId}/status", new { Status = status });
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<List<LeaderboardEntryDto>> GetLeaderboardAsync()
    {
        try
        {
            var res = await _http.GetFromJsonAsync<List<LeaderboardEntryDto>>("leaderboard");
            return res ?? new List<LeaderboardEntryDto>();
        }
        catch
        {
            return new List<LeaderboardEntryDto>();
        }
    }

    public async Task<UserProfileDto?> GetMyProfileAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<UserProfileDto>("users/me/profile");
        }
        catch
        {
            return null;
        }
    }

    public async Task<PagedResult<AdminQuestionItem>> GetQuestionsPagedAsync(
        Guid? categoryId = null,
        string? search = null,
        int page = 1,
        int pageSize = 10)
    {
        try
        {
            var query = new List<string>
            {
                $"page={Math.Max(1, page)}",
                $"pageSize={Math.Clamp(pageSize, 1, 200)}"
            };
            if (categoryId.HasValue && categoryId.Value != Guid.Empty)
                query.Add($"categoryId={categoryId.Value}");
            if (!string.IsNullOrWhiteSpace(search))
                query.Add($"search={Uri.EscapeDataString(search.Trim())}");

            var url = "questions?" + string.Join("&", query);
            var result = await _http.GetFromJsonAsync<PagedResult<AdminQuestionItem>>(url);
            return result ?? new PagedResult<AdminQuestionItem> { Page = page, PageSize = pageSize };
        }
        catch
        {
            return new PagedResult<AdminQuestionItem> { Page = page, PageSize = pageSize };
        }
    }

    public async Task<AdminQuestionItem?> CreateQuestionAsync(SaveQuestionRequest req)
    {
        try
        {
            var resp = await _http.PostAsJsonAsync("questions", req);
            if (!resp.IsSuccessStatusCode) return null;
            return await resp.Content.ReadFromJsonAsync<AdminQuestionItem>();
        }
        catch
        {
            return null;
        }
    }

    public async Task<AdminQuestionItem?> UpdateQuestionAsync(Guid id, SaveQuestionRequest req)
    {
        try
        {
            var resp = await _http.PutAsJsonAsync($"questions/{id}", req);
            if (!resp.IsSuccessStatusCode) return null;
            return await resp.Content.ReadFromJsonAsync<AdminQuestionItem>();
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> DeleteQuestionAsync(Guid id)
    {
        try
        {
            var resp = await _http.DeleteAsync($"questions/{id}");
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<int> ImportQuestionsAsync(List<SaveQuestionRequest> items)
    {
        try
        {
            var resp = await _http.PostAsJsonAsync("questions/import", new { Items = items });
            if (!resp.IsSuccessStatusCode) return 0;
            var res = await resp.Content.ReadFromJsonAsync<ImportResult>();
            return res?.Imported ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private sealed class ImportResult
    {
        public int Imported { get; set; }
    }

    public async Task<bool> BanUserAsync(Guid userId, string reason)
    {
        try
        {
            var resp = await _http.PostAsJsonAsync("users/ban", new { UserId = userId, Reason = reason });
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<PagedResult<AdminUserItem>> GetUsersPagedAsync(string? search = null, int page = 1, int pageSize = 25)
    {
        try
        {
            var query = new List<string>
            {
                $"page={Math.Max(1, page)}",
                $"pageSize={Math.Clamp(pageSize, 1, 200)}"
            };
            if (!string.IsNullOrWhiteSpace(search))
                query.Add($"search={Uri.EscapeDataString(search.Trim())}");

            var result = await _http.GetFromJsonAsync<PagedResult<AdminUserItem>>("users?" + string.Join("&", query));
            return result ?? new PagedResult<AdminUserItem> { Page = page, PageSize = pageSize };
        }
        catch
        {
            return new PagedResult<AdminUserItem> { Page = page, PageSize = pageSize };
        }
    }

    public async Task<bool> SetUserAdminRoleAsync(Guid userId, bool isAdmin)
    {
        try
        {
            var resp = await _http.PostAsJsonAsync($"users/{userId}/role", new { IsAdmin = isAdmin });
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task SaveRoomMetaAsync(PrivateRoomMeta meta)
    {
        var list = await _localStorage.GetAsync<List<PrivateRoomMeta>>(PrivateRoomsKey) ?? new();
        list.RemoveAll(x => x.GameId == meta.GameId);
        list.Add(meta);
        if (list.Count > 50) list = list.TakeLast(50).ToList();
        await _localStorage.SetAsync(PrivateRoomsKey, list);
    }

    public async Task<PrivateRoomMeta?> GetRoomMetaAsync(Guid gameId)
    {
        var list = await _localStorage.GetAsync<List<PrivateRoomMeta>>(PrivateRoomsKey) ?? new();
        return list.FirstOrDefault(x => x.GameId == gameId);
    }

    public async Task<PrivateRoomMeta?> FindRoomByCodeAsync(string code)
    {
        var list = await _localStorage.GetAsync<List<PrivateRoomMeta>>(PrivateRoomsKey) ?? new();
        return list.FirstOrDefault(x => string.Equals(x.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
