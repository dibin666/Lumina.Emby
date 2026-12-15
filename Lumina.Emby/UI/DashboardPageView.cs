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
        private readonly HashSet<long> _expandedSeriesIds = new();
        private readonly Dictionary<long, string> _seriesNameCache = new();
        private readonly object _uiLock = new();

        private string _selectedLibraryFilter = "ALL";
        private string _seriesSearchKeyword = string.Empty;
        private int _seriesPage = 1;
        private int _seriesPageSize;
        private string _operationFeedbackMessage = string.Empty;
        private ItemStatus _operationFeedbackStatus = ItemStatus.None;
        private bool _waitingForRefreshFeedback;
        private volatile bool _disposed;

        public override string Caption => "Lumina.Emby";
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

            RefreshOptionsInPlace();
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
                    _operationFeedbackMessage = LuminaLocalization.T("dash.fb.refreshCompleted");
                    _operationFeedbackStatus = ItemStatus.Succeeded;
                }
            }

            RefreshOptionsInPlace();
            RaiseUIViewInfoChanged();
        }

        private void OnDetectionProgressUpdated(object sender, OverallProgressSnapshot snapshot)
        {
            if (_disposed)
            {
                return;
            }

            RefreshOptionsInPlace(snapshot);
            RaiseUIViewInfoChanged();
        }

        private void OnSubtitleProgressUpdated(object sender, SubtitleOverallSnapshot snapshot)
        {
            if (_disposed)
            {
                return;
            }

            RefreshOptionsInPlace();
            RaiseUIViewInfoChanged();
        }

        private void OnSearchStatsChanged(object sender, SearchIndexStats stats)
        {
            if (_disposed)
            {
                return;
            }

            RefreshOptionsInPlace();
            RaiseUIViewInfoChanged();
        }

        public override void OnDialogResult(IPluginUIView dialogView, bool completedOk, object data)
        {
            if (_disposed)
            {
                return;
            }

            lock (_uiLock)
            {
                var lang = LuminaLocalization.GetCurrentLanguage();
                if (data is string message && !string.IsNullOrWhiteSpace(message))
                {
                    _operationFeedbackMessage = LuminaLocalization.ToLocaleText(message.Trim(), lang);
                    _operationFeedbackStatus = completedOk ? ItemStatus.Succeeded : ItemStatus.None;
                }
                else if (data is TranslateSeriesResult translateResult && !string.IsNullOrWhiteSpace(translateResult.Message))
                {
                    _operationFeedbackMessage = LuminaLocalization.ToLocaleText(translateResult.Message, lang);
                    _operationFeedbackStatus = translateResult.Accepted ? ItemStatus.Succeeded : ItemStatus.Warning;
                }
                else if (data is SubtitleJobSnapshot job)
                {
                    var isFailed = string.Equals(job.State, "Failed", StringComparison.OrdinalIgnoreCase);
                    var target = !string.IsNullOrWhiteSpace(job.EpisodeLabel) ? job.EpisodeLabel : job.SeriesName;
                    _operationFeedbackMessage = isFailed
                        ? LuminaLocalization.ToLocaleText(!string.IsNullOrWhiteSpace(job.ErrorMessage) ? job.ErrorMessage : job.Stage, lang)
                        : LuminaLocalization.Format(lang, "sub.msg.epSubmitted", target);
                    _operationFeedbackStatus = isFailed ? ItemStatus.Failed : ItemStatus.Succeeded;
                }
                else if (completedOk)
                {
                    _operationFeedbackMessage = LuminaLocalization.T("dash.fb.dialogCompleted", lang);
                    _operationFeedbackStatus = ItemStatus.Succeeded;
                }
            }

            if (completedOk)
            {
                // Stale-while-revalidate: keeps current UI data visible while updating counts asynchronously.
                DashboardDataService.InvalidateDashboardCache();
            }

            RefreshOptionsInPlace();
            RaiseUIViewInfoChanged();
        }

        protected internal virtual IPluginUIView HandleOpenSeriesDetails(long seriesId)
        {
            if (seriesId <= 0)
            {
                return null;
            }

            // WIRE_SERIES_DIALOG: replace inline SubItems expansion fallback with:
            // return new SeriesEpisodesDialogView(_plugin, seriesId, allowAdminActions: true, user: User);
            lock (_uiLock)
            {
                var lang = LuminaLocalization.GetCurrentLanguage();
                if (!_expandedSeriesIds.Remove(seriesId))
                {
                    _expandedSeriesIds.Add(seriesId);
                    var name = ResolveSeriesDisplayName(seriesId, lang);
                    _operationFeedbackMessage = LuminaLocalization.Format(lang, "dash.fb.seriesDetailsExpanded", name);
                    _operationFeedbackStatus = ItemStatus.None;
                }
                else
                {
                    _operationFeedbackMessage = string.Empty;
                    _operationFeedbackStatus = ItemStatus.None;
                }
            }

            RefreshOptionsInPlace();
            return this;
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
                        _operationFeedbackMessage = LuminaLocalization.T("api.subNotReady", lang);
                        _operationFeedbackStatus = ItemStatus.Failed;
                    }
                    else
                    {
                        var enabled = DashboardDataService.ToggleAutoSubtitleSeries(toggleSid, plugin: _plugin);
                        var seriesName = ResolveSeriesDisplayName(toggleSid, lang);
                        _operationFeedbackMessage = LuminaLocalization.Format(
                            lang,
                            enabled ? "dash.fb.autoEnabled" : "dash.fb.autoDisabled",
                            seriesName);
                        _operationFeedbackStatus = ItemStatus.Succeeded;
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
                    _operationFeedbackMessage = result?.Message ?? LuminaLocalization.T("sub.msg.noSubFound", lang);
                    _operationFeedbackStatus = result != null && result.Accepted
                        ? ItemStatus.Succeeded
                        : (_plugin.SubtitleTranslationService == null ? ItemStatus.Failed : ItemStatus.Warning);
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
                            _operationFeedbackMessage = LuminaLocalization.T("api.introStarted", lang);
                            _operationFeedbackStatus = ItemStatus.Succeeded;
                        }
                        else
                        {
                            _operationFeedbackMessage = LuminaLocalization.T("api.introNotReady", lang);
                            _operationFeedbackStatus = ItemStatus.Failed;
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
                            _operationFeedbackMessage = LuminaLocalization.T("api.introStopped", lang);
                            _operationFeedbackStatus = ItemStatus.None;
                        }
                        else
                        {
                            _operationFeedbackMessage = LuminaLocalization.T("api.introNotReady", lang);
                            _operationFeedbackStatus = ItemStatus.Failed;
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
                            _operationFeedbackMessage = LuminaLocalization.T("api.subAutoStarted", lang);
                            _operationFeedbackStatus = ItemStatus.Succeeded;
                        }
                        else
                        {
                            _operationFeedbackMessage = LuminaLocalization.T("api.subNotReady", lang);
                            _operationFeedbackStatus = ItemStatus.Failed;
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
                            _operationFeedbackMessage = LuminaLocalization.T("api.searchNotReady", lang);
                            _operationFeedbackStatus = ItemStatus.Failed;
                        }
                        else if (svc.IsIndexing)
                        {
                            _operationFeedbackMessage = LuminaLocalization.T("dash.fb.searchAlreadyRunning", lang);
                            _operationFeedbackStatus = ItemStatus.InProgress;
                        }
                        else
                        {
                            _ = Task.Run(() => svc.RebuildFullIndexAsync(null, default));
                            _operationFeedbackMessage = LuminaLocalization.T("api.searchStarted", lang);
                            _operationFeedbackStatus = ItemStatus.Succeeded;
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
                        _operationFeedbackMessage = LuminaLocalization.T(
                            started ? "dash.fb.refreshStarted" : "dash.fb.refreshInFlight",
                            lang);
                        _operationFeedbackStatus = ItemStatus.InProgress;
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
            var collapseText = LuminaLocalization.T("dash.collapseEps", lang);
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
                var isExpanded = _expandedSeriesIds.Contains(ser.SeriesId);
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
                    Button1 = new ButtonItem(isExpanded ? collapseText : epDetailsText)
                    {
                        CommandId = $"OpenSeriesDetails:{sidText}",
                        ItemData = sidText,
                        Icon = isExpanded ? IconNames.expand_less : IconNames.list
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

                if (isExpanded)
                {
                    serItem.SubItems = BuildInlineEpisodeSubItems(ser.SeriesId, lang);
                }

                opts.SeriesProgressList.Add(serItem);
            }
        }

        private List<GenericListItem> BuildInlineEpisodeSubItems(long seriesId, LuminaLanguage lang)
        {
            var details = DashboardDataService.GetSeriesDetails(seriesId, lang, _plugin);
            if (details == null || details.Episodes.Count == 0)
            {
                return new List<GenericListItem>
                {
                    new(IconNames.info, LuminaLocalization.T("dash.epEmpty", lang), LuminaLocalization.T("dash.epEmptyDesc", lang))
                    {
                        IconMode = ItemListIconMode.SmallRegular,
                        Status = ItemStatus.None
                    }
                };
            }

            var items = new List<GenericListItem>(details.Episodes.Count);
            foreach (var ep in details.Episodes)
            {
                var subMeta = ep.ExternalSubtitleCount > 0 && ep.EmbeddedSubtitleCount > 0
                    ? LuminaLocalization.Format(lang, "dash.epSubBoth", ep.TranslatableSubtitleCount, ep.ExternalSubtitleCount, ep.EmbeddedSubtitleCount)
                    : ep.EmbeddedSubtitleCount > 0
                        ? LuminaLocalization.Format(lang, "dash.epSubEmb", ep.EmbeddedSubtitleCount)
                        : ep.ExternalSubtitleCount > 0
                            ? LuminaLocalization.Format(lang, "dash.epSubExt", ep.ExternalSubtitleCount)
                            : LuminaLocalization.T("dash.epSubNone", lang);

                var parts = new List<string> { ep.MarkerText, subMeta };
                if (ep.TranslatedCount > 0)
                {
                    parts.Add(LuminaLocalization.Format(lang, "dash.epTranslated", ep.TranslatedCount));
                }

                if (ep.HasActiveSubtitleJob)
                {
                    var stage = string.IsNullOrWhiteSpace(ep.ActiveSubtitleStage)
                        ? LuminaLocalization.T("dash.activeStateQueued", lang)
                        : ep.ActiveSubtitleStage;
                    parts.Add(LuminaLocalization.Format(lang, "dash.epTranslating", stage, Math.Clamp(ep.ActiveSubtitlePercent, 0, 100)));
                }

                TagItem tag = null;
                if (ep.HasActiveSubtitleJob)
                {
                    tag = new TagItem($"{Math.Clamp(ep.ActiveSubtitlePercent, 0, 100)}%", TagTypes.Light);
                }
                else if (ep.TranslatedCount > 0)
                {
                    tag = new TagItem(LuminaLocalization.Format(lang, "dash.epTranslated", ep.TranslatedCount), TagTypes.Light, "#52B54B");
                }

                items.Add(new GenericListItem(
                    ep.HasActiveSubtitleJob ? IconNames.translate : IconNames.play_arrow,
                    ep.Label,
                    string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p))))
                {
                    IconMode = ItemListIconMode.SmallRegular,
                    Status = ep.HasActiveSubtitleJob
                        ? ItemStatus.InProgress
                        : (ep.IsAnalyzed ? ItemStatus.Succeeded : ItemStatus.None),
                    HasPercentage = ep.HasActiveSubtitleJob,
                    PercentComplete = ep.HasActiveSubtitleJob ? Math.Clamp(ep.ActiveSubtitlePercent, 0, 100) : 0,
                    Tag = tag
                });
            }

            return items;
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

            opts.ActiveCaption.Caption = LuminaLocalization.T("dash.activeCaption", lang);
            opts.LibraryCaption.Caption = LuminaLocalization.T("dash.libCaption", lang);
            opts.SeriesCaption.Caption = LuminaLocalization.T("dash.seriesCaption", lang);
            opts.StartDetectionButton.Caption = LuminaLocalization.T("dash.btn.startIntro", lang);
            opts.StopDetectionButton.Caption = LuminaLocalization.T("dash.btn.stopIntro", lang);
            opts.RunAutoSubtitleButton.Caption = LuminaLocalization.T("dash.btn.autoSub", lang);
            opts.RebuildSearchButton.Caption = LuminaLocalization.T("dash.btn.rebuildSearch", lang);
            opts.RefreshDashboardButton.Caption = LuminaLocalization.T("dash.btn.refresh", lang);
            opts.SearchSeriesButton.Caption = LuminaLocalization.T("dash.btn.searchSeries", lang);
            opts.ClearSeriesSearchButton.Caption = LuminaLocalization.T("dash.btn.clearSearch", lang);
            opts.PrevSeriesPageButton.Caption = LuminaLocalization.T("dash.prevPage", lang);
            opts.NextSeriesPageButton.Caption = LuminaLocalization.T("dash.nextPage", lang);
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

            base.Dispose();
        }
    }
}
