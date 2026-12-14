using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Plugins.UI.Views;
using StrmAssistant.Configuration;
using StrmAssistant.IntroSkip;
using StrmAssistant.Search;

namespace StrmAssistant.UI
{
    public sealed class DashboardPageView : PluginPageViewBase
    {
        private readonly Plugin _plugin;

        public override string Caption => "StrmAssistant";
        public override string SubCaption => "实时仪表盘";

        public DashboardPageView(Plugin plugin) : base(plugin.Id.ToString("N"))
        {
            _plugin = plugin;
            ShowSave = false;
            AllowSave = false;

            ContentData = BuildOptions();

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
            ContentData = BuildOptions(snapshot);
            RaiseUIViewInfoChanged();
        }

        private void OnSearchStatsChanged(object sender, SearchIndexStats stats)
        {
            ContentData = BuildOptions();
            RaiseUIViewInfoChanged();
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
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
                case "RefreshDashboard":
                    break;
                default:
                    return Task.FromResult<IPluginUIView>(null);
            }

            ContentData = BuildOptions();
            RaiseUIViewInfoChanged();
            return Task.FromResult<IPluginUIView>(this);
        }

        private DashboardOptions BuildOptions(OverallProgressSnapshot precomputed = null)
        {
            var opts = new DashboardOptions();
            var engine = _plugin.IntroDetectionEngine;
            var searchSvc = _plugin.SearchIndexService;
            var cfg = _plugin.ConfigStore?.Current ?? new PluginConfiguration();

            var snap = precomputed ?? engine?.ProgressTracker.GetSnapshot() ?? new OverallProgressSnapshot();

            // 1. Overall Detection Status & Progress Bar
            var statusEnum = MapStatus(snap.State);
            var workerSuffix = snap.IsRunning
                ? $"（活跃线程 {snap.ActiveWorkers}/{snap.MaxConcurrency}）"
                : cfg.EnableIntroOutroTakeover
                    ? $"（已接管内置探测 · 并发 {cfg.MaxConcurrency} 线程）"
                    : "（未启用接管）";

            opts.DetectionStatus = new StatusItem("片头片尾探测引擎", snap.StatusMessage + workerSuffix, statusEnum);
            opts.OverallProgress = new ProgressItem(
                snap.Percent,
                100,
                snap.TotalEpisodes > 0
                    ? $"{snap.CompletedEpisodes}/{snap.TotalEpisodes} 集 ({snap.Percent}%) · 片头 {snap.DetectedIntros} · 片尾 {snap.DetectedOutros}"
                    : snap.StatusMessage);

            opts.StartDetectionButton.IsEnabled = !snap.IsRunning;
            opts.StopDetectionButton.IsEnabled = snap.IsRunning;

            // 2. Search Index Status
            if (searchSvc != null)
            {
                var st = searchSvc.GetStats();
                var sizeKb = st.DatabaseSizeBytes / 1024.0;
                var timeStr = st.LastIndexedAt.HasValue
                    ? st.LastIndexedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
                    : "尚未构建";
                var text = st.IsIndexing
                    ? "正在构建索引..."
                    : $"已索引 {st.TotalItems} 项（剧集 {st.SeriesCount} / 单集 {st.EpisodeCount} / 电影 {st.MovieCount}）· {sizeKb:F1} KB · 更新于 {timeStr}";
                opts.SearchIndexStatus = new StatusItem(
                    "中文增强搜索索引",
                    text,
                    st.IsIndexing ? ItemStatus.InProgress : (cfg.EnableChineseSearch ? ItemStatus.Succeeded : ItemStatus.Warning));
                opts.RebuildSearchButton.IsEnabled = !st.IsIndexing;
            }

            // 3. Per-Library & Per-Series Progress Lists
            if (snap.Libraries.Count > 0 || snap.Series.Count > 0)
            {
                PopulateFromLiveSnapshot(opts, snap);
            }
            else
            {
                PopulateIdleLibraryOverview(opts);
            }

            return opts;
        }

        private static void PopulateFromLiveSnapshot(DashboardOptions opts, OverallProgressSnapshot snap)
        {
            foreach (var lib in snap.Libraries)
            {
                var item = new GenericListItem(
                    IconNames.folder,
                    lib.LibraryName,
                    $"剧集 {lib.CompletedSeries}/{lib.TotalSeries} · 单集 {lib.CompletedEpisodes}/{lib.TotalEpisodes} · 片头 {lib.DetectedIntros} / 片尾 {lib.DetectedOutros}")
                {
                    IconMode = ItemListIconMode.SmallInCircle,
                    Status = MapStatus(lib.State),
                    HasPercentage = true,
                    PercentComplete = lib.Percent,
                    Tag = new TagItem($"{lib.Percent}%", TagTypes.Light, lib.State == DetectionState.Completed ? "#52B54B" : null)
                };
                opts.LibraryProgressList.Add(item);
            }

            foreach (var ser in snap.Series)
            {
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
                    SubItems = new List<GenericListItem>()
                };

                foreach (var ep in ser.Episodes.Take(30))
                {
                    serItem.SubItems.Add(new GenericListItem(
                        IconNames.play_circle_outline,
                        ep.Label,
                        ep.MarkerText)
                    {
                        IconMode = ItemListIconMode.SmallRegular,
                        Status = MapStatus(ep.State)
                    });
                }

                opts.SeriesProgressList.Add(serItem);
            }
        }

        /// <summary>
        /// When no active run has occurred since server startup, show current library/series marker coverage.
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
                    opts.LibraryProgressList.Add(new GenericListItem(IconNames.folder_open, "暂无剧集媒体库数据", "添加剧集媒体库后点击「开始片头片尾探测」即可查看实时进度。"));
                    opts.SeriesProgressList.Add(new GenericListItem(IconNames.tv, "暂无剧集记录", "等待扫描或手动触发探测。"));
                    return;
                }

                var libAgg = new Dictionary<string, (string Name, HashSet<long> SeriesIds, int TotalEp, int IntroEp, int OutroEp)>(StringComparer.OrdinalIgnoreCase);
                var serAgg = new Dictionary<long, (string Name, string LibName, int TotalEp, int IntroEp, int OutroEp, List<GenericListItem> Subs)>();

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

                    if (!libAgg.TryGetValue(libId, out var la))
                    {
                        la = (libName, new HashSet<long>(), 0, 0, 0);
                    }

                    la.SeriesIds.Add(serId);
                    la = (la.Name, la.SeriesIds, la.TotalEp + 1, la.IntroEp + (hasIntro ? 1 : 0), la.OutroEp + (hasOutro ? 1 : 0));
                    libAgg[libId] = la;

                    if (!serAgg.TryGetValue(serId, out var sa))
                    {
                        sa = (serName, libName, 0, 0, 0, new List<GenericListItem>());
                    }

                    var parts = new List<string>();
                    if (hasIntro)
                    {
                        parts.Add($"片头 {Fmt(introStart.StartPositionTicks)}-{Fmt(introEnd.StartPositionTicks)}");
                    }

                    if (hasOutro)
                    {
                        parts.Add($"片尾 {Fmt(credits.StartPositionTicks)}");
                    }

                    if (sa.Subs.Count < 30)
                    {
                        sa.Subs.Add(new GenericListItem(
                            IconNames.play_circle_outline,
                            $"S{(ep.ParentIndexNumber ?? 1):D2}E{(ep.IndexNumber ?? 0):D2} {ep.Name}",
                            parts.Count > 0 ? string.Join(" | ", parts) : "未标记")
                        {
                            IconMode = ItemListIconMode.SmallRegular,
                            Status = parts.Count > 0 ? ItemStatus.Succeeded : ItemStatus.None
                        });
                    }

                    serAgg[serId] = (sa.Name, sa.LibName, sa.TotalEp + 1, sa.IntroEp + (hasIntro ? 1 : 0), sa.OutroEp + (hasOutro ? 1 : 0), sa.Subs);
                }

                foreach (var la in libAgg.Values.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    var covered = Math.Max(la.IntroEp, la.OutroEp);
                    var pct = la.TotalEp > 0 ? (int)Math.Clamp(covered * 100.0 / la.TotalEp, 0, 100) : 0;
                    opts.LibraryProgressList.Add(new GenericListItem(
                        IconNames.folder,
                        la.Name,
                        $"剧集 {la.SeriesIds.Count} 部 · 共 {la.TotalEp} 集 · 已标记片头 {la.IntroEp} / 片尾 {la.OutroEp}")
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = covered > 0 ? ItemStatus.Succeeded : ItemStatus.None,
                        HasPercentage = true,
                        PercentComplete = pct,
                        Tag = new TagItem($"{pct}%", TagTypes.Light, covered == la.TotalEp && la.TotalEp > 0 ? "#52B54B" : null)
                    });
                }

                foreach (var sa in serAgg.Values.OrderBy(x => x.LibName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    var covered = Math.Max(sa.IntroEp, sa.OutroEp);
                    var pct = sa.TotalEp > 0 ? (int)Math.Clamp(covered * 100.0 / sa.TotalEp, 0, 100) : 0;
                    opts.SeriesProgressList.Add(new GenericListItem(
                        IconNames.tv,
                        $"{sa.Name}  [{sa.LibName}]",
                        $"共 {sa.TotalEp} 集 · 已标记片头 {sa.IntroEp} / 片尾 {sa.OutroEp}")
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = covered > 0 ? ItemStatus.Succeeded : ItemStatus.None,
                        HasPercentage = true,
                        PercentComplete = pct,
                        Tag = new TagItem($"{pct}%", TagTypes.Light, covered == sa.TotalEp && sa.TotalEp > 0 ? "#52B54B" : null),
                        SubItems = sa.Subs
                    });
                }
            }
            catch
            {
                // ignore overview errors
            }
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
