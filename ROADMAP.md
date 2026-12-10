# Roadmap

What's planned for the MyAnimeList plugin, release by release. Finished items come off as the [changelog](CHANGELOG.md)
records them. Paths are relative to `Jellyfin.Plugin.MyAnimeList/`. Sizes: **S** small, **M** medium, **L** large.

## v0.3.1: re-watches and sign-in fixes

- [x] Re-watching a completed anime sets MAL's re-watching flag and raises the count once, at the end ([#12](https://github.com/StuxieDev/MyAnimeListPlugin/issues/12))
- [x] `is_rewatching` is sent as `true`, which MAL accepts
- [x] One playback is synced once, even when Jellyfin reports it twice
- [x] Long seasons don't start a re-watch of an earlier, completed part
- [x] A re-watch only starts at episode 1
- [x] Items without a MyAnimeList ID are skipped instead of failing
- [x] The sign-in page waits for the token exchange and shows failures
- [x] MyAnimeList sign-in uses a new PKCE verifier each time, and keeps its redirect URL (signing in again tested on Ridgflix)
- [x] The plugin's own wiki, linked from the Sync tab and the README
- [x] The re-watch fix tested live on Ridgflix: passed on 2026-12-03 with Vampire Knight, with every stop reported twice. The count went up once, at the last episode; a later episode on its own changed nothing.

## v0.4.0: settings pages redone, and sign-in

**A full visual overhaul of the Metadata, Sync and Manual Sync pages** (L), so they look and behave like Jellyfin 12's own dashboard pages: its form layout, section headings, spacing and tabs.

- [ ] **Separate cards:** "List sites" (the admin-wide app details), "Users" (each user's linked accounts and settings), and "Advanced" (API endpoint, ARM server, save location). The user section stops hiding behind "Manual connect a user"
- [ ] **Signing in:** a real **Sign in to MyAnimeList** button that opens the sign-in, in place of the raw link text (on the admin page, an `<a>` with no `href`). Afterwards the page shows "Connected as <name>", updating by itself once the sign-in lands, with **Disconnect** next to it
- [ ] **A proper sign-in result page:** small, branded, that closes itself or goes back to the settings, instead of plain text in a new tab
- [ ] **The callback URL to register** as read-only text with a **Copy** button, next to short instructions for creating the MyAnimeList app, instead of a greyed-out box behind "Generate Callback URL"
- [ ] **Clear success and error states** for **Test Authentication** and saving, not loose text under the button
- [ ] **A stored secret shows as "Secret saved", with Replace**, rather than an empty box
- [ ] **Short hints, with "Learn more" links to the wiki**, instead of paragraphs under every field
- [ ] **Libraries to check:** an **All libraries** switch, on by default, that reveals the list when turned off
- [ ] **Tabs and layout:** Jellyfin's own tab bar instead of small pill buttons, and the wiki link where it's seen

- [ ] **The admin page's Save can delete another provider's details** (S, `Sync/Configuration/ConfigPageJs.js:375`): `splice(indexOf(undefined))` is `splice(-1, 1)`, so saving with Annict, or without a secret, removes the **last** provider's credentials
- [ ] **Saving throws** (S, `ConfigPageJs.js:448`): `populateUserList` gets the wrong arguments
- [ ] **The authorise link is built before the save finishes** (S, `ConfigPageJs.js:135`)
- [ ] **An admin editing another user's page changes their own settings** (S): `UserManagerExtensions.GetUser` returns the current user, not the one asked for
- [ ] **The user dropdown starts on the first user**, and selecting or saving writes a settings entry for them (S). Start on "Select a user", and keep the provider settings apart from the per-user ones
- [ ] **The sign-in finishes on a plain-text page in a new tab** (S): make it a small page that closes itself or tells the settings page, which then shows the new status. The admin page's link has no `href` (`ConfigPageJs.js:157`)
- [ ] **No "saved" sign for the client secret** (S): it comes back blank after saving
- [ ] **Kitsu's sign-in doesn't wait for its token** (S, `Sync/Api/AniSyncController.cs:129`), and asks for the user before the token is saved
- [ ] **API calls** (S–M, `Sync/Api/AuthApiCall.cs`):
  - the wait at `:73` is reversed: it waits for the time since the last call instead of what's left of the gap;
  - a network error becomes an empty "200" response (`:83`, `:106`);
  - headers are added again on every retry (`:76-80`);
  - 429 ignores `Retry-After`;
  - two 401s at once both refresh the token, and MAL replaces the refresh token each time
- [ ] **Finish a MAL re-watch in one write** (S): ask for `my_list_status{num_times_rewatched}` (`Sync/Helpers/ApiCallHelpers.cs:161`, `Sync/Models/Mal/Anime.cs:33`) instead of reading the count back from a first write
- [ ] **Lock by user and MAL anime, not Jellyfin item** (S, `Sync/UpdateProviderStatus.cs`): two episodes of one season, or a playback and a mark-as-played, can still race. The lock table never shrinks
- [ ] **Movies get `IndexNumber = 1` written onto the shared item** (S, `Sync/UpdateProviderStatus.cs`)
- [ ] **Marked-as-played queue** (S): `Sync/Tasks/TaskProcessMarkedMedia.cs:60,82` reads the list outside its lock, and the `_updateTask` check in `Sync/UserDataServerEntry.cs:140` races
- [ ] **`Thread.Sleep(2000)` in async code** (S): `Sync/Api/Mal/MalApiCalls.cs:182`, `Sync/Api/AniSyncController.cs:220`
- [ ] **Security** (S each):
  - [ ] Secrets in web addresses: the Kitsu password (`passwordGrant`) and the client secret (`buildAuthorizeRequestUrl`) are in GET query strings, so they land in proxy and access logs. Send them in POST bodies
  - [ ] Never send secrets back to the page: the client secret is put into the admin page (`ConfigPageJs.js:294`), and `user/configuration` returns access and refresh tokens (`AniSyncController.cs:391`)
  - [ ] State-changing GETs (`deauthenticate`, `passwordGrant`) become POSTs
  - [ ] Sign-in links last 24 hours by default: lower `linkTimeExpire` to about 15 minutes
  - [ ] Escape library and user names put into `innerHTML` (`ConfigPageJs.js:265`, `Sync/Configuration/CommonJs.js:69`), and add `rel="noopener"` (`ConfigPageUser.html:108`)

## v0.5.0: every list site, as you watch

- [ ] **Update AniList, Kitsu, Annict, Shikimori and Simkl on playback** (L). `Sync/UpdateProviderStatus.cs` only builds MAL calls, and `_apiIds` is never filled in, so only MAL is updated. Loop over each user's linked sites, translating the MyAnimeList ID for each (ARM / anime-lists)
- [ ] **Manual Sync from Jellyfin to every linked site** (M), not only MAL
- [ ] **Annict, Shikimori and Simkl in Manual Sync into Jellyfin** (M)
- [ ] Remove the dead `currently_airing` branch in the long-season loop (S)

## Later

- [ ] **Jikan requests** (M, `Providers/MyAnimeList/APIs/JikanSystem/JikanAPI.cs`):
  - the limit is 4 a second and 120 a minute (`:92-94`), above Jikan's 3 and 60;
  - 429s aren't caught in `FetchAndCache` (`:224-242`);
  - a 500 blocks refreshing for 5 minutes;
  - instead: per-host limits, `Retry-After`, and short-lived caching of failed lookups
- [ ] **Mapping overrides** (M): a per-season MyAnimeList ID and episode offset, and `[mal-<id>]` tags on season and Specials folders. Matching OVAs by title (`Sync/UpdateProviderStatus.cs`, `GetOva`) is fragile
- [ ] **A sync log page for each user** (M): the last actions and failures
- [ ] **A retry queue** (M) for updates that fail while a list site is down
- [ ] **Sync the Jellyfin rating to the list score** (M)
- [ ] **An option to sync "mark unplayed"** (S), rolling progress back
- [ ] **Store secrets encrypted** (M), with ASP.NET Data Protection, instead of plain text in the plugin XML
- [ ] **Tests**:
  - [ ] `Update` end to end (M): long seasons, specials and OVAs, movies, missing IDs, library filtering, the Plan to Watch matrix (Watching, On Hold, Dropped, not on the list), repeated stop reports
  - [ ] `AuthApiCall` (S): 401 refresh, 429 back-off, network errors
  - [ ] The sign-in callback (S): state and expiry, and user endpoints refusing other users

## Not planned

- Searching for anime by title during sync. Sync uses the MyAnimeList ID from the metadata, which is more reliable. Fix a wrong match in the metadata instead.
- Running alongside ryandash's MyAnimeList / MyAnimeList-Sync or vosmiic's Ani-Sync. They share routes and the metadata provider.
- Jellyfin versions before 12.

## Leo's own tasks

- [ ] Publish the wiki (the first page has to be created on GitHub's website).
- [ ] Remove the stray "Adults" user entry in Ridgflix's plugin settings, left by the user dropdown (see v0.4.0).
- [ ] Decide when the plugin is stable: its first stable release becomes its first Date Version.
