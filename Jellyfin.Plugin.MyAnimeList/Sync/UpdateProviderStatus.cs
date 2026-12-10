#nullable enable
using Jellyfin.Plugin.MyAnimeList.Sync.Api;
using Jellyfin.Plugin.MyAnimeList.Sync.Helpers;
using Jellyfin.Plugin.MyAnimeList.Sync.Interfaces;
using Jellyfin.Plugin.MyAnimeList.Sync.Models;
using Jellyfin.Plugin.MyAnimeList.Sync.Models.Mal;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.MyAnimeList.Sync
{
    public class UpdateProviderStatus
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IApplicationPaths? _applicationPaths;
        private readonly IServerApplicationHost _serverApplicationHost;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IMemoryCache _memoryCache;
        private readonly IAsyncDelayer _delayer;

        private readonly ILogger<UpdateProviderStatus> _logger;

        internal IApiCallHelpers ApiCallHelpers;
        private UserConfig? _userConfig;

        /// <summary>Sets the user's settings directly, for tests (Update reads them from the plugin's config).</summary>
        internal UserConfig? UserConfigForTests { set => _userConfig = value; }
        private Type? _animeType;
        private readonly ILibraryManager _libraryManager;
        private readonly IFileSystem? _fileSystem;

        private readonly ILoggerFactory _loggerFactory;
        private AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse _apiIds = new();

        public UpdateProviderStatus(IFileSystem fileSystem,
            ILibraryManager libraryManager,
            ILoggerFactory loggerFactory,
            IHttpContextAccessor httpContextAccessor,
            IServerApplicationHost serverApplicationHost,
            IHttpClientFactory httpClientFactory,
            IApplicationPaths applicationPaths,
            IMemoryCache memoryCache,
            IAsyncDelayer delayer)
        {
            _fileSystem = fileSystem;
            _libraryManager = libraryManager;
            _httpContextAccessor = httpContextAccessor;
            _serverApplicationHost = serverApplicationHost;
            _httpClientFactory = httpClientFactory;
            _applicationPaths = applicationPaths;
            _logger = loggerFactory.CreateLogger<UpdateProviderStatus>();
            _loggerFactory = loggerFactory;
            _memoryCache = memoryCache;
            _delayer = delayer;
        }

        /// <summary>
        /// One lock per user and item. Jellyfin can report the same playback stopping more than once within a
        /// second; without this, both reports read the list entry before either updates it, and the update is
        /// applied twice (for example, a re-watch counted twice).
        /// </summary>
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> ItemLocks = new();

        public async Task Update(BaseItem e, Guid? userId, bool playedToCompletion)
        {
            var itemLock = ItemLocks.GetOrAdd($"{userId}:{e.Id}", _ => new SemaphoreSlim(1, 1));
            await itemLock.WaitAsync();
            try
            {
                await UpdateItem(e, userId, playedToCompletion);
            }
            finally
            {
                itemLock.Release();
            }
        }

        private async Task UpdateItem(BaseItem e, Guid? userId, bool playedToCompletion)
        {
            var video = e as Video;
            Episode? episode = video as Episode;
            Movie? movie = video as Movie;
            if (video is Episode)
            {
                _animeType = typeof(Episode);
            }
            else if (video is Movie)
            {
                _animeType = typeof(Movie);
                video.IndexNumber = 1;
            }

            _userConfig = Plugin.Instance?.PluginConfiguration.UserConfig.FirstOrDefault(item => item.UserId == userId);
            if (_userConfig == null)
            {
                _logger.LogWarning($"The user {userId} does not exist in the plugins config file. Skipping");
                return;
            }

            if (_userConfig.UserApiAuth == null)
            {
                _logger.LogWarning($"The user {userId} is not authenticated. Skipping");
                return;
            }

            if (LibraryCheck(_userConfig, _libraryManager, _fileSystem, _logger, e) && video is Episode or Movie && playedToCompletion)
            {
                if ((video is Episode && (episode.IndexNumber == null ||
                                          episode.Season.IndexNumber == null)) ||
                    (video is Movie && movie.IndexNumber == null))
                {
                    _logger.LogError("Video does not contain required index numbers to sync; skipping");
                    return;
                }
                // Sync finds the anime through the MyAnimeList ID on the season (or movie). Anything without one,
                // such as a non-anime show in a library that's checked, is skipped.
                var providerIds = _animeType == typeof(Episode) ? episode.Season.ProviderIds : movie.ProviderIds;
                if (!providerIds.TryGetValue("MyAnimeList", out var malIdText) || !int.TryParse(malIdText, out var malId))
                {
                    _logger.LogInformation($"'{video.Name}' has no MyAnimeList ID on its {(_animeType == typeof(Episode) ? "season" : "movie")}; skipping");
                    return;
                }
                int? myAnimeListId = malId;

                ApiCallHelpers = new ApiCallHelpers(malApiCalls: new MalApiCalls(_httpClientFactory, _loggerFactory, _serverApplicationHost, _httpContextAccessor, _memoryCache, _delayer, _userConfig));
                if (_apiIds.MyAnimeList != null && _apiIds.MyAnimeList != 0 && (episode != null && episode.Season.IndexNumber.Value != 0))
                {
                    await CheckUserListAnimeStatus(_apiIds.MyAnimeList.Value, _animeType == typeof(Episode)
                            ? episode.IndexNumber.Value
                            : movie.IndexNumber.Value);
                }

                Anime? matchingAnime = (await ApiCallHelpers.GetAnime(myAnimeListId.Value));
                _logger.LogInformation($"Found matching {_animeType}: {GetAnimeTitle(matchingAnime)}");
                if (_animeType == typeof(Episode))
                {
                    int episodeNumber = episode.IndexNumber.Value;

                    if (episode?.Season.IndexNumber == 0)
                    {
                        // the episode is an ova or special
                        matchingAnime = await GetOva(matchingAnime.Id, episode.Name, alternativeId: matchingAnime.AlternativeId);
                        if (matchingAnime == null)
                        {
                            _logger.LogWarning($"Could not find OVA");
                            return;
                        }
                    }
                    else if (matchingAnime.NumEpisodes < episode?.IndexNumber.Value)
                    {
                        _logger.LogInformation($"Watched episode passes total episodes in season! {episode?.IndexNumber.Value}>{matchingAnime.NumEpisodes} Checking for additional seasons/cours...");
                        // either we have found the wrong series (highly unlikely) or it is a multi cour series/Jellyfin has grouped next season into the current.
                        int seasonEpisodeCounter = matchingAnime.NumEpisodes;
                        int totalEpisodesWatched = 0;
                        int seasonCounter = episode.Season.IndexNumber.Value;
                        int episodeCount = episode.IndexNumber.Value;
                        Anime? season = matchingAnime;
                        bool isRootSeason = false;
                        if (matchingAnime.NumEpisodes != 0)
                        {
                            while (seasonEpisodeCounter < episodeCount)
                            {

                                var nextSeason = await GetNextSeasonAnime(season.Id, seasonCounter + 1, alternativeId: season.AlternativeId);
                                if (nextSeason == null)
                                {
                                    _logger.LogWarning($"Could not find next season");
                                    if (matchingAnime.Status == AiringStatus.currently_airing && matchingAnime.NumEpisodes == 0)
                                    {
                                        _logger.LogWarning($"Show is currently airing and API reports 0 episodes, going to use first season");
                                        isRootSeason = true;
                                    }
                                    break;
                                }

                                seasonEpisodeCounter += nextSeason.NumEpisodes;
                                seasonCounter++;
                                // complete the current season; we have surpassed it onto the next season/cour
                                totalEpisodesWatched += season.NumEpisodes;
                                await CheckUserListAnimeStatus(season.Id, season.NumEpisodes, alternativeId: matchingAnime.AlternativeId, catchUp: true);
                                season = nextSeason;
                            }

                            if (!isRootSeason)
                            {
                                if (season.Id != matchingAnime.Id)
                                {
                                    matchingAnime = season;
                                    episodeNumber = episodeCount - totalEpisodesWatched;
                                }
                                else
                                {
                                    return;
                                }
                            }
                        }
                    }
                    await CheckUserListAnimeStatus(matchingAnime.Id, episodeNumber, alternativeId: matchingAnime.AlternativeId);
                    return;
                }

                if (_animeType == typeof(Movie))
                {
                    await CheckUserListAnimeStatus(matchingAnime.Id, movie.IndexNumber.Value, alternativeId: matchingAnime.AlternativeId);
                    return;
                }
            }
        }

        /// <summary>
        /// Gets anime's title.
        /// </summary>
        /// <param name="anime">The API anime</param>
        /// <returns>
        /// <see cref="Anime.Title"/> if it isn't empty.<br/>
        /// If it is, then the first <see cref="AlternativeTitles.Synonyms">synonym</see>.<br/>
        /// If there isn't any, then the <see cref="AlternativeTitles.Ja">japanese title</see>.
        /// </returns>
        private static string GetAnimeTitle(Anime anime)
        {
            var title = string.IsNullOrWhiteSpace(anime.Title)
                ? anime.AlternativeTitles.Synonyms.Count > 0
                    ? anime.AlternativeTitles.Synonyms[0]
                    : anime.AlternativeTitles.Ja
                : anime.Title;
            return title;
        }

        /// <summary>
        /// Check if a string exists in another, ignoring symbols and case.
        /// </summary>
        /// <param name="first">The first string.</param>
        /// <param name="second">The second string.</param>
        /// <returns>True if first string contains second string, false if not.</returns>
        private bool ContainsExtended(string? first, string? second)
        {
            return StringFormatter.RemoveSpecialCharacters(first).Contains(StringFormatter.RemoveSpecialCharacters(second), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Checks if the supplied item is in a folder the user wants to track for anime updates.
        /// </summary>
        /// <param name="userConfig">User config.</param>
        /// <param name="libraryManager">Library manager instance.</param>
        /// <param name="fileSystem">File system instance.</param>
        /// <param name="logger">Logger instance.</param>
        /// <param name="item">Item to check location of.</param>
        /// <returns></returns>
        public static bool LibraryCheck(UserConfig userConfig, ILibraryManager libraryManager, IFileSystem? fileSystem, ILogger logger, BaseItem item)
        {
            try
            {
                // user has no library filters
                if (userConfig.LibraryToCheck is { Length: 0 })
                {
                    return true;
                }

                // item is in a path of a folder the user wants to be monitored
                var topParent = item.GetTopParent();
                if (topParent is not null)
                {
                    var allLocations = libraryManager.GetVirtualFolders()
                        .Where(item => userConfig.LibraryToCheck.Contains(item.ItemId))
                        .SelectMany(f => f.Locations)
                        .ToHashSet();
                    if (allLocations.Contains(topParent.Path))
                    {
                        return true;
                    }
                }

                logger.LogInformation("Item is in a folder the user does not want to be monitored; ignoring");
                return false;
            }
            catch (Exception e)
            {
                logger.LogInformation($"Library check ran into an issue: {e.Message}");
                return false;
            }
        }

        /// <param name="catchUp">True when completing an earlier part of a long season on the way to a later one. A
        /// catch-up never starts a re-watch: the earlier part was finished, not watched again.</param>
        private async Task CheckUserListAnimeStatus(int matchingAnimeId, int? episodeNumber, string? alternativeId = null, bool catchUp = false)
        {
            if (episodeNumber == null) return;
            Anime? detectedAnime = await ApiCallHelpers.GetAnime(matchingAnimeId, alternativeId: alternativeId);
            if (detectedAnime == null) return;
            // Progress already past this episode is skipped in UpdateAnimeStatus, so completed
            // anime still reach the rewatch check below, and anime not on the list yet (no
            // MyListStatus) still get added.
            if (detectedAnime.MyListStatus != null && detectedAnime.MyListStatus.Status == Status.Watching)
            {
                _logger.LogInformation($"{(_animeType == typeof(Episode) ? "Series" : "Movie")} ({GetAnimeTitle(detectedAnime)}) found on watching list");
                await UpdateAnimeStatus(detectedAnime, episodeNumber);
                return;
            }

            if (detectedAnime.MyListStatus != null && detectedAnime.MyListStatus.Status == Status.Plan_to_watch)
            {
                _logger.LogInformation($"{(_animeType == typeof(Episode) ? "Series" : "Movie")} ({GetAnimeTitle(detectedAnime)}) found on plan to watch list");
                await UpdateAnimeStatus(detectedAnime, episodeNumber);
                return;
            }

            // check if rewatch completed is checked (this applies even with "plan to watch only")
            _logger.LogInformation($"{(_animeType == typeof(Episode) ? "Series" : "Movie")} ({GetAnimeTitle(detectedAnime)}) not found in plan to watch list{(_userConfig.RewatchCompleted ? ", checking completed list.." : null)}");
            if (await CheckIfRewatchCompleted(detectedAnime, episodeNumber, catchUp))
            {
                return;
            }

            // only plan to watch
            if (_userConfig.PlanToWatchOnly) return;

            _logger.LogInformation("User does not have plan to watch only ticked");

            // everything else
            if (detectedAnime.MyListStatus != null)
            {
                // anime is on user list
                _logger.LogInformation($"{(_animeType == typeof(Episode) ? "Series" : "Movie")} ({GetAnimeTitle(detectedAnime)}) found on {detectedAnime.MyListStatus.Status} list");
                if (detectedAnime.MyListStatus.Status == Status.Completed)
                {
                    _logger.LogInformation($"{(_animeType == typeof(Episode) ? "Series" : "Movie")} ({GetAnimeTitle(detectedAnime)}) found on Completed list, but user does not want to automatically set as rewatching. Skipping");
                    return;
                }
            }
            else
            {
                _logger.LogInformation($"Could not find {GetAnimeTitle(detectedAnime)}");
            }

            await UpdateAnimeStatus(detectedAnime, episodeNumber);
        }

        internal async Task<bool> CheckIfRewatchCompleted(Anime detectedAnime, int? indexNumber, bool catchUp = false)
        {
            string kind = _animeType == typeof(Episode) ? "Series" : "Movie";
            var listStatus = detectedAnime.MyListStatus;

            // Already being re-watched. MAL keeps a re-watch on the Completed list with is_rewatching set; other
            // providers have a Rewatching status of their own.
            if (IsBeingRewatched(listStatus))
            {
                if (!_userConfig.RewatchCompleted)
                {
                    _logger.LogInformation($"{kind} ({GetAnimeTitle(detectedAnime)}) is being re-watched, but user does not want re-watches synced. Skipping");
                }
                else if (listStatus!.NumEpisodesWatched < indexNumber)
                {
                    _logger.LogInformation($"{kind} ({GetAnimeTitle(detectedAnime)}) found on re-watching list");
                    await UpdateAnimeStatus(detectedAnime, indexNumber);
                }
                else
                {
                    _logger.LogInformation($"{kind} ({GetAnimeTitle(detectedAnime)}) is being re-watched, but provider reports episode already watched. Skipping");
                }

                return true;
            }

            if (listStatus is { Status: Status.Completed })
            {
                if (catchUp)
                {
                    _logger.LogInformation($"{kind} ({GetAnimeTitle(detectedAnime)}) is an earlier part already on the Completed list. Skipping");
                }
                else if (_userConfig.RewatchCompleted && indexNumber != 1)
                {
                    // A re-watch starts at the beginning: watching a later episode of a completed anime on its own
                    // (catching a favourite episode, say) isn't a re-watch.
                    _logger.LogInformation($"{kind} ({GetAnimeTitle(detectedAnime)}) found on Completed list, but a re-watch only starts at episode 1. Skipping");
                }
                else if (_userConfig.RewatchCompleted)
                {
                    _logger.LogInformation($"{kind} ({GetAnimeTitle(detectedAnime)}) found on completed list, setting as re-watching");
                    await UpdateAnimeStatus(detectedAnime, indexNumber, true);
                }
                else
                {
                    _logger.LogInformation($"{kind} ({GetAnimeTitle(detectedAnime)}) found on Completed list, but user does not want to automatically set as rewatching. Skipping");
                }

                return true;
            }
            else if (detectedAnime.MyListStatus != null && detectedAnime.MyListStatus.NumEpisodesWatched >= indexNumber)
            {
                _logger.LogInformation($"{(_animeType == typeof(Episode) ? "Series" : "Movie")} ({GetAnimeTitle(detectedAnime)}) found, but provider reports episode already watched. Skipping");
                return true;
            }
            else if (_userConfig.PlanToWatchOnly)
            {
                _logger.LogInformation($"{(_animeType == typeof(Episode) ? "Series" : "Movie")} ({GetAnimeTitle(detectedAnime)}) found, but not on completed or plan to watch list. Skipping");
                return true;
            }

            return false;
        }

        /// <summary>
        /// Update a users anime status.
        /// </summary>
        /// <param name="detectedAnime">The anime search result to update.</param>
        /// <param name="episodeNumber">The episode number to update the anime to.</param>
        /// <param name="setRewatching">Whether to set the show as being re-watched or not.</param>
        internal async Task UpdateAnimeStatus(Anime detectedAnime, int? episodeNumber, bool? setRewatching = null)
        {
            if (episodeNumber == null) return;

            // Never move list progress backwards, unless starting a rewatch of a completed anime.
            if (setRewatching != true && detectedAnime.MyListStatus != null && detectedAnime.MyListStatus.NumEpisodesWatched >= episodeNumber.Value)
            {
                _logger.LogInformation($"Already watched up to {detectedAnime.MyListStatus.NumEpisodesWatched}");
                return;
            }

            bool isSingleEpisode = detectedAnime.NumEpisodes == 1;
            bool alreadyCompleted = detectedAnime.MyListStatus?.Status == Status.Completed;
            bool shouldMarkComplete = episodeNumber.Value == detectedAnime.NumEpisodes || isSingleEpisode;
            // A re-watch starts here (setRewatching) or is already under way.
            bool rewatch = setRewatching == true || IsBeingRewatched(detectedAnime.MyListStatus);

            Status status;
            bool isRewatching;
            int? newRewatchCount;
            DateTime? startDate;
            DateTime? endDate;
            if (rewatch)
            {
                // A re-watch stays on the Completed list with the re-watching flag on (each provider's own
                // "re-watching" state is mapped from that), and the first watch's dates are kept. The re-watch count
                // goes up once, when the re-watch is finished, and the flag is turned off then.
                // MAL doesn't include the count in my_list_status (RewatchCount is null): it's read back from the
                // update's response below instead.
                status = Status.Completed;
                isRewatching = !shouldMarkComplete;
                newRewatchCount = shouldMarkComplete && detectedAnime.MyListStatus?.RewatchCount != null
                    ? detectedAnime.MyListStatus.RewatchCount + 1
                    : null;
                startDate = null;
                endDate = null;
            }
            else
            {
                status = shouldMarkComplete ? Status.Completed : Status.Watching;
                isRewatching = false;
                newRewatchCount = null;
                startDate = (!alreadyCompleted && episodeNumber == 1) ? DateTime.Now : null;
                endDate = shouldMarkComplete && !alreadyCompleted ? DateTime.Now : null;
            }

            // Logging
            string animeTitle = GetAnimeTitle(detectedAnime);
            string animeType = _animeType == typeof(Episode) ? "series" : "movie";

            if (rewatch && shouldMarkComplete)
            {
                _logger.LogInformation($"Finishing re-watch of {animeType} ({animeTitle}), increasing re-watch count.");
            }
            else if (setRewatching == true)
            {
                _logger.LogInformation($"Starting re-watch of {animeType} ({animeTitle}) at episode {episodeNumber.Value}.");
            }
            else if (shouldMarkComplete)
            {
                _logger.LogInformation($"Marking {animeType} ({animeTitle}) as completed.");
            }
            else if (episodeNumber == 1)
            {
                _logger.LogInformation($"Starting new {animeType} ({animeTitle}).");
            }
            else
            {
                _logger.LogInformation($"Updating {animeType} ({animeTitle}) {(rewatch ? "re-watch " : "")}progress to episode {episodeNumber.Value}.");
            }

            // Perform API update
            var response = await ApiCallHelpers.UpdateAnime(
                detectedAnime.Id,
                episodeNumber.Value,
                status,
                startDate: startDate,
                endDate: endDate,
                isRewatching: isRewatching,
                numberOfTimesRewatched: newRewatchCount,
                alternativeId: detectedAnime.AlternativeId,
                ids: _apiIds,
                isShow: _animeType == typeof(Episode)
            );

            if (response == null)
            {
                _logger.LogError($"Could not update anime status for {animeTitle}.");
                return;
            }

            // A finished re-watch whose count the list didn't give us (MAL): the update's response has it.
            if (rewatch && shouldMarkComplete && newRewatchCount == null)
            {
                await ApiCallHelpers.UpdateAnime(
                    detectedAnime.Id,
                    episodeNumber.Value,
                    Status.Completed,
                    isRewatching: false,
                    numberOfTimesRewatched: response.NumTimesRewatched + 1,
                    alternativeId: detectedAnime.AlternativeId,
                    ids: _apiIds,
                    isShow: _animeType == typeof(Episode)
                );
            }
        }

        /// <summary>
        /// Whether a list entry is a re-watch in progress: MAL's Completed with is_rewatching, or a provider's own
        /// Rewatching status.
        /// </summary>
        private static bool IsBeingRewatched(MyListStatus? listStatus)
        {
            return listStatus != null && (listStatus.Status == Status.Rewatching || listStatus.IsRewatching);
        }


        /// <summary>
        /// Get further anime seasons. Jellyfin uses numbered seasons whereas MAL uses entirely different entities.
        /// </summary>
        /// <param name="animeId">ID of the anime to get the different season of.</param>
        /// <param name="seasonNumber">Index of the season to get.</param>
        /// <returns>The different seasons anime or null if unable to retrieve the relations.</returns>
        internal async Task<Anime?> GetNextSeasonAnime(int animeId, int? seasonNumber, string? alternativeId = null)
        {
            _logger.LogInformation($"Attempting to get next season for AnimeId={animeId}");

            var currentSeason = await ApiCallHelpers.GetAnime(animeId, getRelated: true, alternativeId: alternativeId);
            if (currentSeason == null)
                return null;

            var sequel = currentSeason.RelatedAnime?.FirstOrDefault(r => r.RelationType == RelationType.Sequel)?.Anime;

            if (sequel == null)
            {
                _logger.LogInformation($"No sequel found for AnimeId={animeId}");
                return null;
            }

            return await ApiCallHelpers.GetAnime(sequel.Id, getRelated: true, alternativeId: sequel.AlternativeId);
        }

        private async Task<Anime?> GetOva(int animeId, string? episodeName, string? alternativeId = null)
        {
            Anime? anime = await ApiCallHelpers.GetAnime(animeId, getRelated: true, alternativeId: alternativeId);

            if (anime != null)
            {
                var listOfRelatedAnime = anime.RelatedAnime.Where(relation => relation.RelationType is RelationType.Side_Story or RelationType.Alternative_Version or RelationType.Alternative_Setting);
                foreach (RelatedAnime relatedAnime in listOfRelatedAnime)
                {
                    var detailedRelatedAnime = await ApiCallHelpers.GetAnime(relatedAnime.Anime.Id, alternativeId: relatedAnime.Anime.AlternativeId);
                    if (detailedRelatedAnime is { Title: { }, AlternativeTitles: { En: { } } })
                    {
                        if (ContainsExtended(detailedRelatedAnime.Title, episodeName) ||
                            (detailedRelatedAnime.AlternativeTitles.En != null && ContainsExtended(detailedRelatedAnime.AlternativeTitles.En, episodeName)) ||
                            (detailedRelatedAnime.AlternativeTitles.Ja != null && ContainsExtended(detailedRelatedAnime.AlternativeTitles.Ja, episodeName)))
                        {
                            // rough match
                            return detailedRelatedAnime;
                        }
                    }
                }
            }

            // no matches
            return null;
        }
    }
}
