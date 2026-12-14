using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Plugins.UI.Views;
using Lumina.Emby.Configuration;
using Lumina.Emby.IntroSkip;
using Lumina.Emby.Search;

namespace Lumina.Emby.UI
{
    public sealed class DashboardPageView : PluginPageViewBase
    {
        private readonly Plugin _plugin;
        private readonly DashboardOptions _options = new();
        private readonly HashSet<long> _expandedSeriesIds = new();
        private readonly object _uiLock = new();
        private string _selectedLibraryFilter = "ALL";

        public override string Caption => "Lumina.Emby";
        public override string SubCaption => "实时仪表盘";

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
                var opts = ContentData as DashboardOptions ?? _options;
                ContentData = opts;

                var engine = _plugin.IntroDetectionEngine;
                var searchSvc = _plugin.SearchIndexService;
                var cfg = _plugin.ConfigStore?.Current ?? new PluginConfiguration();
                var snap = precomputed ?? engine?.ProgressTracker.GetSnapshot() ?? new OverallProgressSnapshot();

                // 1. Overall Detection Status & Progress Bar (hidden when idle so no bouncing indeterminate bar!)
                var statusEnum = MapStatus(snap.State);
                var statusLine = snap.IsRunning
                    ? $"{snap.StatusMessage} · 活跃线程 {snap.ActiveWorkers}/{snap.MaxConcurrency}" +
                      (string.IsNullOrEmpty(snap.CurrentSeriesSummary) ? string.Empty : $" · {snap.CurrentSeriesSummary}")
                    : snap.StatusMessage + (cfg.EnableIntroOutroTakeover
                        ? $"（已接管内置探测 · 并发 {cfg.MaxConcurrency} 线程）"
                        : "（未启用接管）");

                opts.DetectionStatus = new StatusItem("片头片尾探测引擎", statusLine, statusEnum);
                opts.IsDetectionRunning = snap.IsRunning;
                opts.ShowOverallProgress = snap.IsRunning || (snap.State == DetectionState.Completed && snap.TotalEpisodes > 0);
                opts.ActiveCaption.IsVisible = snap.IsRunning;

                if (opts.ShowOverallProgress)
                {
                    var pct = Math.Clamp(snap.Percent, 1, 100);
                    opts.OverallProgress = new ProgressItem(
                        pct,
                        100,
                        $"{snap.CompletedEpisodes}/{snap.TotalEpisodes} 集 ({pct}%) · 片头 {snap.DetectedIntros} · 片尾 {snap.DetectedOutros}");
                }

                // 2. Real-time Active Series & Per-Worker Episode List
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
                                $"{w.SeriesName} [{w.LibraryName}] · {w.EpisodeLabel}",
                                $"{w.Action}（已用 {sec}s）")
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
                            snap.CurrentSeriesSummary,
                            "正在准备/比对当前季音频指纹序列...")
                        {
                            IconMode = ItemListIconMode.SmallInCircle,
                            Status = ItemStatus.InProgress
                        });
                    }
                }

                opts.StartDetectionButton.IsEnabled = !snap.IsRunning;
                opts.StopDetectionButton.IsEnabled = snap.IsRunning;

                // 3. Search Index Status
                if (searchSvc != null)
                {
                    var st = searchSvc.GetStats();
                    var sizeKb = st.DatabaseSizeBytes / 1024.0;
                    var timeStr = st.LastIndexedAt.HasValue
                        ? st.LastIndexedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
                        : "尚未构建";
                    var text = st.IsIndexing
                        ? "正在后台构建索引..."
                        : $"已索引 {st.TotalItems} 项（剧集 {st.SeriesCount} / 单集 {st.EpisodeCount} / 电影 {st.MovieCount}）· {sizeKb:F1} KB · 更新于 {timeStr}";
                    opts.SearchIndexStatus = new StatusItem(
                        "中文增强搜索索引",
                        text,
                        st.IsIndexing ? ItemStatus.InProgress : (cfg.EnableChineseSearch ? ItemStatus.Succeeded : ItemStatus.Warning));
                    opts.RebuildSearchButton.IsEnabled = !st.IsIndexing;
                }

                // 4. Per-Library & Collapsed Per-Series Lists
                opts.LibraryProgressList.Clear();
                opts.SeriesProgressList.Clear();

                if (snap.Libraries.Count > 0 || snap.Series.Count > 0)
                {
                    PopulateFromLiveSnapshot(opts, snap);
                }
                else
                {
                    PopulateIdleLibraryOverview(opts);
                }
            }
        }

        private void PopulateFromLiveSnapshot(DashboardOptions opts, OverallProgressSnapshot snap)
        {
            UpdateLibraryFilterChoices(opts, snap.Libraries.Select(l => (l.LibraryName, l.LibraryName)));

            foreach (var lib in snap.Libraries)
            {
                opts.LibraryProgressList.Add(new GenericListItem(
                    IconNames.folder,
                    lib.LibraryName,
                    $"剧集 {lib.CompletedSeries}/{lib.TotalSeries} · 单集 {lib.CompletedEpisodes}/{lib.TotalEpisodes} · 片头 {lib.DetectedIntros} / 片尾 {lib.DetectedOutros}")
                {
                    IconMode = ItemListIconMode.SmallInCircle,
                    Status = MapStatus(lib.State),
                    HasPercentage = true,
                    PercentComplete = lib.Percent,
                    Tag = new TagItem($"{lib.Percent}%", TagTypes.Light, lib.State == DetectionState.Completed ? "#52B54B" : null)
                });
            }

            foreach (var ser in snap.Series)
            {
                if (!MatchesLibraryFilter(ser.LibraryName))
                {
                    continue;
                }

                var isExpanded = _expandedSeriesIds.Contains(ser.SeriesId);
                var serItem = new GenericListItem(
                    IconNames.tv,
                    $"{ser.SeriesName}  [{ser.LibraryName}]",
                    $"{ser.CurrentStep} · 单集 {ser.CompletedEpisodes}/{ser.TotalEpisodes} · 片头 {ser.DetectedIntros} / 片尾 {ser.DetectedOutros}")
                {
                    IconMode = ItemListIconMode.SmallInCircle,
                    Status = MapStatus(ser.State),
                    HasPercentage = true,
                    PercentComplete = ser.Percent,
                    Tag = new TagItem($"{ser.Percent}%", TagTypes.Light, ser.State == DetectionState.Completed ? "#52B54B" : null),
                    Button1 = new ButtonItem(isExpanded ? "收起单集" : "展开单集")
                    {
                        CommandId = $"ToggleSeriesExpand:{ser.SeriesId}",
                        Data2 = ser.SeriesId.ToString(),
                        ItemData = ser.SeriesId.ToString(),
                        Icon = isExpanded ? IconNames.expand_less : IconNames.expand_more
                    }
                };

                if (isExpanded && ser.Episodes.Count > 0)
                {
                    serItem.SubItems = new List<GenericListItem>(ser.Episodes.Count);
                    foreach (var ep in ser.Episodes)
                    {
                        serItem.SubItems.Add(new GenericListItem(
                            IconNames.play_arrow,
                            ep.Label,
                            ep.MarkerText)
                        {
                            IconMode = ItemListIconMode.SmallRegular,
                            Status = MapStatus(ep.State)
                        });
                    }
                }

                opts.SeriesProgressList.Add(serItem);
            }
        }

        /// <summary>
        /// When idle before a detection run, shows current Emby library/series marker coverage
        /// with all series collapsed by default and episodes sorted cleanly by Season/Episode.
        /// </summary>
        private void PopulateIdleLibraryOverview(DashboardOptions opts)
        {
            var lm = _plugin.LibraryManager;
            var repo = _plugin.ItemRepository;
            if (lm == null || repo == null)
            {
                return;
            }

            try
            {
                var episodes = lm.GetItemList(new InternalItemsQuery
                {
                    IncludeItemTypes = new[] { "Episode" },
                    Recursive = true,
                    IsVirtualItem = false
                }) ?? Array.Empty<BaseItem>();

                if (episodes.Length == 0)
                {
                    UpdateLibraryFilterChoices(opts, Array.Empty<(string, string)>());
                    opts.LibraryProgressList.Add(new GenericListItem(IconNames.folder_open, "暂无剧集媒体库数据", "添加剧集媒体库后点击「开始片头片尾探测」即可查看实时进度。"));
                    opts.SeriesProgressList.Add(new GenericListItem(IconNames.tv, "暂无剧集记录", "等待扫描或手动触发探测。"));
                    return;
                }

                var analyzedIds = _plugin.IntroDetectionEngine?.CacheRepository?.GetAllAnalyzedEpisodeIds()
                                  ?? new HashSet<long>();

                var libAgg = new Dictionary<string, (string Name, HashSet<long> SeriesIds, int TotalEp, int AnalyzedEp, int IntroEp, int OutroEp)>(StringComparer.OrdinalIgnoreCase);
                var serAgg = new Dictionary<long, (long SeriesId, string Name, string LibName, int TotalEp, int AnalyzedEp, int IntroEp, int OutroEp, List<(int S, int E, string Label, string Marker, bool IsDone)> Eps)>();

                foreach (var raw in episodes)
                {
                    if (raw is not Episode ep)
                    {
                        continue;
                    }

                    var cols = lm.GetCollectionFolders(ep);
                    var libId = cols != null && cols.Length > 0 && cols[0] != null ? cols[0].InternalId.ToString() : "default";
                    var libName = cols != null && cols.Length > 0 && cols[0] != null ? cols[0].Name : "默认媒体库";
                    var serId = ep.SeriesId > 0 ? ep.SeriesId : ep.InternalId;
                    var serName = ep.SeriesName ?? ep.Series?.Name ?? "未知剧集";

                    var chapters = repo.GetChapters(ep) ?? new List<ChapterInfo>();
                    var introStart = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.IntroStart);
                    var introEnd = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.IntroEnd);
                    var credits = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.CreditsStart);

                    var hasIntro = introStart != null && introEnd != null;
                    var hasOutro = credits != null;
                    var isAnalyzed = analyzedIds.Contains(ep.InternalId) || hasIntro || hasOutro;

                    if (!libAgg.TryGetValue(libId, out var la))
                    {
                        la = (libName, new HashSet<long>(), 0, 0, 0, 0);
                    }

                    la.SeriesIds.Add(serId);
                    la = (la.Name, la.SeriesIds, la.TotalEp + 1, la.AnalyzedEp + (isAnalyzed ? 1 : 0), la.IntroEp + (hasIntro ? 1 : 0), la.OutroEp + (hasOutro ? 1 : 0));
                    libAgg[libId] = la;

                    if (!serAgg.TryGetValue(serId, out var sa))
                    {
                        sa = (serId, serName, libName, 0, 0, 0, 0, new List<(int, int, string, string, bool)>());
                    }

                    if (_expandedSeriesIds.Contains(serId))
                    {
                        var parts = new List<string>();
                        if (hasIntro)
                        {
                            parts.Add($"片头 {Fmt(introStart.StartPositionTicks)}-{Fmt(introEnd.StartPositionTicks)}");
                        }

                        if (hasOutro)
                        {
                            parts.Add($"片尾 {Fmt(credits.StartPositionTicks)}");
                        }

                        var sNum = ep.ParentIndexNumber ?? 1;
                        var eNum = ep.IndexNumber ?? 0;
                        var markerText = parts.Count > 0
                            ? string.Join(" | ", parts)
                            : (isAnalyzed ? "已解析（无重复片头片尾）" : "未解析");
                        sa.Eps.Add((sNum, eNum, $"S{sNum:D2}E{eNum:D2} {ep.Name}", markerText, isAnalyzed));
                    }

                    serAgg[serId] = (sa.SeriesId, sa.Name, sa.LibName, sa.TotalEp + 1, sa.AnalyzedEp + (isAnalyzed ? 1 : 0), sa.IntroEp + (hasIntro ? 1 : 0), sa.OutroEp + (hasOutro ? 1 : 0), sa.Eps);
                }

                var orderedLibs = libAgg.Values.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
                UpdateLibraryFilterChoices(opts, orderedLibs.Select(l => (l.Name, l.Name)));

                foreach (var la in orderedLibs)
                {
                    var pct = la.TotalEp > 0 ? (int)Math.Clamp(la.AnalyzedEp * 100.0 / la.TotalEp, 0, 100) : 0;
                    opts.LibraryProgressList.Add(new GenericListItem(
                        IconNames.folder,
                        la.Name,
                        $"剧集 {la.SeriesIds.Count} 部 · 已解析 {la.AnalyzedEp}/{la.TotalEp} 集 · 片头 {la.IntroEp} / 片尾 {la.OutroEp}")
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = la.AnalyzedEp > 0 ? ItemStatus.Succeeded : ItemStatus.None,
                        HasPercentage = true,
                        PercentComplete = pct,
                        Tag = new TagItem($"{pct}%", TagTypes.Light, la.AnalyzedEp == la.TotalEp && la.TotalEp > 0 ? "#52B54B" : null)
                    });
                }

                foreach (var sa in serAgg.Values
                             .OrderBy(x => x.LibName, StringComparer.OrdinalIgnoreCase)
                             .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    if (!MatchesLibraryFilter(sa.LibName))
                    {
                        continue;
                    }

                    var pct = sa.TotalEp > 0 ? (int)Math.Clamp(sa.AnalyzedEp * 100.0 / sa.TotalEp, 0, 100) : 0;
                    var isExpanded = _expandedSeriesIds.Contains(sa.SeriesId);

                    var serItem = new GenericListItem(
                        IconNames.tv,
                        $"{sa.Name}  [{sa.LibName}]",
                        $"已解析 {sa.AnalyzedEp}/{sa.TotalEp} 集 · 片头 {sa.IntroEp} / 片尾 {sa.OutroEp}")
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = sa.AnalyzedEp > 0 ? ItemStatus.Succeeded : ItemStatus.None,
                        HasPercentage = true,
                        PercentComplete = pct,
                        Tag = new TagItem($"{pct}%", TagTypes.Light, sa.AnalyzedEp == sa.TotalEp && sa.TotalEp > 0 ? "#52B54B" : null),
                        Button1 = new ButtonItem(isExpanded ? "收起单集" : "展开单集")
                        {
                            CommandId = $"ToggleSeriesExpand:{sa.SeriesId}",
                            Data2 = sa.SeriesId.ToString(),
                            ItemData = sa.SeriesId.ToString(),
                            Icon = isExpanded ? IconNames.expand_less : IconNames.expand_more
                        }
                    };

                    if (isExpanded && sa.Eps.Count > 0)
                    {
                        serItem.SubItems = sa.Eps
                            .OrderBy(e => e.S)
                            .ThenBy(e => e.E)
                            .Select(e => new GenericListItem(IconNames.play_arrow, e.Label, e.Marker)
                            {
                                IconMode = ItemListIconMode.SmallRegular,
                                Status = e.IsDone ? ItemStatus.Succeeded : ItemStatus.None
                            })
                            .ToList();
                    }

                    opts.SeriesProgressList.Add(serItem);
                }
            }
            catch
            {
                // ignore overview errors
            }
        }

        private void UpdateLibraryFilterChoices(DashboardOptions opts, IEnumerable<(string Value, string Name)> libs)
        {
            var list = new List<EditorSelectOption>
            {
                new EditorSelectOption { Value = "ALL", Name = "全部媒体库", IsEnabled = true }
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

        private static string Fmt(long ticks)
        {
            var ts = TimeSpan.FromTicks(Math.Max(0, ticks));
            return ts.TotalHours >= 1 ? ts.ToString(@"hh\:mm\:ss") : ts.ToString(@"mm\:ss");
        }

        private static ItemStatus MapStatus(DetectionState state)
        {
            return state switch
            {
                DetectionState.Running => ItemStatus.InProgress,
                DetectionState.Completed => ItemStatus.Succeeded,
                DetectionState.Failed => ItemStatus.Failed,
                DetectionState.Cancelled => ItemStatus.Warning,
                _ => ItemStatus.None
            };
        }

        public override void Dispose()
        {
            if (_plugin.IntroDetectionEngine != null)
            {
                _plugin.IntroDetectionEngine.ProgressTracker.ProgressUpdated -= OnDetectionProgressUpdated;
            }

            if (_plugin.SearchIndexService != null)
            {
                _plugin.SearchIndexService.StatsChanged -= OnSearchStatsChanged;
            }

            base.Dispose();
        }
    }
}
