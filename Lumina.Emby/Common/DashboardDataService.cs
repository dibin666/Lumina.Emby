using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Querying;
using ToolGood.Words;
using Lumina.Emby.Configuration;
using Lumina.Emby.IntroSkip;
using Lumina.Emby.Search;
using Lumina.Emby.Subtitle;

namespace Lumina.Emby.Common
{
    public sealed class DashboardSummarySnapshot
    {
        public string IntroStatusText { get; set; } = string.Empty;
        public string IntroRawStatusMessage { get; set; } = string.Empty;
        public bool IntroRunning { get; set; }
        public int IntroPercent { get; set; }
        public DetectionState IntroState { get; set; } = DetectionState.Idle;
        public int IntroActiveWorkers { get; set; }
        public int IntroMaxConcurrency { get; set; }
        public int IntroCompletedEpisodes { get; set; }
        public int IntroTotalEpisodes { get; set; }
        public int IntroDetectedIntros { get; set; }
        public int IntroDetectedOutros { get; set; }

        public string SubtitleStatusText { get; set; } = string.Empty;
        public bool SubtitleRunning { get; set; }
        public int SubtitlePercent { get; set; }
        public int SubtitleActiveCount { get; set; }
        public int SubtitleRunningCount { get; set; }
        public int SubtitleQueuedCount { get; set; }
        public int SubtitleCompletedCount { get; set; }
        public int SubtitleFailedCount { get; set; }
        public int SubtitleAutoCount { get; set; }
        public bool SubtitleFeatureEnabled { get; set; }

        public string SearchStatusText { get; set; } = string.Empty;
        public string SearchCompactStatusText { get; set; } = string.Empty;
        public bool SearchIndexing { get; set; }
        public SearchIndexStats SearchStats { get; set; } = new();
    }

    public sealed class DashboardActiveTaskInfo
    {
        public string JobId { get; set; } = string.Empty;
        public string TaskType { get; set; } = string.Empty;
        public string TaskTypeLabel { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public long SeriesId { get; set; }
        public long EpisodeId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public string PosterTag { get; set; } = string.Empty;
        public string EpisodeLabel { get; set; } = string.Empty;
        public string SourceFile { get; set; } = string.Empty;
        public string Stage { get; set; } = string.Empty;
        public int Percent { get; set; }
        public int CompletedBatches { get; set; }
        public int TotalBatches { get; set; }
        public int TranslatedLines { get; set; }
        public int TotalLines { get; set; }
        public int ElapsedSeconds { get; set; }
    }

    public sealed class DashboardActiveTasksSnapshot
    {
        public bool IsAnyRunning { get; set; }
        public bool IntroRunning { get; set; }
        public int IntroPercent { get; set; }
        public string IntroStatusText { get; set; } = string.Empty;
        public bool SubtitleRunning { get; set; }
        public int SubtitlePercent { get; set; }
        public string SubtitleStatusText { get; set; } = string.Empty;
        public int SubtitleActiveCount { get; set; }
        public int SubtitleRunningCount { get; set; }
        public int SubtitleQueuedCount { get; set; }
        public int SubtitleCompletedCount { get; set; }
        public int SubtitleFailedCount { get; set; }
        public int SubtitleAutoCount { get; set; }
        public List<DashboardActiveTaskInfo> Items { get; set; } = new();
    }

    public sealed class DashboardSeriesSummary
    {
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public string LibraryId { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public string PrimaryImageTag { get; set; } = string.Empty;
        public int TotalEpisodes { get; set; }
        public int AnalyzedEpisodes { get; set; }
        public int IntroCount { get; set; }
        public int OutroCount { get; set; }
        public int IntroPercent { get; set; }
        public int SubtitleSourceCount { get; set; }
        public int SubtitleExternalCount { get; set; }
        public int SubtitleEmbeddedCount { get; set; }
        public int SubtitleTranslatedCount { get; set; }
        public bool SubtitleAutoEnabled { get; set; }
        public bool IsActive { get; set; }
        public bool IsIntroRunning { get; set; }
        public bool IsSubtitleRunning { get; set; }
        public string ActiveText { get; set; } = string.Empty;
    }

    public sealed class DashboardLibrarySummary
    {
        public string LibraryId { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public int TotalSeries { get; set; }
        public int TotalEpisodes { get; set; }
        public int AnalyzedEpisodes { get; set; }
        public int IntroCount { get; set; }
        public int OutroCount { get; set; }
        public int ExternalSubtitleCount { get; set; }
        public int EmbeddedSubtitleCount { get; set; }
        public int SubtitleSourceCount => ExternalSubtitleCount + EmbeddedSubtitleCount;
        public int TranslatedSubtitlesCount { get; set; }
        public int Percent { get; set; }
        public bool HasActiveTasks { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 6;
        public int TotalPages { get; set; } = 1;
        public List<DashboardSeriesSummary> Series { get; set; } = new();
    }

    public sealed class DashboardOverviewSnapshot
    {
        public bool IsCacheReady { get; set; }
        public bool IsCacheWarming { get; set; }
        public bool IsCacheStale { get; set; }
        public DateTimeOffset? CacheBuiltAt { get; set; }
        public DashboardSummarySnapshot Summary { get; set; } = new();
        public List<DashboardActiveTaskInfo> ActiveTasks { get; set; } = new();
        public List<DashboardLibrarySummary> Libraries { get; set; } = new();
        public List<DashboardSeriesSummary> Series { get; set; } = new();
        public string SelectedLibraryFilter { get; set; } = "ALL";
        public string Keyword { get; set; } = string.Empty;
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 6;
        public int TotalFilteredSeries { get; set; }
        public int TotalSeries { get; set; }
        public int TotalPages { get; set; } = 1;
    }

    public sealed class SeriesEpisodeDetail
    {
        public long EpisodeId { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public string EpisodeCode { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string MarkerText { get; set; } = string.Empty;
        public double? IntroStartSec { get; set; }
        public double? IntroEndSec { get; set; }
        public double? CreditsStartSec { get; set; }
        public double DurationSeconds { get; set; }
        public bool HasIntro { get; set; }
        public bool HasOutro { get; set; }
        public bool IsAnalyzed { get; set; }
        public int ExternalSubtitleCount { get; set; }
        public int EmbeddedSubtitleCount { get; set; }
        public int TranslatableSubtitleCount => ExternalSubtitleCount + EmbeddedSubtitleCount;
        public int TranslatedCount { get; set; }
        public bool HasTranslatableSubtitles => TranslatableSubtitleCount > 0;
        public bool HasActiveSubtitleJob { get; set; }
        public string ActiveSubtitleStage { get; set; } = string.Empty;
        public int ActiveSubtitlePercent { get; set; }
        public List<ExternalSubtitleTrackInfo> Tracks { get; set; } = new();
    }

    public sealed class SeriesDetailsSnapshot
    {
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public string LibraryId { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public string PrimaryImageTag { get; set; } = string.Empty;
        public bool SubtitleAutoEnabled { get; set; }
        public int GlossaryCount { get; set; }
        public int TotalEpisodes { get; set; }
        public int AnalyzedEpisodes { get; set; }
        public int IntroCount { get; set; }
        public int OutroCount { get; set; }
        public int ExternalSubtitleCount { get; set; }
        public int EmbeddedSubtitleCount { get; set; }
        public int TranslatedSubtitleCount { get; set; }
        public int TranslatableEpisodesCount { get; set; }
        public List<SeriesEpisodeDetail> Episodes { get; set; } = new();
    }

    public sealed class EpisodeSubtitleTrackDetail
    {
        public string Path { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string Format { get; set; } = string.Empty;
        public string Codec { get; set; } = string.Empty;
        public string Language { get; set; } = string.Empty;
        public string LanguageDisplayName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string OptionLabel { get; set; } = string.Empty;
        public bool IsExternal { get; set; } = true;
        public string OriginLabel { get; set; } = string.Empty;
        public int StreamIndex { get; set; } = -1;
        public bool IsTranslatedByLumina { get; set; }
        public long FileSizeBytes { get; set; }
    }

    public sealed class EpisodeSubtitlesSnapshot
    {
        public long EpisodeId { get; set; }
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public string ItemType { get; set; } = string.Empty;
        public string EpisodeLabel { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public bool ItemFound { get; set; }
        public string DefaultTargetLanguage { get; set; } = "zh-CN";
        public SubtitleOutputMode DefaultOutputMode { get; set; } = SubtitleOutputMode.BilingualTranslatedTop;
        public bool DefaultUseExa { get; set; }
        public bool DefaultOverwrite { get; set; }
        public List<ExternalSubtitleTrackInfo> AllTracks { get; set; } = new();
        public List<EpisodeSubtitleTrackDetail> TranslatableTracks { get; set; } = new();
        public List<EpisodeSubtitleTrackDetail> TranslatedTracks { get; set; } = new();
        public List<SubtitleJobSnapshot> ActiveJobs { get; set; } = new();
        public bool HasActiveJob => ActiveJobs.Count > 0;
        public bool HasTranslatableTracks => TranslatableTracks.Count > 0;
    }

    public sealed class TranslateSeriesResult
    {
        public bool Accepted { get; set; }
        public int QueuedCount { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<SubtitleJobSnapshot> Jobs { get; set; } = new();
    }

    public sealed class TranslatableMediaSearchItem
    {
        public long ItemId { get; set; }
        public string ItemType { get; set; } = string.Empty;
        public string ItemTypeLabel { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DisplayTitle { get; set; } = string.Empty;
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public string EpisodeLabel { get; set; } = string.Empty;
        public int? SeasonNumber { get; set; }
        public int? EpisodeNumber { get; set; }
        public int? ProductionYear { get; set; }
        public string LibraryId { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public string PrimaryImageTag { get; set; } = string.Empty;
        public bool IsSeries { get; set; }
        public bool CanTranslateDirectly { get; set; }
        public int SubtitleSourceCount { get; set; }
        public int SubtitleTranslatedCount { get; set; }
        public bool HasActiveSubtitleJob { get; set; }
    }

    /// <summary>
    /// Thread-safe shared backend data and action layer consumed by both HTTP API endpoints
    /// (<see cref="Lumina.Emby.Api.LuminaEmbyApiService"/>) and native Emby PluginUI views/dialogs.
    /// </summary>
    public static class DashboardDataService
    {
        private static readonly object OverviewCacheLock = new();
        private static readonly TimeSpan OverviewCacheTtl = TimeSpan.FromSeconds(60);
        private static List<CachedLibraryBucket> _cachedLibraries;
        private static DateTimeOffset _cacheBuiltAt = DateTimeOffset.MinValue;
        private static long _cacheGeneration;
        private static long _clearGeneration;
        private static bool _cacheRefreshInFlight;

        /// <summary>
        /// Raised on a background thread whenever a background dashboard overview cache warm-up completes.
        /// UI views can subscribe and trigger <c>RaiseUIViewInfoChanged()</c>.
        /// </summary>
        public static event EventHandler OverviewCacheUpdated;

        public static bool IsOverviewCacheReady
        {
            get
            {
                lock (OverviewCacheLock)
                {
                    return _cachedLibraries != null;
                }
            }
        }

        public static bool IsOverviewCacheWarming
        {
            get
            {
                lock (OverviewCacheLock)
                {
                    return _cacheRefreshInFlight;
                }
            }
        }

        public static DateTimeOffset? LastCacheBuiltAt
        {
            get
            {
                lock (OverviewCacheLock)
                {
                    return _cacheBuiltAt == DateTimeOffset.MinValue ? null : _cacheBuiltAt;
                }
            }
        }

        public static void InvalidateDashboardCache()
        {
            lock (OverviewCacheLock)
            {
                _cacheGeneration++;
                _cacheBuiltAt = DateTimeOffset.MinValue;
            }
        }

        public static void ClearDashboardCache()
        {
            lock (OverviewCacheLock)
            {
                _cacheGeneration++;
                _clearGeneration++;
                _cachedLibraries = null;
                _cacheBuiltAt = DateTimeOffset.MinValue;
            }
        }

        public static bool WarmDashboardCacheInBackground(Plugin plugin = null)
        {
            long queuedClearGen;
            lock (OverviewCacheLock)
            {
                if (_cacheRefreshInFlight)
                {
                    return false;
                }

                _cacheRefreshInFlight = true;
                queuedClearGen = _clearGeneration;
            }

            var targetPlugin = plugin ?? Plugin.Instance;
            _ = Task.Run(() =>
            {
                var updated = false;
                var ownsRefreshSlot = true;
                try
                {
                    const int maxPasses = 2;
                    for (var pass = 0; pass < maxPasses; pass++)
                    {
                        long startGen;
                        long startClearGen;
                        lock (OverviewCacheLock)
                        {
                            if (_clearGeneration != queuedClearGen)
                            {
                                _cacheRefreshInFlight = false;
                                ownsRefreshSlot = false;
                                break;
                            }

                            startGen = _cacheGeneration;
                            startClearGen = _clearGeneration;
                        }

                        var built = TryBuildLibraryBucketsSnapshot(targetPlugin ?? Plugin.Instance);
                        if (built == null)
                        {
                            lock (OverviewCacheLock)
                            {
                                _cacheRefreshInFlight = false;
                                ownsRefreshSlot = false;
                            }

                            break;
                        }

                        var needFollowUp = false;
                        lock (OverviewCacheLock)
                        {
                            if (_clearGeneration != startClearGen)
                            {
                                // Cache was explicitly cleared mid-flight; discard pre-clear snapshot.
                                _cacheRefreshInFlight = false;
                                ownsRefreshSlot = false;
                                break;
                            }

                            var invalidatedMidFlight = _cacheGeneration != startGen;
                            _cachedLibraries = built;
                            if (invalidatedMidFlight)
                            {
                                // Keep stale so mid-flight mutations are never masked for OverviewCacheTtl.
                                _cacheBuiltAt = DateTimeOffset.MinValue;
                                needFollowUp = pass + 1 < maxPasses;
                            }
                            else
                            {
                                _cacheBuiltAt = DateTimeOffset.UtcNow;
                                updated = true;
                            }

                            if (!needFollowUp)
                            {
                                _cacheRefreshInFlight = false;
                                ownsRefreshSlot = false;
                            }
                        }

                        if (!needFollowUp)
                        {
                            if (!updated)
                            {
                                updated = true;
                            }

                            break;
                        }
                    }
                }
                catch
                {
                    // ignore background warm errors
                }
                finally
                {
                    if (ownsRefreshSlot)
                    {
                        lock (OverviewCacheLock)
                        {
                            _cacheRefreshInFlight = false;
                        }
                    }
                }

                if (updated)
                {
                    RaiseOverviewCacheUpdated();
                }
            });

            return true;
        }

        public static bool RefreshDashboardCacheInBackground(Plugin plugin = null)
        {
            InvalidateDashboardCache();
            return WarmDashboardCacheInBackground(plugin);
        }

        /// <summary>
        /// Returns the latest cached dashboard overview immediately without blocking on a cold library scan.
        /// If the cache is cold or stale, triggers a background warm-up that raises <see cref="OverviewCacheUpdated"/>.
        /// </summary>
        public static DashboardOverviewSnapshot GetDashboardOverviewImmediate(
            string libraryFilter = null,
            string keyword = null,
            int page = 1,
            int pageSize = 0,
            LuminaLanguage? language = null,
            Plugin plugin = null,
            OverallProgressSnapshot precomputedIntro = null)
        {
            return GetDashboardOverview(
                libraryFilter: libraryFilter,
                keyword: keyword,
                page: page,
                pageSize: pageSize,
                forceRefresh: false,
                allowBlockingBuild: false,
                language: language,
                plugin: plugin,
                precomputedIntro: precomputedIntro);
        }

        /// <summary>
        /// Returns a flat filtered and paginated dashboard overview snapshot (ideal for native PluginUI).
        /// Always populates <see cref="DashboardOverviewSnapshot.Libraries"/> with all libraries for filter dropdowns.
        /// </summary>
        public static DashboardOverviewSnapshot GetDashboardOverview(
            string libraryFilter = null,
            string keyword = null,
            int page = 1,
            int pageSize = 0,
            bool forceRefresh = false,
            bool allowBlockingBuild = true,
            LuminaLanguage? language = null,
            Plugin plugin = null,
            OverallProgressSnapshot precomputedIntro = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var cfg = resolvedPlugin?.ConfigStore?.Current ?? new PluginConfiguration();
            var effectivePageSize = pageSize > 0
                ? Math.Clamp(pageSize, 1, 2000)
                : Math.Clamp(cfg.DashboardSeriesPageSize, 3, 24);
            var normalizedLibFilter = string.IsNullOrWhiteSpace(libraryFilter) ? "ALL" : libraryFilter.Trim();
            var normalizedKeyword = (keyword ?? string.Empty).Trim();

            var introSnap = precomputedIntro
                            ?? resolvedPlugin?.IntroDetectionEngine?.ProgressTracker?.GetSnapshot()
                            ?? new OverallProgressSnapshot();
            var subSnap = resolvedPlugin?.SubtitleTranslationService?.ProgressTracker?.GetSnapshot()
                          ?? new SubtitleOverallSnapshot();
            var searchStats = resolvedPlugin?.SearchIndexService?.GetStats() ?? new SearchIndexStats();

            var summary = BuildSummarySnapshot(introSnap, subSnap, searchStats, cfg, lang);
            var activeTasks = BuildActiveTaskInfos(resolvedPlugin?.LibraryManager, introSnap, subSnap, lang);

            var cacheResult = AcquireLibraryBuckets(resolvedPlugin, forceRefresh, allowBlockingBuild);
            var snapshot = new DashboardOverviewSnapshot
            {
                IsCacheReady = cacheResult.Buckets != null,
                IsCacheWarming = cacheResult.IsWarming,
                IsCacheStale = cacheResult.IsStale,
                CacheBuiltAt = cacheResult.BuiltAt,
                Summary = summary,
                ActiveTasks = activeTasks,
                SelectedLibraryFilter = normalizedLibFilter,
                Keyword = normalizedKeyword,
                Page = Math.Max(1, page),
                PageSize = effectivePageSize,
                TotalPages = 1
            };

            if (cacheResult.Buckets == null)
            {
                return snapshot;
            }

            var liveSeriesMap = BuildLiveIntroSeriesMap(introSnap);
            var activeSubSeries = BuildActiveSubtitleSeriesMap(subSnap);
            var autoSeriesLookup = BuildAutoSeriesLookup(resolvedPlugin, cfg);

            var filteredSeries = new List<SeriesAgg>();
            var totalSeriesAll = 0;

            foreach (var bucket in cacheResult.Buckets)
            {
                totalSeriesAll += bucket.Series.Count;
                var bucketActive = bucket.Series.Any(s => IsSeriesActive(s.SeriesId, liveSeriesMap, activeSubSeries));

                snapshot.Libraries.Add(new DashboardLibrarySummary
                {
                    LibraryId = bucket.LibraryId,
                    LibraryName = FormatCachedLibraryName(bucket, lang),
                    TotalSeries = bucket.Series.Count,
                    TotalEpisodes = bucket.TotalEpisodes,
                    AnalyzedEpisodes = bucket.AnalyzedEpisodes,
                    IntroCount = bucket.IntroCount,
                    OutroCount = bucket.OutroCount,
                    ExternalSubtitleCount = bucket.ExternalSubtitleCount,
                    EmbeddedSubtitleCount = bucket.EmbeddedSubtitleCount,
                    TranslatedSubtitlesCount = bucket.TranslatedSubtitlesCount,
                    Percent = ComputePercent(bucket.AnalyzedEpisodes, bucket.TotalEpisodes),
                    HasActiveTasks = bucketActive,
                    Page = 1,
                    PageSize = effectivePageSize,
                    TotalPages = Math.Max(1, (int)Math.Ceiling(bucket.Series.Count / (double)effectivePageSize))
                });

                if (!MatchesLibraryFilter(bucket, normalizedLibFilter, lang))
                {
                    continue;
                }

                foreach (var sa in bucket.Series)
                {
                    if (MatchesSeriesKeyword(sa, bucket, normalizedKeyword, lang))
                    {
                        filteredSeries.Add(sa);
                    }
                }
            }

            var ordered = filteredSeries
                .OrderBy(s => IsSeriesActive(s.SeriesId, liveSeriesMap, activeSubSeries) ? 0 : 1)
                .ThenBy(s => s.SeriesName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var totalFiltered = ordered.Count;
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalFiltered / (double)effectivePageSize));
            var currentPage = Math.Clamp(page, 1, totalPages);

            snapshot.TotalSeries = totalSeriesAll;
            snapshot.TotalFilteredSeries = totalFiltered;
            snapshot.TotalPages = totalPages;
            snapshot.Page = currentPage;

            foreach (var sa in ordered.Skip((currentPage - 1) * effectivePageSize).Take(effectivePageSize))
            {
                snapshot.Series.Add(BuildSeriesSummary(sa, liveSeriesMap, activeSubSeries, autoSeriesLookup, lang));
            }

            return snapshot;
        }

        /// <summary>
        /// Returns a per-library paginated dashboard overview snapshot (used by <c>/LuminaEmby/Overview</c>).
        /// </summary>
        public static DashboardOverviewSnapshot GetDashboardOverviewByLibrary(
            int pageSize = 0,
            IDictionary<string, int> libraryPages = null,
            bool forceRefresh = false,
            bool allowBlockingBuild = true,
            LuminaLanguage? language = null,
            Plugin plugin = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var cfg = resolvedPlugin?.ConfigStore?.Current ?? new PluginConfiguration();
            var effectivePageSize = pageSize > 0
                ? Math.Clamp(pageSize, 2, 2000)
                : Math.Clamp(cfg.DashboardSeriesPageSize, 3, 24);

            var introSnap = resolvedPlugin?.IntroDetectionEngine?.ProgressTracker?.GetSnapshot()
                            ?? new OverallProgressSnapshot();
            var subSnap = resolvedPlugin?.SubtitleTranslationService?.ProgressTracker?.GetSnapshot()
                          ?? new SubtitleOverallSnapshot();
            var searchStats = resolvedPlugin?.SearchIndexService?.GetStats() ?? new SearchIndexStats();

            var summary = BuildSummarySnapshot(introSnap, subSnap, searchStats, cfg, lang);
            var activeTasks = BuildActiveTaskInfos(resolvedPlugin?.LibraryManager, introSnap, subSnap, lang);

            var lm = resolvedPlugin?.LibraryManager;
            var repo = resolvedPlugin?.ItemRepository;
            if (lm == null || repo == null)
            {
                return new DashboardOverviewSnapshot
                {
                    IsCacheReady = false,
                    IsCacheWarming = IsOverviewCacheWarming,
                    CacheBuiltAt = LastCacheBuiltAt,
                    Summary = summary,
                    ActiveTasks = activeTasks,
                    Page = 1,
                    PageSize = effectivePageSize,
                    TotalPages = 1
                };
            }

            var cacheResult = AcquireLibraryBuckets(resolvedPlugin, forceRefresh, allowBlockingBuild);
            var snapshot = new DashboardOverviewSnapshot
            {
                IsCacheReady = cacheResult.Buckets != null,
                IsCacheWarming = cacheResult.IsWarming,
                IsCacheStale = cacheResult.IsStale,
                CacheBuiltAt = cacheResult.BuiltAt,
                Summary = summary,
                ActiveTasks = activeTasks,
                Page = 1,
                PageSize = effectivePageSize,
                TotalPages = 1
            };

            if (cacheResult.Buckets == null)
            {
                return snapshot;
            }

            var liveSeriesMap = BuildLiveIntroSeriesMap(introSnap);
            var activeSubSeries = BuildActiveSubtitleSeriesMap(subSnap);
            var autoSeriesLookup = BuildAutoSeriesLookup(resolvedPlugin, cfg);

            var totalSeriesAll = 0;
            foreach (var bucket in cacheResult.Buckets)
            {
                var allSeries = bucket.Series
                    .OrderBy(s => IsSeriesActive(s.SeriesId, liveSeriesMap, activeSubSeries) ? 0 : 1)
                    .ThenBy(s => s.SeriesName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var totalSeries = allSeries.Count;
                totalSeriesAll += totalSeries;
                var totalPages = Math.Max(1, (int)Math.Ceiling(totalSeries / (double)effectivePageSize));
                var requestedPage = libraryPages != null && libraryPages.TryGetValue(bucket.LibraryId, out var p) ? p : 1;
                var currentPage = Math.Clamp(requestedPage, 1, totalPages);

                var pageSeries = allSeries.Skip((currentPage - 1) * effectivePageSize).Take(effectivePageSize).ToList();
                var cards = new List<DashboardSeriesSummary>(pageSeries.Count);
                foreach (var sa in pageSeries)
                {
                    cards.Add(BuildSeriesSummary(sa, liveSeriesMap, activeSubSeries, autoSeriesLookup, lang));
                }

                snapshot.Libraries.Add(new DashboardLibrarySummary
                {
                    LibraryId = bucket.LibraryId,
                    LibraryName = FormatCachedLibraryName(bucket, lang),
                    TotalSeries = totalSeries,
                    TotalEpisodes = bucket.TotalEpisodes,
                    AnalyzedEpisodes = bucket.AnalyzedEpisodes,
                    IntroCount = bucket.IntroCount,
                    OutroCount = bucket.OutroCount,
                    ExternalSubtitleCount = bucket.ExternalSubtitleCount,
                    EmbeddedSubtitleCount = bucket.EmbeddedSubtitleCount,
                    TranslatedSubtitlesCount = bucket.TranslatedSubtitlesCount,
                    Percent = ComputePercent(bucket.AnalyzedEpisodes, bucket.TotalEpisodes),
                    HasActiveTasks = bucket.Series.Any(s => IsSeriesActive(s.SeriesId, liveSeriesMap, activeSubSeries)),
                    Page = currentPage,
                    PageSize = effectivePageSize,
                    TotalPages = totalPages,
                    Series = cards
                });
            }

            snapshot.TotalSeries = totalSeriesAll;
            snapshot.TotalFilteredSeries = totalSeriesAll;
            return snapshot;
        }

        public static DashboardActiveTasksSnapshot GetActiveTasksSnapshot(
            LuminaLanguage? language = null,
            Plugin plugin = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var cfg = resolvedPlugin?.ConfigStore?.Current ?? new PluginConfiguration();
            var introSnap = resolvedPlugin?.IntroDetectionEngine?.ProgressTracker?.GetSnapshot()
                            ?? new OverallProgressSnapshot();
            var subSnap = resolvedPlugin?.SubtitleTranslationService?.ProgressTracker?.GetSnapshot()
                          ?? new SubtitleOverallSnapshot();

            var items = BuildActiveTaskInfos(resolvedPlugin?.LibraryManager, introSnap, subSnap, lang);
            var autoSeriesCount = CountAutoSubtitleSeries(cfg);

            return new DashboardActiveTasksSnapshot
            {
                IsAnyRunning = introSnap.IsRunning || subSnap.IsRunning || items.Count > 0,
                IntroRunning = introSnap.IsRunning,
                IntroPercent = introSnap.Percent,
                IntroStatusText = BuildIntroSummaryLine(introSnap, cfg, lang),
                SubtitleRunning = subSnap.IsRunning,
                SubtitlePercent = subSnap.Percent,
                SubtitleStatusText = BuildSubtitleSummaryLine(subSnap, cfg, lang),
                SubtitleActiveCount = subSnap.ActiveCount,
                SubtitleRunningCount = subSnap.RunningCount,
                SubtitleQueuedCount = subSnap.QueuedCount,
                SubtitleCompletedCount = subSnap.CompletedCount,
                SubtitleFailedCount = subSnap.FailedCount,
                SubtitleAutoCount = autoSeriesCount,
                Items = items
            };
        }

        /// <summary>
        /// Returns detailed per-episode intro/outro and subtitle information for a series.
        /// </summary>
        public static SeriesDetailsSnapshot GetSeriesDetails(
            long seriesId,
            LuminaLanguage? language = null,
            Plugin plugin = null,
            User user = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var lm = resolvedPlugin?.LibraryManager;
            var repo = resolvedPlugin?.ItemRepository;
            var subSvc = resolvedPlugin?.SubtitleTranslationService;
            var analyzedIds = resolvedPlugin?.IntroDetectionEngine?.CacheRepository?.GetAllAnalyzedEpisodeIds()
                              ?? new HashSet<long>();

            var emptyResp = new SeriesDetailsSnapshot
            {
                SeriesId = seriesId,
                SeriesName = LuminaLocalization.T("dash.unknownSeries", lang)
            };

            var query = new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Episode" },
                AncestorIds = new[] { seriesId },
                Recursive = true,
                IsVirtualItem = false
            };
            var folderConstraint = ApplyUserToQuery(query, user, resolvedPlugin?.UserManager, lm);
            if (folderConstraint.NoAccessibleFolders)
            {
                return emptyResp;
            }

            var seriesItem = lm != null && seriesId > 0 ? lm.GetItemById(seriesId) : null;
            if (seriesItem != null &&
                folderConstraint.RestrictedFolderTokens != null &&
                !IsItemInAllowedFolders(lm, seriesItem, folderConstraint.RestrictedFolderTokens))
            {
                return emptyResp;
            }

            var (libId, libName) = seriesItem != null
                ? ResolveLibraryInfo(lm, seriesItem, lang)
                : (string.Empty, string.Empty);

            var resp = new SeriesDetailsSnapshot
            {
                SeriesId = seriesId,
                SeriesName = seriesItem?.Name ?? LuminaLocalization.T("dash.unknownSeries", lang),
                LibraryId = libId,
                LibraryName = libName,
                PrimaryImageTag = TryGetPrimaryImageTag(seriesItem),
                SubtitleAutoEnabled = seriesItem != null && (subSvc?.IsSeriesAutoEnabled(seriesId) ?? false),
                GlossaryCount = seriesId > 0 ? (resolvedPlugin?.GlossaryRepository?.GetCount(seriesId) ?? 0) : 0
            };

            if (lm == null || repo == null || seriesId <= 0)
            {
                return resp;
            }

            BaseItem[] eps = null;
            if (user != null)
            {
                var qr = lm.QueryItems(query);
                if (qr?.Items != null)
                {
                    eps = qr.Items;
                }
            }

            eps ??= lm.GetItemList(query) ?? Array.Empty<BaseItem>();

            var orderedEpisodes = eps.OfType<Episode>()
                .Where(ep => folderConstraint.RestrictedFolderTokens == null ||
                             IsItemInAllowedFolders(lm, ep, folderConstraint.RestrictedFolderTokens))
                .OrderBy(e => e.ParentIndexNumber ?? 1)
                .ThenBy(e => e.IndexNumber ?? 0)
                .ToList();

            if (seriesItem == null && orderedEpisodes.Count > 0)
            {
                var firstEp = orderedEpisodes[0];
                var (epLibId, epLibName) = ResolveLibraryInfo(lm, firstEp, lang);
                resp.LibraryId = epLibId;
                resp.LibraryName = epLibName;
                resp.SubtitleAutoEnabled = subSvc?.IsSeriesAutoEnabled(seriesId) ?? false;
                if (!string.IsNullOrWhiteSpace(firstEp.SeriesName))
                {
                    resp.SeriesName = firstEp.SeriesName;
                }
            }

            var activeJobsByEp = new Dictionary<long, SubtitleJobSnapshot>();
            var subSnap = subSvc?.ProgressTracker?.GetSnapshot();
            if (subSnap?.ActiveJobs != null)
            {
                foreach (var job in subSnap.ActiveJobs)
                {
                    if (job.EpisodeId > 0 && !activeJobsByEp.ContainsKey(job.EpisodeId))
                    {
                        activeJobsByEp[job.EpisodeId] = job;
                    }
                }
            }

            var dirFileCache = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

            foreach (var ep in orderedEpisodes)
            {
                var chapters = repo.GetChapters(ep) ?? new List<ChapterInfo>();
                var introStart = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.IntroStart);
                var introEnd = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.IntroEnd);
                var credits = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.CreditsStart);

                var hasIntro = introStart != null && introEnd != null;
                var hasOutro = credits != null;

                var parts = new List<string>();
                if (hasIntro)
                {
                    parts.Add($"{LuminaLocalization.T("dash.introTag", lang)} {FormatTicks(introStart.StartPositionTicks)}-{FormatTicks(introEnd.StartPositionTicks)}");
                }

                if (hasOutro)
                {
                    parts.Add($"{LuminaLocalization.T("dash.outroTag", lang)} {FormatTicks(credits.StartPositionTicks)}");
                }

                var isAnalyzed = analyzedIds.Contains(ep.InternalId) || parts.Count > 0;
                var markerText = parts.Count > 0
                    ? string.Join(" | ", parts)
                    : (isAnalyzed ? LuminaLocalization.T("dash.analyzedNoMarker", lang) : LuminaLocalization.T("dash.notAnalyzed", lang));

                var tracks = subSvc != null
                    ? subSvc.ListEpisodeSubtitlesInternal(ep, dirFileCache)
                    : new List<ExternalSubtitleTrackInfo>();
                LocalizeTracksInPlace(tracks, lang);

                var extCount = 0;
                var embCount = 0;
                var transCount = 0;
                foreach (var t in tracks)
                {
                    if (t.IsTranslatedByLumina) transCount++;
                    else if (t.IsExternal) extCount++;
                    else embCount++;
                }

                var sNum = ep.ParentIndexNumber ?? 1;
                var eNum = ep.IndexNumber ?? 0;
                var epCode = $"S{sNum:D2}E{eNum:D2}";
                var title = ep.Name ?? string.Empty;
                var hasActive = activeJobsByEp.TryGetValue(ep.InternalId, out var activeJob);

                resp.Episodes.Add(new SeriesEpisodeDetail
                {
                    EpisodeId = ep.InternalId,
                    SeasonNumber = sNum,
                    EpisodeNumber = eNum,
                    EpisodeCode = epCode,
                    Title = title,
                    Label = $"{epCode} {title}",
                    MarkerText = markerText,
                    IntroStartSec = hasIntro ? Math.Round(TimeSpan.FromTicks(introStart.StartPositionTicks).TotalSeconds, 2) : null,
                    IntroEndSec = hasIntro ? Math.Round(TimeSpan.FromTicks(introEnd.StartPositionTicks).TotalSeconds, 2) : null,
                    CreditsStartSec = hasOutro ? Math.Round(TimeSpan.FromTicks(credits.StartPositionTicks).TotalSeconds, 2) : null,
                    DurationSeconds = ep.RunTimeTicks.HasValue && ep.RunTimeTicks.Value > 0 ? Math.Round(TimeSpan.FromTicks(ep.RunTimeTicks.Value).TotalSeconds, 2) : 0,
                    HasIntro = hasIntro,
                    HasOutro = hasOutro,
                    IsAnalyzed = isAnalyzed,
                    ExternalSubtitleCount = extCount,
                    EmbeddedSubtitleCount = embCount,
                    TranslatedCount = transCount,
                    HasActiveSubtitleJob = hasActive,
                    ActiveSubtitleStage = hasActive ? LuminaLocalization.ToLocaleText(activeJob.Stage, lang) : string.Empty,
                    ActiveSubtitlePercent = hasActive ? activeJob.Percent : 0,
                    Tracks = tracks
                });

                resp.TotalEpisodes++;
                if (isAnalyzed) resp.AnalyzedEpisodes++;
                if (hasIntro) resp.IntroCount++;
                if (hasOutro) resp.OutroCount++;
                resp.ExternalSubtitleCount += extCount;
                resp.EmbeddedSubtitleCount += embCount;
                resp.TranslatedSubtitleCount += transCount;
                if (extCount + embCount > 0) resp.TranslatableEpisodesCount++;
            }

            return resp;
        }

        /// <summary>
        /// Lists translatable external &amp; embedded text subtitle tracks, existing Lumina-translated tracks,
        /// and active subtitle translation jobs for an episode or movie.
        /// </summary>
        public static EpisodeSubtitlesSnapshot GetEpisodeSubtitles(
            long episodeId,
            LuminaLanguage? language = null,
            Plugin plugin = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var cfg = resolvedPlugin?.ConfigStore?.Current ?? new PluginConfiguration();
            var lm = resolvedPlugin?.LibraryManager;
            var subSvc = resolvedPlugin?.SubtitleTranslationService;

            var item = lm != null && episodeId > 0 ? lm.GetItemById(episodeId) : null;
            var ep = item as Episode;
            var (_, libName) = ResolveLibraryInfo(lm, item, lang);

            var label = ep != null
                ? $"S{(ep.ParentIndexNumber ?? 1):D2}E{(ep.IndexNumber ?? 0):D2} {ep.Name}"
                : (item?.Name ?? $"Item #{episodeId}");

            var allTracks = subSvc != null && episodeId > 0
                ? subSvc.ListEpisodeExternalSubtitles(episodeId)
                : new List<ExternalSubtitleTrackInfo>();
            LocalizeTracksInPlace(allTracks, lang);

            var translatable = new List<EpisodeSubtitleTrackDetail>();
            var translated = new List<EpisodeSubtitleTrackDetail>();
            foreach (var tr in allTracks)
            {
                var detail = ToTrackDetail(tr, lang);
                if (tr.IsTranslatedByLumina)
                {
                    translated.Add(detail);
                }
                else
                {
                    translatable.Add(detail);
                }
            }

            var activeJobs = subSvc?.ProgressTracker?.GetActiveJobsForEpisode(episodeId)
                             ?? new List<SubtitleJobSnapshot>();
            LocalizeJobsInPlace(activeJobs, lang);

            var itemType = item switch
            {
                Episode => "Episode",
                Movie => "Movie",
                Series => "Series",
                Video => "Video",
                _ => item?.GetType().Name ?? string.Empty
            };

            return new EpisodeSubtitlesSnapshot
            {
                EpisodeId = episodeId,
                SeriesId = ep?.SeriesId ?? 0,
                SeriesName = ep?.SeriesName ?? ep?.Series?.Name ?? item?.Name ?? string.Empty,
                LibraryName = item != null ? libName : string.Empty,
                ItemType = itemType,
                EpisodeLabel = label,
                Title = item?.Name ?? string.Empty,
                ItemFound = item != null,
                DefaultTargetLanguage = cfg.SubtitleTargetLanguage,
                DefaultOutputMode = cfg.SubtitleOutputMode,
                DefaultUseExa = cfg.EnableExaSearch,
                DefaultOverwrite = cfg.OverwriteExistingTranslatedSubtitles,
                AllTracks = allTracks,
                TranslatableTracks = translatable,
                TranslatedTracks = translated,
                ActiveJobs = activeJobs
            };
        }

        /// <summary>
        /// Toggles or explicitly sets automatic subtitle translation for a series, persisting configuration.
        /// Returns the resulting enabled state.
        /// </summary>
        public static bool ToggleAutoSubtitleSeries(
            long seriesId,
            bool? enabled = null,
            Plugin plugin = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var svc = resolvedPlugin?.SubtitleTranslationService;
            if (svc == null)
            {
                return enabled ?? false;
            }

            if (seriesId <= 0)
            {
                return false;
            }

            var targetEnabled = enabled ?? !svc.IsSeriesAutoEnabled(seriesId);
            svc.SetSeriesAutoEnabled(seriesId, targetEnabled);
            return svc.IsSeriesAutoEnabled(seriesId);
        }

        /// <summary>
        /// Triggers manual subtitle translation for all translatable episodes in a series.
        /// </summary>
        public static TranslateSeriesResult StartTranslateSeries(
            long seriesId,
            string sourceLang = null,
            string targetLang = null,
            SubtitleOutputMode? outputMode = null,
            bool? useExa = null,
            bool? overwrite = null,
            LuminaLanguage? language = null,
            Plugin plugin = null,
            User user = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var svc = resolvedPlugin?.SubtitleTranslationService;
            if (svc == null)
            {
                return new TranslateSeriesResult
                {
                    Accepted = false,
                    QueuedCount = 0,
                    Message = LuminaLocalization.T("api.subNotReady", lang)
                };
            }

            if (seriesId <= 0)
            {
                return new TranslateSeriesResult
                {
                    Accepted = false,
                    QueuedCount = 0,
                    Message = LuminaLocalization.T("sub.msg.selectFirst", lang)
                };
            }

            if (user != null && !CanUserAccessSeries(user, seriesId, resolvedPlugin))
            {
                return new TranslateSeriesResult
                {
                    Accepted = false,
                    QueuedCount = 0,
                    Message = NativeUiLocalization.T("seriesDlg.folderDenied", lang)
                };
            }

            var jobs = svc.StartManualSeriesTranslation(
                seriesId,
                targetLang,
                outputMode,
                useExa,
                overwrite,
                sourceLang) ?? new List<SubtitleJobSnapshot>();

            LocalizeJobsInPlace(jobs, lang);

            return new TranslateSeriesResult
            {
                Accepted = jobs.Count > 0,
                QueuedCount = jobs.Count,
                Jobs = jobs,
                Message = jobs.Count > 0
                    ? LuminaLocalization.Format(lang, "sub.msg.seriesSubmitted", jobs.Count)
                    : LuminaLocalization.T("sub.msg.noSubFound", lang)
            };
        }

        /// <summary>
        /// Triggers manual subtitle translation for a single episode or movie.
        /// </summary>
        public static SubtitleJobSnapshot StartTranslateEpisode(
            long episodeId,
            string subtitlePath = null,
            int? streamIndex = null,
            string sourceLang = null,
            string targetLang = null,
            SubtitleOutputMode? outputMode = null,
            bool? useExa = null,
            bool? overwrite = null,
            string triggeredBy = "Manual-UI",
            User currentUser = null,
            LuminaLanguage? language = null,
            Plugin plugin = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var svc = resolvedPlugin?.SubtitleTranslationService;
            if (svc == null)
            {
                return new SubtitleJobSnapshot
                {
                    EpisodeId = episodeId,
                    State = "Failed",
                    Stage = LuminaLocalization.T("api.subNotReady", lang),
                    ErrorMessage = "SubtitleTranslationService not ready"
                };
            }

            if (currentUser != null)
            {
                var constraint = ResolveFolderAccessConstraint(currentUser, resolvedPlugin?.UserManager, resolvedPlugin?.LibraryManager, out _);
                var targetItem = episodeId > 0 ? resolvedPlugin?.LibraryManager?.GetItemById(episodeId) : null;
                if (constraint.NoAccessibleFolders ||
                    (constraint.RestrictedFolderTokens != null &&
                     (targetItem == null || !IsItemInAllowedFolders(resolvedPlugin?.LibraryManager, targetItem, constraint.RestrictedFolderTokens))))
                {
                    var denied = NativeUiLocalization.T("seriesDlg.folderDenied", lang);
                    return new SubtitleJobSnapshot
                    {
                        EpisodeId = episodeId,
                        State = "Failed",
                        Stage = denied,
                        ErrorMessage = denied
                    };
                }
            }

            var normalizedTriggeredBy = string.IsNullOrWhiteSpace(triggeredBy) ? "Manual-UI" : triggeredBy.Trim();
            if (currentUser != null && !string.IsNullOrWhiteSpace(currentUser.Name) &&
                normalizedTriggeredBy.IndexOf(currentUser.Name, StringComparison.OrdinalIgnoreCase) < 0)
            {
                normalizedTriggeredBy = $"{normalizedTriggeredBy} · {currentUser.Name}";
            }

            var snapshot = svc.StartManualEpisodeTranslation(new SubtitleJobRequest
            {
                EpisodeId = episodeId,
                SubtitlePath = subtitlePath,
                StreamIndex = streamIndex,
                SourceLanguage = sourceLang,
                TargetLanguage = targetLang,
                OutputMode = outputMode,
                UseExaSearch = useExa,
                OverwriteExisting = overwrite,
                TriggeredBy = normalizedTriggeredBy
            });

            if (snapshot != null && lang == LuminaLanguage.ZhTw)
            {
                snapshot.Stage = LuminaLocalization.ToLocaleText(snapshot.Stage, lang);
                snapshot.ErrorMessage = LuminaLocalization.ToLocaleText(snapshot.ErrorMessage, lang);
            }

            return snapshot;
        }

        public static async Task<SubtitlePreviewResult> PreviewEpisodeSubtitleAsync(
            long episodeId,
            string subtitlePath = null,
            int? streamIndex = null,
            string sourceLang = null,
            string targetLang = null,
            SubtitleOutputMode? outputMode = null,
            bool? useExa = null,
            int previewLines = 15,
            User currentUser = null,
            LuminaLanguage? language = null,
            Plugin plugin = null,
            CancellationToken ct = default)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var svc = resolvedPlugin?.SubtitleTranslationService;
            if (svc == null)
            {
                return new SubtitlePreviewResult
                {
                    Ok = false,
                    EpisodeId = episodeId,
                    Message = LuminaLocalization.T("api.subNotReady", lang)
                };
            }

            if (currentUser != null)
            {
                var constraint = ResolveFolderAccessConstraint(currentUser, resolvedPlugin?.UserManager, resolvedPlugin?.LibraryManager, out _);
                var targetItem = episodeId > 0 ? resolvedPlugin?.LibraryManager?.GetItemById(episodeId) : null;
                if (constraint.NoAccessibleFolders ||
                    (constraint.RestrictedFolderTokens != null &&
                     (targetItem == null || !IsItemInAllowedFolders(resolvedPlugin?.LibraryManager, targetItem, constraint.RestrictedFolderTokens))))
                {
                    return new SubtitlePreviewResult
                    {
                        Ok = false,
                        EpisodeId = episodeId,
                        Message = NativeUiLocalization.T("seriesDlg.folderDenied", lang)
                    };
                }
            }

            var res = await svc.PreviewEpisodeTranslationAsync(new SubtitlePreviewRequest
            {
                EpisodeId = episodeId,
                SubtitlePath = subtitlePath,
                StreamIndex = streamIndex,
                SourceLanguage = sourceLang,
                TargetLanguage = targetLang,
                OutputMode = outputMode,
                UseExaSearch = useExa,
                PreviewLineCount = previewLines
            }, ct).ConfigureAwait(false);

            if (res != null && lang == LuminaLanguage.ZhTw)
            {
                res.Message = LuminaLocalization.ToLocaleText(res.Message, lang);
            }

            return res;
        }

        public static string FormatTokenCount(long tokens, bool estimated = false)
        {
            var prefix = estimated && tokens > 0 ? "~" : string.Empty;
            if (tokens >= 1_000_000)
            {
                return $"{prefix}{(tokens / 1_000_000.0):F2}M";
            }

            if (tokens >= 1_000)
            {
                return $"{prefix}{(tokens / 1_000.0):F1}K";
            }

            return $"{prefix}{tokens}";
        }

        public static string FormatAvgDuration(long avgMs)
        {
            if (avgMs <= 0)
            {
                return "-";
            }

            var sec = avgMs / 1000.0;
            if (sec >= 60.0)
            {
                var mins = (int)(sec / 60.0);
                var rem = (int)Math.Round(sec - mins * 60.0);
                return $"{mins}m{rem:D2}s";
            }

            return $"{sec:F1}s";
        }

        public static (string RecentLine, string TotalLine, bool HasData) BuildApiUsageCardLines(
            ApiUsageSummarySnapshot snap,
            LuminaLanguage lang)
        {
            if (snap == null || (snap.TotalJobs == 0 && snap.TotalPreviewCalls == 0))
            {
                var empty = LuminaLocalization.T("dash.usageEmpty", lang);
                return (empty, empty, false);
            }

            var recentTokensText = FormatTokenCount(snap.RecentTotalTokens, snap.RecentHasEstimatedTokens);
            var recentAvgText = FormatAvgDuration(snap.RecentAvgDurationMs);
            var recentLine = LuminaLocalization.Format(
                lang,
                "dash.usageRecentLine",
                snap.RecentJobs,
                snap.RecentSucceeded,
                snap.RecentFailed,
                snap.RecentFailureRatePercent,
                recentTokensText,
                recentAvgText);
            if (snap.RecentPreviewCalls > 0)
            {
                recentLine += LuminaLocalization.Format(lang, "dash.usagePreviewSuffix", snap.RecentPreviewCalls);
            }

            var totalTokensText = FormatTokenCount(snap.TotalTokens, snap.TotalHasEstimatedTokens);
            var totalAvgText = FormatAvgDuration(snap.TotalAvgDurationMs);
            var totalLine = LuminaLocalization.Format(
                lang,
                "dash.usageTotalLine",
                snap.TotalJobs,
                snap.TotalTranslatedLines,
                totalTokensText,
                totalAvgText,
                snap.TotalFailureRatePercent);

            if (snap.TopModels != null && snap.TopModels.Count > 0)
            {
                var modelSummary = string.Join(" / ", snap.TopModels.Take(2).Select(m =>
                    $"{m.Model} ({FormatTokenCount(m.TotalTokens)}, {FormatAvgDuration(m.AvgDurationMs)})"));
                totalLine += LuminaLocalization.Format(lang, "dash.usageModelsSuffix", modelSummary);
            }

            return (recentLine, totalLine, true);
        }

        /// <summary>
        /// Searches translatable media items (Series, Movies, Episodes) by keyword for the user-menu
        /// subtitle translation page, honoring the user's Emby library access &amp; policy restrictions.
        /// When <paramref name="keyword"/> is empty, returns recently added accessible Series and Movies.
        /// </summary>
        public static List<TranslatableMediaSearchItem> SearchTranslatableMedia(
            User user,
            string keyword,
            int limit = 30,
            LuminaLanguage? language = null,
            Plugin plugin = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var lm = resolvedPlugin?.LibraryManager;
            if (lm == null)
            {
                return new List<TranslatableMediaSearchItem>();
            }

            var clampedLimit = Math.Clamp(limit <= 0 ? 30 : limit, 1, 200);
            var trimmedKeyword = (keyword ?? string.Empty).Trim();
            var hasKeyword = trimmedKeyword.Length > 0;

            var query = new InternalItemsQuery
            {
                IncludeItemTypes = hasKeyword
                    ? new[] { "Series", "Movie", "Episode" }
                    : new[] { "Series", "Movie" },
                Recursive = true,
                IsVirtualItem = false,
                Limit = clampedLimit
            };

            if (hasKeyword)
            {
                // Leave OrderBy empty so SearchHarmonyPatcher can rank matches by FTS5 BM25 relevance.
                query.SearchTerm = trimmedKeyword;
            }
            else
            {
                query.OrderBy = new[]
                {
                    (ItemSortBy.DateCreated, SortOrder.Descending),
                    (ItemSortBy.SortName, SortOrder.Ascending)
                };
            }

            var folderConstraint = ApplyUserToQuery(query, user, resolvedPlugin?.UserManager, lm);
            if (folderConstraint.NoAccessibleFolders)
            {
                return new List<TranslatableMediaSearchItem>();
            }

            BaseItem[] rawItems;
            var usedQueryItems = false;
            try
            {
                var qr = lm.QueryItems(query);
                if (qr?.Items != null)
                {
                    rawItems = qr.Items;
                    usedQueryItems = true;
                }
                else
                {
                    rawItems = lm.GetItemList(query) ?? Array.Empty<BaseItem>();
                }
            }
            catch
            {
                rawItems = lm.GetItemList(query) ?? Array.Empty<BaseItem>();
            }

            var subSvc = resolvedPlugin?.SubtitleTranslationService;
            var subSnap = subSvc?.ProgressTracker?.GetSnapshot();
            var activeEpIds = new HashSet<long>();
            var activeSeriesIds = new HashSet<long>();
            if (subSnap?.ActiveJobs != null)
            {
                foreach (var job in subSnap.ActiveJobs)
                {
                    if (job.EpisodeId > 0) activeEpIds.Add(job.EpisodeId);
                    if (job.SeriesId > 0) activeSeriesIds.Add(job.SeriesId);
                }
            }

            var cachedSeriesCounts = GetCachedSeriesSubtitleCountMap();
            var dirFileCache = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            var seenIds = new HashSet<long>();
            var results = new List<TranslatableMediaSearchItem>(Math.Min(rawItems.Length, clampedLimit));

            foreach (var item in rawItems)
            {
                if (item == null || item.InternalId <= 0 || !seenIds.Add(item.InternalId))
                {
                    continue;
                }

                if (item is not Series && item is not Movie && item is not Episode)
                {
                    continue;
                }

                if (!usedQueryItems && hasKeyword && !MatchesItemKeywordFallback(item, trimmedKeyword))
                {
                    continue;
                }

                if (folderConstraint.RestrictedFolderTokens != null &&
                    !IsItemInAllowedFolders(lm, item, folderConstraint.RestrictedFolderTokens))
                {
                    continue;
                }

                var (libId, libName) = ResolveLibraryInfo(lm, item, lang);
                var posterTag = TryGetPrimaryImageTag(item);

                if (item is Series ser)
                {
                    cachedSeriesCounts.TryGetValue(ser.InternalId, out var counts);
                    var displayTitle = ser.ProductionYear.HasValue
                        ? $"{ser.Name} ({ser.ProductionYear.Value})"
                        : (ser.Name ?? LuminaLocalization.T("dash.unknownSeries", lang));

                    results.Add(new TranslatableMediaSearchItem
                    {
                        ItemId = ser.InternalId,
                        ItemType = "Series",
                        ItemTypeLabel = LuminaLocalization.T("search.type.series", lang),
                        Name = ser.Name ?? string.Empty,
                        DisplayTitle = displayTitle,
                        SeriesId = ser.InternalId,
                        SeriesName = ser.Name ?? string.Empty,
                        ProductionYear = ser.ProductionYear,
                        LibraryId = libId,
                        LibraryName = libName,
                        PrimaryImageTag = posterTag,
                        IsSeries = true,
                        CanTranslateDirectly = false,
                        SubtitleSourceCount = counts.SourceCount,
                        SubtitleTranslatedCount = counts.TranslatedCount,
                        HasActiveSubtitleJob = activeSeriesIds.Contains(ser.InternalId)
                    });
                }
                else if (item is Episode ep)
                {
                    var sNum = ep.ParentIndexNumber ?? 1;
                    var eNum = ep.IndexNumber ?? 0;
                    var epCode = $"S{sNum:D2}E{eNum:D2}";
                    var serId = ep.SeriesId > 0 ? ep.SeriesId : (ep.Series?.InternalId ?? 0);
                    var serName = ep.SeriesName ?? ep.Series?.Name ?? LuminaLocalization.T("dash.unknownSeries", lang);
                    var (srcCount, transCount) = CountItemSubtitlesQuick(subSvc, ep, dirFileCache);

                    results.Add(new TranslatableMediaSearchItem
                    {
                        ItemId = ep.InternalId,
                        ItemType = "Episode",
                        ItemTypeLabel = LuminaLocalization.T("search.type.episode", lang),
                        Name = ep.Name ?? string.Empty,
                        DisplayTitle = $"{serName} · {epCode} {ep.Name}".Trim(),
                        SeriesId = serId,
                        SeriesName = serName,
                        EpisodeLabel = epCode,
                        SeasonNumber = sNum,
                        EpisodeNumber = eNum,
                        ProductionYear = ep.ProductionYear,
                        LibraryId = libId,
                        LibraryName = libName,
                        PrimaryImageTag = posterTag,
                        IsSeries = false,
                        CanTranslateDirectly = true,
                        SubtitleSourceCount = srcCount,
                        SubtitleTranslatedCount = transCount,
                        HasActiveSubtitleJob = activeEpIds.Contains(ep.InternalId)
                    });
                }
                else if (item is Movie movie)
                {
                    var (srcCount, transCount) = CountItemSubtitlesQuick(subSvc, movie, dirFileCache);
                    var displayTitle = movie.ProductionYear.HasValue
                        ? $"{movie.Name} ({movie.ProductionYear.Value})"
                        : (movie.Name ?? string.Empty);

                    results.Add(new TranslatableMediaSearchItem
                    {
                        ItemId = movie.InternalId,
                        ItemType = "Movie",
                        ItemTypeLabel = LuminaLocalization.T("search.type.movie", lang),
                        Name = movie.Name ?? string.Empty,
                        DisplayTitle = displayTitle,
                        ProductionYear = movie.ProductionYear,
                        LibraryId = libId,
                        LibraryName = libName,
                        PrimaryImageTag = posterTag,
                        IsSeries = false,
                        CanTranslateDirectly = true,
                        SubtitleSourceCount = srcCount,
                        SubtitleTranslatedCount = transCount,
                        HasActiveSubtitleJob = activeEpIds.Contains(movie.InternalId)
                    });
                }

                if (results.Count >= clampedLimit)
                {
                    break;
                }
            }

            return results;
        }

        public static SubtitleJobSnapshot GetSubtitleJob(
            string jobId,
            LuminaLanguage? language = null,
            Plugin plugin = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var snap = resolvedPlugin?.SubtitleTranslationService?.ProgressTracker?.GetJob(jobId)
                       ?? new SubtitleJobSnapshot { JobId = jobId ?? string.Empty, State = "NotFound" };

            if (lang == LuminaLanguage.ZhTw)
            {
                snap.Stage = LuminaLocalization.ToLocaleText(snap.Stage, lang);
                snap.ErrorMessage = LuminaLocalization.ToLocaleText(snap.ErrorMessage, lang);
            }

            return snap;
        }

        public static List<SubtitleJobSnapshot> GetActiveSubtitleJobs(
            long? seriesId = null,
            long? episodeId = null,
            LuminaLanguage? language = null,
            Plugin plugin = null,
            User user = null)
        {
            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            var tracker = resolvedPlugin?.SubtitleTranslationService?.ProgressTracker;
            if (tracker == null)
            {
                return new List<SubtitleJobSnapshot>();
            }

            List<SubtitleJobSnapshot> jobs;
            if (episodeId.HasValue && episodeId.Value > 0)
            {
                jobs = tracker.GetActiveJobsForEpisode(episodeId.Value);
            }
            else
            {
                var snap = tracker.GetSnapshot();
                jobs = snap?.ActiveJobs ?? new List<SubtitleJobSnapshot>();
                if (seriesId.HasValue && seriesId.Value > 0)
                {
                    jobs = jobs.Where(j => j.SeriesId == seriesId.Value).ToList();
                }
            }

            if (user != null)
            {
                jobs = FilterJobsForUser(jobs, user, resolvedPlugin);
            }

            LocalizeJobsInPlace(jobs, lang);
            return jobs;
        }

        public static bool CanUserAccessItem(User user, BaseItem item, Plugin plugin = null)
        {
            if (user == null)
            {
                return item != null;
            }

            if (item == null)
            {
                return false;
            }

            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lm = resolvedPlugin?.LibraryManager;
            var constraint = ResolveFolderAccessConstraint(user, resolvedPlugin?.UserManager, lm, out _);
            if (constraint.NoAccessibleFolders)
            {
                return false;
            }

            if (constraint.RestrictedFolderTokens != null &&
                !IsItemInAllowedFolders(lm, item, constraint.RestrictedFolderTokens))
            {
                return false;
            }

            return true;
        }

        public static bool CanUserAccessItemId(User user, long itemId, Plugin plugin = null)
        {
            if (itemId <= 0)
            {
                return false;
            }

            if (user == null)
            {
                return true;
            }

            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lm = resolvedPlugin?.LibraryManager;
            var constraint = ResolveFolderAccessConstraint(user, resolvedPlugin?.UserManager, lm, out _);
            if (constraint.NoAccessibleFolders)
            {
                return false;
            }

            if (constraint.RestrictedFolderTokens == null)
            {
                return true;
            }

            var item = lm?.GetItemById(itemId);
            return item != null && IsItemInAllowedFolders(lm, item, constraint.RestrictedFolderTokens);
        }

        public static bool CanUserAccessSeries(User user, long seriesId, Plugin plugin = null)
        {
            if (seriesId <= 0)
            {
                return false;
            }

            if (user == null)
            {
                return true;
            }

            var resolvedPlugin = plugin ?? Plugin.Instance;
            var lm = resolvedPlugin?.LibraryManager;
            var constraint = ResolveFolderAccessConstraint(user, resolvedPlugin?.UserManager, lm, out _);
            if (constraint.NoAccessibleFolders)
            {
                return false;
            }

            if (constraint.RestrictedFolderTokens == null)
            {
                return true;
            }

            if (lm == null)
            {
                return false;
            }

            var seriesItem = lm.GetItemById(seriesId);
            if (seriesItem != null)
            {
                return IsItemInAllowedFolders(lm, seriesItem, constraint.RestrictedFolderTokens);
            }

            var query = new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Episode" },
                AncestorIds = new[] { seriesId },
                Recursive = true,
                IsVirtualItem = false,
                Limit = 1
            };
            ApplyUserToQuery(query, user, resolvedPlugin?.UserManager, lm);
            var eps = lm.QueryItems(query)?.Items ?? lm.GetItemList(query) ?? Array.Empty<BaseItem>();
            return eps.Length > 0 && eps.Any(ep => IsItemInAllowedFolders(lm, ep, constraint.RestrictedFolderTokens));
        }

        public static User ResolveUser(string userId, Plugin plugin = null)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            var um = (plugin ?? Plugin.Instance)?.UserManager;
            if (um == null)
            {
                return null;
            }

            var trimmed = userId.Trim();
            try
            {
                if (Guid.TryParse(trimmed, out var guid))
                {
                    var byGuid = um.GetUserById(guid);
                    if (byGuid != null) return byGuid;
                }

                if (long.TryParse(trimmed, out var internalId) && internalId > 0)
                {
                    var byInternal = um.GetUserById(internalId);
                    if (byInternal != null) return byInternal;
                }

                var byStr = um.GetUserById(trimmed);
                if (byStr != null) return byStr;

                return um.GetUserByName(trimmed);
            }
            catch
            {
                return null;
            }
        }

        public static User ResolveUserFromDto(UserDto userDto, Plugin plugin = null)
        {
            if (userDto == null)
            {
                return null;
            }

            return ResolveUser(userDto.Id, plugin)
                   ?? (!string.IsNullOrWhiteSpace(userDto.Name) ? ResolveUser(userDto.Name, plugin) : null);
        }

        public static bool CanUserTranslateSubtitles(User user, Plugin plugin = null)
        {
            if (user == null)
            {
                return false;
            }

            var resolvedPlugin = plugin ?? Plugin.Instance;
            var cfg = resolvedPlugin?.ConfigStore?.Current ?? new PluginConfiguration();
            return SubtitlePermissionHelper.CanUserTranslateSubtitles(user, cfg, resolvedPlugin?.UserManager);
        }

        public static bool CanUserDtoTranslateSubtitles(UserDto userDto, Plugin plugin = null)
        {
            var domainUser = ResolveUserFromDto(userDto, plugin);
            return CanUserTranslateSubtitles(domainUser, plugin);
        }

        public static SubtitleOutputMode? ParseOutputMode(string raw)
        {
            if (!string.IsNullOrWhiteSpace(raw) &&
                Enum.TryParse<SubtitleOutputMode>(raw.Trim(), true, out var parsed))
            {
                return parsed;
            }

            return null;
        }

        private readonly struct CacheAcquireResult
        {
            public List<CachedLibraryBucket> Buckets { get; init; }
            public bool IsStale { get; init; }
            public bool IsWarming { get; init; }
            public DateTimeOffset? BuiltAt { get; init; }
        }

        private static CacheAcquireResult AcquireLibraryBuckets(Plugin plugin, bool forceRefresh, bool allowBlockingBuild)
        {
            List<CachedLibraryBucket> existing;
            DateTimeOffset builtAt;
            lock (OverviewCacheLock)
            {
                existing = _cachedLibraries;
                builtAt = _cacheBuiltAt;
            }

            var isFresh = existing != null && (DateTimeOffset.UtcNow - builtAt) < OverviewCacheTtl;
            if (!forceRefresh && isFresh)
            {
                return new CacheAcquireResult
                {
                    Buckets = existing,
                    IsStale = false,
                    IsWarming = IsOverviewCacheWarming,
                    BuiltAt = builtAt == DateTimeOffset.MinValue ? null : builtAt
                };
            }

            // Stale-while-revalidate: return existing snapshot immediately (<2ms) and refresh asynchronously!
            if (!forceRefresh && existing != null)
            {
                WarmDashboardCacheInBackground(plugin);
                return new CacheAcquireResult
                {
                    Buckets = existing,
                    IsStale = true,
                    IsWarming = true,
                    BuiltAt = builtAt == DateTimeOffset.MinValue ? null : builtAt
                };
            }

            if (!allowBlockingBuild)
            {
                if (forceRefresh)
                {
                    InvalidateDashboardCache();
                }

                WarmDashboardCacheInBackground(plugin);
                return new CacheAcquireResult
                {
                    Buckets = existing,
                    IsStale = existing != null,
                    IsWarming = true,
                    BuiltAt = builtAt == DateTimeOffset.MinValue ? null : builtAt
                };
            }

            long startGen;
            long startClearGen;
            lock (OverviewCacheLock)
            {
                startGen = _cacheGeneration;
                startClearGen = _clearGeneration;
            }

            var built = TryBuildLibraryBucketsSnapshot(plugin);
            if (built != null)
            {
                var now = DateTimeOffset.UtcNow;
                var invalidatedMidFlight = false;
                var clearedMidFlight = false;
                lock (OverviewCacheLock)
                {
                    clearedMidFlight = _clearGeneration != startClearGen;
                    invalidatedMidFlight = _cacheGeneration != startGen;
                    if (!clearedMidFlight)
                    {
                        _cachedLibraries = built;
                        _cacheBuiltAt = invalidatedMidFlight ? DateTimeOffset.MinValue : now;
                    }
                }

                if (!clearedMidFlight && invalidatedMidFlight)
                {
                    WarmDashboardCacheInBackground(plugin);
                }

                return new CacheAcquireResult
                {
                    Buckets = built,
                    IsStale = invalidatedMidFlight || clearedMidFlight,
                    IsWarming = IsOverviewCacheWarming,
                    BuiltAt = (!clearedMidFlight && !invalidatedMidFlight) ? now : null
                };
            }

            return new CacheAcquireResult
            {
                Buckets = existing,
                IsStale = existing != null,
                IsWarming = IsOverviewCacheWarming,
                BuiltAt = builtAt == DateTimeOffset.MinValue ? null : builtAt
            };
        }

        private static List<CachedLibraryBucket> TryBuildLibraryBucketsSnapshot(Plugin plugin)
        {
            var lm = plugin?.LibraryManager;
            var repo = plugin?.ItemRepository;
            var subSvc = plugin?.SubtitleTranslationService;
            if (lm == null || repo == null)
            {
                return null;
            }

            var result = new List<CachedLibraryBucket>();
            var analyzedIds = plugin?.IntroDetectionEngine?.CacheRepository?.GetAllAnalyzedEpisodeIds()
                              ?? new HashSet<long>();

            // 1. Fetch Series ONCE to resolve CollectionFolders & PrimaryImageTag per series (NOT per episode!)
            var seriesItems = lm.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Series" },
                Recursive = true,
                IsVirtualItem = false
            }) ?? Array.Empty<BaseItem>();

            var seriesMeta = new Dictionary<long, (string Name, string LibId, string LibName, bool IsDefaultLib, string PosterTag)>(seriesItems.Length);
            foreach (var s in seriesItems)
            {
                if (s == null || s.InternalId <= 0) continue;
                var (libId, libName, isDefaultLib) = ResolveRawLibraryInfo(lm, s);
                var tag = TryGetPrimaryImageTag(s);
                seriesMeta[s.InternalId] = (s.Name ?? "未知剧集", libId, libName, isDefaultLib, tag);
            }

            // 2. Fetch Episodes ONCE and group by SeriesId
            var episodes = lm.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Episode" },
                Recursive = true,
                IsVirtualItem = false
            }) ?? Array.Empty<BaseItem>();

            var libMap = new Dictionary<string, CachedLibraryBucket>(StringComparer.OrdinalIgnoreCase);
            var seriesAggMap = new Dictionary<long, SeriesAgg>();

            foreach (var raw in episodes)
            {
                if (raw is not Episode ep) continue;

                var serId = ep.SeriesId > 0 ? ep.SeriesId : ep.InternalId;
                if (!seriesAggMap.TryGetValue(serId, out var agg))
                {
                    string serName, libId, libName, posterTag;
                    bool isDefaultLib;
                    if (seriesMeta.TryGetValue(serId, out var meta))
                    {
                        serName = meta.Name;
                        libId = meta.LibId;
                        libName = meta.LibName;
                        isDefaultLib = meta.IsDefaultLib;
                        posterTag = meta.PosterTag;
                    }
                    else
                    {
                        (libId, libName, isDefaultLib) = ResolveRawLibraryInfo(lm, ep);
                        serName = ep.SeriesName ?? ep.Series?.Name ?? "未知剧集";
                        posterTag = GetSeriesPrimaryImageTag(lm, serId);
                    }

                    agg = new SeriesAgg
                    {
                        SeriesId = serId,
                        SeriesName = serName,
                        LibraryId = libId,
                        LibraryName = libName,
                        IsDefaultLibrary = isDefaultLib,
                        PrimaryImageTag = posterTag
                    };
                    seriesAggMap[serId] = agg;

                    if (!libMap.TryGetValue(libId, out var bucket))
                    {
                        bucket = new CachedLibraryBucket
                        {
                            LibraryId = libId,
                            LibraryName = libName,
                            IsDefaultLibrary = isDefaultLib
                        };
                        libMap[libId] = bucket;
                    }

                    bucket.Series.Add(agg);
                }

                agg.Episodes.Add(ep);
                agg.TotalEpisodes++;

                var chapters = repo.GetChapters(ep) ?? new List<ChapterInfo>();
                var hasIntro = chapters.Any(c => c.MarkerType == MarkerType.IntroStart) &&
                               chapters.Any(c => c.MarkerType == MarkerType.IntroEnd);
                var hasOutro = chapters.Any(c => c.MarkerType == MarkerType.CreditsStart);
                var isAnalyzed = analyzedIds.Contains(ep.InternalId) || hasIntro || hasOutro;

                if (isAnalyzed) agg.AnalyzedEpisodes++;
                if (hasIntro) agg.IntroCount++;
                if (hasOutro) agg.OutroCount++;
            }

            // 3. Single-pass subtitle counting with directory-level file cache (1 FS read per season folder!)
            var dirFileCache = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var bucket in libMap.Values.OrderBy(b => b.LibraryName, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var sa in bucket.Series)
                {
                    if (subSvc != null)
                    {
                        var (extCnt, embCnt, transCnt) = subSvc.CountEpisodeListSubtitlesFast(sa.Episodes, dirFileCache);
                        sa.ExternalSubtitleCount = extCnt;
                        sa.EmbeddedSubtitleCount = embCnt;
                        sa.TranslatedSubtitleCount = transCnt;
                    }

                    // Release episode references from long-lived cache
                    sa.Episodes.Clear();
                }

                bucket.TotalEpisodes = bucket.Series.Sum(x => x.TotalEpisodes);
                bucket.AnalyzedEpisodes = bucket.Series.Sum(x => x.AnalyzedEpisodes);
                bucket.IntroCount = bucket.Series.Sum(x => x.IntroCount);
                bucket.OutroCount = bucket.Series.Sum(x => x.OutroCount);
                bucket.ExternalSubtitleCount = bucket.Series.Sum(x => x.ExternalSubtitleCount);
                bucket.EmbeddedSubtitleCount = bucket.Series.Sum(x => x.EmbeddedSubtitleCount);
                bucket.TranslatedSubtitlesCount = bucket.Series.Sum(x => x.TranslatedSubtitleCount);
                result.Add(bucket);
            }

            return result;
        }

        private static DashboardSummarySnapshot BuildSummarySnapshot(
            OverallProgressSnapshot introSnap,
            SubtitleOverallSnapshot subSnap,
            SearchIndexStats searchStats,
            PluginConfiguration cfg,
            LuminaLanguage lang)
        {
            var autoSeriesCount = CountAutoSubtitleSeries(cfg);
            var sizeKb = searchStats.DatabaseSizeBytes / 1024.0;
            var timeStr = searchStats.LastIndexedAt.HasValue
                ? searchStats.LastIndexedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                : LuminaLocalization.T("dash.notBuilt", lang);

            return new DashboardSummarySnapshot
            {
                IntroRunning = introSnap.IsRunning,
                IntroPercent = introSnap.Percent,
                IntroState = introSnap.State,
                IntroRawStatusMessage = LuminaLocalization.ToLocaleText(introSnap.StatusMessage, lang),
                IntroStatusText = BuildIntroSummaryLine(introSnap, cfg, lang),
                IntroActiveWorkers = introSnap.ActiveWorkers,
                IntroMaxConcurrency = introSnap.MaxConcurrency > 0 ? introSnap.MaxConcurrency : cfg.MaxConcurrency,
                IntroCompletedEpisodes = introSnap.CompletedEpisodes,
                IntroTotalEpisodes = introSnap.TotalEpisodes,
                IntroDetectedIntros = introSnap.DetectedIntros,
                IntroDetectedOutros = introSnap.DetectedOutros,
                SubtitleRunning = subSnap.IsRunning,
                SubtitlePercent = subSnap.Percent,
                SubtitleStatusText = BuildSubtitleSummaryLine(subSnap, cfg, lang),
                SubtitleActiveCount = subSnap.ActiveCount,
                SubtitleRunningCount = subSnap.RunningCount,
                SubtitleQueuedCount = subSnap.QueuedCount,
                SubtitleCompletedCount = subSnap.CompletedCount,
                SubtitleFailedCount = subSnap.FailedCount,
                SubtitleAutoCount = autoSeriesCount,
                SubtitleFeatureEnabled = cfg.EnableSubtitleTranslation,
                SearchIndexing = searchStats.IsIndexing,
                SearchStats = searchStats,
                SearchStatusText = searchStats.IsIndexing
                    ? LuminaLocalization.T("dash.indexing", lang)
                    : LuminaLocalization.Format(lang, "dash.searchStatsLine", searchStats.TotalItems, searchStats.SeriesCount, searchStats.EpisodeCount, searchStats.MovieCount, sizeKb, timeStr),
                SearchCompactStatusText = searchStats.IsIndexing
                    ? LuminaLocalization.T("dash.indexing", lang)
                    : LuminaLocalization.Format(lang, "dash.searchStatsCompact", searchStats.TotalItems, searchStats.SeriesCount, searchStats.EpisodeCount)
            };
        }

        private static List<DashboardActiveTaskInfo> BuildActiveTaskInfos(
            ILibraryManager lm,
            OverallProgressSnapshot introSnap,
            SubtitleOverallSnapshot subSnap,
            LuminaLanguage lang)
        {
            var items = new List<DashboardActiveTaskInfo>();

            if (introSnap.IsRunning)
            {
                var seriesPctMap = new Dictionary<long, int>();
                foreach (var s in introSnap.Series)
                {
                    seriesPctMap[s.SeriesId] = s.Percent;
                }

                if (introSnap.ActiveItems.Count > 0)
                {
                    foreach (var w in introSnap.ActiveItems)
                    {
                        var serId = introSnap.Series.FirstOrDefault(s =>
                            string.Equals(s.SeriesName, w.SeriesName, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(s.LibraryName, w.LibraryName, StringComparison.OrdinalIgnoreCase))?.SeriesId ?? 0;

                        items.Add(new DashboardActiveTaskInfo
                        {
                            TaskType = "IntroSkip",
                            TaskTypeLabel = LuminaLocalization.T("tab.intro", lang),
                            State = "Running",
                            SeriesId = serId,
                            SeriesName = w.SeriesName,
                            LibraryName = w.LibraryName,
                            PosterTag = GetSeriesPrimaryImageTag(lm, serId),
                            EpisodeLabel = w.EpisodeLabel,
                            Stage = LuminaLocalization.ToLocaleText(w.Action, lang),
                            Percent = serId > 0 && seriesPctMap.TryGetValue(serId, out var sp) ? sp : introSnap.Percent,
                            ElapsedSeconds = Math.Max(0, (int)(DateTimeOffset.UtcNow - w.StartedAt).TotalSeconds)
                        });
                    }
                }
                else
                {
                    var runningSer = introSnap.Series.FirstOrDefault(s => s.State == DetectionState.Running);
                    items.Add(new DashboardActiveTaskInfo
                    {
                        TaskType = "IntroSkip",
                        TaskTypeLabel = LuminaLocalization.T("tab.intro", lang),
                        State = "Running",
                        SeriesId = runningSer?.SeriesId ?? 0,
                        SeriesName = runningSer?.SeriesName ?? LuminaLocalization.ToLocaleText(introSnap.CurrentSeriesSummary, lang),
                        LibraryName = runningSer?.LibraryName ?? string.Empty,
                        PosterTag = runningSer != null ? GetSeriesPrimaryImageTag(lm, runningSer.SeriesId) : string.Empty,
                        EpisodeLabel = runningSer != null ? $"{runningSer.CompletedEpisodes}/{runningSer.TotalEpisodes} 集" : string.Empty,
                        Stage = LuminaLocalization.ToLocaleText(runningSer?.CurrentStep ?? introSnap.StatusMessage, lang),
                        Percent = runningSer?.Percent ?? introSnap.Percent,
                        ElapsedSeconds = introSnap.StartedAt.HasValue
                            ? Math.Max(0, (int)(DateTimeOffset.UtcNow - introSnap.StartedAt.Value).TotalSeconds)
                            : 0
                    });
                }
            }

            foreach (var job in subSnap.ActiveJobs)
            {
                items.Add(new DashboardActiveTaskInfo
                {
                    JobId = job.JobId,
                    TaskType = "Subtitle",
                    TaskTypeLabel = LuminaLocalization.T("tab.subtitle", lang),
                    State = job.State,
                    SeriesId = job.SeriesId,
                    EpisodeId = job.EpisodeId,
                    SeriesName = job.SeriesName,
                    LibraryName = job.LibraryName,
                    PosterTag = GetSeriesPrimaryImageTag(lm, job.SeriesId),
                    EpisodeLabel = job.EpisodeLabel,
                    SourceFile = job.SourceFile,
                    Stage = LuminaLocalization.ToLocaleText(job.Stage, lang),
                    Percent = job.Percent,
                    CompletedBatches = job.CompletedBatches,
                    TotalBatches = job.TotalBatches,
                    TranslatedLines = job.TranslatedLines,
                    TotalLines = job.TotalLines,
                    ElapsedSeconds = Math.Max(0, (int)(DateTimeOffset.UtcNow - job.StartedAt).TotalSeconds)
                });
            }

            return items;
        }

        private static DashboardSeriesSummary BuildSeriesSummary(
            SeriesAgg sa,
            Dictionary<long, SeriesProgressSnapshot> liveSeriesMap,
            Dictionary<long, SubtitleJobSnapshot> activeSubSeries,
            Func<long, bool> isAutoEnabled,
            LuminaLanguage lang)
        {
            var hasLiveIntro = liveSeriesMap.TryGetValue(sa.SeriesId, out var liveIntro);
            var isIntroRunning = hasLiveIntro && liveIntro.State == DetectionState.Running;
            var hasLiveSub = activeSubSeries.TryGetValue(sa.SeriesId, out var liveSub);

            var introPct = isIntroRunning
                ? liveIntro.Percent
                : ComputePercent(sa.AnalyzedEpisodes, sa.TotalEpisodes);

            var activeParts = new List<string>();
            if (isIntroRunning)
            {
                activeParts.Add($"{LuminaLocalization.T("tab.intro", lang)}: {LuminaLocalization.ToLocaleText(liveIntro.CurrentStep, lang)} ({liveIntro.Percent}%)");
            }

            if (hasLiveSub)
            {
                activeParts.Add($"{LuminaLocalization.T("tab.subtitle", lang)}: {LuminaLocalization.ToLocaleText(liveSub.Stage, lang)} ({liveSub.Percent}%)");
            }

            return new DashboardSeriesSummary
            {
                SeriesId = sa.SeriesId,
                SeriesName = sa.SeriesName,
                LibraryId = sa.LibraryId,
                LibraryName = sa.IsDefaultLibrary ? LuminaLocalization.T("dash.defaultLib", lang) : sa.LibraryName,
                PrimaryImageTag = sa.PrimaryImageTag,
                TotalEpisodes = sa.TotalEpisodes,
                AnalyzedEpisodes = sa.AnalyzedEpisodes,
                IntroCount = sa.IntroCount,
                OutroCount = sa.OutroCount,
                IntroPercent = introPct,
                SubtitleSourceCount = sa.ExternalSubtitleCount + sa.EmbeddedSubtitleCount,
                SubtitleExternalCount = sa.ExternalSubtitleCount,
                SubtitleEmbeddedCount = sa.EmbeddedSubtitleCount,
                SubtitleTranslatedCount = sa.TranslatedSubtitleCount,
                SubtitleAutoEnabled = isAutoEnabled(sa.SeriesId),
                IsActive = activeParts.Count > 0,
                IsIntroRunning = isIntroRunning,
                IsSubtitleRunning = hasLiveSub,
                ActiveText = string.Join(" · ", activeParts)
            };
        }

        private static Dictionary<long, SeriesProgressSnapshot> BuildLiveIntroSeriesMap(OverallProgressSnapshot introSnap)
        {
            var map = new Dictionary<long, SeriesProgressSnapshot>();
            if (introSnap?.Series != null)
            {
                foreach (var s in introSnap.Series)
                {
                    map[s.SeriesId] = s;
                }
            }

            return map;
        }

        private static Dictionary<long, SubtitleJobSnapshot> BuildActiveSubtitleSeriesMap(SubtitleOverallSnapshot subSnap)
        {
            var map = new Dictionary<long, SubtitleJobSnapshot>();
            if (subSnap?.ActiveJobs != null)
            {
                foreach (var j in subSnap.ActiveJobs)
                {
                    if (!map.ContainsKey(j.SeriesId))
                    {
                        map[j.SeriesId] = j;
                    }
                }
            }

            return map;
        }

        private static Func<long, bool> BuildAutoSeriesLookup(Plugin plugin, PluginConfiguration cfg)
        {
            var subSvc = plugin?.SubtitleTranslationService;
            if (subSvc == null)
            {
                return _ => false;
            }

            if (plugin?.ConfigStore != null)
            {
                var set = new HashSet<string>(
                    (cfg?.AutoSubtitleSeriesIds ?? string.Empty)
                        .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => s.Trim())
                        .Where(s => s.Length > 0),
                    StringComparer.OrdinalIgnoreCase);

                return sid => sid > 0 && set.Contains(sid.ToString());
            }

            return sid => subSvc.IsSeriesAutoEnabled(sid);
        }

        private static Dictionary<long, (int SourceCount, int TranslatedCount)> GetCachedSeriesSubtitleCountMap()
        {
            List<CachedLibraryBucket> buckets;
            lock (OverviewCacheLock)
            {
                buckets = _cachedLibraries;
            }

            var map = new Dictionary<long, (int SourceCount, int TranslatedCount)>();
            if (buckets == null)
            {
                return map;
            }

            foreach (var b in buckets)
            {
                foreach (var s in b.Series)
                {
                    map[s.SeriesId] = (s.ExternalSubtitleCount + s.EmbeddedSubtitleCount, s.TranslatedSubtitleCount);
                }
            }

            return map;
        }

        private static (int SourceCount, int TranslatedCount) CountItemSubtitlesQuick(
            SubtitleTranslationService subSvc,
            BaseItem item,
            Dictionary<string, string[]> dirFileCache)
        {
            if (subSvc == null || item == null)
            {
                return (0, 0);
            }

            try
            {
                var tracks = subSvc.ListEpisodeSubtitlesInternal(item, dirFileCache);
                var src = 0;
                var trans = 0;
                foreach (var t in tracks)
                {
                    if (t.IsTranslatedByLumina) trans++;
                    else src++;
                }

                return (src, trans);
            }
            catch
            {
                return (0, 0);
            }
        }

        private readonly struct FolderAccessConstraint
        {
            public bool NoAccessibleFolders { get; init; }
            public HashSet<string> RestrictedFolderTokens { get; init; }
        }

        private static List<SubtitleJobSnapshot> FilterJobsForUser(
            List<SubtitleJobSnapshot> jobs,
            User user,
            Plugin resolvedPlugin)
        {
            if (jobs == null || jobs.Count == 0 || user == null)
            {
                return jobs ?? new List<SubtitleJobSnapshot>();
            }

            var lm = resolvedPlugin?.LibraryManager;
            var constraint = ResolveFolderAccessConstraint(user, resolvedPlugin?.UserManager, lm, out _);
            if (constraint.NoAccessibleFolders)
            {
                return new List<SubtitleJobSnapshot>();
            }

            if (constraint.RestrictedFolderTokens == null)
            {
                return jobs;
            }

            var filtered = new List<SubtitleJobSnapshot>(jobs.Count);
            foreach (var job in jobs)
            {
                if (job == null)
                {
                    continue;
                }

                BaseItem item = null;
                if (lm != null)
                {
                    if (job.EpisodeId > 0)
                    {
                        try { item = lm.GetItemById(job.EpisodeId); } catch { }
                    }

                    if (item == null && job.SeriesId > 0)
                    {
                        try { item = lm.GetItemById(job.SeriesId); } catch { }
                    }
                }

                if (item != null)
                {
                    if (IsItemInAllowedFolders(lm, item, constraint.RestrictedFolderTokens))
                    {
                        filtered.Add(job);
                    }

                    continue;
                }

                if (!string.IsNullOrWhiteSpace(job.LibraryName) &&
                    constraint.RestrictedFolderTokens.Contains(job.LibraryName.Trim()))
                {
                    filtered.Add(job);
                }
            }

            return filtered;
        }

        private static FolderAccessConstraint ResolveFolderAccessConstraint(
            User user,
            IUserManager userManager,
            ILibraryManager libraryManager,
            out long[] topParentIds)
        {
            topParentIds = null;
            if (user == null)
            {
                return default;
            }

            var policy = TryGetUserPolicy(user, userManager);
            if (policy == null || policy.EnableAllFolders)
            {
                return default;
            }

            var allowedTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var parentIdList = new List<long>();

            if (policy.EnabledFolders != null)
            {
                foreach (var token in policy.EnabledFolders)
                {
                    AddNormalizedFolderToken(allowedTokens, token);
                }
            }

            if (libraryManager != null)
            {
                try
                {
                    var userFolders = libraryManager.GetVirtualFolders(user, false, CancellationToken.None);
                    if (userFolders != null)
                    {
                        foreach (var vf in userFolders)
                        {
                            if (vf == null) continue;
                            AddNormalizedFolderToken(allowedTokens, vf.Guid);
                            AddNormalizedFolderToken(allowedTokens, vf.ItemId);
                            AddNormalizedFolderToken(allowedTokens, vf.Id);
                            if (!string.IsNullOrWhiteSpace(vf.Name))
                            {
                                allowedTokens.Add(vf.Name.Trim());
                            }

                            if (long.TryParse(vf.ItemId, out var parsedItemId) && parsedItemId > 0)
                            {
                                parentIdList.Add(parsedItemId);
                            }
                            else if (long.TryParse(vf.Id, out var parsedId) && parsedId > 0)
                            {
                                parentIdList.Add(parsedId);
                            }
                        }
                    }
                }
                catch
                {
                    // ignore virtual folder lookup error and rely on query.User + EnabledFolders
                }
            }

            if (parentIdList.Count > 0)
            {
                topParentIds = parentIdList.Distinct().ToArray();
            }

            if (allowedTokens.Count == 0)
            {
                return new FolderAccessConstraint { NoAccessibleFolders = true };
            }

            return new FolderAccessConstraint
            {
                NoAccessibleFolders = false,
                RestrictedFolderTokens = allowedTokens
            };
        }

        private static MediaBrowser.Model.Users.UserPolicy TryGetUserPolicy(User user, IUserManager userManager)
        {
            if (user == null)
            {
                return null;
            }

            try
            {
                return userManager?.GetUserPolicy(user) ?? user.Policy;
            }
            catch
            {
                try { return user.Policy; } catch { return null; }
            }
        }

        private static FolderAccessConstraint ApplyUserToQuery(
            InternalItemsQuery query,
            User user,
            IUserManager userManager,
            ILibraryManager libraryManager = null)
        {
            if (query == null || user == null)
            {
                return default;
            }

            var policy = TryGetUserPolicy(user, userManager);
            if (policy != null)
            {
                query.MaxParentalRating = policy.MaxParentalRating;
                if (policy.MaxParentalRating.HasValue && policy.BlockUnratedItems != null)
                {
                    query.BlockUnratedItems = policy.BlockUnratedItems
                        .Where(i => (int)i != 9)
                        .ToArray();
                }

                if (policy.IsTagBlockingModeInclusive)
                {
                    if (policy.BlockedTags != null)
                    {
                        query.IncludeInheritedTags = policy.BlockedTags;
                    }

                    query.AllowTagOrRating = policy.AllowTagOrRating;
                }
                else if (policy.BlockedTags != null)
                {
                    query.ExcludeInheritedTags = policy.BlockedTags;
                }
            }

            query.User = user;

            var constraint = ResolveFolderAccessConstraint(user, userManager, libraryManager, out var topParentIds);
            if (topParentIds != null && topParentIds.Length > 0)
            {
                query.TopParentIds = topParentIds;
            }

            return constraint;
        }

        private static void AddNormalizedFolderToken(HashSet<string> tokens, string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return;
            }

            var trimmed = raw.Trim();
            tokens.Add(trimmed);
            if (Guid.TryParse(trimmed, out var guid))
            {
                tokens.Add(guid.ToString("N"));
                tokens.Add(guid.ToString("D"));
            }
        }

        private static bool IsItemInAllowedFolders(
            ILibraryManager lm,
            BaseItem item,
            HashSet<string> allowedFolderTokens)
        {
            if (lm == null || item == null || allowedFolderTokens == null || allowedFolderTokens.Count == 0)
            {
                return true;
            }

            try
            {
                var cols = lm.GetCollectionFolders(item);
                if (cols == null || cols.Length == 0)
                {
                    return true;
                }

                foreach (var folder in cols)
                {
                    if (folder == null) continue;
                    if (folder.Id != Guid.Empty &&
                        (allowedFolderTokens.Contains(folder.Id.ToString("N")) ||
                         allowedFolderTokens.Contains(folder.Id.ToString("D"))))
                    {
                        return true;
                    }

                    if (folder.InternalId > 0 && allowedFolderTokens.Contains(folder.InternalId.ToString()))
                    {
                        return true;
                    }

                    if (!string.IsNullOrWhiteSpace(folder.Name) && allowedFolderTokens.Contains(folder.Name.Trim()))
                    {
                        return true;
                    }
                }

                return false;
            }
            catch
            {
                return true;
            }
        }

        private static bool MatchesLibraryFilter(CachedLibraryBucket bucket, string libraryFilter, LuminaLanguage lang)
        {
            if (string.IsNullOrWhiteSpace(libraryFilter) ||
                string.Equals(libraryFilter, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return string.Equals(bucket.LibraryId, libraryFilter, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(bucket.LibraryName, libraryFilter, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(FormatCachedLibraryName(bucket, lang), libraryFilter, StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesSeriesKeyword(
            SeriesAgg sa,
            CachedLibraryBucket bucket,
            string keyword,
            LuminaLanguage lang)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return true;
            }

            var haystack = $"{sa.SeriesName} {FormatCachedLibraryName(bucket, lang)}";
            return MatchesKeywordText(haystack, keyword);
        }

        private static bool MatchesItemKeywordFallback(BaseItem item, string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword) || item == null)
            {
                return true;
            }

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.Name)) parts.Add(item.Name);
            if (!string.IsNullOrWhiteSpace(item.OriginalTitle)) parts.Add(item.OriginalTitle);
            if (item is Episode ep)
            {
                if (!string.IsNullOrWhiteSpace(ep.SeriesName)) parts.Add(ep.SeriesName);
                parts.Add($"S{(ep.ParentIndexNumber ?? 1):D2}E{(ep.IndexNumber ?? 0):D2}");
            }

            return MatchesKeywordText(string.Join(" ", parts), keyword);
        }

        private static bool MatchesKeywordText(string haystack, string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(haystack))
            {
                return false;
            }

            var tokens = keyword.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                return true;
            }

            string simplifiedHaystack = null;
            foreach (var token in tokens)
            {
                if (haystack.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                simplifiedHaystack ??= ToSimplifiedSafe(haystack);
                var simplifiedToken = ToSimplifiedSafe(token);
                if (simplifiedHaystack.IndexOf(simplifiedToken, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static string ToSimplifiedSafe(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            try
            {
                return WordsHelper.ToSimplifiedChinese(text);
            }
            catch
            {
                return text;
            }
        }

        private static EpisodeSubtitleTrackDetail ToTrackDetail(ExternalSubtitleTrackInfo tr, LuminaLanguage lang)
        {
            var originLabel = tr.IsExternal
                ? LuminaLocalization.T("sub.origin.external", lang)
                : LuminaLocalization.T("sub.origin.embedded", lang);
            var langLabel = !string.IsNullOrWhiteSpace(tr.LanguageDisplayName)
                ? tr.LanguageDisplayName
                : tr.Language;
            var titlePart = !string.IsNullOrWhiteSpace(tr.Title) ? $" - {tr.Title}" : string.Empty;
            var suffix = tr.IsExternal ? $" · {tr.FileName}" : $" · #{tr.StreamIndex}";
            var optionLabel = $"[{originLabel} {tr.Format}] {langLabel} ({tr.Language}){titlePart}{suffix}";

            return new EpisodeSubtitleTrackDetail
            {
                Path = tr.Path,
                FileName = tr.FileName,
                Format = tr.Format,
                Codec = tr.Codec,
                Language = tr.Language,
                LanguageDisplayName = tr.LanguageDisplayName,
                Title = tr.Title,
                DisplayName = tr.DisplayName,
                OptionLabel = optionLabel,
                IsExternal = tr.IsExternal,
                OriginLabel = originLabel,
                StreamIndex = tr.StreamIndex,
                IsTranslatedByLumina = tr.IsTranslatedByLumina,
                FileSizeBytes = tr.FileSizeBytes
            };
        }

        private static void LocalizeTracksInPlace(List<ExternalSubtitleTrackInfo> tracks, LuminaLanguage lang)
        {
            if (tracks == null || lang != LuminaLanguage.ZhTw)
            {
                return;
            }

            foreach (var tr in tracks)
            {
                tr.LanguageDisplayName = LuminaLocalization.ToLocaleText(tr.LanguageDisplayName, lang);
                tr.DisplayName = LuminaLocalization.ToLocaleText(tr.DisplayName, lang);
            }
        }

        private static void LocalizeJobsInPlace(List<SubtitleJobSnapshot> jobs, LuminaLanguage lang)
        {
            if (jobs == null || lang != LuminaLanguage.ZhTw)
            {
                return;
            }

            foreach (var job in jobs)
            {
                job.Stage = LuminaLocalization.ToLocaleText(job.Stage, lang);
                job.ErrorMessage = LuminaLocalization.ToLocaleText(job.ErrorMessage, lang);
            }
        }

        private static (string LibraryId, string LibraryName, bool IsDefault) ResolveRawLibraryInfo(
            ILibraryManager lm,
            BaseItem item)
        {
            if (lm != null && item != null)
            {
                try
                {
                    var cols = lm.GetCollectionFolders(item);
                    if (cols != null && cols.Length > 0 && cols[0] != null)
                    {
                        return (cols[0].InternalId.ToString(), cols[0].Name ?? "默认媒体库", false);
                    }
                }
                catch
                {
                    // fallback below
                }
            }

            return ("default", "默认媒体库", true);
        }

        private static (string LibraryId, string LibraryName) ResolveLibraryInfo(
            ILibraryManager lm,
            BaseItem item,
            LuminaLanguage lang)
        {
            var (libId, libName, isDefault) = ResolveRawLibraryInfo(lm, item);
            return (libId, isDefault ? LuminaLocalization.T("dash.defaultLib", lang) : libName);
        }

        private static string FormatCachedLibraryName(CachedLibraryBucket bucket, LuminaLanguage lang)
        {
            return bucket.IsDefaultLibrary
                ? LuminaLocalization.T("dash.defaultLib", lang)
                : bucket.LibraryName;
        }

        private static string TryGetPrimaryImageTag(BaseItem item)
        {
            if (item == null) return string.Empty;
            try
            {
                var img = item.GetImageInfo(ImageType.Primary, 0);
                return img != null ? img.DateModified.Ticks.ToString() : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string GetSeriesPrimaryImageTag(ILibraryManager lm, long seriesId)
        {
            if (lm == null || seriesId <= 0) return string.Empty;
            try
            {
                return TryGetPrimaryImageTag(lm.GetItemById(seriesId));
            }
            catch
            {
                return string.Empty;
            }
        }

        private static int CountAutoSubtitleSeries(PluginConfiguration cfg)
        {
            return (cfg?.AutoSubtitleSeriesIds ?? string.Empty)
                .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                .Count(s => !string.IsNullOrWhiteSpace(s));
        }

        private static string BuildIntroSummaryLine(OverallProgressSnapshot introSnap, PluginConfiguration cfg, LuminaLanguage lang)
        {
            var introMsg = LuminaLocalization.ToLocaleText(introSnap.StatusMessage, lang);
            return introSnap.IsRunning
                ? $"{introMsg} · {introSnap.CompletedEpisodes}/{introSnap.TotalEpisodes} 集 ({introSnap.Percent}%)"
                : LuminaLocalization.Format(lang, "dash.introIdleTakeover", introMsg, cfg.MaxConcurrency);
        }

        private static string BuildSubtitleSummaryLine(SubtitleOverallSnapshot subSnap, PluginConfiguration cfg, LuminaLanguage lang)
        {
            if (subSnap.IsRunning)
            {
                return LuminaLocalization.ToLocaleText(subSnap.StatusMessage, lang);
            }

            return LuminaLocalization.Format(
                lang,
                "dash.subReadyLine",
                cfg.SubtitleApiProvider,
                cfg.SubtitleModelName,
                cfg.EnableAutoSubtitleTranslate ? LuminaLocalization.T("dash.subModeAuto", lang) : LuminaLocalization.T("dash.subModeManual", lang));
        }

        private static bool IsSeriesActive(
            long seriesId,
            Dictionary<long, SeriesProgressSnapshot> liveIntro,
            Dictionary<long, SubtitleJobSnapshot> liveSub)
        {
            return (liveIntro.TryGetValue(seriesId, out var li) && li.State == DetectionState.Running) ||
                   liveSub.ContainsKey(seriesId);
        }

        private static int ComputePercent(int part, int total)
        {
            return total > 0 ? (int)Math.Clamp(part * 100.0 / total, 0, 100) : 0;
        }

        private static string FormatTicks(long ticks)
        {
            var ts = TimeSpan.FromTicks(Math.Max(0, ticks));
            return ts.TotalHours >= 1 ? ts.ToString(@"hh\:mm\:ss") : ts.ToString(@"mm\:ss");
        }

        private static void RaiseOverviewCacheUpdated()
        {
            var handlers = OverviewCacheUpdated;
            if (handlers == null)
            {
                return;
            }

            foreach (EventHandler handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(null, EventArgs.Empty);
                }
                catch
                {
                    // isolate subscriber exceptions
                }
            }
        }

        private sealed class CachedLibraryBucket
        {
            public string LibraryId { get; init; } = string.Empty;
            public string LibraryName { get; init; } = string.Empty;
            public bool IsDefaultLibrary { get; init; }
            public int TotalEpisodes { get; set; }
            public int AnalyzedEpisodes { get; set; }
            public int IntroCount { get; set; }
            public int OutroCount { get; set; }
            public int ExternalSubtitleCount { get; set; }
            public int EmbeddedSubtitleCount { get; set; }
            public int TranslatedSubtitlesCount { get; set; }
            public List<SeriesAgg> Series { get; } = new();
        }

        private sealed class SeriesAgg
        {
            public long SeriesId { get; init; }
            public string SeriesName { get; init; } = string.Empty;
            public string LibraryId { get; init; } = string.Empty;
            public string LibraryName { get; init; } = string.Empty;
            public bool IsDefaultLibrary { get; init; }
            public string PrimaryImageTag { get; init; } = string.Empty;
            public int TotalEpisodes { get; set; }
            public int AnalyzedEpisodes { get; set; }
            public int IntroCount { get; set; }
            public int OutroCount { get; set; }
            public int ExternalSubtitleCount { get; set; }
            public int EmbeddedSubtitleCount { get; set; }
            public int TranslatedSubtitleCount { get; set; }
            public List<BaseItem> Episodes { get; } = new();
        }
    }
}
