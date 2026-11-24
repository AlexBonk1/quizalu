using System.Text.Json;
using Microsoft.JSInterop;

namespace Quizalu.Frontend.Services;

public interface IBrowserLocalStorage
{
    ValueTask<T?> GetAsync<T>(string key);
    ValueTask SetAsync<T>(string key, T value);
    ValueTask RemoveAsync(string key);
    ValueTask ClearAsync();
}

public class LocalStorageService(IJSRuntime jsRuntime) : IBrowserLocalStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async ValueTask SetAsync<T>(string key, T value)
    {
        if (value is null)
        {
            await RemoveAsync(key);
            return;
        }
        var json = JsonSerializer.Serialize(value, JsonOptions);
        await jsRuntime.InvokeVoidAsync("localStorage.setItem", key, json);
    }

    public async ValueTask<T?> GetAsync<T>(string key)
    {
        try
        {
            var json = await jsRuntime.InvokeAsync<string?>("localStorage.getItem", key);
            if (string.IsNullOrWhiteSpace(json))
                return default;

            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch
        {
            return default;
        }
    }

    public ValueTask RemoveAsync(string key) =>
        jsRuntime.InvokeVoidAsync("localStorage.removeItem", key);

    public ValueTask ClearAsync() =>
        jsRuntime.InvokeVoidAsync("localStorage.clear");
}
