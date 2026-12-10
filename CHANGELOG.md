# Changelog

All notable changes to the MyAnimeList plugin are documented here. The format is based on
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). The plugin is pre-stable, so it uses
[Semantic Versioning](https://semver.org) on `0.x.y` for now. Its first stable release will be its
first [Date Versioning](https://datevers.ing) release (`YY.MM.DD`, the UTC release date, with `-1`,
`-2`… for later releases the same day), and every release after that will be a Date Version too.
There will be no v1.0.0. Jellyfin shows each version with a fourth part: `0.2.0` is `0.2.0.0`
(and later `26.10.23` would be `26.10.23.0`, `26.10.23-1` would be `26.10.23.1`).

## v0.3.1

### Changed
- **The plugin has its own guide**, in the [wiki](https://github.com/StuxieDev/MyAnimeListPlugin/wiki): Installation, Metadata Setup, Sync Setup, Provider Apps and How Sync Works. The **Sync** tab and the README link to it, instead of vosmiic's Ani-Sync guide, which describes a different plugin.
- **The README says what sync really does.**
  - Watching updates MyAnimeList only. The README said it also updated AniList, Kitsu, Annict, Shikimori and Simkl, which it doesn't (yet: see the new [roadmap](ROADMAP.md)).
  - Manual Sync can bring MyAnimeList, AniList and Kitsu lists into Jellyfin.
  - Sync finds each anime through the MyAnimeList ID on its season or movie, so it needs MyAnimeList metadata. It doesn't use AniList or AniDB IDs, as the README said.
- **A re-watch only starts at episode 1.** Watching a single later episode of a completed anime, such as its finale, no longer starts and finishes a re-watch.
- **A `ROADMAP.md`** with the planned fixes and features, including a redesign of the settings pages.

### Fixed
- **Re-watching a completed anime works on MyAnimeList** ([#12](https://github.com/StuxieDev/MyAnimeListPlugin/issues/12)). With "Automatically set completed shows as rewatching?" on, starting a completed anime again used to leave MAL's re-watching flag off and raise the re-watch count on every episode, sometimes twice. Now:
  - episode 1 turns the re-watching flag on, keeps the anime on the Completed list and leaves the count alone;
  - each later episode moves the progress on;
  - the last episode turns the flag off and raises the re-watch count by one.
- **The re-watching flag reaches MAL.** The plugin sent `is_rewatching=True`, which MAL ignores; it now sends `true`.
- **One episode is synced once.** Jellyfin sometimes reports the same episode stopping twice within a second. Both reports used to update the list at the same time; now the second waits for the first and sees the episode is already done.
- **Long seasons don't touch the re-watch count of their earlier parts.** When a Jellyfin season runs past the end of its MyAnimeList anime (two cours in one season, say), the plugin completes the earlier part on the way. If that part was already completed, it used to start a re-watch of it and raise its count on every episode of the later part.
- **Episodes and movies without a MyAnimeList ID are skipped.** In a checked library that isn't only anime, they used to fail with "Fatal error occured during anime sync job"; now they're skipped with a short log line.
- **Signing in says when it fails.** The page after signing in to a list site said "Success!" even when the token exchange failed; it now waits for it, and shows the error if there is one.
- **Signing in uses the same redirect URL from start to finish**, so it no longer fails when the callback is reached through a different address (a reverse proxy, say).

### Security
- **MyAnimeList sign-in uses a new PKCE code verifier each time.** It used one fixed value written in the plugin's source, which made PKCE useless. Each sign-in now gets a random verifier, kept with its sign-in link.

## v0.3.0

### Changed
- **A `test` → `staging` → `main` workflow.** Work and releases happen on `test`; changes go live in two steps, through pull requests: `test` → `staging`, then `staging` → `main`. Nothing is pushed to `staging` or `main` directly, and GitHub protects both. CONTRIBUTING.md has a new "Branches and going live" section, and the README's Versioning section says how releases move.
- **A release is published when it reaches `main`**, not when its tag is pushed. `.github/workflows/release.yml` now runs on merges into `main`: if `VERSION.md`'s version has no GitHub Release yet, it builds that version's tag and publishes it, the same way as before.
- **`commit.sh` and `commit.bat` refuse to run on `staging` or `main`**, since releases are made on `test`. After tagging, they print the push command and the two `gh pr create` commands for going live; they used to say to push `main`.
- **Dependabot opens its pull requests against `test`**, so dependency updates go through the same steps.

The plugin itself is unchanged.

## v0.2.0

### Added
- `tests/run.sh` checks `VERSION.md`, the newest changelog heading, the version in `Directory.Build.props` and `meta.json`, and the versioning rules below. The release workflow runs it before the unit tests.

### Changed
- The plugin is pre-stable, so it's versioned with SemVer `0.x.y` until its first stable release, which will be its first [Date Versioning](https://datevers.ing) release (there will be no v1.0.0). The two earlier releases have been relabelled: v26.10.23 is now v0.1.0 and v26.10.23-1 is now v0.1.1. `commit.sh` / `commit.bat` and the release workflow accept `0.x.y` versions as well as Date Versions, and refuse `0.x.y` once a Date Version has been released.
- In Jellyfin this release is version `0.2.0.0`. If you installed v26.10.23-1 (shown as `26.10.23.1`), Jellyfin sees that as the newer version and won't offer this one as an update: uninstall the plugin, restart, and install it again from the catalogue.

## v0.1.1

_Released 2026-10-23 as v26.10.23-1._

The first published release: v0.1.0 was tagged but never released, because a test failed while it was being built.

### Fixed
- A sync unit test failed at random. Its helper for making unique test IDs never remembered the IDs it gave out, so two test anime could share an ID. That stopped the v0.1.0 release from building. The plugin itself is unchanged.

## v0.1.0

_Released 2026-10-23 as v26.10.23 (tagged, but never published; see v0.1.1)._

First release of MyAnimeList as a standalone StuxieDev project, for Jellyfin 12. It joins two of ryandash's plugins into one: [jellyfin-plugin-myanimelist](https://github.com/ryandash/jellyfin-plugin-myanimelist) 12.0.0.2 (metadata) and [jellyfin-myanimelist-sync](https://github.com/ryandash/jellyfin-myanimelist-sync) 1.6.0.2 (watch status sync, itself a fork of vosmiic's [jellyfin-ani-sync](https://github.com/vosmiic/jellyfin-ani-sync)).

### Added
- Published from [StuxieDev/MyAnimeListPlugin](https://github.com/StuxieDev/MyAnimeListPlugin), with its own plugin ID, repository manifest, logo and banner.
- Watch status sync, from MyAnimeList-Sync, in the same plugin as the metadata. Its settings are on new **Sync** and **Manual Sync** tabs next to the **Metadata** tab, and are stored in the plugin's one settings file.
- The release workflow runs the unit tests before building.

### Changed
- Built for Jellyfin 12 (.NET 10, `targetAbi` 12.0.0.0). The sync code previously targeted Jellyfin 10.11.
- The release zip now includes `meta.json`, the banner and the three libraries the plugin needs (FuzzierSharp, JikanDotNet, LiteDB), and the server's own copies of Jellyfin's libraries are no longer bundled.
- Fetching the character list (one API request per character and voice actor) is skipped when people aren't being added to the item, which saves a lot of requests on every refresh.
- The plugin no longer creates an unused `myanimelist_<version>` folder inside Jellyfin's plugins folder.

### Fixed
- **The plugin no longer fails to load.** Its cache database was opened in LiteDB's "shared" mode, which needs a system-wide named mutex. Jellyfin can't create one when it runs in Docker or as a non-root user, so the plugin failed with "The system cannot open the device or file specified. : 'Global\…Mutex'" and provided no metadata. The cache now opens in direct mode, which only this process uses anyway.
- Searches and lookups no longer fail when a result is an anime that hasn't aired yet. Tenrai gives those a partial date like `2027-10`, which JikanDotNet couldn't read, so the whole request failed and fell back to the backup API, which often returned unrelated anime (searching "Sousou no Frieren" matched nothing). Partial dates are now padded to the first day of the month or year.
- If the cache database is damaged, it's deleted and created again. If it still can't be opened, or the cache folder can't be created, the plugin keeps going with an in-memory cache instead of failing to load.
- Clearing out caches from older versions no longer deletes the current cache's journal file.
- A failed cache write no longer stops all later cache writes for the rest of the session.
- Sync: the first episode of an anime that isn't on your list yet no longer fails with an error before the anime is added.
- Sync: "Set as rewatching" for completed anime works again. The already-watched check ran before the rewatch check, so completed anime were always skipped.
- Sync: progress is never set lower than what your list already shows, unless a rewatch is being started.
- Sync: an anime on your "plan to watch" list is no longer updated twice for the same episode.

### Removed
- Sync unit tests for code that had already been removed upstream.
