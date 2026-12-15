using System;
using System.Collections.Generic;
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
    public sealed class DashboardPageView : PluginPageViewBase
    {
        private readonly Plugin _plugin;
        private readonly DashboardOptions _options = new();
        private readonly HashSet<long> _expandedSeriesIds = new();
        private readonly object _uiLock = new();
        private string _selectedLibraryFilter = "ALL";
        private int _seriesPage = 1;

        public override string Caption => "Lumina.Emby";
        public override string SubCaption => LuminaLocalization.T("dash.title");

        public DashboardPageView(Plugin plugin) : base(plugin.Id.ToString("N"))
        {
            _plugin = plugin;
            ShowSave = false;
            AllowSave = false;

            ContentData = _options;
            RefreshOptionsInPlace();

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
        }

        private void OnDetectionProgressUpdated(object sender, OverallProgressSnapshot snapshot)
        {
            RefreshOptionsInPlace(snapshot);
            RaiseUIViewInfoChanged();
        }

        private void OnSubtitleProgressUpdated(object sender, SubtitleOverallSnapshot snapshot)
        {
            RefreshOptionsInPlace();
            RaiseUIViewInfoChanged();
        }

        private void OnSearchStatsChanged(object sender, SearchIndexStats stats)
        {
            RefreshOptionsInPlace();
            RaiseUIViewInfoChanged();
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            if (commandId != null && commandId.StartsWith("ToggleSeriesExpand", StringComparison.Ordinal))
            {
                var idText = commandId.Contains(':')
                    ? commandId.Substring(commandId.IndexOf(':') + 1)
                    : (!string.IsNullOrWhiteSpace(data) ? data : itemId);

                if (long.TryParse(idText?.Trim().Trim('"'), out var sid))
                {
                    lock (_uiLock)
                    {
                        if (!_expandedSeriesIds.Remove(sid))
                        {
                            _expandedSeriesIds.Add(sid);
                        }
                    }
                }

                RefreshOptionsInPlace();
                RaiseUIViewInfoChanged();
                return Task.FromResult<IPluginUIView>(this);
            }

            switch (commandId)
            {
                case "StartIntroDetection":
                    _plugin.IntroDetectionEngine?.StartBackgroundRun();
                    break;
                case "StopIntroDetection":
                    _plugin.IntroDetectionEngine?.CancelActiveRun();
                    break;
                case "StartAutoSubtitle":
                    _plugin.SubtitleTranslationService?.StartAutoScanBackground();
                    break;
                case "RebuildSearchIndex":
                    var svc = _plugin.SearchIndexService;
                    if (svc != null && !svc.IsIndexing)
                    {
                        _ = Task.Run(() => svc.RebuildFullIndexAsync(null, default));
                    }

                    break;
                case "FilterLibrary":
                    lock (_uiLock)
                    {
                        var posted = (ContentData as DashboardOptions)?.SelectedLibraryFilter;
                        _selectedLibraryFilter = !string.IsNullOrWhiteSpace(posted) ? posted : "ALL";
                        _seriesPage = 1;
                    }

                    break;
                case "DashboardPrevPage":
                    lock (_uiLock)
                    {
                        _seriesPage = Math.Max(1, _seriesPage - 1);
                    }

                    break;
                case "DashboardNextPage":
                    lock (_uiLock)
                    {
                        _seriesPage++;
                    }

                    break;
                case "RefreshDashboard":
                    break;
                default:
                    return Task.FromResult<IPluginUIView>(null);
            }

            RefreshOptionsInPlace();
            RaiseUIViewInfoChanged();
            return Task.FromResult<IPluginUIView>(this);
        }

        private void RefreshOptionsInPlace(OverallProgressSnapshot precomputed = null)
        {
            lock (_uiLock)
            {
                var lang = LuminaLocalization.GetCurrentLanguage();
                var opts = ContentData as DashboardOptions ?? _options;
                ContentData = opts;

                opts.ActiveCaption.Caption = LuminaLocalization.T("dash.activeCaption", lang);
                opts.LibraryCaption.Caption = LuminaLocalization.T("dash.libCaption", lang);
                opts.SeriesCaption.Caption = LuminaLocalization.T("dash.seriesCaption", lang);
                opts.StartDetectionButton.Caption = LuminaLocalization.T("dash.btn.startIntro", lang);
                opts.StopDetectionButton.Caption = LuminaLocalization.T("dash.btn.stopIntro", lang);
                opts.RunAutoSubtitleButton.Caption = LuminaLocalization.T("dash.btn.autoSub", lang);
                opts.RebuildSearchButton.Caption = LuminaLocalization.T("dash.btn.rebuildSearch", lang);
                opts.RefreshDashboardButton.Caption = LuminaLocalization.T("dash.btn.refresh", lang);
                opts.PrevSeriesPageButton.Caption = LuminaLocalization.T("dash.prevPage", lang);
                opts.NextSeriesPageButton.Caption = LuminaLocalization.T("dash.nextPage", lang);

                var engine = _plugin.IntroDetectionEngine;
                var subSvc = _plugin.SubtitleTranslationService;
                var searchSvc = _plugin.SearchIndexService;
                var cfg = _plugin.ConfigStore?.Current ?? new PluginConfiguration();
                var snap = precomputed ?? engine?.ProgressTracker.GetSnapshot() ?? new OverallProgressSnapshot();
                var subSnap = subSvc?.ProgressTracker.GetSnapshot() ?? new SubtitleOverallSnapshot();

                var introMsg = LuminaLocalization.ToLocaleText(snap.StatusMessage, lang);
                var statusEnum = MapStatus(snap.State);
                var statusLine = snap.IsRunning
                    ? LuminaLocalization.Format(lang, "dash.introRunningLine", introMsg, snap.ActiveWorkers, snap.MaxConcurrency)
                    : (cfg.EnableIntroOutroTakeover
                        ? LuminaLocalization.Format(lang, "dash.introIdleTakeover", introMsg, cfg.MaxConcurrency)
                        : LuminaLocalization.Format(lang, "dash.introIdleOff", introMsg));

                opts.DetectionStatus = new StatusItem(LuminaLocalization.T("dash.introStatus", lang), statusLine, statusEnum);
                opts.ShowOverallProgress = snap.IsRunning || (snap.State == DetectionState.Completed && snap.TotalEpisodes > 0);

                if (opts.ShowOverallProgress)
                {
                    var pct = Math.Clamp(snap.Percent, 1, 100);
                    opts.OverallProgress = new ProgressItem(
                        pct,
                        100,
                        LuminaLocalization.Format(lang, "dash.introProgressText", snap.CompletedEpisodes, snap.TotalEpisodes, pct, snap.DetectedIntros, snap.DetectedOutros));
                }

                var subMsg = LuminaLocalization.ToLocaleText(subSnap.StatusMessage, lang);
                var subLine = subSnap.IsRunning
                    ? subMsg
                    : (cfg.EnableSubtitleTranslation
                        ? LuminaLocalization.Format(
                            lang,
                            "dash.subReadyLine",
                            cfg.SubtitleApiProvider,
                            cfg.SubtitleModelName,
                            cfg.EnableAutoSubtitleTranslate ? LuminaLocalization.T("dash.subModeAuto", lang) : LuminaLocalization.T("dash.subModeManual", lang))
                        : LuminaLocalization.T("dash.notEnabled", lang));
                opts.SubtitleStatus = new StatusItem(
                    LuminaLocalization.T("dash.subtitleStatus", lang),
                    subLine,
                    subSnap.IsRunning ? ItemStatus.InProgress : (cfg.EnableSubtitleTranslation ? ItemStatus.Succeeded : ItemStatus.None));

                opts.ActiveTasksList.Clear();
                if (snap.IsRunning)
                {
                    if (snap.ActiveItems.Count > 0)
                    {
                        foreach (var w in snap.ActiveItems)
                        {
                            var sec = Math.Max(0, (int)(DateTimeOffset.UtcNow - w.StartedAt).TotalSeconds);
                            opts.ActiveTasksList.Add(new GenericListItem(
                                IconNames.speed,
                                $"[{LuminaLocalization.T("tab.intro", lang)}] {w.SeriesName} · {w.EpisodeLabel}",
                                $"{LuminaLocalization.ToLocaleText(w.Action, lang)} · {LuminaLocalization.Format(lang, "dash.elapsed", sec)}")
                            {
                                IconMode = ItemListIconMode.SmallInCircle,
                                Status = ItemStatus.InProgress
                            });
                        }
                    }
                    else if (!string.IsNullOrEmpty(snap.CurrentSeriesSummary))
                    {
                        opts.ActiveTasksList.Add(new GenericListItem(
                            IconNames.speed,
                            $"[{LuminaLocalization.T("tab.intro", lang)}] {LuminaLocalization.ToLocaleText(snap.CurrentSeriesSummary, lang)}",
                            LuminaLocalization.T("dash.analyzingSeason", lang))
                        {
                            IconMode = ItemListIconMode.SmallInCircle,
                            Status = ItemStatus.InProgress
                        });
                    }
                }

                foreach (var job in subSnap.ActiveJobs)
                {
                    var sec = Math.Max(0, (int)(DateTimeOffset.UtcNow - job.StartedAt).TotalSeconds);
                    var batchDetail = job.TotalBatches > 0
                        ? $" · {job.CompletedBatches}/{job.TotalBatches} 批 · {job.TranslatedLines}/{job.TotalLines} 条"
                        : string.Empty;
                    var epPart = !string.IsNullOrWhiteSpace(job.EpisodeLabel) &&
                                 !string.Equals(job.EpisodeLabel, job.SeriesName, StringComparison.OrdinalIgnoreCase)
                        ? $" · {job.EpisodeLabel}"
                        : string.Empty;
                    opts.ActiveTasksList.Add(new GenericListItem(
                        IconNames.translate,
                        $"[{LuminaLocalization.T("tab.subtitle", lang)}] {job.SeriesName}{epPart}",
                        $"{LuminaLocalization.ToLocaleText(job.Stage, lang)}{LuminaLocalization.ToLocaleText(batchDetail, lang)} ({job.Percent}% · {LuminaLocalization.Format(lang, "dash.elapsed", sec)})")
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = ItemStatus.InProgress,
                        HasPercentage = true,
                        PercentComplete = job.Percent
                    });
                }

                opts.HasActiveTasks = opts.ActiveTasksList.Count > 0;
                opts.ActiveCaption.IsVisible = opts.HasActiveTasks;

                opts.StartDetectionButton.IsEnabled = !snap.IsRunning;
                opts.StopDetectionButton.IsEnabled = snap.IsRunning;

                if (searchSvc != null)
                {
                    var st = searchSvc.GetStats();
                    var sizeKb = st.DatabaseSizeBytes / 1024.0;
                    var timeStr = st.LastIndexedAt.HasValue
                        ? st.LastIndexedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                        : LuminaLocalization.T("dash.notBuilt", lang);
                    var text = st.IsIndexing
                        ? LuminaLocalization.T("dash.indexing", lang)
                        : LuminaLocalization.Format(lang, "dash.searchStatsLine", st.TotalItems, st.SeriesCount, st.EpisodeCount, st.MovieCount, sizeKb, timeStr);
                    opts.SearchIndexStatus = new StatusItem(
                        LuminaLocalization.T("dash.searchStatus", lang),
                        text,
                        st.IsIndexing ? ItemStatus.InProgress : (cfg.EnableChineseSearch ? ItemStatus.Succeeded : ItemStatus.None));
                    opts.RebuildSearchButton.IsEnabled = !st.IsIndexing;
                }

                opts.LibraryProgressList.Clear();
                opts.SeriesProgressList.Clear();

                var pageSize = Math.Clamp(cfg.DashboardSeriesPageSize, 3, 12);
                if (snap.Libraries.Count > 0 || snap.Series.Count > 0)
                {
                    PopulateFromLiveSnapshot(opts, snap, pageSize, lang);
                }
                else
                {
                    PopulateIdleLibraryOverview(opts, lang);
                }
            }
        }

        private void PopulateFromLiveSnapshot(DashboardOptions opts, OverallProgressSnapshot snap, int pageSize, LuminaLanguage lang)
        {
            UpdateLibraryFilterChoices(opts, snap.Libraries.Select(l => (l.LibraryName, l.LibraryName)), lang);

            foreach (var lib in snap.Libraries)
            {
                opts.LibraryProgressList.Add(new GenericListItem(
                    IconNames.folder,
                    lib.LibraryName,
                    LuminaLocalization.Format(lang, "dash.libRowDesc", lib.CompletedSeries, lib.TotalSeries, lib.CompletedEpisodes, lib.TotalEpisodes, lib.DetectedIntros, lib.DetectedOutros))
                {
                    IconMode = ItemListIconMode.SmallInCircle,
                    Status = MapStatus(lib.State),
                    HasPercentage = true,
                    PercentComplete = lib.Percent,
                    Tag = new TagItem($"{lib.Percent}%", TagTypes.Light, lib.State == DetectionState.Completed ? "#52B54B" : null)
                });
            }

            var filtered = snap.Series.Where(s => MatchesLibraryFilter(s.LibraryName)).ToList();
            var totalPages = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSize));
            if (_seriesPage > totalPages) _seriesPage = totalPages;

            opts.PrevSeriesPageButton.IsEnabled = _seriesPage > 1;
            opts.NextSeriesPageButton.IsEnabled = _seriesPage < totalPages;
            opts.SeriesCaption.Caption = LuminaLocalization.Format(lang, "dash.seriesCaptionPaged", _seriesPage, totalPages, filtered.Count);

            foreach (var ser in filtered.Skip((_seriesPage - 1) * pageSize).Take(pageSize))
            {
                var isExpanded = _expandedSeriesIds.Contains(ser.SeriesId);
                var serItem = new GenericListItem(
                    IconNames.tv,
                    $"{ser.SeriesName} [{ser.LibraryName}]",
                    LuminaLocalization.Format(lang, "dash.seriesRowDesc", LuminaLocalization.ToLocaleText(ser.CurrentStep, lang), ser.CompletedEpisodes, ser.TotalEpisodes, ser.DetectedIntros, ser.DetectedOutros))
                {
                    IconMode = ItemListIconMode.SmallInCircle,
                    Status = MapStatus(ser.State),
                    HasPercentage = true,
                    PercentComplete = ser.Percent,
                    Tag = new TagItem($"{ser.Percent}%", TagTypes.Light, ser.State == DetectionState.Completed ? "#52B54B" : null),
                    Button1 = new ButtonItem(isExpanded ? LuminaLocalization.T("dash.collapseEps", lang) : LuminaLocalization.T("dash.expandEps", lang))
                    {
                        CommandId = $"ToggleSeriesExpand:{ser.SeriesId}",
                        Data2 = ser.SeriesId.ToString(),
                        ItemData = ser.SeriesId.ToString(),
                        Icon = isExpanded ? IconNames.expand_less : IconNames.expand_more
                    }
                };

                if (isExpanded && ser.Episodes.Count > 0)
                {
                    serItem.SubItems = ser.Episodes.Select(ep => new GenericListItem(
                        IconNames.play_arrow,
                        ep.Label,
                        LuminaLocalization.ToLocaleText(ep.MarkerText, lang))
                    {
                        IconMode = ItemListIconMode.SmallRegular,
                        Status = MapStatus(ep.State)
                    }).ToList();
                }

                opts.SeriesProgressList.Add(serItem);
            }
        }

        private void PopulateIdleLibraryOverview(DashboardOptions opts, LuminaLanguage lang)
        {
            UpdateLibraryFilterChoices(opts, Array.Empty<(string, string)>(), lang);
            opts.PrevSeriesPageButton.IsEnabled = false;
            opts.NextSeriesPageButton.IsEnabled = false;
            opts.LibraryProgressList.Add(new GenericListItem(
                IconNames.folder_special,
                LuminaLocalization.T("dash.libReadyTitle", lang),
                LuminaLocalization.T("dash.libReadyDesc", lang)));
            opts.SeriesProgressList.Add(new GenericListItem(
                IconNames.tv,
                LuminaLocalization.T("dash.seriesReadyTitle", lang),
                LuminaLocalization.T("dash.seriesReadyDesc", lang)));
        }

        private void UpdateLibraryFilterChoices(DashboardOptions opts, IEnumerable<(string Value, string Name)> libs, LuminaLanguage lang)
        {
            var list = new List<EditorSelectOption>
            {
                new EditorSelectOption { Value = "ALL", Name = LuminaLocalization.T("dash.allLibs", lang), IsEnabled = true }
            };

            foreach (var (val, name) in libs)
            {
                if (!string.IsNullOrWhiteSpace(val) && list.All(x => !string.Equals(x.Value, val, StringComparison.OrdinalIgnoreCase)))
                {
                    list.Add(new EditorSelectOption { Value = val, Name = name, IsEnabled = true });
                }
            }

            opts.LibraryFilterList = list;
            if (list.All(x => !string.Equals(x.Value, _selectedLibraryFilter, StringComparison.OrdinalIgnoreCase)))
            {
                _selectedLibraryFilter = "ALL";
            }

            opts.SelectedLibraryFilter = _selectedLibraryFilter;
        }

        private bool MatchesLibraryFilter(string libraryName)
        {
            return string.IsNullOrEmpty(_selectedLibraryFilter) ||
                   string.Equals(_selectedLibraryFilter, "ALL", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(_selectedLibraryFilter, libraryName, StringComparison.OrdinalIgnoreCase);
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
