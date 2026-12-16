using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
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

    [Route("/LuminaEmby/Subtitles/Preview", "POST", Summary = "Dry-run preview translation for the first N lines of a subtitle track")]
    [Authenticated]
    public sealed class PreviewEpisodeSubtitleRequest : IReturn<SubtitlePreviewResult>
    {
        public long EpisodeId { get; set; }
        public string SubtitlePath { get; set; }
        public int? StreamIndex { get; set; }
        public string SourceLanguage { get; set; }
        public string TargetLanguage { get; set; }
        public string OutputMode { get; set; }
        public bool? UseExaSearch { get; set; }
        public int? PreviewLineCount { get; set; }
    }

    [Route("/LuminaEmby/Subtitles/Usage", "GET", Summary = "Get subtitle translation API usage and latency statistics")]
    [Authenticated]
    public sealed class GetSubtitleApiUsageRequest : IReturn<ApiUsageSummarySnapshot>
    {
        public int Days { get; set; } = 7;
    }

    [Route("/LuminaEmby/Subtitles/Usage/Reset", "POST", Summary = "Clear stored subtitle translation API usage statistics")]
    [Authenticated]
    public sealed class ResetSubtitleApiUsageRequest : IReturn<ActionAckResponse>
    {
    }

    [Route("/LuminaEmby/Series/{SeriesId}/Glossary", "GET", Summary = "Get per-series subtitle translation glossary")]
    [Authenticated]
    public sealed class GetSeriesGlossaryRequest : IReturn<SeriesGlossarySnapshot>
    {
        [ApiMember(Name = "SeriesId", ParameterType = "path", IsRequired = true)]
        public long SeriesId { get; set; }
    }

    [Route("/LuminaEmby/Series/{SeriesId}/Glossary", "POST", Summary = "Save per-series subtitle translation glossary")]
    [Authenticated]
    public sealed class SaveSeriesGlossaryRequest : IReturn<SeriesGlossarySnapshot>
    {
        [ApiMember(Name = "SeriesId", ParameterType = "path", IsRequired = true)]
        public long SeriesId { get; set; }
        public string RawText { get; set; }
        public List<GlossaryEntry> Entries { get; set; }
    }

    [Route("/LuminaEmby/Series/{SeriesId}/Glossary/Extract", "POST", Summary = "AI-extract glossary terms from a series' first available subtitle")]
    [Authenticated]
    public sealed class ExtractSeriesGlossaryRequest : IReturn<GlossaryExtractResult>
    {
        [ApiMember(Name = "SeriesId", ParameterType = "path", IsRequired = true)]
        public long SeriesId { get; set; }
    }

    [Route("/LuminaEmby/Intro/Episode/{EpisodeId}", "GET", Summary = "Get intro/outro marker details for a single episode")]
    [Authenticated]
    public sealed class GetEpisodeIntroMarkersRequest : IReturn<EpisodeMarkerSnapshot>
    {
        [ApiMember(Name = "EpisodeId", ParameterType = "path", IsRequired = true)]
        public long EpisodeId { get; set; }
    }

    [Route("/LuminaEmby/Intro/Episode/{EpisodeId}", "POST", Summary = "Save manual intro/outro markers for a single episode")]
    [Authenticated]
    public sealed class SaveEpisodeIntroMarkersRequest : IReturn<SaveEpisodeIntroMarkersResponse>
    {
        [ApiMember(Name = "EpisodeId", ParameterType = "path", IsRequired = true)]
        public long EpisodeId { get; set; }
        public double? IntroStartSec { get; set; }
        public double? IntroEndSec { get; set; }
        public double? CreditsStartSec { get; set; }
        public string IntroStartText { get; set; }
        public string IntroEndText { get; set; }
        public string CreditsStartText { get; set; }
    }

    [Route("/LuminaEmby/Intro/Episode/{EpisodeId}/Clear", "POST", Summary = "Clear intro/outro markers for a single episode")]
    [Authenticated]
    public sealed class ClearEpisodeIntroMarkersRequest : IReturn<ActionAckResponse>
    {
        [ApiMember(Name = "EpisodeId", ParameterType = "path", IsRequired = true)]
        public long EpisodeId { get; set; }
    }

    [Route("/LuminaEmby/Intro/Episode/{EpisodeId}/Redetect", "POST", Summary = "Re-detect intro/outro markers for a single episode")]
    [Authenticated]
    public sealed class RedetectEpisodeIntroMarkersRequest : IReturn<ActionAckResponse>
    {
        [ApiMember(Name = "EpisodeId", ParameterType = "path", IsRequired = true)]
        public long EpisodeId { get; set; }
    }

    public sealed class SaveEpisodeIntroMarkersResponse
    {
        public bool Ok { get; set; }
        public string Message { get; set; } = string.Empty;
        public EpisodeMarkerSnapshot Snapshot { get; set; }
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
        public string SubtitleAssStylePreset { get; set; }
        public string SubtitleAssPrimaryFont { get; set; }
        public int? SubtitleAssPrimaryFontSize { get; set; }
        public string SubtitleAssPrimaryColor { get; set; }
        public string SubtitleAssSecondaryColor { get; set; }
        public string SubtitleAssOutlineColor { get; set; }
        public int? SubtitleAssSecondaryScalePercent { get; set; }
        public double? SubtitleAssOutlineWidth { get; set; }
        public bool? SubtitleConvertSrtToAssForStyle { get; set; }
        public bool? EnableAutoGlossaryExtraction { get; set; }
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
        public bool? EnableAutoUpdateCheck { get; set; }
        public bool? AutoInstallUpdates { get; set; }
        public string GitHubProxyUrl { get; set; }
    }

    [Route("/LuminaEmby/Update/Status", "GET", Summary = "Get Lumina plugin update status")]
    [Authenticated]
    public sealed class GetPluginUpdateStatusRequest : IReturn<PluginUpdateSnapshot>
    {
    }

    [Route("/LuminaEmby/Update/Check", "POST", Summary = "Check GitHub Releases for Lumina plugin updates")]
    [Authenticated]
    public sealed class CheckPluginUpdateRequest : IReturn<PluginUpdateSnapshot>
    {
    }

    [Route("/LuminaEmby/Update/Install", "POST", Summary = "Download and install the latest Lumina plugin update in background")]
    [Authenticated]
    public sealed class InstallPluginUpdateRequest : IReturn<ActionAckResponse>
    {
    }

    [Route("/LuminaEmby/Update/Restart", "POST", Summary = "Request Emby server restart to apply pending Lumina plugin update")]
    [Authenticated]
    public sealed class RestartServerForUpdateRequest : IReturn<ActionAckResponse>
    {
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

        public static void InvalidateDashboardCache() => DashboardDataService.InvalidateDashboardCache();

        public static void WarmDashboardCacheInBackground() => DashboardDataService.WarmDashboardCacheInBackground();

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
            var snap = DashboardDataService.GetActiveTasksSnapshot(lang, Plugin.Instance);

            return new DashboardActiveResponse
            {
                IsAnyRunning = snap.IsAnyRunning,
                IntroRunning = snap.IntroRunning,
                IntroPercent = snap.IntroPercent,
                IntroStatusText = snap.IntroStatusText,
                SubtitleRunning = snap.SubtitleRunning,
                SubtitlePercent = snap.SubtitlePercent,
                SubtitleStatusText = snap.SubtitleStatusText,
                SubtitleActiveCount = snap.SubtitleActiveCount,
                SubtitleRunningCount = snap.SubtitleRunningCount,
                SubtitleQueuedCount = snap.SubtitleQueuedCount,
                SubtitleCompletedCount = snap.SubtitleCompletedCount,
                SubtitleFailedCount = snap.SubtitleFailedCount,
                SubtitleAutoCount = snap.SubtitleAutoCount,
                Items = snap.Items.Select(x => new DashboardActiveItemDto
                {
                    JobId = x.JobId,
                    TaskType = x.TaskType,
                    TaskTypeLabel = x.TaskTypeLabel,
                    State = x.State,
                    SeriesId = x.SeriesId,
                    EpisodeId = x.EpisodeId,
                    SeriesName = x.SeriesName,
                    LibraryName = x.LibraryName,
                    PosterTag = x.PosterTag,
                    EpisodeLabel = x.EpisodeLabel,
                    SourceFile = x.SourceFile,
                    Stage = x.Stage,
                    Percent = x.Percent,
                    CompletedBatches = x.CompletedBatches,
                    TotalBatches = x.TotalBatches,
                    TranslatedLines = x.TranslatedLines,
                    TotalLines = x.TotalLines,
                    ElapsedSeconds = x.ElapsedSeconds
                }).ToList()
            };
        }

        public DashboardApiResponse Get(GetDashboardRequest request)
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var plugin = Plugin.Instance;
            var cfg = plugin?.ConfigStore?.Current ?? new PluginConfiguration();
            var pageSize = request.PageSize > 0 ? Math.Clamp(request.PageSize, 2, 2000) : Math.Clamp(cfg.DashboardSeriesPageSize, 3, 24);
            var libPages = ParseLibraryPages(request.LibraryPages);

            var overview = DashboardDataService.GetDashboardOverviewByLibrary(
                pageSize: pageSize,
                libraryPages: libPages,
                forceRefresh: request.ForceRefresh,
                allowBlockingBuild: true,
                language: lang,
                plugin: plugin);

            return new DashboardApiResponse
            {
                Summary = new DashboardSummaryDto
                {
                    IntroRunning = overview.Summary.IntroRunning,
                    IntroPercent = overview.Summary.IntroPercent,
                    IntroStatusText = overview.Summary.IntroStatusText,
                    SubtitleRunning = overview.Summary.SubtitleRunning,
                    SubtitlePercent = overview.Summary.SubtitlePercent,
                    SubtitleAutoCount = overview.Summary.SubtitleAutoCount,
                    SubtitleStatusText = overview.Summary.SubtitleStatusText,
                    SearchIndexing = overview.Summary.SearchIndexing,
                    SearchStatusText = overview.Summary.SearchCompactStatusText
                },
                Libraries = overview.Libraries.Select(lib => new DashboardLibrarySectionDto
                {
                    LibraryId = lib.LibraryId,
                    LibraryName = lib.LibraryName,
                    TotalSeries = lib.TotalSeries,
                    TotalEpisodes = lib.TotalEpisodes,
                    AnalyzedEpisodes = lib.AnalyzedEpisodes,
                    IntroCount = lib.IntroCount,
                    OutroCount = lib.OutroCount,
                    TranslatedSubtitlesCount = lib.TranslatedSubtitlesCount,
                    Percent = lib.Percent,
                    Page = lib.Page,
                    PageSize = lib.PageSize,
                    TotalPages = lib.TotalPages,
                    Series = lib.Series.Select(s => new DashboardSeriesCardDto
                    {
                        SeriesId = s.SeriesId,
                        SeriesName = s.SeriesName,
                        LibraryId = s.LibraryId,
                        LibraryName = s.LibraryName,
                        PrimaryImageTag = s.PrimaryImageTag,
                        TotalEpisodes = s.TotalEpisodes,
                        AnalyzedEpisodes = s.AnalyzedEpisodes,
                        IntroCount = s.IntroCount,
                        OutroCount = s.OutroCount,
                        IntroPercent = s.IntroPercent,
                        SubtitleSourceCount = s.SubtitleSourceCount,
                        SubtitleExternalCount = s.SubtitleExternalCount,
                        SubtitleEmbeddedCount = s.SubtitleEmbeddedCount,
                        SubtitleTranslatedCount = s.SubtitleTranslatedCount,
                        SubtitleAutoEnabled = s.SubtitleAutoEnabled,
                        IsActive = s.IsActive,
                        ActiveText = s.ActiveText
                    }).ToList()
                }).ToList()
            };
        }

        public SeriesEpisodesResponse Get(GetSeriesEpisodesRequest request)
        {
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var details = DashboardDataService.GetSeriesDetails(request.SeriesId, lang, Plugin.Instance);

            return new SeriesEpisodesResponse
            {
                SeriesId = details.SeriesId,
                SeriesName = details.SeriesName,
                SubtitleAutoEnabled = details.SubtitleAutoEnabled,
                Episodes = details.Episodes.Select(ep => new SeriesEpisodeRowDto
                {
                    EpisodeId = ep.EpisodeId,
                    SeasonNumber = ep.SeasonNumber,
                    EpisodeNumber = ep.EpisodeNumber,
                    Label = ep.Label,
                    MarkerText = ep.MarkerText,
                    IsAnalyzed = ep.IsAnalyzed,
                    ExternalSubtitles = ep.Tracks,
                    TranslatedCount = ep.TranslatedCount
                }).ToList()
            };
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
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var snap = DashboardDataService.GetEpisodeSubtitles(request.EpisodeId, lang, Plugin.Instance);

            return new EpisodeSubtitlesResponse
            {
                EpisodeId = snap.EpisodeId,
                SeriesId = snap.SeriesId,
                SeriesName = snap.SeriesName,
                EpisodeLabel = snap.EpisodeLabel,
                DefaultTargetLanguage = snap.DefaultTargetLanguage,
                DefaultOutputMode = snap.DefaultOutputMode.ToString(),
                DefaultUseExa = snap.DefaultUseExa,
                DefaultOverwrite = snap.DefaultOverwrite,
                Tracks = snap.AllTracks,
                ActiveJobs = snap.ActiveJobs
            };
        }

        public SubtitleJobSnapshot Post(TranslateEpisodeSubtitleRequest request)
        {
            var currentUser = EnsureSubtitleTranslationPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var mode = DashboardDataService.ParseOutputMode(request.OutputMode);
            var triggeredBy = string.IsNullOrWhiteSpace(request.TriggeredBy) ? "Manual-Api" : request.TriggeredBy;

            return DashboardDataService.StartTranslateEpisode(
                episodeId: request.EpisodeId,
                subtitlePath: request.SubtitlePath,
                streamIndex: request.StreamIndex,
                sourceLang: request.SourceLanguage,
                targetLang: request.TargetLanguage,
                outputMode: mode,
                useExa: request.UseExaSearch,
                overwrite: request.OverwriteExisting,
                triggeredBy: triggeredBy,
                currentUser: currentUser,
                language: lang,
                plugin: Plugin.Instance);
        }

        public TranslateSeriesResponse Post(TranslateSeriesSubtitleRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var mode = DashboardDataService.ParseOutputMode(request.OutputMode);
            var result = DashboardDataService.StartTranslateSeries(
                seriesId: request.SeriesId,
                sourceLang: request.SourceLanguage,
                targetLang: request.TargetLanguage,
                outputMode: mode,
                useExa: request.UseExaSearch,
                overwrite: request.OverwriteExisting,
                language: lang,
                plugin: Plugin.Instance);

            return new TranslateSeriesResponse
            {
                QueuedCount = result.QueuedCount,
                Jobs = result.Jobs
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
            var enabled = DashboardDataService.ToggleAutoSubtitleSeries(request.SeriesId, request.Enabled, Plugin.Instance);
            return new ToggleAutoSeriesResponse
            {
                SeriesId = request.SeriesId,
                Enabled = enabled
            };
        }

        public SubtitleJobSnapshot Get(GetSubtitleJobRequest request)
        {
            EnsureSubtitleTranslationPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            return DashboardDataService.GetSubtitleJob(request.JobId, lang, Plugin.Instance);
        }

        public SubtitlePreviewResult Post(PreviewEpisodeSubtitleRequest request)
        {
            var currentUser = EnsureSubtitleTranslationPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var mode = DashboardDataService.ParseOutputMode(request?.OutputMode);
            var lines = request?.PreviewLineCount ?? 15;

            return DashboardDataService.PreviewEpisodeSubtitleAsync(
                episodeId: request?.EpisodeId ?? 0,
                subtitlePath: request?.SubtitlePath,
                streamIndex: request?.StreamIndex,
                sourceLang: request?.SourceLanguage,
                targetLang: request?.TargetLanguage,
                outputMode: mode,
                useExa: request?.UseExaSearch,
                previewLines: lines,
                currentUser: currentUser,
                language: lang,
                plugin: Plugin.Instance,
                ct: CancellationToken.None).GetAwaiter().GetResult();
        }

        public ApiUsageSummarySnapshot Get(GetSubtitleApiUsageRequest request)
        {
            EnsureAdminPermission();
            var days = request != null && request.Days > 0 ? request.Days : 7;
            return Plugin.Instance?.LogRepository?.GetApiUsageSummary(days)
                   ?? new ApiUsageSummarySnapshot { RecentDays = Math.Clamp(days, 1, 365) };
        }

        public ActionAckResponse Post(ResetSubtitleApiUsageRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            Plugin.Instance?.LogRepository?.ClearApiUsage();
            return new ActionAckResponse
            {
                Accepted = true,
                Message = LuminaLocalization.T("dash.fb.usageCleared", lang)
            };
        }

        public SeriesGlossarySnapshot Get(GetSeriesGlossaryRequest request)
        {
            EnsureAdminPermission();
            var plugin = Plugin.Instance;
            var sid = request?.SeriesId ?? 0;
            var entries = plugin?.GlossaryRepository?.ListEntries(sid) ?? new List<GlossaryEntry>();
            var seriesName = sid > 0 ? (plugin?.LibraryManager?.GetItemById(sid)?.Name ?? string.Empty) : string.Empty;
            return new SeriesGlossarySnapshot
            {
                SeriesId = sid,
                SeriesName = seriesName,
                Count = entries.Count,
                RawText = SeriesGlossaryRepository.FormatGlossaryText(entries),
                Entries = entries
            };
        }

        public SeriesGlossarySnapshot Post(SaveSeriesGlossaryRequest request)
        {
            EnsureAdminPermission();
            var plugin = Plugin.Instance;
            var sid = request?.SeriesId ?? 0;
            var repo = plugin?.GlossaryRepository;
            if (repo == null || sid <= 0)
            {
                return new SeriesGlossarySnapshot { SeriesId = sid };
            }

            var entries = request.Entries != null
                ? request.Entries
                : SeriesGlossaryRepository.ParseGlossaryText(request.RawText);
            repo.ReplaceSeriesGlossary(sid, entries);
            var saved = repo.ListEntries(sid);
            var seriesName = plugin?.LibraryManager?.GetItemById(sid)?.Name ?? string.Empty;
            return new SeriesGlossarySnapshot
            {
                SeriesId = sid,
                SeriesName = seriesName,
                Count = saved.Count,
                RawText = SeriesGlossaryRepository.FormatGlossaryText(saved),
                Entries = saved
            };
        }

        public GlossaryExtractResult Post(ExtractSeriesGlossaryRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var svc = Plugin.Instance?.SubtitleTranslationService;
            if (svc == null)
            {
                return new GlossaryExtractResult { Ok = false, Message = LuminaLocalization.T("api.subNotReady", lang) };
            }

            var res = svc.ExtractSeriesGlossaryAsync(request?.SeriesId ?? 0, CancellationToken.None, saveToRepository: true)
                .GetAwaiter().GetResult();
            if (res != null && lang == LuminaLanguage.ZhTw)
            {
                res.Message = LuminaLocalization.ToLocaleText(res.Message, lang);
            }

            return res;
        }

        public EpisodeMarkerSnapshot Get(GetEpisodeIntroMarkersRequest request)
        {
            EnsureAdminPermission();
            var engine = Plugin.Instance?.IntroDetectionEngine;
            return engine?.GetEpisodeMarkerDetails(request?.EpisodeId ?? 0)
                   ?? new EpisodeMarkerSnapshot { EpisodeId = request?.EpisodeId ?? 0 };
        }

        public SaveEpisodeIntroMarkersResponse Post(SaveEpisodeIntroMarkersRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var engine = Plugin.Instance?.IntroDetectionEngine;
            if (engine == null || request == null)
            {
                return new SaveEpisodeIntroMarkersResponse
                {
                    Ok = false,
                    Message = LuminaLocalization.T("api.introNotReady", lang)
                };
            }

            double? introStart = request.IntroStartSec;
            double? introEnd = request.IntroEndSec;
            double? creditsStart = request.CreditsStartSec;

            if (!introStart.HasValue && request.IntroStartText != null)
            {
                if (!MarkerTimeHelper.TryParseTimeInput(request.IntroStartText, out introStart))
                {
                    return new SaveEpisodeIntroMarkersResponse { Ok = false, Message = NativeUiLocalization.T("markerDlg.err.invalidIntroStart", lang) };
                }
            }

            if (!introEnd.HasValue && request.IntroEndText != null)
            {
                if (!MarkerTimeHelper.TryParseTimeInput(request.IntroEndText, out introEnd))
                {
                    return new SaveEpisodeIntroMarkersResponse { Ok = false, Message = NativeUiLocalization.T("markerDlg.err.invalidIntroEnd", lang) };
                }
            }

            if (!creditsStart.HasValue && request.CreditsStartText != null)
            {
                if (!MarkerTimeHelper.TryParseTimeInput(request.CreditsStartText, out creditsStart))
                {
                    return new SaveEpisodeIntroMarkersResponse { Ok = false, Message = NativeUiLocalization.T("markerDlg.err.invalidOutroStart", lang) };
                }
            }

            var (ok, msg, snap) = engine.SaveManualMarkers(request.EpisodeId, introStart, introEnd, creditsStart);
            return new SaveEpisodeIntroMarkersResponse
            {
                Ok = ok,
                Message = LuminaLocalization.ToLocaleText(msg, lang),
                Snapshot = snap
            };
        }

        public ActionAckResponse Post(ClearEpisodeIntroMarkersRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var engine = Plugin.Instance?.IntroDetectionEngine;
            if (engine == null)
            {
                return new ActionAckResponse { Accepted = false, Message = LuminaLocalization.T("api.introNotReady", lang) };
            }

            var (ok, msg) = engine.ClearEpisodeMarkers(request?.EpisodeId ?? 0);
            return new ActionAckResponse { Accepted = ok, Message = LuminaLocalization.ToLocaleText(msg, lang) };
        }

        public ActionAckResponse Post(RedetectEpisodeIntroMarkersRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var engine = Plugin.Instance?.IntroDetectionEngine;
            if (engine == null)
            {
                return new ActionAckResponse { Accepted = false, Message = LuminaLocalization.T("api.introNotReady", lang) };
            }

            var (accepted, msg) = engine.StartRedetectEpisode(request?.EpisodeId ?? 0);
            return new ActionAckResponse { Accepted = accepted, Message = LuminaLocalization.ToLocaleText(msg, lang) };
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
                if (!string.IsNullOrWhiteSpace(request.SubtitleAssStylePreset) && Enum.TryParse<SubtitleAssStylePreset>(request.SubtitleAssStylePreset, true, out var stylePreset)) cfg.SubtitleAssStylePreset = stylePreset;
                if (request.SubtitleAssPrimaryFont != null) cfg.SubtitleAssPrimaryFont = request.SubtitleAssPrimaryFont.Trim();
                if (request.SubtitleAssPrimaryFontSize.HasValue) cfg.SubtitleAssPrimaryFontSize = request.SubtitleAssPrimaryFontSize.Value;
                if (request.SubtitleAssPrimaryColor != null) cfg.SubtitleAssPrimaryColor = request.SubtitleAssPrimaryColor.Trim();
                if (request.SubtitleAssSecondaryColor != null) cfg.SubtitleAssSecondaryColor = request.SubtitleAssSecondaryColor.Trim();
                if (request.SubtitleAssOutlineColor != null) cfg.SubtitleAssOutlineColor = request.SubtitleAssOutlineColor.Trim();
                if (request.SubtitleAssSecondaryScalePercent.HasValue) cfg.SubtitleAssSecondaryScalePercent = request.SubtitleAssSecondaryScalePercent.Value;
                if (request.SubtitleAssOutlineWidth.HasValue) cfg.SubtitleAssOutlineWidth = request.SubtitleAssOutlineWidth.Value;
                if (request.SubtitleConvertSrtToAssForStyle.HasValue) cfg.SubtitleConvertSrtToAssForStyle = request.SubtitleConvertSrtToAssForStyle.Value;
                if (request.EnableAutoGlossaryExtraction.HasValue) cfg.EnableAutoGlossaryExtraction = request.EnableAutoGlossaryExtraction.Value;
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
                if (request.EnableAutoUpdateCheck.HasValue) cfg.EnableAutoUpdateCheck = request.EnableAutoUpdateCheck.Value;
                if (request.AutoInstallUpdates.HasValue) cfg.AutoInstallUpdates = request.AutoInstallUpdates.Value;
                if (request.GitHubProxyUrl != null) cfg.GitHubProxyUrl = request.GitHubProxyUrl.Trim();
            });

            return store.CloneCurrent();
        }

        public PluginUpdateSnapshot Get(GetPluginUpdateStatusRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var svc = Plugin.Instance?.UpdateService;
            if (svc == null)
            {
                return new PluginUpdateSnapshot
                {
                    State = PluginUpdateState.Idle,
                    CurrentVersion = PluginUpdateService.FormatVersion(Plugin.Instance?.Version ?? typeof(Plugin).Assembly.GetName().Version),
                    ReleaseUrl = PluginUpdateService.RepoHtmlUrl,
                    StatusMessage = LuminaLocalization.ToLocaleText("更新服务未就绪", lang)
                };
            }

            var snap = svc.GetSnapshot();
            if (lang == LuminaLanguage.ZhTw)
            {
                snap.StatusMessage = LuminaLocalization.ToLocaleText(snap.StatusMessage, lang);
                snap.ErrorMessage = LuminaLocalization.ToLocaleText(snap.ErrorMessage, lang);
            }

            return snap;
        }

        public PluginUpdateSnapshot Post(CheckPluginUpdateRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var svc = Plugin.Instance?.UpdateService;
            if (svc == null)
            {
                var notReady = LuminaLocalization.ToLocaleText("更新服务未就绪", lang);
                return new PluginUpdateSnapshot
                {
                    State = PluginUpdateState.Failed,
                    CurrentVersion = PluginUpdateService.FormatVersion(Plugin.Instance?.Version ?? typeof(Plugin).Assembly.GetName().Version),
                    ReleaseUrl = PluginUpdateService.RepoHtmlUrl,
                    ErrorMessage = notReady,
                    StatusMessage = notReady
                };
            }

            var snap = svc.CheckForUpdatesAsync(manual: true, cancellationToken: CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            if (lang == LuminaLanguage.ZhTw)
            {
                snap.StatusMessage = LuminaLocalization.ToLocaleText(snap.StatusMessage, lang);
                snap.ErrorMessage = LuminaLocalization.ToLocaleText(snap.ErrorMessage, lang);
            }

            return snap;
        }

        public ActionAckResponse Post(InstallPluginUpdateRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var svc = Plugin.Instance?.UpdateService;
            if (svc == null)
            {
                return new ActionAckResponse
                {
                    Accepted = false,
                    Message = LuminaLocalization.ToLocaleText("更新服务未就绪", lang)
                };
            }

            var snap = svc.GetSnapshot();
            if (snap.IsBusy)
            {
                var busyMsg = string.IsNullOrWhiteSpace(snap.StatusMessage) ? "更新任务正在进行中" : snap.StatusMessage;
                return new ActionAckResponse
                {
                    Accepted = true,
                    Message = LuminaLocalization.ToLocaleText(busyMsg, lang)
                };
            }

            if (snap.PendingRestart && !snap.HasUpdate)
            {
                return new ActionAckResponse
                {
                    Accepted = false,
                    Message = LuminaLocalization.ToLocaleText($"已安装 v{snap.InstalledVersion}，请重启 Emby 服务器使其生效", lang)
                };
            }

            svc.StartBackgroundInstall();
            var msg = !string.IsNullOrWhiteSpace(snap.LatestVersion) && snap.HasUpdate
                ? $"已开始后台下载并安装 v{snap.LatestVersion}"
                : "已开始后台检查并安装最新版本";
            return new ActionAckResponse
            {
                Accepted = true,
                Message = LuminaLocalization.ToLocaleText(msg, lang)
            };
        }

        public ActionAckResponse Post(RestartServerForUpdateRequest request)
        {
            EnsureAdminPermission();
            var lang = LuminaLocalization.ResolveLanguage(Request);
            var svc = Plugin.Instance?.UpdateService;
            if (svc == null)
            {
                return new ActionAckResponse
                {
                    Accepted = false,
                    Message = LuminaLocalization.ToLocaleText("更新服务未就绪", lang)
                };
            }

            var ok = svc.RequestServerRestart();
            var msg = ok
                ? "已发送 Emby 服务器重启指令"
                : "当前运行环境不支持自动重启，请手动重启 Emby 服务器";
            return new ActionAckResponse
            {
                Accepted = ok,
                Message = LuminaLocalization.ToLocaleText(msg, lang)
            };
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
    }
}
