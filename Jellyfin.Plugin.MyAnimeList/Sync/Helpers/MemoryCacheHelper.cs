#nullable enable
using System;
using Jellyfin.Plugin.MyAnimeList.Sync.Configuration;
using Jellyfin.Plugin.MyAnimeList.Sync.Models;
using Microsoft.Extensions.Caching.Memory;

namespace Jellyfin.Plugin.MyAnimeList.Sync.Helpers;

public class MemoryCacheHelper
{
    public static string GetLastCallDateTimeKey(ApiName provider) => $"{provider}LastCallDateTime";

    public static string GenerateState(IMemoryCache memoryCache, Guid userId, ApiName provider, string? codeVerifier = null, string? redirectUrl = null) {
        var key = Guid.NewGuid().ToString().Replace("-", "");
        memoryCache.Set(key, new StoredState {
            ApiName = provider,
            UserId = userId,
            CodeVerifier = codeVerifier,
            RedirectUrl = redirectUrl
        }, DateTimeOffset.Now.AddMinutes(Plugin.Instance?.Configuration.authenticationLinkExpireTimeMinutes ?? 1440));
        return key;
    }

    public static StoredState? ConsumeState(IMemoryCache memoryCache, string key) {
        StoredState? storedState = memoryCache.Get<StoredState>(key);
        memoryCache.Remove(key);
        return storedState;
    }
}