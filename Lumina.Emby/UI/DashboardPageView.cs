using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Model.Plugins.UI.Views;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.IntroSkip;
using Lumina.Emby.Search;
using Lumina.Emby.Subtitle;

namespace Lumina.Emby.UI
{
    public class DashboardPageView : PluginPageViewBase
    {
        private static readonly int[] SupportedPageSizes = { 6, 12, 20, 30 };

        private readonly Plugin _plugin;
        private readonly DashboardOptions _options = new();
        private readonly Dictionary<long, string> _seriesNameCache = new();
        private readonly object _uiLock = new();

        private string _selectedLibraryFilter = "ALL";
        private string _seriesSearchKeyword = string.Empty;
        private int _seriesPage = 1;
        private int _seriesPageSize;
        private string _operationFeedbackMessage = string.Empty;
        private ItemStatus _operationFeedbackStatus = ItemStatus.None;
        private bool _waitingForRefreshFeedback;
        private bool _feedbackIsUpdateProgress;
        private volatile bool _disposed;

        public override string Caption => "Lumina";
        public override string SubCaption => LuminaLocalization.T("dash.title");

        public DashboardPageView(Plugin plugin) : base(plugin.Id.ToString("N"))
        {
            _plugin = plugin;
            ShowSave = false;
            AllowSave = false;

            var configuredPageSize = _plugin.ConfigStore?.Current?.DashboardSeriesPageSize ?? 6;
            _seriesPageSize = MapInitialPageSize(configuredPageSize);

            ContentData = _options;

            // Subscribe before initial overview read so fast background warm-ups are never missed.
            DashboardDataService.OverviewCacheUpdated += OnOverviewCacheUpdated;

            if (_plugin.IntroDetectionEngine != null)
            {
                _plugin.IntroDetectionEngine.ProgressTracker.ProgressUpdated += OnDetectionProgressUpdated;
            }

            if (_plugin.SubtitleTranslationService != null)
            {
                _plugin.SubtitleTranslationService.ProgressTracker.ProgressUpdated += OnSubtitleProgressUpdated;
            }

            if (_plugin.SearchIndexService != null)
            {
                _plugin.SearchIndexService.StatsChanged += OnSearchStatsChanged;
            }

            if (_plugin.UpdateService != null)
            {
                _plugin.UpdateService.StatusChanged += OnPluginUpdateStatusChanged;
            }

            if (_plugin.LogRepository != null)
            {
                _plugin.LogRepository.UsageUpdated += OnApiUsageUpdated;
            }

            RefreshOptionsInPlace();
        }

        private void OnApiUsageUpdated(object sender, EventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            RefreshOptionsInPlace();
            if (!_disposed)
            {
                RaiseUIViewInfoChanged();
            }
        }

        private void OnOverviewCacheUpdated(object sender, EventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            lock (_uiLock)
            {
                if (_waitingForRefreshFeedback)
                {
                    _waitingForRefreshFeedback = false;
                    SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.refreshCompleted"), ItemStatus.Succeeded);
                }
            }

            RefreshOptionsInPlace();
            if (!_disposed)
            {
                RaiseUIViewInfoChanged();
            }
        }

        private void OnDetectionProgressUpdated(object sender, OverallProgressSnapshot snapshot)
        {
            if (_disposed)
            {
                return;
            }

            RefreshOptionsInPlace(snapshot);
            if (!_disposed)
            {
                RaiseUIViewInfoChanged();
            }
        }

        private void OnSubtitleProgressUpdated(object sender, SubtitleOverallSnapshot snapshot)
        {
            if (_disposed)
            {
                return;
            }

            RefreshOptionsInPlace();
            if (!_disposed)
            {
                RaiseUIViewInfoChanged();
            }
        }

        private void OnSearchStatsChanged(object sender, SearchIndexStats stats)
        {
            if (_disposed)
            {
                return;
            }

            RefreshOptionsInPlace();
            if (!_disposed)
            {
                RaiseUIViewInfoChanged();
            }
        }

        private void OnPluginUpdateStatusChanged(object sender, PluginUpdateSnapshot snapshot)
        {
            if (_disposed)
            {
                return;
            }

            if (snapshot != null && !snapshot.IsBusy)
            {
                var lang = LuminaLocalization.GetCurrentLanguage();
                lock (_uiLock)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    if (_feedbackIsUpdateProgress && _operationFeedbackStatus == ItemStatus.InProgress)
                    {
                        ApplySettledUpdateFeedbackLocked(snapshot, lang);
                    }
                }
            }

            RefreshOptionsInPlace();
            if (!_disposed)
            {
                RaiseUIViewInfoChanged();
            }
        }

        private void SetOperationFeedbackLocked(string message, ItemStatus status, bool isUpdateProgress = false)
        {
            _operationFeedbackMessage = message ?? string.Empty;
            _operationFeedbackStatus = status;
            _feedbackIsUpdateProgress = isUpdateProgress;
        }

        private void ClearOperationFeedbackLocked()
        {
            _operationFeedbackMessage = string.Empty;
            _operationFeedbackStatus = ItemStatus.None;
            _feedbackIsUpdateProgress = false;
        }

        private void ApplySettledUpdateFeedbackLocked(PluginUpdateSnapshot snapshot, LuminaLanguage lang)
        {
            if (snapshot == null || snapshot.IsBusy)
            {
                return;
            }

            switch (snapshot.State)
            {
                case PluginUpdateState.UpToDate:
                    SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.updateUpToDate", lang), ItemStatus.Succeeded);
                    break;
                case PluginUpdateState.PendingRestart:
                {
                    var targetVer = !string.IsNullOrWhiteSpace(snapshot.InstalledVersion)
                        ? snapshot.InstalledVersion
                        : snapshot.LatestVersion;
                    SetOperationFeedbackLocked(LuminaLocalization.Format(lang, "dash.fb.updatePendingRestart", targetVer), ItemStatus.Succeeded);
                    break;
                }
                case PluginUpdateState.UpdateAvailable:
                case PluginUpdateState.Failed:
                case PluginUpdateState.Idle:
                    ClearOperationFeedbackLocked();
                    break;
            }
        }

        public override void OnDialogResult(IPluginUIView dialogView, bool completedOk, object data)
        {
            try
            {
                if (_disposed)
                {
                    return;
                }

                var shouldInvalidateCache = completedOk;

                lock (_uiLock)
                {
                    var lang = LuminaLocalization.GetCurrentLanguage();
                    if (dialogView is SeriesEpisodesDialogView seriesDialog)
                    {
                        if (seriesDialog.HasMutated)
                        {
                            shouldInvalidateCache = true;
                        }

                        if (!string.IsNullOrWhiteSpace(seriesDialog.LastFeedbackMessage))
                        {
                            SetOperationFeedbackLocked(
                                LuminaLocalization.ToLocaleText(seriesDialog.LastFeedbackMessage.Trim(), lang),
                                seriesDialog.LastFeedbackLevel != ItemStatus.None
                                    ? seriesDialog.LastFeedbackLevel
                                    : (seriesDialog.HasMutated ? ItemStatus.Succeeded : ItemStatus.None));
                        }
                        else if (seriesDialog.HasMutated)
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.dialogCompleted", lang), ItemStatus.Succeeded);
                        }
                    }
                    else if (dialogView is EpisodeTranslateDialogView episodeDialog)
                    {
                        if (completedOk || (episodeDialog.SubmittedJob != null && !episodeDialog.SubmittedFailed))
                        {
                            shouldInvalidateCache = true;
                        }

                        if (!string.IsNullOrWhiteSpace(episodeDialog.ResultMessage))
                        {
                            SetOperationFeedbackLocked(
                                LuminaLocalization.ToLocaleText(episodeDialog.ResultMessage.Trim(), lang),
                                episodeDialog.SubmittedFailed ? ItemStatus.Failed : ItemStatus.Succeeded);
                        }
                        else if (episodeDialog.SubmittedJob != null)
                        {
                            var target = !string.IsNullOrWhiteSpace(episodeDialog.SubmittedJob.EpisodeLabel)
                                ? episodeDialog.SubmittedJob.EpisodeLabel
                                : episodeDialog.SubmittedJob.SeriesName;
                            SetOperationFeedbackLocked(
                                LuminaLocalization.Format(lang, "sub.msg.epSubmitted", target),
                                episodeDialog.SubmittedFailed ? ItemStatus.Failed : ItemStatus.Succeeded);
                        }
                    }
                    else if (dialogView is PluginUpdateDialogView updateDialog)
                    {
                        shouldInvalidateCache = false;
                        if (!string.IsNullOrWhiteSpace(updateDialog.LastFeedbackMessage))
                        {
                            var level = updateDialog.LastFeedbackLevel != ItemStatus.None
                                ? updateDialog.LastFeedbackLevel
                                : (updateDialog.HasMutated ? ItemStatus.Succeeded : ItemStatus.None);
                            if (level == ItemStatus.InProgress)
                            {
                                var currentSnap = _plugin.UpdateService?.GetSnapshot();
                                if (currentSnap != null && !currentSnap.IsBusy)
                                {
                                    ApplySettledUpdateFeedbackLocked(currentSnap, lang);
                                }
                                else
                                {
                                    SetOperationFeedbackLocked(
                                        LuminaLocalization.ToLocaleText(updateDialog.LastFeedbackMessage.Trim(), lang),
                                        level,
                                        isUpdateProgress: true);
                                }
                            }
                            else
                            {
                                SetOperationFeedbackLocked(
                                    LuminaLocalization.ToLocaleText(updateDialog.LastFeedbackMessage.Trim(), lang),
                                    level);
                            }
                        }
                        else if (updateDialog.HasMutated || completedOk)
                        {
                            SetOperationFeedbackLocked(NativeUiLocalization.T("updDlg.saved", lang), ItemStatus.Succeeded);
                        }
                    }
                    else if (data is string message && !string.IsNullOrWhiteSpace(message))
                    {
                        SetOperationFeedbackLocked(
                            LuminaLocalization.ToLocaleText(message.Trim(), lang),
                            completedOk ? ItemStatus.Succeeded : ItemStatus.None);
                    }
                    else if (data is TranslateSeriesResult translateResult && !string.IsNullOrWhiteSpace(translateResult.Message))
                    {
                        SetOperationFeedbackLocked(
                            LuminaLocalization.ToLocaleText(translateResult.Message, lang),
                            translateResult.Accepted ? ItemStatus.Succeeded : ItemStatus.Warning);
                    }
                    else if (data is SubtitleJobSnapshot job)
                    {
                        var isFailed = string.Equals(job.State, "Failed", StringComparison.OrdinalIgnoreCase);
                        var target = !string.IsNullOrWhiteSpace(job.EpisodeLabel) ? job.EpisodeLabel : job.SeriesName;
                        SetOperationFeedbackLocked(
                            isFailed
                                ? LuminaLocalization.ToLocaleText(!string.IsNullOrWhiteSpace(job.ErrorMessage) ? job.ErrorMessage : job.Stage, lang)
                                : LuminaLocalization.Format(lang, "sub.msg.epSubmitted", target),
                            isFailed ? ItemStatus.Failed : ItemStatus.Succeeded);
                    }
                    else if (completedOk)
                    {
                        SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.dialogCompleted", lang), ItemStatus.Succeeded);
                    }
                }

                if (shouldInvalidateCache)
                {
                    // Stale-while-revalidate: keeps current UI data visible while updating counts asynchronously.
                    DashboardDataService.InvalidateDashboardCache();
                }

                RefreshOptionsInPlace();
                RaiseUIViewInfoChanged();
            }
            finally
            {
                if (!ReferenceEquals(dialogView, this))
                {
                    (dialogView as IDisposable)?.Dispose();
                }
            }
        }

        protected internal virtual IPluginUIView HandleOpenSeriesDetails(long seriesId)
        {
            if (seriesId <= 0)
            {
                return null;
            }

            return new SeriesEpisodesDialogView(_plugin, seriesId, allowAdminActions: true, user: User);
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            if (string.IsNullOrWhiteSpace(commandId))
            {
                return Task.FromResult<IPluginUIView>(null);
            }

            var lang = LuminaLocalization.GetCurrentLanguage();
            var posted = ContentData as DashboardOptions;

            if (IsSeriesCommand(commandId, "OpenSeriesDetails") || IsSeriesCommand(commandId, "ToggleSeriesExpand"))
            {
                if (!TryParseSeriesId(commandId, itemId, data, out var detailsSid))
                {
                    return Task.FromResult<IPluginUIView>(null);
                }

                return Task.FromResult(HandleOpenSeriesDetails(detailsSid));
            }

            if (IsSeriesCommand(commandId, "ToggleAutoSeries"))
            {
                if (!TryParseSeriesId(commandId, itemId, data, out var toggleSid))
                {
                    return Task.FromResult<IPluginUIView>(null);
                }

                lock (_uiLock)
                {
                    if (_plugin.SubtitleTranslationService == null)
                    {
                        SetOperationFeedbackLocked(LuminaLocalization.T("api.subNotReady", lang), ItemStatus.Failed);
                    }
                    else
                    {
                        var enabled = DashboardDataService.ToggleAutoSubtitleSeries(toggleSid, plugin: _plugin);
                        var seriesName = ResolveSeriesDisplayName(toggleSid, lang);
                        SetOperationFeedbackLocked(
                            LuminaLocalization.Format(
                                lang,
                                enabled ? "dash.fb.autoEnabled" : "dash.fb.autoDisabled",
                                seriesName),
                            ItemStatus.Succeeded);
                    }
                }

                RefreshOptionsInPlace();
                return Task.FromResult<IPluginUIView>(this);
            }

            if (IsSeriesCommand(commandId, "TranslateSeries"))
            {
                if (!TryParseSeriesId(commandId, itemId, data, out var translateSid))
                {
                    return Task.FromResult<IPluginUIView>(null);
                }

                var result = DashboardDataService.StartTranslateSeries(translateSid, language: lang, plugin: _plugin);
                lock (_uiLock)
                {
                    SetOperationFeedbackLocked(
                        result?.Message ?? LuminaLocalization.T("sub.msg.noSubFound", lang),
                        result != null && result.Accepted
                            ? ItemStatus.Succeeded
                            : (_plugin.SubtitleTranslationService == null ? ItemStatus.Failed : ItemStatus.Warning));
                }

                RefreshOptionsInPlace();
                return Task.FromResult<IPluginUIView>(this);
            }

            switch (commandId)
            {
                case "FilterLibrary":
                {
                    lock (_uiLock)
                    {
                        var rawFilter = posted != null ? posted.SelectedLibraryFilter : data;
                        var nextFilter = NormalizeLibraryFilter(rawFilter);
                        if (string.Equals(nextFilter, _selectedLibraryFilter, StringComparison.OrdinalIgnoreCase))
                        {
                            return Task.FromResult<IPluginUIView>(null);
                        }

                        _selectedLibraryFilter = nextFilter;
                        if (posted != null)
                        {
                            _seriesSearchKeyword = (posted.SeriesSearchKeyword ?? string.Empty).Trim();
                        }

                        _seriesPage = 1;
                    }

                    break;
                }

                case "ChangeDashboardPageSize":
                {
                    lock (_uiLock)
                    {
                        var rawSize = posted != null ? posted.SelectedSeriesPageSize : data;
                        var nextSize = ParseSupportedPageSize(rawSize, _seriesPageSize);
                        if (nextSize == _seriesPageSize)
                        {
                            return Task.FromResult<IPluginUIView>(null);
                        }

                        _seriesPageSize = nextSize;
                        if (posted != null)
                        {
                            _seriesSearchKeyword = (posted.SeriesSearchKeyword ?? string.Empty).Trim();
                        }

                        _seriesPage = 1;
                    }

                    break;
                }

                case "SearchSeries":
                {
                    lock (_uiLock)
                    {
                        if (posted != null)
                        {
                            _seriesSearchKeyword = (posted.SeriesSearchKeyword ?? string.Empty).Trim();
                            if (!string.IsNullOrWhiteSpace(posted.SelectedLibraryFilter))
                            {
                                _selectedLibraryFilter = NormalizeLibraryFilter(posted.SelectedLibraryFilter);
                            }

                            if (!string.IsNullOrWhiteSpace(posted.SelectedSeriesPageSize))
                            {
                                _seriesPageSize = ParseSupportedPageSize(posted.SelectedSeriesPageSize, _seriesPageSize);
                            }
                        }
                        else
                        {
                            _seriesSearchKeyword = (data ?? string.Empty).Trim();
                        }

                        _seriesPage = 1;
                    }

                    break;
                }

                case "ClearSeriesSearch":
                {
                    lock (_uiLock)
                    {
                        _seriesSearchKeyword = string.Empty;
                        _seriesPage = 1;
                    }

                    break;
                }

                case "DashboardPrevPage":
                {
                    lock (_uiLock)
                    {
                        _seriesPage = Math.Max(1, _seriesPage - 1);
                    }

                    break;
                }

                case "DashboardNextPage":
                {
                    lock (_uiLock)
                    {
                        _seriesPage++;
                    }

                    break;
                }

                case "StartIntroDetection":
                {
                    lock (_uiLock)
                    {
                        if (_plugin.IntroDetectionEngine != null)
                        {
                            _plugin.IntroDetectionEngine.StartBackgroundRun();
                            SetOperationFeedbackLocked(LuminaLocalization.T("api.introStarted", lang), ItemStatus.Succeeded);
                        }
                        else
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("api.introNotReady", lang), ItemStatus.Failed);
                        }
                    }

                    break;
                }

                case "StopIntroDetection":
                {
                    lock (_uiLock)
                    {
                        if (_plugin.IntroDetectionEngine != null)
                        {
                            _plugin.IntroDetectionEngine.CancelActiveRun();
                            SetOperationFeedbackLocked(LuminaLocalization.T("api.introStopped", lang), ItemStatus.None);
                        }
                        else
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("api.introNotReady", lang), ItemStatus.Failed);
                        }
                    }

                    break;
                }

                case "StartAutoSubtitle":
                {
                    lock (_uiLock)
                    {
                        if (_plugin.SubtitleTranslationService != null)
                        {
                            _plugin.SubtitleTranslationService.StartAutoScanBackground();
                            SetOperationFeedbackLocked(LuminaLocalization.T("api.subAutoStarted", lang), ItemStatus.Succeeded);
                        }
                        else
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("api.subNotReady", lang), ItemStatus.Failed);
                        }
                    }

                    break;
                }

                case "RebuildSearchIndex":
                {
                    var svc = _plugin.SearchIndexService;
                    lock (_uiLock)
                    {
                        if (svc == null)
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("api.searchNotReady", lang), ItemStatus.Failed);
                        }
                        else if (svc.IsIndexing)
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.searchAlreadyRunning", lang), ItemStatus.InProgress);
                        }
                        else
                        {
                            _ = Task.Run(() => svc.RebuildFullIndexAsync(null, default));
                            SetOperationFeedbackLocked(LuminaLocalization.T("api.searchStarted", lang), ItemStatus.Succeeded);
                        }
                    }

                    break;
                }

                case "RefreshDashboard":
                {
                    var started = DashboardDataService.RefreshDashboardCacheInBackground(_plugin);
                    lock (_uiLock)
                    {
                        _waitingForRefreshFeedback = true;
                        SetOperationFeedbackLocked(
                            LuminaLocalization.T(
                                started ? "dash.fb.refreshStarted" : "dash.fb.refreshInFlight",
                                lang),
                            ItemStatus.InProgress);
                    }

                    break;
                }

                case "OpenUpdateDialog":
                case "OpenUpdateSettings":
                    return Task.FromResult<IPluginUIView>(new PluginUpdateDialogView(_plugin, User));

                case "ResetApiUsage":
                {
                    lock (_uiLock)
                    {
                        _plugin.LogRepository?.ClearApiUsage();
                        SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.usageCleared", lang), ItemStatus.Succeeded);
                    }

                    break;
                }

                case "DialogCancel":
                    // Idempotent guard if a user double-clicks the close button while a child dialog is closing.
                    return Task.FromResult<IPluginUIView>(this);

                case "CheckPluginUpdate":
                {
                    var svc = _plugin.UpdateService;
                    lock (_uiLock)
                    {
                        if (svc == null)
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.updateNotReady", lang), ItemStatus.Failed);
                        }
                        else if (svc.GetSnapshot().IsBusy)
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.updateBusy", lang), ItemStatus.InProgress, isUpdateProgress: true);
                        }
                        else
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.updateCheckStarted", lang), ItemStatus.InProgress, isUpdateProgress: true);
                            svc.StartBackgroundCheck(manual: true);
                        }
                    }

                    break;
                }

                case "InstallPluginUpdate":
                {
                    var svc = _plugin.UpdateService;
                    lock (_uiLock)
                    {
                        if (svc == null)
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.updateNotReady", lang), ItemStatus.Failed);
                        }
                        else
                        {
                            var snap = svc.GetSnapshot();
                            if (snap.IsBusy)
                            {
                                SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.updateBusy", lang), ItemStatus.InProgress, isUpdateProgress: true);
                            }
                            else if (snap.PendingRestart && !snap.HasUpdate)
                            {
                                var targetVer = !string.IsNullOrWhiteSpace(snap.InstalledVersion)
                                    ? snap.InstalledVersion
                                    : snap.LatestVersion;
                                SetOperationFeedbackLocked(LuminaLocalization.Format(lang, "dash.fb.updatePendingRestart", targetVer), ItemStatus.Succeeded);
                            }
                            else if (!snap.HasUpdate)
                            {
                                SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.updateUpToDate", lang), ItemStatus.None);
                            }
                            else
                            {
                                SetOperationFeedbackLocked(LuminaLocalization.Format(lang, "dash.fb.updateInstallStarted", snap.LatestVersion), ItemStatus.InProgress, isUpdateProgress: true);
                                svc.StartBackgroundInstall();
                            }
                        }
                    }

                    break;
                }

                case "RestartEmbyServer":
                {
                    var svc = _plugin.UpdateService;
                    lock (_uiLock)
                    {
                        if (svc == null)
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.updateNotReady", lang), ItemStatus.Failed);
                        }
                        else if (svc.RequestServerRestart())
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.restartRequested", lang), ItemStatus.Succeeded);
                        }
                        else
                        {
                            SetOperationFeedbackLocked(LuminaLocalization.T("dash.fb.restartUnsupported", lang), ItemStatus.Warning);
                        }
                    }

                    break;
                }

                default:
                    return Task.FromResult<IPluginUIView>(null);
            }

            RefreshOptionsInPlace();
            return Task.FromResult<IPluginUIView>(this);
        }

        private void RefreshOptionsInPlace(OverallProgressSnapshot precomputed = null)
        {
            lock (_uiLock)
            {
                if (_disposed)
                {
                    return;
                }

                var lang = LuminaLocalization.GetCurrentLanguage();
                var opts = ContentData as DashboardOptions ?? _options;
                ContentData = opts;

                EnsureOptionElements(opts, lang);

                var cfg = _plugin.ConfigStore?.Current ?? new PluginConfiguration();
                var overview = DashboardDataService.GetDashboardOverviewImmediate(
                    libraryFilter: _selectedLibraryFilter,
                    keyword: _seriesSearchKeyword,
                    page: _seriesPage,
                    pageSize: _seriesPageSize,
                    language: lang,
                    plugin: _plugin,
                    precomputedIntro: precomputed);

                var summary = overview.Summary ?? new DashboardSummarySnapshot();

                // 1. Status cards & overall progress
                var introStatusEnum = summary.IntroRunning
                    ? ItemStatus.InProgress
                    : (summary.IntroState == DetectionState.Idle
                        ? (cfg.EnableIntroOutroTakeover ? ItemStatus.Succeeded : ItemStatus.None)
                        : MapStatus(summary.IntroState));
                var introLine = !string.IsNullOrWhiteSpace(summary.IntroStatusText)
                    ? summary.IntroStatusText
                    : LuminaLocalization.T("dash.idle", lang);
                if (!summary.IntroRunning && !cfg.EnableIntroOutroTakeover)
                {
                    var rawMsg = !string.IsNullOrWhiteSpace(summary.IntroRawStatusMessage)
                        ? summary.IntroRawStatusMessage
                        : LuminaLocalization.T("dash.idle", lang);
                    introLine = LuminaLocalization.Format(lang, "dash.introIdleOff", rawMsg);
                }

                opts.DetectionStatus = new StatusItem(
                    LuminaLocalization.T("dash.introStatus", lang),
                    introLine,
                    introStatusEnum);

                opts.ShowOverallProgress = summary.IntroRunning ||
                                           (summary.IntroState == DetectionState.Completed && summary.IntroTotalEpisodes > 0);
                if (opts.ShowOverallProgress)
                {
                    var pct = Math.Clamp(summary.IntroPercent, 1, 100);
                    opts.OverallProgress = new ProgressItem(
                        pct,
                        100,
                        LuminaLocalization.Format(
                            lang,
                            "dash.introProgressText",
                            summary.IntroCompletedEpisodes,
                            summary.IntroTotalEpisodes,
                            pct,
                            summary.IntroDetectedIntros,
                            summary.IntroDetectedOutros));
                }

                var subActive = summary.SubtitleRunning || summary.SubtitleActiveCount > 0;
                var subLine = BuildSubtitleStatusLine(summary, lang);
                var subStatusEnum = subActive
                    ? ItemStatus.InProgress
                    : (summary.SubtitleFeatureEnabled ? ItemStatus.Succeeded : ItemStatus.None);
                opts.SubtitleStatus = new StatusItem(
                    LuminaLocalization.T("dash.subtitleStatus", lang),
                    subLine,
                    subStatusEnum);

                var searchLine = !string.IsNullOrWhiteSpace(summary.SearchStatusText)
                    ? summary.SearchStatusText
                    : LuminaLocalization.T("dash.ready", lang);
                opts.SearchIndexStatus = new StatusItem(
                    LuminaLocalization.T("dash.searchStatus", lang),
                    searchLine,
                    summary.SearchIndexing
                        ? ItemStatus.InProgress
                        : (cfg.EnableChineseSearch ? ItemStatus.Succeeded : ItemStatus.None));

                opts.HasOperationFeedback = !string.IsNullOrWhiteSpace(_operationFeedbackMessage);
                opts.OperationFeedbackStatus = new StatusItem(
                    LuminaLocalization.T("dash.opFeedback", lang),
                    opts.HasOperationFeedback ? LuminaLocalization.ToLocaleText(_operationFeedbackMessage, lang) : string.Empty,
                    _operationFeedbackStatus);

                // 1b. Plugin version & update section + API usage stats (populated before warming early-return so both are always live)
                UpdatePluginUpdateSection(opts, lang);
                UpdateApiUsageSection(opts, lang);

                // 2. Active tasks list (intro + subtitle jobs)
                opts.ActiveTasksList.Clear();
                foreach (var task in overview.ActiveTasks)
                {
                    opts.ActiveTasksList.Add(BuildActiveTaskListItem(task, lang));
                }

                opts.HasActiveTasks = opts.ActiveTasksList.Count > 0;
                opts.ActiveCaption.IsVisible = opts.HasActiveTasks;
                opts.ActiveCaption.Caption = opts.HasActiveTasks
                    ? LuminaLocalization.Format(lang, "dash.activeCaptionCount", opts.ActiveTasksList.Count)
                    : LuminaLocalization.T("dash.activeCaption", lang);

                // 3. Action button enabled states (keep StopDetectionButton and NextSeriesPageButton visible)
                opts.StartDetectionButton.IsEnabled = !summary.IntroRunning;
                opts.StopDetectionButton.IsEnabled = summary.IntroRunning;
                opts.StopDetectionButton.IsVisible = true;
                opts.RebuildSearchButton.IsEnabled = !summary.SearchIndexing;
                opts.NextSeriesPageButton.IsVisible = true;

                // 4. Filter & page size choices (repopulate every refresh/postback)
                opts.SeriesPageSizeList = DashboardOptions.BuildSeriesPageSizeOptions(lang);
                opts.SelectedSeriesPageSize = _seriesPageSize.ToString(CultureInfo.InvariantCulture);
                opts.SeriesSearchKeyword = _seriesSearchKeyword;

                opts.LibraryProgressList.Clear();
                opts.SeriesProgressList.Clear();

                if (!overview.IsCacheReady)
                {
                    PopulateWarmingState(opts, lang);
                    return;
                }

                var filterReset = UpdateLibraryFilterChoices(opts, overview.Libraries, lang);
                if (filterReset)
                {
                    overview = DashboardDataService.GetDashboardOverviewImmediate(
                        libraryFilter: _selectedLibraryFilter,
                        keyword: _seriesSearchKeyword,
                        page: 1,
                        pageSize: _seriesPageSize,
                        language: lang,
                        plugin: _plugin,
                        precomputedIntro: precomputed);
                }

                PopulateOverviewContent(opts, overview, lang);
            }
        }

        private void PopulateWarmingState(DashboardOptions opts, LuminaLanguage lang)
        {
            UpdateLibraryFilterChoices(opts, Array.Empty<DashboardLibrarySummary>(), lang);

            opts.LibraryCaption.Caption = LuminaLocalization.T("dash.libCaptionRefreshing", lang);
            opts.SeriesCaption.Caption = LuminaLocalization.T("dash.seriesCaption", lang);
            opts.PrevSeriesPageButton.IsEnabled = false;
            opts.NextSeriesPageButton.IsEnabled = false;

            opts.LibraryProgressList.Add(new GenericListItem(
                StandardIcons.Loading,
                LuminaLocalization.T("dash.loadingLibTitle", lang),
                LuminaLocalization.T("dash.loadingLibDesc", lang))
            {
                IconMode = ItemListIconMode.SmallInCircle,
                Status = ItemStatus.InProgress
            });

            opts.SeriesProgressList.Add(new GenericListItem(
                StandardIcons.Loading,
                LuminaLocalization.T("dash.loadingSeriesTitle", lang),
                LuminaLocalization.T("dash.loadingSeriesDesc", lang))
            {
                IconMode = ItemListIconMode.SmallInCircle,
                Status = ItemStatus.InProgress
            });
        }

        private void PopulateOverviewContent(DashboardOptions opts, DashboardOverviewSnapshot overview, LuminaLanguage lang)
        {
            if (overview.IsCacheWarming)
            {
                opts.LibraryCaption.Caption = LuminaLocalization.T("dash.libCaptionRefreshing", lang);
            }
            else if (overview.CacheBuiltAt.HasValue)
            {
                var updatedTime = overview.CacheBuiltAt.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                opts.LibraryCaption.Caption = LuminaLocalization.Format(lang, "dash.libCaptionUpdated", updatedTime);
            }
            else
            {
                opts.LibraryCaption.Caption = LuminaLocalization.T("dash.libCaption", lang);
            }

            if (overview.Libraries.Count == 0)
            {
                opts.LibraryProgressList.Add(new GenericListItem(
                    IconNames.folder_special,
                    LuminaLocalization.T("dash.emptyLibTitle", lang),
                    LuminaLocalization.T("dash.emptyLibDesc", lang))
                {
                    IconMode = ItemListIconMode.SmallInCircle,
                    Status = ItemStatus.None
                });
            }
            else
            {
                foreach (var lib in overview.Libraries)
                {
                    var pct = Math.Clamp(lib.Percent, 0, 100);
                    opts.LibraryProgressList.Add(new GenericListItem(
                        IconNames.folder,
                        lib.LibraryName,
                        LuminaLocalization.Format(
                            lang,
                            "dash.libStatsRich",
                            lib.TotalSeries,
                            lib.AnalyzedEpisodes,
                            lib.TotalEpisodes,
                            lib.IntroCount,
                            lib.OutroCount,
                            lib.SubtitleSourceCount,
                            lib.TranslatedSubtitlesCount))
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        HasPercentage = true,
                        PercentComplete = pct,
                        Tag = new TagItem($"{pct}%", TagTypes.Light, pct >= 100 ? "#52B54B" : null),
                        Status = lib.HasActiveTasks
                            ? ItemStatus.InProgress
                            : (pct >= 100 ? ItemStatus.Succeeded : ItemStatus.None)
                    });
                }
            }

            _seriesPage = Math.Max(1, overview.Page);
            var totalPages = Math.Max(1, overview.TotalPages);
            opts.PrevSeriesPageButton.IsEnabled = _seriesPage > 1;
            opts.NextSeriesPageButton.IsEnabled = _seriesPage < totalPages;
            opts.SeriesCaption.Caption = LuminaLocalization.Format(
                lang,
                "dash.seriesCaptionPaged",
                _seriesPage,
                totalPages,
                overview.TotalFilteredSeries);

            if (overview.Series.Count == 0)
            {
                opts.SeriesProgressList.Add(new GenericListItem(
                    IconNames.tv,
                    LuminaLocalization.T("dash.emptySeriesTitle", lang),
                    LuminaLocalization.T("dash.emptySeriesDesc", lang))
                {
                    IconMode = ItemListIconMode.SmallInCircle,
                    Status = ItemStatus.None
                });
                return;
            }

            var autoOnText = LuminaLocalization.T("dash.autoOn", lang);
            var autoOffText = LuminaLocalization.T("dash.autoOff", lang);
            var epDetailsText = LuminaLocalization.T("dash.btn.epDetails", lang);
            var translateSeriesText = LuminaLocalization.T("dash.btn.translateSeries", lang);

            var showLibraryTag = string.Equals(_selectedLibraryFilter, "ALL", StringComparison.OrdinalIgnoreCase);

            foreach (var ser in overview.Series)
            {
                if (ser.SeriesId > 0 && !string.IsNullOrWhiteSpace(ser.SeriesName))
                {
                    _seriesNameCache[ser.SeriesId] = ser.SeriesName;
                }

                var pct = Math.Clamp(ser.IntroPercent, 0, 100);
                var sidText = ser.SeriesId.ToString(CultureInfo.InvariantCulture);
                var primaryText = showLibraryTag && !string.IsNullOrWhiteSpace(ser.LibraryName)
                    ? $"{ser.SeriesName} [{ser.LibraryName}]"
                    : ser.SeriesName;

                var serItem = new GenericListItem(
                    IconNames.tv,
                    primaryText,
                    BuildSeriesSecondaryText(ser, lang))
                {
                    IconMode = ItemListIconMode.SmallInCircle,
                    Status = ser.IsActive
                        ? ItemStatus.InProgress
                        : (pct >= 100 ? ItemStatus.Succeeded : ItemStatus.None),
                    HasPercentage = true,
                    PercentComplete = pct,
                    Tag = new TagItem($"{pct}%", TagTypes.Light, pct >= 100 ? "#52B54B" : null),
                    Toggle = new ToggleButtonItem(ser.SubtitleAutoEnabled ? autoOnText : autoOffText)
                    {
                        IsChecked = ser.SubtitleAutoEnabled,
                        CommandId = $"ToggleAutoSeries:{sidText}",
                        ItemData = sidText,
                        IsEnabled = true
                    },
                    Button1 = new ButtonItem(epDetailsText)
                    {
                        CommandId = $"OpenSeriesDetails:{sidText}",
                        ItemData = sidText,
                        Icon = IconNames.list
                    },
                    Button2 = new ButtonItem(translateSeriesText)
                    {
                        CommandId = $"TranslateSeries:{sidText}",
                        ItemData = sidText,
                        Icon = IconNames.translate,
                        ConfirmationPrompt = LuminaLocalization.Format(lang, "dash.btn.translateSeriesConfirm", ser.SeriesName),
                        IsEnabled = ser.SubtitleSourceCount > 0
                    }
                };

                opts.SeriesProgressList.Add(serItem);
            }
        }

        private static GenericListItem BuildActiveTaskListItem(DashboardActiveTaskInfo task, LuminaLanguage lang)
        {
            var isSubtitle = string.Equals(task.TaskType, "Subtitle", StringComparison.OrdinalIgnoreCase);
            var isQueued = string.Equals(task.State, "Queued", StringComparison.OrdinalIgnoreCase);
            var pct = Math.Clamp(task.Percent, 0, 100);

            var typeLabel = !string.IsNullOrWhiteSpace(task.TaskTypeLabel)
                ? task.TaskTypeLabel
                : LuminaLocalization.T(isSubtitle ? "tab.subtitle" : "tab.intro", lang);

            var title = $"[{typeLabel}] {task.SeriesName}";
            if (!string.IsNullOrWhiteSpace(task.EpisodeLabel) &&
                !string.Equals(task.EpisodeLabel, task.SeriesName, StringComparison.OrdinalIgnoreCase))
            {
                title += $" · {task.EpisodeLabel}";
            }

            if (!string.IsNullOrWhiteSpace(task.LibraryName))
            {
                title += $" [{task.LibraryName}]";
            }

            var detailParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(task.Stage))
            {
                detailParts.Add(LuminaLocalization.ToLocaleText(task.Stage, lang));
            }
            else if (isQueued)
            {
                detailParts.Add(LuminaLocalization.T("dash.activeStateQueued", lang));
            }

            if (task.TotalBatches > 0)
            {
                detailParts.Add(LuminaLocalization.Format(
                    lang,
                    "dash.activeBatchProgress",
                    task.CompletedBatches,
                    task.TotalBatches,
                    task.TranslatedLines,
                    task.TotalLines));
            }
            else if (task.TotalLines > 0)
            {
                detailParts.Add(LuminaLocalization.Format(
                    lang,
                    "dash.activeLinesProgress",
                    task.TranslatedLines,
                    task.TotalLines));
            }

            detailParts.Add(FormatElapsed(task.ElapsedSeconds, lang));

            var tagText = isQueued && pct == 0
                ? LuminaLocalization.T("dash.activeStateQueued", lang)
                : $"{pct}%";

            return new GenericListItem(
                isSubtitle ? IconNames.translate : IconNames.speed,
                title,
                string.Join(" · ", detailParts.Where(p => !string.IsNullOrWhiteSpace(p))))
            {
                IconMode = ItemListIconMode.SmallInCircle,
                Status = ItemStatus.InProgress,
                HasPercentage = true,
                PercentComplete = pct,
                Tag = new TagItem(tagText, TagTypes.Light)
            };
        }

        private static string BuildSubtitleStatusLine(DashboardSummarySnapshot summary, LuminaLanguage lang)
        {
            var autoPart = LuminaLocalization.Format(lang, "dash.subSummaryAutoCount", summary.SubtitleAutoCount);
            if (summary.SubtitleRunning || summary.SubtitleActiveCount > 0)
            {
                var baseText = !string.IsNullOrWhiteSpace(summary.SubtitleStatusText)
                    ? summary.SubtitleStatusText
                    : LuminaLocalization.T("dash.idle", lang);
                var countsPart = LuminaLocalization.Format(
                    lang,
                    "dash.subSummaryActiveCounts",
                    summary.SubtitleRunningCount,
                    summary.SubtitleQueuedCount,
                    summary.SubtitleCompletedCount,
                    summary.SubtitleFailedCount);
                return summary.SubtitleAutoCount > 0
                    ? $"{baseText} · {countsPart} · {autoPart}"
                    : $"{baseText} · {countsPart}";
            }

            if (!summary.SubtitleFeatureEnabled)
            {
                return LuminaLocalization.T("dash.notEnabled", lang);
            }

            var readyBase = !string.IsNullOrWhiteSpace(summary.SubtitleStatusText)
                ? summary.SubtitleStatusText
                : LuminaLocalization.T("dash.ready", lang);
            return $"{readyBase} · {autoPart}";
        }

        private static string BuildSeriesSecondaryText(DashboardSeriesSummary ser, LuminaLanguage lang)
        {
            var introMeta = LuminaLocalization.Format(
                lang,
                "dash.seriesIntroMeta",
                ser.AnalyzedEpisodes,
                ser.TotalEpisodes,
                ser.IntroCount,
                ser.OutroCount);

            var subMeta = ser.SubtitleExternalCount > 0 && ser.SubtitleEmbeddedCount > 0
                ? LuminaLocalization.Format(lang, "dash.seriesSubBoth", ser.SubtitleSourceCount, ser.SubtitleExternalCount, ser.SubtitleEmbeddedCount, ser.SubtitleTranslatedCount)
                : ser.SubtitleEmbeddedCount > 0
                    ? LuminaLocalization.Format(lang, "dash.seriesSubEmb", ser.SubtitleEmbeddedCount, ser.SubtitleTranslatedCount)
                    : ser.SubtitleExternalCount > 0
                        ? LuminaLocalization.Format(lang, "dash.seriesSubExt", ser.SubtitleExternalCount, ser.SubtitleTranslatedCount)
                        : ser.SubtitleTranslatedCount > 0
                            ? LuminaLocalization.Format(lang, "dash.seriesSubTranslatedOnly", ser.SubtitleTranslatedCount)
                            : LuminaLocalization.T("dash.seriesSubNone", lang);

            var activeSuffix = ser.IsActive && !string.IsNullOrWhiteSpace(ser.ActiveText)
                ? $" · {ser.ActiveText}"
                : string.Empty;

            return $"{introMeta} · {subMeta}{activeSuffix}";
        }

        private bool UpdateLibraryFilterChoices(DashboardOptions opts, IEnumerable<DashboardLibrarySummary> libs, LuminaLanguage lang)
        {
            var list = new List<EditorSelectOption>
            {
                new() { Value = "ALL", Name = LuminaLocalization.T("dash.allLibs", lang), IsEnabled = true }
            };

            string matchedCanonicalValue = null;
            if (libs != null)
            {
                foreach (var lib in libs)
                {
                    if (lib == null)
                    {
                        continue;
                    }

                    var val = !string.IsNullOrWhiteSpace(lib.LibraryId) ? lib.LibraryId : lib.LibraryName;
                    var name = !string.IsNullOrWhiteSpace(lib.LibraryName) ? lib.LibraryName : val;
                    if (string.IsNullOrWhiteSpace(val))
                    {
                        continue;
                    }

                    if (list.All(x => !string.Equals(x.Value, val, StringComparison.OrdinalIgnoreCase)))
                    {
                        list.Add(new EditorSelectOption { Value = val, Name = name, IsEnabled = true });
                    }

                    if (matchedCanonicalValue == null &&
                        !string.Equals(_selectedLibraryFilter, "ALL", StringComparison.OrdinalIgnoreCase) &&
                        (string.Equals(_selectedLibraryFilter, val, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(_selectedLibraryFilter, name, StringComparison.OrdinalIgnoreCase)))
                    {
                        matchedCanonicalValue = val;
                    }
                }
            }

            opts.LibraryFilterList = list;

            var resetToAll = false;
            if (string.Equals(_selectedLibraryFilter, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                _selectedLibraryFilter = "ALL";
            }
            else if (matchedCanonicalValue != null)
            {
                _selectedLibraryFilter = matchedCanonicalValue;
            }
            else if (list.Count > 1)
            {
                _selectedLibraryFilter = "ALL";
                resetToAll = true;
            }
            else
            {
                _selectedLibraryFilter = "ALL";
            }

            opts.SelectedLibraryFilter = _selectedLibraryFilter;
            return resetToAll;
        }

        private void EnsureOptionElements(DashboardOptions opts, LuminaLanguage lang)
        {
            opts.ActiveCaption ??= new CaptionItem(LuminaLocalization.T("dash.activeCaption", lang)) { Icon = IconNames.speed, IsVisible = false };
            opts.ActiveTasksList ??= new GenericItemList();
            opts.StartDetectionButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.startIntro", lang)) { Icon = IconNames.play_arrow, CommandId = "StartIntroDetection" };
            opts.StopDetectionButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.stopIntro", lang)) { Icon = IconNames.stop, CommandId = "StopIntroDetection" };
            opts.RunAutoSubtitleButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.autoSub", lang)) { Icon = IconNames.translate, CommandId = "StartAutoSubtitle" };
            opts.RebuildSearchButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.rebuildSearch", lang)) { Icon = IconNames.manage_search, CommandId = "RebuildSearchIndex" };
            opts.RefreshDashboardButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.refresh", lang)) { Icon = IconNames.refresh, CommandId = "RefreshDashboard" };
            opts.OpenUpdateDialogButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.update", lang)) { Icon = IconNames.system_update, CommandId = "OpenUpdateDialog" };
            opts.Spacer1 ??= new SpacerItem(SpacerSize.Small);
            opts.LibraryCaption ??= new CaptionItem(LuminaLocalization.T("dash.libCaption", lang)) { Icon = IconNames.folder_special };
            opts.LibraryProgressList ??= new GenericItemList();
            opts.Spacer2 ??= new SpacerItem(SpacerSize.Small);
            opts.SeriesCaption ??= new CaptionItem(LuminaLocalization.T("dash.seriesCaption", lang)) { Icon = IconNames.tv };
            opts.SearchSeriesButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.searchSeries", lang)) { Icon = IconNames.search, CommandId = "SearchSeries" };
            opts.ClearSeriesSearchButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.clearSearch", lang)) { Icon = IconNames.filter_alt_off, CommandId = "ClearSeriesSearch" };
            opts.PrevSeriesPageButton ??= new ButtonItem(LuminaLocalization.T("dash.prevPage", lang)) { Icon = IconNames.navigate_before, CommandId = "DashboardPrevPage" };
            opts.NextSeriesPageButton ??= new ButtonItem(LuminaLocalization.T("dash.nextPage", lang)) { Icon = IconNames.navigate_next, CommandId = "DashboardNextPage" };
            opts.SeriesProgressList ??= new GenericItemList();
            opts.SpacerUsage ??= new SpacerItem(SpacerSize.Small);
            opts.ApiUsageCaption ??= new CaptionItem(LuminaLocalization.T("dash.usageCaption", lang)) { Icon = IconNames.analytics };
            opts.ResetApiUsageButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.resetUsage", lang)) { Icon = IconNames.delete, CommandId = "ResetApiUsage" };
            opts.Spacer3 ??= new SpacerItem(SpacerSize.Small);
            opts.UpdateCaption ??= new CaptionItem(LuminaLocalization.T("dash.updateCaption", lang)) { Icon = IconNames.system_update };
            opts.CheckUpdateButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.checkUpdate", lang)) { Icon = IconNames.update, CommandId = "CheckPluginUpdate" };
            opts.InstallUpdateButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.installUpdate", lang)) { Icon = IconNames.cloud_download, CommandId = "InstallPluginUpdate" };
            opts.OpenUpdateSettingsButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.updateSettings", lang)) { Icon = IconNames.settings, CommandId = "OpenUpdateSettings" };
            opts.RestartEmbyButton ??= new ButtonItem(LuminaLocalization.T("dash.btn.restartEmby", lang)) { Icon = IconNames.restart_alt, CommandId = "RestartEmbyServer" };

            opts.ActiveCaption.Caption = LuminaLocalization.T("dash.activeCaption", lang);
            opts.LibraryCaption.Caption = LuminaLocalization.T("dash.libCaption", lang);
            opts.SeriesCaption.Caption = LuminaLocalization.T("dash.seriesCaption", lang);
            opts.ApiUsageCaption.Caption = LuminaLocalization.T("dash.usageCaption", lang);
            opts.ResetApiUsageButton.Caption = LuminaLocalization.T("dash.btn.resetUsage", lang);
            opts.ResetApiUsageButton.ConfirmationPrompt = LuminaLocalization.T("dash.btn.resetUsageConfirm", lang);
            opts.UpdateCaption.Caption = LuminaLocalization.T("dash.updateCaption", lang);
            opts.StartDetectionButton.Caption = LuminaLocalization.T("dash.btn.startIntro", lang);
            opts.StopDetectionButton.Caption = LuminaLocalization.T("dash.btn.stopIntro", lang);
            opts.RunAutoSubtitleButton.Caption = LuminaLocalization.T("dash.btn.autoSub", lang);
            opts.RebuildSearchButton.Caption = LuminaLocalization.T("dash.btn.rebuildSearch", lang);
            opts.RefreshDashboardButton.Caption = LuminaLocalization.T("dash.btn.refresh", lang);
            opts.SearchSeriesButton.Caption = LuminaLocalization.T("dash.btn.searchSeries", lang);
            opts.ClearSeriesSearchButton.Caption = LuminaLocalization.T("dash.btn.clearSearch", lang);
            opts.PrevSeriesPageButton.Caption = LuminaLocalization.T("dash.prevPage", lang);
            opts.NextSeriesPageButton.Caption = LuminaLocalization.T("dash.nextPage", lang);
            opts.CheckUpdateButton.Caption = LuminaLocalization.T("dash.btn.checkUpdate", lang);
            opts.InstallUpdateButton.Caption = LuminaLocalization.T("dash.btn.installUpdate", lang);
            opts.OpenUpdateSettingsButton.Caption = LuminaLocalization.T("dash.btn.updateSettings", lang);
            opts.RestartEmbyButton.Caption = LuminaLocalization.T("dash.btn.restartEmby", lang);
        }

        private void UpdatePluginUpdateSection(DashboardOptions opts, LuminaLanguage lang)
        {
            var svc = _plugin.UpdateService;
            var hasService = svc != null;
            var snap = svc?.GetSnapshot() ?? new PluginUpdateSnapshot
            {
                State = PluginUpdateState.Idle,
                CurrentVersion = PluginUpdateService.FormatVersion(_plugin.Version ?? typeof(Plugin).Assembly.GetName().Version),
                ReleaseUrl = PluginUpdateService.RepoHtmlUrl
            };

            var currentVer = !string.IsNullOrWhiteSpace(snap.CurrentVersion) ? snap.CurrentVersion : "0.0.0";
            var latestVer = !string.IsNullOrWhiteSpace(snap.LatestVersion) ? snap.LatestVersion : currentVer;
            var installedVer = !string.IsNullOrWhiteSpace(snap.InstalledVersion) ? snap.InstalledVersion : latestVer;
            var errText = !string.IsNullOrWhiteSpace(snap.ErrorMessage)
                ? LuminaLocalization.ToLocaleText(snap.ErrorMessage.Trim(), lang)
                : LuminaLocalization.ToLocaleText(snap.StatusMessage ?? string.Empty, lang);

            // Conditional top notice banner (ONLY for UpdateAvailable / Downloading / Installing / PendingRestart / Failed)
            var showNotice = snap.State == PluginUpdateState.UpdateAvailable ||
                             snap.State == PluginUpdateState.Downloading ||
                             snap.State == PluginUpdateState.Installing ||
                             snap.State == PluginUpdateState.PendingRestart ||
                             snap.State == PluginUpdateState.Failed;
            opts.HasUpdateNotice = showNotice;
            if (showNotice)
            {
                var (noticeText, noticeLevel) = snap.State switch
                {
                    PluginUpdateState.UpdateAvailable => (
                        LuminaLocalization.Format(lang, "dash.update.noticeAvailable", latestVer, currentVer),
                        ItemStatus.Warning),
                    PluginUpdateState.Downloading => (
                        LuminaLocalization.Format(lang, "dash.update.noticeDownloading", latestVer, Math.Clamp(snap.DownloadPercent, 0, 100)),
                        ItemStatus.InProgress),
                    PluginUpdateState.Installing => (
                        LuminaLocalization.Format(lang, "dash.update.noticeInstalling", latestVer),
                        ItemStatus.InProgress),
                    PluginUpdateState.PendingRestart => (
                        LuminaLocalization.Format(lang, "dash.update.noticePendingRestart", installedVer, currentVer),
                        ItemStatus.Succeeded),
                    PluginUpdateState.Failed => (
                        LuminaLocalization.Format(lang, "dash.update.noticeFailed", errText),
                        ItemStatus.Failed),
                    _ => (string.Empty, ItemStatus.None)
                };

                opts.UpdateNoticeStatus = new StatusItem(
                    LuminaLocalization.T("dash.updateNotice", lang),
                    noticeText,
                    noticeLevel);
            }
            else
            {
                opts.UpdateNoticeStatus = new StatusItem(
                    LuminaLocalization.T("dash.updateNotice", lang),
                    string.Empty,
                    ItemStatus.None);
            }

            // Dynamic top action bar button caption
            if (snap.IsBusy)
            {
                opts.OpenUpdateDialogButton.Caption = LuminaLocalization.T("dash.btn.updating", lang);
            }
            else if (snap.HasUpdate && !string.IsNullOrWhiteSpace(snap.LatestVersion))
            {
                opts.OpenUpdateDialogButton.Caption = LuminaLocalization.Format(lang, "dash.btn.updateVersion", snap.LatestVersion);
            }
            else if (snap.PendingRestart || snap.State == PluginUpdateState.PendingRestart)
            {
                opts.OpenUpdateDialogButton.Caption = LuminaLocalization.T("dash.btn.pendingRestart", lang);
            }
            else
            {
                opts.OpenUpdateDialogButton.Caption = LuminaLocalization.T("dash.btn.update", lang);
            }

            opts.OpenUpdateDialogButton.IsEnabled = true;

            // Bottom version & update status card
            var verParts = new List<string>
            {
                LuminaLocalization.Format(lang, "dash.update.verPrefix", currentVer)
            };

            ItemStatus verStatusLevel;
            switch (snap.State)
            {
                case PluginUpdateState.Checking:
                    verParts.Add(LuminaLocalization.T("dash.update.stateChecking", lang));
                    verStatusLevel = ItemStatus.InProgress;
                    break;
                case PluginUpdateState.UpdateAvailable:
                    verParts.Add(LuminaLocalization.Format(lang, "dash.update.stateAvailable", latestVer));
                    verStatusLevel = ItemStatus.Warning;
                    break;
                case PluginUpdateState.Downloading:
                    verParts.Add(LuminaLocalization.Format(lang, "dash.update.stateDownloading", latestVer, Math.Clamp(snap.DownloadPercent, 0, 100)));
                    verStatusLevel = ItemStatus.InProgress;
                    break;
                case PluginUpdateState.Installing:
                    verParts.Add(LuminaLocalization.Format(lang, "dash.update.stateInstalling", latestVer));
                    verStatusLevel = ItemStatus.InProgress;
                    break;
                case PluginUpdateState.PendingRestart:
                    verParts.Add(LuminaLocalization.Format(lang, "dash.update.statePendingRestart", installedVer));
                    verStatusLevel = ItemStatus.Succeeded;
                    break;
                case PluginUpdateState.UpToDate:
                    verParts.Add(LuminaLocalization.T("dash.update.stateUpToDate", lang));
                    verStatusLevel = ItemStatus.Succeeded;
                    break;
                case PluginUpdateState.Failed:
                    verParts.Add(LuminaLocalization.Format(lang, "dash.update.stateFailed", errText));
                    verStatusLevel = ItemStatus.Failed;
                    break;
                default:
                    verParts.Add(LuminaLocalization.T("dash.update.stateIdle", lang));
                    verStatusLevel = ItemStatus.None;
                    break;
            }

            if (snap.CheckedAt.HasValue && snap.State != PluginUpdateState.Checking)
            {
                var checkedTime = snap.CheckedAt.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                verParts.Add(LuminaLocalization.Format(lang, "dash.update.checkedAt", checkedTime));
            }

            opts.PluginVersionStatus = new StatusItem(
                LuminaLocalization.T("dash.pluginVersion", lang),
                string.Join(" · ", verParts),
                verStatusLevel);

            // Bottom update buttons
            opts.CheckUpdateButton.IsEnabled = hasService && !snap.IsBusy;
            opts.InstallUpdateButton.IsEnabled = hasService && snap.HasUpdate && !snap.IsBusy;
            opts.InstallUpdateButton.ConfirmationPrompt = snap.HasUpdate && !string.IsNullOrWhiteSpace(snap.LatestVersion)
                ? LuminaLocalization.Format(lang, "dash.btn.installUpdateConfirmVer", snap.LatestVersion)
                : LuminaLocalization.T("dash.btn.installUpdateConfirm", lang);
            opts.OpenUpdateSettingsButton.IsEnabled = true;

            var canRestart = hasService && snap.PendingRestart && snap.CanRestartServer;
            opts.CanRestartForUpdate = canRestart;
            opts.RestartEmbyButton.IsVisible = canRestart;
            opts.RestartEmbyButton.IsEnabled = canRestart;
            opts.RestartEmbyButton.ConfirmationPrompt = LuminaLocalization.T("dash.btn.restartEmbyConfirm", lang);
        }

        private void UpdateApiUsageSection(DashboardOptions opts, LuminaLanguage lang)
        {
            var snap = _plugin.LogRepository?.GetApiUsageSummary(7);
            var (recentLine, totalLine, hasData) = DashboardDataService.BuildApiUsageCardLines(snap, lang);
            var recentStatus = !hasData
                ? ItemStatus.None
                : (snap != null && snap.RecentFailureRatePercent >= 30.0 ? ItemStatus.Warning : ItemStatus.Succeeded);

            opts.ApiUsageRecentStatus = new StatusItem(
                LuminaLocalization.T("dash.usageRecentLabel", lang),
                recentLine,
                recentStatus);

            opts.ApiUsageTotalStatus = new StatusItem(
                LuminaLocalization.T("dash.usageTotalLabel", lang),
                totalLine,
                hasData ? ItemStatus.Succeeded : ItemStatus.None);

            opts.ResetApiUsageButton.IsEnabled = hasData && _plugin.LogRepository != null;
        }

        private string ResolveSeriesDisplayName(long seriesId, LuminaLanguage lang)
        {
            if (_seriesNameCache.TryGetValue(seriesId, out var cached) && !string.IsNullOrWhiteSpace(cached))
            {
                return cached;
            }

            try
            {
                var item = _plugin.LibraryManager?.GetItemById(seriesId);
                if (!string.IsNullOrWhiteSpace(item?.Name))
                {
                    _seriesNameCache[seriesId] = item.Name;
                    return item.Name;
                }
            }
            catch
            {
                // ignore lookup failure
            }

            return $"{LuminaLocalization.T("dash.unknownSeries", lang)} #{seriesId}";
        }

        private static bool IsSeriesCommand(string commandId, string prefix)
        {
            return string.Equals(commandId, prefix, StringComparison.Ordinal) ||
                   commandId.StartsWith(prefix + ":", StringComparison.Ordinal);
        }

        private static bool TryParseSeriesId(string commandId, string itemId, string data, out long seriesId)
        {
            seriesId = 0;
            if (!string.IsNullOrWhiteSpace(commandId))
            {
                var sep = commandId.IndexOf(':');
                if (sep >= 0 && sep + 1 < commandId.Length &&
                    TryParsePositiveLong(commandId.Substring(sep + 1), out seriesId))
                {
                    return true;
                }
            }

            if (TryParsePositiveLong(data, out seriesId))
            {
                return true;
            }

            return TryParsePositiveLong(itemId, out seriesId);
        }

        private static bool TryParsePositiveLong(string raw, out long value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var cleaned = raw.Trim().Trim('"');
            return long.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value > 0;
        }

        private static string NormalizeLibraryFilter(string raw)
        {
            return string.IsNullOrWhiteSpace(raw) ? "ALL" : raw.Trim();
        }

        private static int MapInitialPageSize(int configured)
        {
            foreach (var candidate in SupportedPageSizes)
            {
                if (configured <= candidate)
                {
                    return candidate;
                }
            }

            return SupportedPageSizes[SupportedPageSizes.Length - 1];
        }

        private static int ParseSupportedPageSize(string raw, int fallback)
        {
            if (int.TryParse(raw?.Trim().Trim('"'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
                SupportedPageSizes.Contains(parsed))
            {
                return parsed;
            }

            return fallback;
        }

        private static string FormatElapsed(int elapsedSeconds, LuminaLanguage lang)
        {
            var safe = Math.Max(0, elapsedSeconds);
            if (safe >= 60)
            {
                return LuminaLocalization.Format(lang, "dash.elapsedMin", safe / 60, safe % 60);
            }

            return LuminaLocalization.Format(lang, "dash.elapsed", safe);
        }

        private static ItemStatus MapStatus(DetectionState state)
        {
            return state switch
            {
                DetectionState.Running => ItemStatus.InProgress,
                DetectionState.Completed => ItemStatus.Succeeded,
                DetectionState.Failed => ItemStatus.Failed,
                DetectionState.Cancelled => ItemStatus.None,
                _ => ItemStatus.None
            };
        }

        public override void Dispose()
        {
            lock (_uiLock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                DashboardDataService.OverviewCacheUpdated -= OnOverviewCacheUpdated;

                if (_plugin.IntroDetectionEngine != null)
                {
                    _plugin.IntroDetectionEngine.ProgressTracker.ProgressUpdated -= OnDetectionProgressUpdated;
                }

                if (_plugin.SubtitleTranslationService != null)
                {
                    _plugin.SubtitleTranslationService.ProgressTracker.ProgressUpdated -= OnSubtitleProgressUpdated;
                }

                if (_plugin.SearchIndexService != null)
                {
                    _plugin.SearchIndexService.StatsChanged -= OnSearchStatsChanged;
                }

                if (_plugin.UpdateService != null)
                {
                    _plugin.UpdateService.StatusChanged -= OnPluginUpdateStatusChanged;
                }

                if (_plugin.LogRepository != null)
                {
                    _plugin.LogRepository.UsageUpdated -= OnApiUsageUpdated;
                }
            }

            base.Dispose();
        }
    }
}
