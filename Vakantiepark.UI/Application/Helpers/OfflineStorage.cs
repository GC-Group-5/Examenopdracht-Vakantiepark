using System.Text.Json;
using Microsoft.JSInterop;
using Vakantiepark.UI.Application.DTOs;

namespace Vakantiepark.UI.Application.Helpers
{
    // US-21: the last loaded data in localStorage, so the guest app can show it without a connection.
    public class OfflineStorage
    {
        private const string KeyPrefix = "vakantiepark.offline.";

        private readonly IJSRuntime JSRuntime;

        public OfflineStorage(IJSRuntime jsRuntime)
        {
            JSRuntime = jsRuntime;
        }

        public async Task SaveAsync<T>(string key, T value)
        {
            SavedValue<T> saved = new SavedValue<T>() { Value = value, SavedAt = DateTime.UtcNow };
            await JSRuntime.InvokeVoidAsync("localStorage.setItem", KeyPrefix + key, JsonSerializer.Serialize(saved));
        }

        public async Task<SavedValue<T>?> GetAsync<T>(string key)
        {
            string? json = await JSRuntime.InvokeAsync<string?>("localStorage.getItem", KeyPrefix + key);
            return json is null ? null : JsonSerializer.Deserialize<SavedValue<T>>(json);
        }

        public async Task RemoveAsync(string key)
            => await JSRuntime.InvokeVoidAsync("localStorage.removeItem", KeyPrefix + key);
    }
}
