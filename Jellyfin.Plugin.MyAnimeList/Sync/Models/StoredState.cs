#nullable enable
using System;
using Jellyfin.Plugin.MyAnimeList.Sync.Configuration;

namespace Jellyfin.Plugin.MyAnimeList.Sync.Models;

public class StoredState {
    public Guid UserId { get; set; }
    public ApiName ApiName { get; set; }

    /// <summary>The PKCE code verifier sent with this sign-in (MyAnimeList only), unique to it.</summary>
    public string? CodeVerifier { get; set; }

    /// <summary>The redirect URL the sign-in started with; the token exchange must send the same one.</summary>
    public string? RedirectUrl { get; set; }
}