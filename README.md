<p align="center">
  <img src="assets/logo.svg" alt="MyAnimeList plugin logo" width="128">
</p>

# MyAnimeList – Jellyfin Plugin

Two things in one plugin for [Jellyfin](https://jellyfin.org/):

- **Metadata:** adds [MyAnimeList](https://myanimelist.net) as a metadata provider for anime series, seasons, episodes, movies and people, using the [Jikan](https://jikan.moe) API (through [Tenrai](https://tenrai.org) by default).
- **Sync:** updates your MyAnimeList list as you watch: episode progress, completed shows, re-watches. **Manual Sync** can also bring your AniList or Kitsu list into Jellyfin. The settings let you link AniList, Kitsu, Annict, Shikimori and Simkl accounts too, but watching doesn't update those sites yet (see the [roadmap](ROADMAP.md)).

Built for **Jellyfin 12**.

## Installation

Add the plugin repository in Jellyfin under **Dashboard → Plugins → Repositories → +** :

```
https://github.com/StuxieDev/MyAnimeListPlugin/releases/latest/download/manifest.json
```

Then install **MyAnimeList** from the plugin catalogue and restart Jellyfin.

**Moving from ryandash's MyAnimeList and MyAnimeList-Sync (or vosmiic's Ani-Sync) plugins:** uninstall them first, then install this one and restart. Don't run them side by side: they register the same metadata provider and the same `/AniSync` API routes. Your metadata settings carry over, because this plugin uses the same settings file. Sync settings don't, so link your accounts again under the **Sync** tab. This plugin has its own plugin ID, so the other repositories can't "update" over it.

### Requirements

- Jellyfin 12.0 or newer
- For sync: a MyAnimeList account and an API app (client ID and secret) from [myanimelist.net/apiconfig](https://myanimelist.net/apiconfig)

## Metadata

Enable **MyAnimeList** as a metadata (and image) provider in your anime library's settings, then refresh the library's metadata.

For the best matches, name folders after the anime's MyAnimeList title, and use `Season 01` (or the first season's name with the season number):

```
Anime
└── Anime Name A
    ├── Specials
    │   └── Anime Name - S00E0# - Special Title.mkv
    ├── Season 01
    │   ├── Anime Name A - S01E01-E02.mkv
    │   └── Anime Name A - S01E03.mkv
    └── Season 02
        ├── Anime Name A - S02E01.mkv
        ├── Anime Name A - S02E02 Part 1.mkv
        └── Anime Name A - S02E02 Part 2.mkv
```

If a special has several episodes, number them S00E01, S00E02… so the right one is picked.

To skip the search, put the MyAnimeList ID in the series folder name as `[mal-<id>]`:

```
Anime
└── Attack on Titan [mal-16498]
    └── Season 01
        └── Attack on Titan - S01E01.mkv
```

Settings are under **Dashboard → Plugins → MyAnimeList → Metadata**: title language, which fields to fill in, people and genre limits, NSFW results, cache times and the Jikan URLs.

## Sync

1. Open **Dashboard → Plugins → MyAnimeList → Sync**.
2. Create an API app on the list site, using the callback URL the page shows, and enter its client ID (and secret).
3. Pick the Jellyfin user, select the site and authorize it.
4. Choose the libraries to watch and how rewatches and "plan to watch" are handled, then save.

Progress is sent to MyAnimeList when an episode or movie finishes playing, or (if you turn it on) when you mark it as played. Matching uses the MyAnimeList ID that the metadata above gives each season or movie, so sync needs MyAnimeList metadata turned on. **Manual Sync** brings a whole MyAnimeList, AniList or Kitsu list into Jellyfin, or sends Jellyfin's progress to MyAnimeList.

The [wiki](https://github.com/StuxieDev/MyAnimeListPlugin/wiki) has the full guide: [Sync Setup](https://github.com/StuxieDev/MyAnimeListPlugin/wiki/Sync-Setup) explains every setting, [Provider Apps](https://github.com/StuxieDev/MyAnimeListPlugin/wiki/Provider-Apps) covers creating each list site's app, and [How Sync Works](https://github.com/StuxieDev/MyAnimeListPlugin/wiki/How-Sync-Works) covers re-watches, "plan to watch" and multi-part seasons.

With **Enable user pages** on and the Plugin Pages plugin installed, each user gets a **MyAnimeList Sync** page to link their own accounts.

## Build from source

```bash
dotnet build Jellyfin.Plugin.MyAnimeList/Jellyfin.Plugin.MyAnimeList.csproj -c Release
```

See [CONTRIBUTING.md](CONTRIBUTING.md) for development, testing and release details.

## Versioning

The plugin is pre-stable, so it uses [Semantic Versioning](https://semver.org) on `0.x.y` (tags `v0.x.y`) for now. Its first stable release will be its first [Date Versioning](https://datevers.ing) release, tagged with the UTC release date as `vYY.MM.DD` (plus `-1`, `-2`… for later releases the same day), and every release after it will be a Date Version too. There will be no v1.0.0. Jellyfin shows versions with a fourth part, so `0.2.0` appears as `0.2.0.0`. See [CHANGELOG.md](CHANGELOG.md) for what changed in each release.

The first two releases were originally tagged `v26.10.23` and `v26.10.23-1` and are now `v0.1.0` and `v0.1.1`. If you installed `v26.10.23-1` (shown in Jellyfin as `26.10.23.1`), Jellyfin won't offer the `0.x` releases as updates: uninstall the plugin, restart, and install it again from the catalogue.

Work and releases happen on the `test` branch. Changes reach `staging` and then `main` (live) only through pull requests: `test` → `staging` → `main`. A release is published to Jellyfin once it reaches `main`. See [CONTRIBUTING.md](CONTRIBUTING.md) for the release steps.

## Credits

Based on [jellyfin-plugin-myanimelist](https://github.com/ryandash/jellyfin-plugin-myanimelist) and [jellyfin-myanimelist-sync](https://github.com/ryandash/jellyfin-myanimelist-sync) by ryandash; the sync part is in turn a fork of [jellyfin-ani-sync](https://github.com/vosmiic/jellyfin-ani-sync) by vosmiic. Maintained by [StuxieDev](https://github.com/StuxieDev) as one standalone plugin, for Jellyfin 12. Metadata comes from [Jikan](https://jikan.moe) and [Tenrai](https://tenrai.org); not affiliated with MyAnimeList or the other list sites.

© Leo Ridgwell (StuxieDev) for changes made since the originals. Licensed under the [GNU General Public License v3.0](LICENSE.md), like jellyfin-ani-sync; the metadata code was published under the GNU GPL v2.
