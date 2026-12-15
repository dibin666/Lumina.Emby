using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Services;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.IntroSkip;
using Lumina.Emby.Search;
using Lumina.Emby.Subtitle;

namespace Lumina.Emby.Api
{
    [Route("/LuminaEmby/Web/client.js", "GET", Summary = "Serve Lumina.Emby injected web client script")]
    [Unauthenticated]
    public sealed class GetWebClientScriptRequest : IReturn<object>
    {
        public string V { get; set; }
    }

    [Route("/LuminaEmby/Status", "GET", Summary = "Get Lumina.Emby overall status")]
    public sealed class GetLuminaStatusRequest : IReturn<LuminaStatusResponse>
    {
    }

    [Route("/LuminaEmby/Overview", "GET", Summary = "Get paginated per-library dashboard data")]
    public sealed class GetDashboardRequest : IReturn<DashboardApiResponse>
    {
        public int PageSize { get; set; } = 6;
        public string LibraryPages { get; set; }
        public bool ForceRefresh { get; set; }
    }

    [Route("/LuminaEmby/ActiveTasks", "GET", Summary = "Get live active processing tasks for dashboard")]
    public sealed class GetDashboardActiveRequest : IReturn<DashboardActiveResponse>
    {
    }

    [Route("/LuminaEmby/Series/{SeriesId}/Episodes", "GET", Summary = "Get episode details for a series")]
    public sealed class GetSeriesEpisodesRequest : IReturn<SeriesEpisodesResponse>
    {
        [ApiMember(Name = "SeriesId", ParameterType = "path", IsRequired = true)]
        public long SeriesId { get; set; }
    }

    [Route("/LuminaEmby/Logs", "GET", Summary = "Query historical processing logs")]
    public sealed class GetLogsRequest : IReturn<LogPageResult>
    {
        public string Category { get; set; }
        public string Result { get; set; }
        public string Search { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 15;
    }

    [Route("/LuminaEmby/Logs/Clear", "POST", Summary = "Clear historical processing logs")]
    public sealed class ClearLogsRequest : IReturn<ActionAckResponse>
    {
    }

    [Route("/LuminaEmby/Search/Rebuild", "POST", Summary = "Trigger full Chinese search index rebuild")]
    public sealed class RebuildSearchRequest : IReturn<ActionAckResponse>
    {
    }

    [Route("/LuminaEmby/Intro/Start", "POST", Summary = "Start multi-threaded intro/outro detection")]
    public sealed class StartIntroDetectionRequest : IReturn<ActionAckResponse>
    {
    }

    [Route("/LuminaEmby/Intro/Stop", "POST", Summary = "Stop active intro/outro detection")]
    public sealed class StopIntroDetectionRequest : IReturn<ActionAckResponse>
    {
    }

    [Route("/LuminaEmby/Subtitles/Permissions", "GET", Summary = "Get current user's subtitle translation entry permission")]
    [Authenticated]
    public sealed class GetSubtitlePermissionsRequest : IReturn<SubtitlePermissionResponse>
    {
    }

    [Route("/LuminaEmby/Subtitles/Episode/{EpisodeId}", "GET", Summary = "List external text subtitles for an episode")]
    [Authenticated]
    public sealed class GetEpisodeSubtitlesRequest : IReturn<EpisodeSubtitlesResponse>
    {
        [ApiMember(Name = "EpisodeId", ParameterType = "path", IsRequired = true)]
        public long EpisodeId { get; set; }
    }

    [Route("/LuminaEmby/Subtitles/Translate", "POST", Summary = "Manually translate an episode external or embedded subtitle")]
    [Authenticated]
    public sealed class TranslateEpisodeSubtitleRequest : IReturn<SubtitleJobSnapshot>
    {
        public long EpisodeId { get; set; }
        public string SubtitlePath { get; set; }
        public int? StreamIndex { get; set; }
        public string SourceLanguage { get; set; }
        public string TargetLanguage { get; set; }
        public string OutputMode { get; set; }
        public bool? UseExaSearch { get; set; }
        public bool? OverwriteExisting { get; set; }
        public string TriggeredBy { get; set; }
    }

    [Route("/LuminaEmby/Subtitles/TranslateSeries", "POST", Summary = "Manually translate all external or embedded subtitles in a series")]
    [Authenticated]
    public sealed class TranslateSeriesSubtitleRequest : IReturn<TranslateSeriesResponse>
    {
        public long SeriesId { get; set; }
        public string SourceLanguage { get; set; }
        public string TargetLanguage { get; set; }
        public string OutputMode { get; set; }
        public bool? UseExaSearch { get; set; }
        public bool? OverwriteExisting { get; set; }
    }

    [Route("/LuminaEmby/Subtitles/AutoScan", "POST", Summary = "Trigger automatic subtitle translation scan")]
    [Authenticated]
    public sealed class RunAutoSubtitleScanRequest : IReturn<ActionAckResponse>
    {
    }

    [Route("/LuminaEmby/Subtitles/ToggleAutoSeries", "POST", Summary = "Enable or disable automatic subtitle translation for a series")]
    [Authenticated]
    public sealed class ToggleAutoSeriesRequest : IReturn<ToggleAutoSeriesResponse>
    {
        public long SeriesId { get; set; }
        public bool Enabled { get; set; }
    }

    [Route("/LuminaEmby/Subtitles/Job/{JobId}", "GET", Summary = "Get subtitle translation job status")]
    [Authenticated]
    public sealed class GetSubtitleJobRequest : IReturn<SubtitleJobSnapshot>
    {
        [ApiMember(Name = "JobId", ParameterType = "path", IsRequired = true)]
        public string JobId { get; set; }
    }

    [Route("/LuminaEmby/Subtitles/TestApi", "POST", Summary = "Test configured LLM subtitle translation API")]
    [Authenticated]
    public sealed class TestSubtitleApiRequest : IReturn<ActionAckResponse>
    {
        public string SubtitleApiProvider { get; set; }
        public string SubtitleApiBaseUrl { get; set; }
        public string SubtitleApiKey { get; set; }
        public string SubtitleModelName { get; set; }
        public string SubtitleReasoningEffort { get; set; }
        public int? SubtitleThinkingBudgetTokens { get; set; }
        public int? SubtitleTimeoutSeconds { get; set; }
    }

    [Route("/LuminaEmby/Subtitles/TestExa", "POST", Summary = "Test configured Exa search API")]
    [Authenticated]
    public sealed class TestExaApiRequest : IReturn<ActionAckResponse>
    {
        public string ExaApiBaseUrl { get; set; }
        public string ExaApiKey { get; set; }
        public int? ExaMaxResults { get; set; }
    }

    [Route("/LuminaEmby/Config", "GET", Summary = "Get current Lumina.Emby configuration")]
    [Authenticated]
    public sealed class GetLuminaConfigRequest : IReturn<PluginConfiguration>
    {
    }

    [Route("/LuminaEmby/Config", "POST", Summary = "Update Lumina.Emby configuration")]
    [Authenticated]
    public sealed class UpdateLuminaConfigRequest : IReturn<PluginConfiguration>
    {
        public bool? EnableSubtitleTranslation { get; set; }
        public string SubtitleApiProvider { get; set; }
        public string SubtitleApiBaseUrl { get; set; }
        public string SubtitleApiKey { get; set; }
        public string SubtitleModelName { get; set; }
        public string SubtitleReasoningEffort { get; set; }
        public int? SubtitleThinkingBudgetTokens { get; set; }
        public int? SubtitleBatchSize { get; set; }
        public int? SubtitleTimeoutSeconds { get; set; }
        public string SubtitleTargetLanguage { get; set; }
        public string SubtitleOutputMode { get; set; }
        public string SubtitleCustomPrompt { get; set; }
        public bool? EnableExaSearch { get; set; }
        public string ExaApiBaseUrl { get; set; }
        public string ExaApiKey { get; set; }
        public int? ExaMaxResults { get; set; }
        public bool? EnableAutoSubtitleTranslate { get; set; }
        public string AutoSubtitleScope { get; set; }
        public string AutoSubtitleSeriesIds { get; set; }
        public string AutoSubtitleLibraryIds { get; set; }
        public bool? OverwriteExistingTranslatedSubtitles { get; set; }
        public string SubtitleSourcePreference { get; set; }
        public string PreferredSourceLanguages { get; set; }
        public string SubtitleAllowedUserIds { get; set; }
        public string SubtitleDeniedUserIds { get; set; }
        public int? DashboardSeriesPageSize { get; set; }
    }

    public sealed class SubtitlePermissionResponse
    {
        public string UserId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public bool IsAdministrator { get; set; }
        public bool CanTranslateSubtitles { get; set; }
    }

    public sealed class ActionAckResponse
    {
        public bool Accepted { get; set; }
        public string Message { get; set; }
    }

    public sealed class ToggleAutoSeriesResponse
    {
        public long SeriesId { get; set; }
        public bool Enabled { get; set; }
    }

    public sealed class TranslateSeriesResponse
    {
        public int QueuedCount { get; set; }
        public List<SubtitleJobSnapshot> Jobs { get; set; } = new();
    }

    public sealed class EpisodeSubtitlesResponse
    {
        public long EpisodeId { get; set; }
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public string EpisodeLabel { get; set; } = string.Empty;
        public string DefaultTargetLanguage { get; set; } = "zh-CN";
        public string DefaultOutputMode { get; set; } = nameof(SubtitleOutputMode.BilingualTranslatedTop);
        public bool DefaultUseExa { get; set; }
        public bool DefaultOverwrite { get; set; }
        public List<ExternalSubtitleTrackInfo> Tracks { get; set; } = new();
        public List<SubtitleJobSnapshot> ActiveJobs { get; set; } = new();
    }

    public sealed class LuminaStatusResponse
    {
        public SearchIndexStats Search { get; set; }
        public OverallProgressSnapshot Detection { get; set; }
        public SubtitleOverallSnapshot Subtitle { get; set; }
    }

    public sealed class DashboardSummaryDto
    {
        public string IntroStatusText { get; set; } = string.Empty;
        public bool IntroRunning { get; set; }
        public int IntroPercent { get; set; }
        public string SubtitleStatusText { get; set; } = string.Empty;
        public bool SubtitleRunning { get; set; }
        public int SubtitlePercent { get; set; }
        public int SubtitleAutoCount { get; set; }
        public string SearchStatusText { get; set; } = string.Empty;
        public bool SearchIndexing { get; set; }
    }

    public sealed class DashboardSeriesCardDto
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
        public string ActiveText { get; set; } = string.Empty;
    }

    public sealed class DashboardLibrarySectionDto
    {
        public string LibraryId { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public int TotalSeries { get; set; }
        public int TotalEpisodes { get; set; }
        public int AnalyzedEpisodes { get; set; }
        public int IntroCount { get; set; }
        public int OutroCount { get; set; }
        public int TranslatedSubtitlesCount { get; set; }
        public int Percent { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
        public List<DashboardSeriesCardDto> Series { get; set; } = new();
    }

    public sealed class DashboardApiResponse
    {
        public DashboardSummaryDto Summary { get; set; } = new();
        public List<DashboardLibrarySectionDto> Libraries { get; set; } = new();
    }

    public sealed class DashboardActiveItemDto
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

    public sealed class DashboardActiveResponse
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
        public List<DashboardActiveItemDto> Items { get; set; } = new();
    }

    public sealed class SeriesEpisodeRowDto
    {
        public long EpisodeId { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public string Label { get; set; } = string.Empty;
        public string MarkerText { get; set; } = string.Empty;
        public bool IsAnalyzed { get; set; }
        public List<ExternalSubtitleTrackInfo> ExternalSubtitles { get; set; } = new();
        public int TranslatedCount { get; set; }
    }

    public sealed class SeriesEpisodesResponse
    {
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public bool SubtitleAutoEnabled { get; set; }
        public List<SeriesEpisodeRowDto> Episodes { get; set; } = new();
    }

    public sealed class LuminaEmbyApiService : IService, IRequiresRequest
    {
        private readonly IHttpResultFactory _resultFactory;
        private readonly ISessionContext _sessionContext;
        private readonly IAuthorizationContext _authorizationContext;
        private readonly IUserManager _userManager;
        private static readonly byte[] CachedClientJsBytes = LoadClientJsBytes();
        private static readonly object OverviewCacheLock = new();
        private static List<CachedLibraryBucket> _cachedLibraries;
        private static DateTimeOffset _cacheBuiltAt = DateTimeOffset.MinValue;
        private static int _cacheRefreshInFlight;
        private static readonly TimeSpan OverviewCacheTtl = TimeSpan.FromSeconds(60);

        public static void InvalidateDashboardCache()
        {
            lock (OverviewCacheLock)
            {
                _cacheBuiltAt = DateTimeOffset.MinValue;
            }
        }

        public static void WarmDashboardCacheInBackground()
        {
            if (Interlocked.CompareExchange(ref _cacheRefreshInFlight, 1, 0) != 0)
            {
                return;
            }

            _ = Task.Run(() =>
            {
                try
                {
                    var built = BuildLibraryBucketsSnapshot(Plugin.Instance);
                    lock (OverviewCacheLock)
                    {
                        _cachedLibraries = built;
                        _cacheBuiltAt = DateTimeOffset.UtcNow;
                    }
                }
                catch
                {
                    // ignore background warm errors
                }
                finally
                {
                    Interlocked.Exchange(ref _cacheRefreshInFlight, 0);
                }
            });
        }

        private static List<CachedLibraryBucket> GetOrBuildLibraryBuckets(Plugin plugin, bool forceRefresh)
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
                return existing;
            }

            // Stale-while-revalidate: return existing snapshot immediately (<2ms) and refresh asynchronously!
            if (!forceRefresh && existing != null)
            {
                WarmDashboardCacheInBackground();
                return existing;
            }

            var built = BuildLibraryBucketsSnapshot(plugin);
            lock (OverviewCacheLock)
            {
                _cachedLibraries = built;
                _cacheBuiltAt = DateTimeOffset.UtcNow;
            }

            return built;
        }

        private static List<CachedLibraryBucket> BuildLibraryBucketsSnapshot(Plugin plugin)
        {
            var result = new List<CachedLibraryBucket>();
            var lm = plugin?.LibraryManager;
            var repo = plugin?.ItemRepository;
            var subSvc = plugin?.SubtitleTranslationService;
            if (lm == null || repo == null)
            {
                return result;
            }

            var analyzedIds = plugin?.IntroDetectionEngine?.CacheRepository?.GetAllAnalyzedEpisodeIds() ?? new HashSet<long>();

            // 1. Fetch Series ONCE to resolve CollectionFolders & PrimaryImageTag per series (NOT per episode!)
            var seriesItems = lm.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Series" },
                Recursive = true,
                IsVirtualItem = false
            }) ?? Array.Empty<BaseItem>();

            var seriesMeta = new Dictionary<long, (string Name, string LibId, string LibName, string PosterTag)>(seriesItems.Length);
            foreach (var s in seriesItems)
            {
                if (s == null || s.InternalId <= 0) continue;
                var cols = lm.GetCollectionFolders(s);
                var libId = cols != null && cols.Length > 0 && cols[0] != null ? cols[0].InternalId.ToString() : "default";
                var libName = cols != null && cols.Length > 0 && cols[0] != null ? cols[0].Name : "默认媒体库";
                var img = s.GetImageInfo(ImageType.Primary, 0);
                var tag = img != null ? img.DateModified.Ticks.ToString() : string.Empty;
                seriesMeta[s.InternalId] = (s.Name ?? "未知剧集", libId, libName, tag);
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
                    if (seriesMeta.TryGetValue(serId, out var meta))
                    {
                        serName = meta.Name;
                        libId = meta.LibId;
                        libName = meta.LibName;
                        posterTag = meta.PosterTag;
                    }
                    else
                    {
                        var cols = lm.GetCollectionFolders(ep);
                        libId = cols != null && cols.Length > 0 && cols[0] != null ? cols[0].InternalId.ToString() : "default";
                        libName = cols != null && cols.Length > 0 && cols[0] != null ? cols[0].Name : "默认媒体库";
                        serName = ep.SeriesName ?? ep.Series?.Name ?? "未知剧集";
                        posterTag = GetSeriesPrimaryImageTag(lm, serId);
                    }

                    agg = new SeriesAgg
                    {
                        SeriesId = serId,
                        SeriesName = serName,
                        LibraryId = libId,
                        LibraryName = libName,
                        PrimaryImageTag = posterTag
                    };
                    seriesAggMap[serId] = agg;

                    if (!libMap.TryGetValue(libId, out var bucket))
                    {
                        bucket = new CachedLibraryBucket { LibraryId = libId, LibraryName = libName };
                        libMap[libId] = bucket;
                    }

                    bucket.Series.Add(agg);
                }

                agg.Episodes.Add(ep);
                agg.TotalEpisodes++;

                var chapters = repo.GetChapters(ep) ?? new List<ChapterInfo>();
                var hasIntro = chapters.Any(c => c.MarkerType == MarkerType.IntroStart) && chapters.Any(c => c.MarkerType == MarkerType.IntroEnd);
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
                bucket.TranslatedSubtitlesCount = bucket.Series.Sum(x => x.TranslatedSubtitleCount);
                result.Add(bucket);
            }

            return result;
        }

        public IRequest Request { get; set; }

        public LuminaEmbyApiService(
            IHttpResultFactory resultFactory,
            ISessionContext sessionContext,
            IAuthorizationContext authorizationContext,
            IUserManager userManager)
        {
            _resultFactory = resultFactory;
            _sessionContext = sessionContext;
            _authorizationContext = authorizationContext;
            _userManager = userManager;
        }

        private static byte[] LoadClientJsBytes()
        {
            try
            {
                using var stream = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("Lumina.Emby.Resources.lumina-client.js");
                if (stream == null)
                {
                    return Encoding.UTF8.GetBytes("/* lumina-client.js missing */");
                }

                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                return ms.ToArray();
            }
            catch
            {
                return Encoding.UTF8.GetBytes("/* lumina-client.js error */");
            }
        }

        public object Get(GetWebClientScriptRequest request)
        {
            var headers = new Dictionary<string, string>
            {
                ["Cache-Control"] = "no-cache, must-revalidate"
            };
            return _resultFactory.GetResult(
                Request,
                new ReadOnlyMemory<byte>(CachedClientJsBytes),
                "application/javascript; charset=utf-8",
                headers);
        }

        public LuminaStatusResponse Get(GetLuminaStatusRequest request)
        {
            var plugin = Plugin.Instance;
            return new LuminaStatusResponse
            {
                Search = plugin?.SearchIndexService?.GetStats() ?? new SearchIndexStats(),
                Detection = plugin?.IntroDetectionEngine?.ProgressTracker?.GetSnapshot() ?? new OverallProgressSnapshot(),
                Subtitle = plugin?.SubtitleTranslationService?.ProgressTracker?.GetSnapshot() ?? new SubtitleOverallSnapshot()
            };
        }

        public DashboardActiveResponse Get(GetDashboardActiveRequest request)
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var plugin = Plugin.Instance;
            var cfg = plugin?.ConfigStore?.Current ?? new PluginConfiguration();
            var lm = plugin?.LibraryManager;
            var introSnap = plugin?.IntroDetectionEngine?.ProgressTracker?.GetSnapshot() ?? new OverallProgressSnapshot();
            var subSnap = plugin?.SubtitleTranslationService?.ProgressTracker?.GetSnapshot() ?? new SubtitleOverallSnapshot();

            var items = new List<DashboardActiveItemDto>();

            if (introSnap.IsRunning)
            {
                var seriesPctMap = introSnap.Series.ToDictionary(s => s.SeriesId, s => s.Percent);
                if (introSnap.ActiveItems.Count > 0)
                {
                    foreach (var w in introSnap.ActiveItems)
                    {
                        var serId = introSnap.Series.FirstOrDefault(s =>
                            string.Equals(s.SeriesName, w.SeriesName, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(s.LibraryName, w.LibraryName, StringComparison.OrdinalIgnoreCase))?.SeriesId ?? 0;

                        items.Add(new DashboardActiveItemDto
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
                    items.Add(new DashboardActiveItemDto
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
                        ElapsedSeconds = introSnap.StartedAt.HasValue ? Math.Max(0, (int)(DateTimeOffset.UtcNow - introSnap.StartedAt.Value).TotalSeconds) : 0
                    });
                }
            }

            foreach (var job in subSnap.ActiveJobs)
            {
                items.Add(new DashboardActiveItemDto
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

            var autoSeriesCount = CountAutoSubtitleSeries(cfg);

            return new DashboardActiveResponse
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

        public DashboardApiResponse Get(GetDashboardRequest request)
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var plugin = Plugin.Instance;
            var cfg = plugin?.ConfigStore?.Current ?? new PluginConfiguration();
            var pageSize = request.PageSize > 0 ? Math.Clamp(request.PageSize, 2, 2000) : Math.Clamp(cfg.DashboardSeriesPageSize, 3, 24);
            var libPages = ParseLibraryPages(request.LibraryPages);

            var introSnap = plugin?.IntroDetectionEngine?.ProgressTracker?.GetSnapshot() ?? new OverallProgressSnapshot();
            var subSnap = plugin?.SubtitleTranslationService?.ProgressTracker?.GetSnapshot() ?? new SubtitleOverallSnapshot();
            var searchStats = plugin?.SearchIndexService?.GetStats() ?? new SearchIndexStats();

            var autoSeriesCount = CountAutoSubtitleSeries(cfg);

            var resp = new DashboardApiResponse
            {
                Summary = new DashboardSummaryDto
                {
                    IntroRunning = introSnap.IsRunning,
                    IntroPercent = introSnap.Percent,
                    IntroStatusText = BuildIntroSummaryLine(introSnap, cfg, lang),
                    SubtitleRunning = subSnap.IsRunning,
                    SubtitlePercent = subSnap.Percent,
                    SubtitleAutoCount = autoSeriesCount,
                    SubtitleStatusText = BuildSubtitleSummaryLine(subSnap, cfg, lang),
                    SearchIndexing = searchStats.IsIndexing,
                    SearchStatusText = searchStats.IsIndexing
                        ? LuminaLocalization.T("dash.indexing", lang)
                        : LuminaLocalization.Format(lang, "dash.searchStatsCompact", searchStats.TotalItems, searchStats.SeriesCount, searchStats.EpisodeCount)
                }
            };

            var lm = plugin?.LibraryManager;
            var repo = plugin?.ItemRepository;
            var subSvc = plugin?.SubtitleTranslationService;
            if (lm == null || repo == null)
            {
                return resp;
            }

            var liveSeriesMap = introSnap.Series.ToDictionary(s => s.SeriesId, s => s);
            var activeSubSeries = subSnap.ActiveJobs
                .GroupBy(j => j.SeriesId)
                .ToDictionary(g => g.Key, g => g.First());

            var buckets = GetOrBuildLibraryBuckets(plugin, request.ForceRefresh);

            foreach (var bucket in buckets)
            {
                var allSeries = bucket.Series
                    .OrderBy(s => IsSeriesActive(s.SeriesId, liveSeriesMap, activeSubSeries) ? 0 : 1)
                    .ThenBy(s => s.SeriesName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var totalSeries = allSeries.Count;
                var totalPages = Math.Max(1, (int)Math.Ceiling(totalSeries / (double)pageSize));
                var requestedPage = libPages.TryGetValue(bucket.LibraryId, out var p) ? p : 1;
                var currentPage = Math.Clamp(requestedPage, 1, totalPages);

                var pageSeries = allSeries.Skip((currentPage - 1) * pageSize).Take(pageSize).ToList();
                var cards = new List<DashboardSeriesCardDto>(pageSeries.Count);

                foreach (var sa in pageSeries)
                {
                    var hasLiveIntro = liveSeriesMap.TryGetValue(sa.SeriesId, out var liveIntro);
                    var hasLiveSub = activeSubSeries.TryGetValue(sa.SeriesId, out var liveSub);

                    var introPct = hasLiveIntro && liveIntro.State == DetectionState.Running
                        ? liveIntro.Percent
                        : (sa.TotalEpisodes > 0 ? (int)Math.Clamp(sa.AnalyzedEpisodes * 100.0 / sa.TotalEpisodes, 0, 100) : 0);

                    var activeParts = new List<string>();
                    if (hasLiveIntro && liveIntro.State == DetectionState.Running)
                    {
                        activeParts.Add($"{LuminaLocalization.T("tab.intro", lang)}: {LuminaLocalization.ToLocaleText(liveIntro.CurrentStep, lang)} ({liveIntro.Percent}%)");
                    }

                    if (hasLiveSub)
                    {
                        activeParts.Add($"{LuminaLocalization.T("tab.subtitle", lang)}: {LuminaLocalization.ToLocaleText(liveSub.Stage, lang)} ({liveSub.Percent}%)");
                    }

                    cards.Add(new DashboardSeriesCardDto
                    {
                        SeriesId = sa.SeriesId,
                        SeriesName = sa.SeriesName,
                        LibraryId = sa.LibraryId,
                        LibraryName = sa.LibraryName,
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
                        SubtitleAutoEnabled = subSvc?.IsSeriesAutoEnabled(sa.SeriesId) ?? false,
                        IsActive = activeParts.Count > 0,
                        ActiveText = string.Join(" · ", activeParts)
                    });
                }

                resp.Libraries.Add(new DashboardLibrarySectionDto
                {
                    LibraryId = bucket.LibraryId,
                    LibraryName = bucket.LibraryName,
                    TotalSeries = totalSeries,
                    TotalEpisodes = bucket.TotalEpisodes,
                    AnalyzedEpisodes = bucket.AnalyzedEpisodes,
                    IntroCount = bucket.IntroCount,
                    OutroCount = bucket.OutroCount,
                    TranslatedSubtitlesCount = bucket.TranslatedSubtitlesCount,
                    Percent = bucket.TotalEpisodes > 0 ? (int)Math.Clamp(bucket.AnalyzedEpisodes * 100.0 / bucket.TotalEpisodes, 0, 100) : 0,
                    Page = currentPage,
                    PageSize = pageSize,
                    TotalPages = totalPages,
                    Series = cards
                });
            }

            return resp;
        }

        public SeriesEpisodesResponse Get(GetSeriesEpisodesRequest request)
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var plugin = Plugin.Instance;
            var lm = plugin?.LibraryManager;
            var repo = plugin?.ItemRepository;
            var subSvc = plugin?.SubtitleTranslationService;
            var analyzedIds = plugin?.IntroDetectionEngine?.CacheRepository?.GetAllAnalyzedEpisodeIds() ?? new HashSet<long>();

            var seriesItem = lm?.GetItemById(request.SeriesId);
            var resp = new SeriesEpisodesResponse
            {
                SeriesId = request.SeriesId,
                SeriesName = seriesItem?.Name ?? LuminaLocalization.T("dash.unknownSeries", lang),
                SubtitleAutoEnabled = subSvc?.IsSeriesAutoEnabled(request.SeriesId) ?? false
            };

            if (lm == null || repo == null)
            {
                return resp;
            }

            var eps = lm.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Episode" },
                AncestorIds = new[] { request.SeriesId },
                Recursive = true,
                IsVirtualItem = false
            }) ?? Array.Empty<BaseItem>();

            foreach (var ep in eps.OfType<Episode>()
                         .OrderBy(e => e.ParentIndexNumber ?? 1)
                         .ThenBy(e => e.IndexNumber ?? 0))
            {
                var chapters = repo.GetChapters(ep) ?? new List<ChapterInfo>();
                var introStart = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.IntroStart);
                var introEnd = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.IntroEnd);
                var credits = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.CreditsStart);

                var parts = new List<string>();
                if (introStart != null && introEnd != null)
                {
                    parts.Add($"{LuminaLocalization.T("dash.introTag", lang)} {Fmt(introStart.StartPositionTicks)}-{Fmt(introEnd.StartPositionTicks)}");
                }

                if (credits != null)
                {
                    parts.Add($"{LuminaLocalization.T("dash.outroTag", lang)} {Fmt(credits.StartPositionTicks)}");
                }

                var isAnalyzed = analyzedIds.Contains(ep.InternalId) || parts.Count > 0;
                var markerText = parts.Count > 0
                    ? string.Join(" | ", parts)
                    : (isAnalyzed ? LuminaLocalization.T("dash.analyzedNoMarker", lang) : LuminaLocalization.T("dash.notAnalyzed", lang));
                var tracks = subSvc?.ListEpisodeExternalSubtitles(ep.InternalId) ?? new List<ExternalSubtitleTrackInfo>();

                var sNum = ep.ParentIndexNumber ?? 1;
                var eNum = ep.IndexNumber ?? 0;
                resp.Episodes.Add(new SeriesEpisodeRowDto
                {
                    EpisodeId = ep.InternalId,
                    SeasonNumber = sNum,
                    EpisodeNumber = eNum,
                    Label = $"S{sNum:D2}E{eNum:D2} {ep.Name}",
                    MarkerText = markerText,
                    IsAnalyzed = isAnalyzed,
                    ExternalSubtitles = tracks,
                    TranslatedCount = tracks.Count(t => t.IsTranslatedByLumina)
                });
            }

            return resp;
        }

        public LogPageResult Get(GetLogsRequest request)
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var repo = Plugin.Instance?.LogRepository;
            if (repo == null)
            {
                return new LogPageResult { Page = 1, PageSize = request.PageSize, TotalPages = 1 };
            }

            var page = repo.QueryLogs(request.Category, request.Result, request.Search, request.Page, request.PageSize);
            foreach (var item in page.Items)
            {
                item.CategoryLabel = LuminaLocalization.CategoryLabel(item.Category, lang);
                item.ResultLabel = LuminaLocalization.ResultLabel(item.Result, lang);
                if (lang == LuminaLanguage.ZhTw)
                {
                    item.Content = LuminaLocalization.ToLocaleText(item.Content, lang);
                }
            }

            return page;
        }

        public ActionAckResponse Post(ClearLogsRequest request)
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            Plugin.Instance?.LogRepository?.ClearAll();
            return new ActionAckResponse { Accepted = true, Message = LuminaLocalization.T("api.logsCleared", lang) };
        }

        public ActionAckResponse Post(RebuildSearchRequest request)
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var svc = Plugin.Instance?.SearchIndexService;
            if (svc == null)
            {
                return new ActionAckResponse { Accepted = false, Message = LuminaLocalization.T("api.searchNotReady", lang) };
            }

            _ = Task.Run(() => svc.RebuildFullIndexAsync(null, CancellationToken.None));
            return new ActionAckResponse { Accepted = true, Message = LuminaLocalization.T("api.searchStarted", lang) };
        }

        public ActionAckResponse Post(StartIntroDetectionRequest request)
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var engine = Plugin.Instance?.IntroDetectionEngine;
            if (engine == null)
            {
                return new ActionAckResponse { Accepted = false, Message = LuminaLocalization.T("api.introNotReady", lang) };
            }

            engine.StartBackgroundRun();
            return new ActionAckResponse { Accepted = true, Message = LuminaLocalization.T("api.introStarted", lang) };
        }

        public ActionAckResponse Post(StopIntroDetectionRequest request)
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            Plugin.Instance?.IntroDetectionEngine?.CancelActiveRun();
            return new ActionAckResponse { Accepted = true, Message = LuminaLocalization.T("api.introStopped", lang) };
        }

        public SubtitlePermissionResponse Get(GetSubtitlePermissionsRequest request)
        {
            var cfg = Plugin.Instance?.ConfigStore?.Current ?? new PluginConfiguration();
            var user = ResolveRequestUser();
            if (user == null)
            {
                return new SubtitlePermissionResponse
                {
                    CanTranslateSubtitles = false
                };
            }

            var isAdmin = SubtitlePermissionHelper.IsAdministrator(user, _userManager);
            var canTranslate = SubtitlePermissionHelper.CanUserTranslateSubtitles(user, cfg, _userManager);
            return new SubtitlePermissionResponse
            {
                UserId = SubtitlePermissionHelper.NormalizeUserId(user),
                UserName = user.Name ?? string.Empty,
                IsAdministrator = isAdmin,
                CanTranslateSubtitles = canTranslate
            };
        }

        public EpisodeSubtitlesResponse Get(GetEpisodeSubtitlesRequest request)
        {
            EnsureSubtitleTranslationPermission();
            var plugin = Plugin.Instance;
            var cfg = plugin?.ConfigStore?.Current ?? new PluginConfiguration();
            var item = plugin?.LibraryManager?.GetItemById(request.EpisodeId);
            var ep = item as Episode;

            var label = ep != null
                ? $"S{(ep.ParentIndexNumber ?? 1):D2}E{(ep.IndexNumber ?? 0):D2} {ep.Name}"
                : (item?.Name ?? $"Item #{request.EpisodeId}");

            var lang = LuminaLocalization.ResolveLanguage(Request);
            var tracks = plugin?.SubtitleTranslationService?.ListEpisodeExternalSubtitles(request.EpisodeId)
                         ?? new List<ExternalSubtitleTrackInfo>();
            if (lang == LuminaLanguage.ZhTw)
            {
                foreach (var tr in tracks)
                {
                    tr.LanguageDisplayName = LuminaLocalization.ToLocaleText(tr.LanguageDisplayName, lang);
                    tr.DisplayName = LuminaLocalization.ToLocaleText(tr.DisplayName, lang);
                }
            }

            var activeJobs = plugin?.SubtitleTranslationService?.ProgressTracker?.GetActiveJobsForEpisode(request.EpisodeId)
                             ?? new List<SubtitleJobSnapshot>();
            if (lang == LuminaLanguage.ZhTw)
            {
                foreach (var job in activeJobs)
                {
                    job.Stage = LuminaLocalization.ToLocaleText(job.Stage, lang);
                    job.ErrorMessage = LuminaLocalization.ToLocaleText(job.ErrorMessage, lang);
                }
            }

            return new EpisodeSubtitlesResponse
            {
                EpisodeId = request.EpisodeId,
                SeriesId = ep?.SeriesId ?? 0,
                SeriesName = ep?.SeriesName ?? ep?.Series?.Name ?? item?.Name ?? string.Empty,
                EpisodeLabel = label,
                DefaultTargetLanguage = cfg.SubtitleTargetLanguage,
                DefaultOutputMode = cfg.SubtitleOutputMode.ToString(),
                DefaultUseExa = cfg.EnableExaSearch,
                DefaultOverwrite = cfg.OverwriteExistingTranslatedSubtitles,
                Tracks = tracks,
                ActiveJobs = activeJobs
            };
        }

        public SubtitleJobSnapshot Post(TranslateEpisodeSubtitleRequest request)
        {
            var currentUser = EnsureSubtitleTranslationPermission();
            var svc = Plugin.Instance?.SubtitleTranslationService;
            if (svc == null)
            {
                return new SubtitleJobSnapshot
                {
                    State = "Failed",
                    ErrorMessage = "SubtitleTranslationService not ready"
                };
            }

            SubtitleOutputMode? mode = null;
            if (!string.IsNullOrWhiteSpace(request.OutputMode) &&
                Enum.TryParse<SubtitleOutputMode>(request.OutputMode, true, out var parsedMode))
            {
                mode = parsedMode;
            }

            var triggeredBy = string.IsNullOrWhiteSpace(request.TriggeredBy) ? "Manual-Api" : request.TriggeredBy;
            if (currentUser != null && !string.IsNullOrWhiteSpace(currentUser.Name) &&
                triggeredBy.IndexOf(currentUser.Name, StringComparison.OrdinalIgnoreCase) < 0)
            {
                triggeredBy = $"{triggeredBy} · {currentUser.Name}";
            }

            return svc.StartManualEpisodeTranslation(new SubtitleJobRequest
            {
                EpisodeId = request.EpisodeId,
                SubtitlePath = request.SubtitlePath,
                StreamIndex = request.StreamIndex,
                SourceLanguage = request.SourceLanguage,
                TargetLanguage = request.TargetLanguage,
                OutputMode = mode,
                UseExaSearch = request.UseExaSearch,
                OverwriteExisting = request.OverwriteExisting,
                TriggeredBy = triggeredBy
            });
        }

        public TranslateSeriesResponse Post(TranslateSeriesSubtitleRequest request)
        {
            EnsureAdminPermission();
            var svc = Plugin.Instance?.SubtitleTranslationService;
            if (svc == null)
            {
                return new TranslateSeriesResponse();
            }

            SubtitleOutputMode? mode = null;
            if (!string.IsNullOrWhiteSpace(request.OutputMode) &&
                Enum.TryParse<SubtitleOutputMode>(request.OutputMode, true, out var parsedMode))
            {
                mode = parsedMode;
            }

            var jobs = svc.StartManualSeriesTranslation(
                request.SeriesId,
                request.TargetLanguage,
                mode,
                request.UseExaSearch,
                request.OverwriteExisting,
                request.SourceLanguage);

            return new TranslateSeriesResponse
            {
                QueuedCount = jobs.Count,
                Jobs = jobs
            };
        }

        public ActionAckResponse Post(RunAutoSubtitleScanRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var svc = Plugin.Instance?.SubtitleTranslationService;
            if (svc == null)
            {
                return new ActionAckResponse { Accepted = false, Message = LuminaLocalization.T("api.subNotReady", lang) };
            }

            svc.StartAutoScanBackground();
            return new ActionAckResponse { Accepted = true, Message = LuminaLocalization.T("api.subAutoStarted", lang) };
        }

        public ToggleAutoSeriesResponse Post(ToggleAutoSeriesRequest request)
        {
            EnsureAdminPermission();
            var svc = Plugin.Instance?.SubtitleTranslationService;
            svc?.SetSeriesAutoEnabled(request.SeriesId, request.Enabled);
            return new ToggleAutoSeriesResponse
            {
                SeriesId = request.SeriesId,
                Enabled = svc?.IsSeriesAutoEnabled(request.SeriesId) ?? request.Enabled
            };
        }

        public SubtitleJobSnapshot Get(GetSubtitleJobRequest request)
        {
            EnsureSubtitleTranslationPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var snap = Plugin.Instance?.SubtitleTranslationService?.ProgressTracker?.GetJob(request.JobId)
                       ?? new SubtitleJobSnapshot { JobId = request.JobId, State = "NotFound" };
            if (lang == LuminaLanguage.ZhTw)
            {
                snap.Stage = LuminaLocalization.ToLocaleText(snap.Stage, lang);
                snap.ErrorMessage = LuminaLocalization.ToLocaleText(snap.ErrorMessage, lang);
            }

            return snap;
        }

        public ActionAckResponse Post(TestSubtitleApiRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var svc = Plugin.Instance?.SubtitleTranslationService;
            if (svc == null)
            {
                return new ActionAckResponse { Accepted = false, Message = LuminaLocalization.T("api.subNotReady", lang) };
            }

            var cfg = Plugin.Instance?.ConfigStore?.CloneCurrent() ?? new PluginConfiguration();
            if (request != null)
            {
                if (!string.IsNullOrWhiteSpace(request.SubtitleApiProvider) &&
                    Enum.TryParse<SubtitleApiProvider>(request.SubtitleApiProvider, true, out var prov))
                {
                    cfg.SubtitleApiProvider = prov;
                }

                if (!string.IsNullOrWhiteSpace(request.SubtitleApiBaseUrl))
                {
                    cfg.SubtitleApiBaseUrl = request.SubtitleApiBaseUrl.Trim();
                }

                if (!string.IsNullOrWhiteSpace(request.SubtitleApiKey))
                {
                    cfg.SubtitleApiKey = request.SubtitleApiKey.Trim();
                }

                if (!string.IsNullOrWhiteSpace(request.SubtitleModelName))
                {
                    cfg.SubtitleModelName = request.SubtitleModelName.Trim();
                }

                if (!string.IsNullOrWhiteSpace(request.SubtitleReasoningEffort) &&
                    Enum.TryParse<ReasoningEffortLevel>(request.SubtitleReasoningEffort, true, out var eff))
                {
                    cfg.SubtitleReasoningEffort = eff;
                }

                if (request.SubtitleThinkingBudgetTokens.HasValue)
                {
                    cfg.SubtitleThinkingBudgetTokens = Math.Clamp(request.SubtitleThinkingBudgetTokens.Value, 0, 65536);
                }

                if (request.SubtitleTimeoutSeconds.HasValue)
                {
                    cfg.SubtitleTimeoutSeconds = Math.Clamp(request.SubtitleTimeoutSeconds.Value, 15, 600);
                }
            }

            var (ok, msg) = svc.TestLlmApiAsync(cfg, CancellationToken.None).GetAwaiter().GetResult();
            return new ActionAckResponse { Accepted = ok, Message = LuminaLocalization.ToLocaleText(msg, lang) };
        }

        public ActionAckResponse Post(TestExaApiRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var svc = Plugin.Instance?.SubtitleTranslationService;
            if (svc == null)
            {
                return new ActionAckResponse { Accepted = false, Message = LuminaLocalization.T("api.subNotReady", lang) };
            }

            var cfg = Plugin.Instance?.ConfigStore?.CloneCurrent() ?? new PluginConfiguration();
            if (request != null)
            {
                if (!string.IsNullOrWhiteSpace(request.ExaApiBaseUrl))
                {
                    cfg.ExaApiBaseUrl = request.ExaApiBaseUrl.Trim();
                }

                if (!string.IsNullOrWhiteSpace(request.ExaApiKey))
                {
                    cfg.ExaApiKey = request.ExaApiKey.Trim();
                }

                if (request.ExaMaxResults.HasValue)
                {
                    cfg.ExaMaxResults = Math.Clamp(request.ExaMaxResults.Value, 1, 10);
                }
            }

            var (ok, msg) = svc.TestExaApiAsync(cfg, CancellationToken.None).GetAwaiter().GetResult();
            return new ActionAckResponse { Accepted = ok, Message = LuminaLocalization.ToLocaleText(msg, lang) };
        }

        public PluginConfiguration Get(GetLuminaConfigRequest request)
        {
            EnsureAdminPermission();
            return Plugin.Instance?.ConfigStore?.CloneCurrent() ?? new PluginConfiguration();
        }

        public PluginConfiguration Post(UpdateLuminaConfigRequest request)
        {
            EnsureAdminPermission();
            var store = Plugin.Instance?.ConfigStore;
            if (store == null)
            {
                return new PluginConfiguration();
            }

            store.Update(cfg =>
            {
                if (request.EnableSubtitleTranslation.HasValue) cfg.EnableSubtitleTranslation = request.EnableSubtitleTranslation.Value;
                if (!string.IsNullOrWhiteSpace(request.SubtitleApiProvider) && Enum.TryParse<SubtitleApiProvider>(request.SubtitleApiProvider, true, out var prov)) cfg.SubtitleApiProvider = prov;
                if (request.SubtitleApiBaseUrl != null) cfg.SubtitleApiBaseUrl = request.SubtitleApiBaseUrl.Trim();
                if (request.SubtitleApiKey != null) cfg.SubtitleApiKey = request.SubtitleApiKey.Trim();
                if (request.SubtitleModelName != null) cfg.SubtitleModelName = request.SubtitleModelName.Trim();
                if (!string.IsNullOrWhiteSpace(request.SubtitleReasoningEffort) && Enum.TryParse<ReasoningEffortLevel>(request.SubtitleReasoningEffort, true, out var eff)) cfg.SubtitleReasoningEffort = eff;
                if (request.SubtitleThinkingBudgetTokens.HasValue) cfg.SubtitleThinkingBudgetTokens = request.SubtitleThinkingBudgetTokens.Value;
                if (request.SubtitleBatchSize.HasValue) cfg.SubtitleBatchSize = request.SubtitleBatchSize.Value;
                if (request.SubtitleTimeoutSeconds.HasValue) cfg.SubtitleTimeoutSeconds = request.SubtitleTimeoutSeconds.Value;
                if (request.SubtitleTargetLanguage != null) cfg.SubtitleTargetLanguage = request.SubtitleTargetLanguage.Trim();
                if (!string.IsNullOrWhiteSpace(request.SubtitleOutputMode) && Enum.TryParse<SubtitleOutputMode>(request.SubtitleOutputMode, true, out var mode)) cfg.SubtitleOutputMode = mode;
                if (request.SubtitleCustomPrompt != null) cfg.SubtitleCustomPrompt = request.SubtitleCustomPrompt;
                if (request.EnableExaSearch.HasValue) cfg.EnableExaSearch = request.EnableExaSearch.Value;
                if (request.ExaApiBaseUrl != null) cfg.ExaApiBaseUrl = request.ExaApiBaseUrl.Trim();
                if (request.ExaApiKey != null) cfg.ExaApiKey = request.ExaApiKey.Trim();
                if (request.ExaMaxResults.HasValue) cfg.ExaMaxResults = request.ExaMaxResults.Value;
                if (request.EnableAutoSubtitleTranslate.HasValue) cfg.EnableAutoSubtitleTranslate = request.EnableAutoSubtitleTranslate.Value;
                if (!string.IsNullOrWhiteSpace(request.AutoSubtitleScope) && Enum.TryParse<AutoSubtitleScope>(request.AutoSubtitleScope, true, out var scope)) cfg.AutoSubtitleScope = scope;
                if (request.AutoSubtitleSeriesIds != null) cfg.AutoSubtitleSeriesIds = request.AutoSubtitleSeriesIds;
                if (request.AutoSubtitleLibraryIds != null) cfg.AutoSubtitleLibraryIds = request.AutoSubtitleLibraryIds;
                if (request.OverwriteExistingTranslatedSubtitles.HasValue) cfg.OverwriteExistingTranslatedSubtitles = request.OverwriteExistingTranslatedSubtitles.Value;
                if (!string.IsNullOrWhiteSpace(request.SubtitleSourcePreference) && Enum.TryParse<SubtitleSourcePreference>(request.SubtitleSourcePreference, true, out var srcPref)) cfg.SubtitleSourcePreference = srcPref;
                if (request.PreferredSourceLanguages != null) cfg.PreferredSourceLanguages = request.PreferredSourceLanguages.Trim();
                if (request.SubtitleAllowedUserIds != null) cfg.SubtitleAllowedUserIds = request.SubtitleAllowedUserIds.Trim();
                if (request.SubtitleDeniedUserIds != null) cfg.SubtitleDeniedUserIds = request.SubtitleDeniedUserIds.Trim();
                if (request.DashboardSeriesPageSize.HasValue) cfg.DashboardSeriesPageSize = request.DashboardSeriesPageSize.Value;
            });

            return store.CloneCurrent();
        }

        private User ResolveRequestUser()
        {
            try
            {
                var user = _sessionContext?.GetUser(Request);
                if (user != null)
                {
                    return user;
                }
            }
            catch
            {
                // fallback below
            }

            try
            {
                var auth = _authorizationContext?.GetAuthorizationInfo(Request);
                if (auth?.User != null)
                {
                    return auth.User;
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private bool IsAdminApiKeyRequest()
        {
            try
            {
                var auth = _authorizationContext?.GetAuthorizationInfo(Request);
                if (auth != null && auth.User == null && !string.IsNullOrEmpty(auth.Token))
                {
                    return auth.TokenRoles == null ||
                           auth.TokenRoles.Length == 0 ||
                           auth.TokenRoles.Any(r => string.Equals(r, "Admin", StringComparison.OrdinalIgnoreCase));
                }
            }
            catch
            {
                // ignore
            }

            return false;
        }

        private User EnsureSubtitleTranslationPermission()
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var cfg = Plugin.Instance?.ConfigStore?.Current ?? new PluginConfiguration();
            var user = ResolveRequestUser();

            if (user != null)
            {
                if (!SubtitlePermissionHelper.CanUserTranslateSubtitles(user, cfg, _userManager))
                {
                    var msg = LuminaLocalization.T("api.subPermDenied", lang);
                    throw new SecurityException(msg, msg, SecurityExceptionType.UserRestrictedFromFeature);
                }

                return user;
            }

            if (IsAdminApiKeyRequest())
            {
                return null;
            }

            var deniedMsg = LuminaLocalization.T("api.subPermDenied", lang);
            throw new SecurityException(deniedMsg, deniedMsg, SecurityExceptionType.Generic);
        }

        private void EnsureAdminPermission()
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var user = ResolveRequestUser();
            if (user != null)
            {
                if (SubtitlePermissionHelper.IsAdministrator(user, _userManager))
                {
                    return;
                }

                var msg = LuminaLocalization.T("api.subPermDenied", lang);
                throw new SecurityException(msg, msg, SecurityExceptionType.UserRestrictedFromFeature);
            }

            if (IsAdminApiKeyRequest())
            {
                return;
            }

            var deniedMsg = LuminaLocalization.T("api.subPermDenied", lang);
            throw new SecurityException(deniedMsg, deniedMsg, SecurityExceptionType.Generic);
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

        private static string GetSeriesPrimaryImageTag(MediaBrowser.Controller.Library.ILibraryManager lm, long seriesId)
        {
            if (lm == null || seriesId <= 0) return string.Empty;
            try
            {
                var item = lm.GetItemById(seriesId);
                if (item == null) return string.Empty;
                var img = item.GetImageInfo(ImageType.Primary, 0);
                if (img == null) return string.Empty;
                return img.DateModified.Ticks.ToString();
            }
            catch
            {
                return string.Empty;
            }
        }

        private static Dictionary<string, int> ParseLibraryPages(string raw)
        {
            var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(raw)) return dict;

            foreach (var part in raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var idx = part.IndexOf(':');
                if (idx > 0 && idx < part.Length - 1)
                {
                    var key = part.Substring(0, idx).Trim();
                    if (int.TryParse(part.Substring(idx + 1).Trim(), out var page) && page > 0)
                    {
                        dict[key] = page;
                    }
                }
            }

            return dict;
        }

        private static string Fmt(long ticks)
        {
            var ts = TimeSpan.FromTicks(Math.Max(0, ticks));
            return ts.TotalHours >= 1 ? ts.ToString(@"hh\:mm\:ss") : ts.ToString(@"mm\:ss");
        }

        private sealed class CachedLibraryBucket
        {
            public string LibraryId { get; init; } = string.Empty;
            public string LibraryName { get; init; } = string.Empty;
            public int TotalEpisodes { get; set; }
            public int AnalyzedEpisodes { get; set; }
            public int IntroCount { get; set; }
            public int OutroCount { get; set; }
            public int TranslatedSubtitlesCount { get; set; }
            public List<SeriesAgg> Series { get; } = new();
        }

        private sealed class SeriesAgg
        {
            public long SeriesId { get; init; }
            public string SeriesName { get; init; } = string.Empty;
            public string LibraryId { get; init; } = string.Empty;
            public string LibraryName { get; init; } = string.Empty;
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
