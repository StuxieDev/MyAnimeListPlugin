using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Jellyfin.Plugin.MyAnimeList.Sync;
using Jellyfin.Plugin.MyAnimeList.Sync.Configuration;
using Jellyfin.Plugin.MyAnimeList.Sync.Helpers;
using Jellyfin.Plugin.MyAnimeList.Sync.Interfaces;
using Jellyfin.Plugin.MyAnimeList.Sync.Models;
using Jellyfin.Plugin.MyAnimeList.Sync.Models.Mal;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using Assert = NUnit.Framework.Legacy.ClassicAssert;

namespace Jellyfin.Plugin.MyAnimeList.Tests.Sync;

public class GeneralFlowTests {
    private Mock<IFileSystem> _mockFileSystem { get; set; }
    private Mock<ILibraryManager> _mockLibraryManager { get; set; }
    private ILoggerFactory _LoggerFactory { get; set; }
    private Mock<IHttpContextAccessor> _mockHttpContextAccessor { get; set; }
    private Mock<IServerApplicationHost> _mockServerApplicationHost { get; set; }
    private Mock<IHttpClientFactory> _mockHttpClientFactory { get; set; }
    private Mock<IApplicationPaths> _mockApplicationPaths { get; set; }
    private MemoryCache _memoryCache { get; set; }
    private Mock<IAsyncDelayer> _mockAsyncDelayer { get; set; }
    private Mock<IApiCallHelpers> _mockApiCallHelpers { get; set; }
    private UpdateProviderStatus _updateProviderStatus { get; set; }

    [SetUp]
    public void SetUp() {
        _mockFileSystem = new Mock<IFileSystem>();
        _mockLibraryManager = new Mock<ILibraryManager>();
        _LoggerFactory = new NullLoggerFactory();
        _mockHttpContextAccessor = new Mock<IHttpContextAccessor>();
        _mockServerApplicationHost = new Mock<IServerApplicationHost>();
        _mockHttpClientFactory = new Mock<IHttpClientFactory>();
        _mockApplicationPaths = new Mock<IApplicationPaths>();
        _mockApiCallHelpers = new Mock<IApiCallHelpers>();
        _memoryCache = new MemoryCache(new MemoryCacheOptions());
        _mockAsyncDelayer = new Mock<IAsyncDelayer>();
        _updateProviderStatus = new UpdateProviderStatus(_mockFileSystem.Object,
            _mockLibraryManager.Object, _LoggerFactory, _mockHttpContextAccessor.Object,
            _mockServerApplicationHost.Object, _mockHttpClientFactory.Object, _mockApplicationPaths.Object,
            _memoryCache, _mockAsyncDelayer.Object);
        _updateProviderStatus.ApiCallHelpers = _mockApiCallHelpers.Object;
    }

    /// <summary>
    /// Mark an anime that doesn't exist in the user list as complete.
    /// </summary>
    [Test]
    public async Task UpdateAnimeWithoutExistingStatusAndFinished() {
        int episodesWatched = 10;
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            NumEpisodes = episodesWatched
        };

        _mockApiCallHelpers.Setup(s => s.UpdateAnime(1, episodesWatched,
            Status.Completed, It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>())).Returns(Task.FromResult(new UpdateAnimeStatusResponse()));

        await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, episodesWatched);

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(1, episodesWatched,
            Status.Completed, It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
    }

    /// <summary>
    /// Tests updating an anime not present in the users list.
    /// </summary>
    [Test]
    public async Task UpdateAnimeWithoutExistingStatusAndInProgress() {
        int episodesWatched = 10;
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            NumEpisodes = episodesWatched + 1
        };

        _mockApiCallHelpers.Setup(s => s.UpdateAnime(1, episodesWatched,
            Status.Watching, It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>())).Returns(Task.FromResult(new UpdateAnimeStatusResponse()));

        await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, episodesWatched);

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(1, episodesWatched,
            Status.Watching, It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
    }


    /// <summary>
    /// Checks if we handle a null response from the API.
    /// </summary>
    [Test]
    public async Task UpdateAnimeNullResponseHandling() {
        int episodesWatched = 10;
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            NumEpisodes = episodesWatched + 1
        };

        _mockApiCallHelpers.Setup(s => s.UpdateAnime(1, episodesWatched,
            Status.Watching, It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>())).Returns(Task.FromResult<UpdateAnimeStatusResponse>(null));

        Assert.DoesNotThrowAsync(async () => await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, episodesWatched));
    }

    /// <summary>
    /// Tests the case of watching an episode you have already watched; expected should be to skip the update process.
    /// </summary>
    [Test]
    public async Task UpdateAnimeWithAlreadyWatched() {
        int episodesWatched = 10;
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            MyListStatus = new MyListStatus {
                NumEpisodesWatched = episodesWatched + 1
            }
        };

        await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, episodesWatched);

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<Status>(), It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Never);
    }

    /// <summary>
    /// Update with a single episode (movie/ova).
    /// </summary>
    [Test]
    public async Task UpdateAnimeWithSingleEpisode() {
        int episodesWatched = 1;
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            NumEpisodes = episodesWatched
        };

        _mockApiCallHelpers.Setup(s => s.UpdateAnime(1, episodesWatched,
            Status.Completed, It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>())).Returns(Task.FromResult(new UpdateAnimeStatusResponse()));

        await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, episodesWatched);

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(It.IsAny<int>(), It.IsAny<int>(),
            Status.Completed, It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
    }

    /// <summary>
    /// Update in-progress first episode rewatch.
    /// </summary>
    [Test]
    public async Task UpdateAnimeReWatchingFirstEpisode() {
        int episodesWatched = 1;
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            NumEpisodes = episodesWatched + 1,
            MyListStatus = new MyListStatus {
                NumEpisodesWatched = 0
            }
        };

        _mockApiCallHelpers.Setup(s => s.UpdateAnime(1, episodesWatched,
            It.IsAny<Status>(), It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>())).Returns(Task.FromResult(new UpdateAnimeStatusResponse()));

        await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, episodesWatched);

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(It.IsAny<int>(), It.IsAny<int>(),
            Status.Watching, It.IsAny<bool?>(), It.IsAny<int?>(),
            It.Is<DateTime>(startDate => startDate >= DateTime.Now - TimeSpan.FromSeconds(30) && startDate < DateTime.Now + TimeSpan.FromSeconds(30)), // give range in case test takes some time for some reason
            It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
    }

    private void SetupAnyUpdate(int numTimesRewatched = 0) {
        _mockApiCallHelpers.Setup(s => s.UpdateAnime(It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<Status>(), It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()))
            .Returns(Task.FromResult(new UpdateAnimeStatusResponse { NumTimesRewatched = numTimesRewatched }));
    }

    private void VerifyUpdates(int times) {
        _mockApiCallHelpers.Verify(s => s.UpdateAnime(It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<Status>(), It.IsAny<bool?>(), It.IsAny<int?>(),
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Exactly(times));
    }

    /// <summary>
    /// Starting a re-watch of a completed anime (issue #12): one update, still Completed, with the re-watching flag
    /// on, the re-watch count unchanged and the first watch's dates kept.
    /// </summary>
    [Test]
    public async Task StartRewatchOfCompletedAnime() {
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            NumEpisodes = 12,
            MyListStatus = new MyListStatus { Status = Status.Completed, NumEpisodesWatched = 12, IsRewatching = false }
        };
        SetupAnyUpdate();

        await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, 1, true);

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(1, 1, Status.Completed, true, null,
            null, null, It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
        VerifyUpdates(1);
    }

    /// <summary>
    /// The next episode of a re-watch moves progress on, keeps the flag on and leaves the count alone.
    /// </summary>
    [Test]
    public async Task ContinueRewatch() {
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            NumEpisodes = 12,
            MyListStatus = new MyListStatus { Status = Status.Completed, NumEpisodesWatched = 1, IsRewatching = true }
        };
        SetupAnyUpdate();

        await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, 2);

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(1, 2, Status.Completed, true, null,
            null, null, It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
        VerifyUpdates(1);
    }

    /// <summary>
    /// Finishing a MAL re-watch (MAL doesn't give the count up front): the flag goes off, then the count from the
    /// update's response goes up by exactly one.
    /// </summary>
    [Test]
    public async Task FinishRewatchOnMal() {
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            NumEpisodes = 12,
            MyListStatus = new MyListStatus { Status = Status.Completed, NumEpisodesWatched = 11, IsRewatching = true, RewatchCount = null }
        };
        SetupAnyUpdate(numTimesRewatched: 2);

        await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, 12);

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(1, 12, Status.Completed, false, null,
            null, null, It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
        _mockApiCallHelpers.Verify(s => s.UpdateAnime(1, 12, Status.Completed, false, 3,
            It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
        VerifyUpdates(2);
    }

    /// <summary>
    /// Finishing a re-watch on a provider that gives the count up front (AniList's Repeating, say): one update, with
    /// the count up by one and the flag off.
    /// </summary>
    [Test]
    public async Task FinishRewatchWithKnownCount() {
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            NumEpisodes = 12,
            MyListStatus = new MyListStatus { Status = Status.Rewatching, NumEpisodesWatched = 11, IsRewatching = true, RewatchCount = 1 }
        };
        SetupAnyUpdate();

        await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, 12);

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(1, 12, Status.Completed, false, 2,
            null, null, It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
        VerifyUpdates(1);
    }

    private static Anime CompletedAnime(bool isRewatching = false, int watched = 12) => new Anime {
        Id = 1,
        Title = "title",
        NumEpisodes = 12,
        MyListStatus = new MyListStatus { Status = Status.Completed, NumEpisodesWatched = watched, IsRewatching = isRewatching }
    };

    private void UseUserConfig(bool rewatchCompleted = true, bool planToWatchOnly = true) {
        _updateProviderStatus.UserConfigForTests = new UserConfig { RewatchCompleted = rewatchCompleted, PlanToWatchOnly = planToWatchOnly };
    }

    /// <summary>
    /// Episode 1 of a completed anime starts a re-watch.
    /// </summary>
    [Test]
    public async Task CompletedAnimeEpisodeOneStartsRewatch() {
        UseUserConfig();
        SetupAnyUpdate();

        Assert.IsTrue(await _updateProviderStatus.CheckIfRewatchCompleted(CompletedAnime(), 1));

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(1, 1, Status.Completed, true, null,
            null, null, It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
    }

    /// <summary>
    /// Watching only a later episode (the finale, say) of a completed anime isn't a re-watch: nothing changes.
    /// </summary>
    [Test]
    public async Task CompletedAnimeLaterEpisodeDoesNotStartRewatch() {
        UseUserConfig();
        SetupAnyUpdate();

        Assert.IsTrue(await _updateProviderStatus.CheckIfRewatchCompleted(CompletedAnime(), 12));

        VerifyUpdates(0);
    }

    /// <summary>
    /// Completing an earlier part of a long season on the way to a later part never starts a re-watch of it.
    /// </summary>
    [Test]
    public async Task CatchUpOfCompletedEarlierPartChangesNothing() {
        UseUserConfig();
        SetupAnyUpdate();

        Assert.IsTrue(await _updateProviderStatus.CheckIfRewatchCompleted(CompletedAnime(), 12, catchUp: true));

        VerifyUpdates(0);
    }

    /// <summary>
    /// With re-watching off, a completed anime is left alone.
    /// </summary>
    [Test]
    public async Task CompletedAnimeWithRewatchOffChangesNothing() {
        UseUserConfig(rewatchCompleted: false);
        SetupAnyUpdate();

        Assert.IsTrue(await _updateProviderStatus.CheckIfRewatchCompleted(CompletedAnime(), 1));

        VerifyUpdates(0);
    }

    /// <summary>
    /// The next episode of a re-watch under way moves it on.
    /// </summary>
    [Test]
    public async Task RewatchUnderWayMovesOn() {
        UseUserConfig();
        SetupAnyUpdate();

        Assert.IsTrue(await _updateProviderStatus.CheckIfRewatchCompleted(CompletedAnime(isRewatching: true, watched: 1), 2));

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(1, 2, Status.Completed, true, null,
            null, null, It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
    }

    /// <summary>
    /// A second report of the same episode (Jellyfin reporting a stop twice) finds it already done: nothing changes.
    /// </summary>
    [Test]
    public async Task RewatchRepeatedEpisodeChangesNothing() {
        UseUserConfig();
        SetupAnyUpdate();

        Assert.IsTrue(await _updateProviderStatus.CheckIfRewatchCompleted(CompletedAnime(isRewatching: true, watched: 1), 1));

        VerifyUpdates(0);
    }

    /// <summary>
    /// Re-watching a one-episode anime (a movie) starts and finishes it at once: the count goes up once.
    /// </summary>
    [Test]
    public async Task RewatchSingleEpisodeAnime() {
        Anime detectedAnime = new Anime {
            Id = 1,
            Title = "title",
            NumEpisodes = 1,
            MyListStatus = new MyListStatus { Status = Status.Completed, NumEpisodesWatched = 1, IsRewatching = false, RewatchCount = 0 }
        };
        SetupAnyUpdate();

        await _updateProviderStatus.UpdateAnimeStatus(detectedAnime, 1, true);

        _mockApiCallHelpers.Verify(s => s.UpdateAnime(1, 1, Status.Completed, false, 1,
            null, null, It.IsAny<string>(),
            It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), It.IsAny<bool?>()), Times.Once);
        VerifyUpdates(1);
    }

}