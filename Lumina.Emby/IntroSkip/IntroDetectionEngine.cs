using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.IntroSkip
{
    public sealed class EpisodeMarkerSnapshot
    {
        public long EpisodeId { get; set; }
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public string EpisodeLabel { get; set; } = string.Empty;
        public double DurationSeconds { get; set; }
        public double? IntroStartSec { get; set; }
        public double? IntroEndSec { get; set; }
        public double? CreditsStartSec { get; set; }
        public bool IsAnalyzed { get; set; }
        public string Source { get; set; } = string.Empty;
        public bool ItemFound { get; set; }
    }

    public static class MarkerTimeHelper
    {
        /// <summary>
        /// Parses flexible user time inputs: "mm:ss", "hh:mm:ss", "mm:ss.5", or raw seconds like "90" / "92.5".
        /// Empty/whitespace yields null (clear marker).
        /// </summary>
        public static bool TryParseTimeInput(string raw, out double? seconds)
        {
            seconds = null;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return true;
            }

            var text = raw.Trim().Replace('：', ':');
            if (double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rawSec))
            {
                if (double.IsNaN(rawSec) || double.IsInfinity(rawSec) || rawSec < 0)
                {
                    return false;
                }

                seconds = Math.Round(rawSec, 2);
                return true;
            }

            var parts = text.Split(':');
            if (parts.Length == 2)
            {
                if (int.TryParse(parts[0], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var m) &&
                    double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) &&
                    m >= 0 && s >= 0 && s < 60)
                {
                    seconds = Math.Round(m * 60.0 + s, 2);
                    return true;
                }

                return false;
            }

            if (parts.Length == 3)
            {
                if (int.TryParse(parts[0], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var h) &&
                    int.TryParse(parts[1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var m) &&
                    double.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) &&
                    h >= 0 && m >= 0 && m < 60 && s >= 0 && s < 60)
                {
                    seconds = Math.Round(h * 3600.0 + m * 60.0 + s, 2);
                    return true;
                }

                return false;
            }

            return false;
        }

        public static string FormatSeconds(double? seconds)
        {
            if (!seconds.HasValue || seconds.Value < 0)
            {
                return string.Empty;
            }

            var rounded = Math.Round(seconds.Value, 1);
            var whole = (long)Math.Floor(rounded);
            var frac = Math.Round(rounded - whole, 1);
            var ts = TimeSpan.FromSeconds(whole);
            var baseStr = ts.TotalHours >= 1
                ? $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}"
                : $"{ts.Minutes:D2}:{ts.Seconds:D2}";
            return frac >= 0.1
                ? $"{baseStr}.{(int)Math.Round(frac * 10)}"
                : baseStr;
        }
    }

    public sealed class IntroDetectionEngine : IDisposable
    {
        private readonly ILibraryManager _libraryManager;
        private readonly IItemRepository _itemRepository;
        private readonly ConfigurationStore _configStore;
        private readonly IntroCacheRepository _cacheRepository;
        private readonly ChromaprintExtractor _extractor;
        private readonly BoundaryRefiner _refiner;
        private readonly DetectionProgressTracker _tracker;
        private readonly ProcessingLogRepository _logRepo;
        private readonly ILogger _logger;

        private readonly SemaphoreSlim _runGate = new(1, 1);
        private readonly object _ctsLock = new();
        private CancellationTokenSource _activeCts;

        private readonly ConcurrentDictionary<long, byte> _pendingAutoSeries = new();
        private readonly object _autoTimerLock = new();
        private Timer _autoTimer;
        private volatile bool _disposed;

        public DetectionProgressTracker ProgressTracker => _tracker;
        public IntroCacheRepository CacheRepository => _cacheRepository;
        public bool IsRunning => _tracker.GetSnapshot().IsRunning;
        public event EventHandler MarkersUpdated;

        public IntroDetectionEngine(
            ILibraryManager libraryManager,
            IItemRepository itemRepository,
            string ffmpegPath,
            ConfigurationStore configStore,
            IntroCacheRepository cacheRepository,
            ILogger logger,
            ProcessingLogRepository logRepo = null)
        {
            _libraryManager = libraryManager;
            _itemRepository = itemRepository;
            _configStore = configStore;
            _cacheRepository = cacheRepository;
            _logRepo = logRepo;
            _logger = logger;

            _extractor = new ChromaprintExtractor(ffmpegPath, logger);
            _refiner = new BoundaryRefiner(ffmpegPath, logger);
            _tracker = new DetectionProgressTracker();

            _libraryManager.ItemAdded += OnItemAdded;
        }

        public void StartBackgroundRun()
        {
            if (IsRunning)
            {
                return;
            }

            _ = Task.Run(() => RunAllAsync(null, CancellationToken.None));
        }

        public void CancelActiveRun()
        {
            lock (_ctsLock)
            {
                try
                {
                    _activeCts?.Cancel();
                }
                catch
                {
                    // ignore
                }
            }
        }

        public EpisodeMarkerSnapshot GetEpisodeMarkerDetails(long episodeId)
        {
            var snap = new EpisodeMarkerSnapshot { EpisodeId = episodeId };
            if (episodeId <= 0 || _libraryManager == null || _itemRepository == null)
            {
                return snap;
            }

            var item = _libraryManager.GetItemById(episodeId);
            if (item == null)
            {
                return snap;
            }

            var ep = item as Episode;
            snap.ItemFound = true;
            snap.SeriesId = ep != null ? (ep.SeriesId > 0 ? ep.SeriesId : (ep.Series?.InternalId ?? 0)) : 0;
            snap.SeriesName = ep?.SeriesName ?? ep?.Series?.Name ?? string.Empty;
            snap.EpisodeLabel = ep != null
                ? $"S{(ep.ParentIndexNumber ?? 1):D2}E{(ep.IndexNumber ?? 0):D2} {ep.Name}"
                : (item.Name ?? $"#{episodeId}");
            snap.DurationSeconds = item.RunTimeTicks.HasValue && item.RunTimeTicks.Value > 0
                ? Math.Round(TimeSpan.FromTicks(item.RunTimeTicks.Value).TotalSeconds, 2)
                : 0;

            var chapters = _itemRepository.GetChapters(item) ?? new List<ChapterInfo>();
            var introStart = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.IntroStart);
            var introEnd = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.IntroEnd);
            var credits = chapters.FirstOrDefault(c => c.MarkerType == MarkerType.CreditsStart);

            if (introStart != null && introEnd != null)
            {
                snap.IntroStartSec = Math.Round(TimeSpan.FromTicks(introStart.StartPositionTicks).TotalSeconds, 2);
                snap.IntroEndSec = Math.Round(TimeSpan.FromTicks(introEnd.StartPositionTicks).TotalSeconds, 2);
            }

            if (credits != null)
            {
                snap.CreditsStartSec = Math.Round(TimeSpan.FromTicks(credits.StartPositionTicks).TotalSeconds, 2);
            }

            var (exists, source) = _cacheRepository != null
                ? _cacheRepository.GetEpisodeAnalyzedInfo(episodeId)
                : (false, string.Empty);
            snap.IsAnalyzed = exists || snap.IntroStartSec.HasValue || snap.CreditsStartSec.HasValue;
            snap.Source = !string.IsNullOrWhiteSpace(source)
                ? source
                : (snap.IntroStartSec.HasValue || snap.CreditsStartSec.HasValue ? "Existing" : string.Empty);

            return snap;
        }

        public (bool Ok, string Message, EpisodeMarkerSnapshot Snapshot) SaveManualMarkers(
            long episodeId,
            double? introStartSec,
            double? introEndSec,
            double? creditsStartSec)
        {
            if (episodeId <= 0 || _libraryManager == null || _itemRepository == null)
            {
                return (false, "片头片尾服务未就绪或单集 ID 无效", null);
            }

            var item = _libraryManager.GetItemById(episodeId);
            if (item == null)
            {
                return (false, $"未找到单集 (ID: {episodeId})", null);
            }

            var durationSec = item.RunTimeTicks.HasValue && item.RunTimeTicks.Value > 0
                ? TimeSpan.FromTicks(item.RunTimeTicks.Value).TotalSeconds
                : 0;

            if (introStartSec.HasValue != introEndSec.HasValue)
            {
                return (false, "片头开始与结束时间必须同时填写，或同时留空以清除片头", null);
            }

            if (introStartSec.HasValue && introEndSec.HasValue)
            {
                if (introStartSec.Value < 0 || introEndSec.Value <= introStartSec.Value + 1.0)
                {
                    return (false, "片头结束时间必须晚于片头开始时间至少 1 秒", null);
                }

                if (durationSec > 0 && introEndSec.Value > durationSec)
                {
                    return (false, $"片头结束时间不能超过视频总时长 ({MarkerTimeHelper.FormatSeconds(durationSec)})", null);
                }
            }

            if (creditsStartSec.HasValue)
            {
                if (creditsStartSec.Value < 0)
                {
                    return (false, "片尾开始时间不能为负数", null);
                }

                if (durationSec > 0 && creditsStartSec.Value >= durationSec)
                {
                    return (false, $"片尾开始时间必须小于视频总时长 ({MarkerTimeHelper.FormatSeconds(durationSec)})", null);
                }

                if (introEndSec.HasValue && creditsStartSec.Value <= introEndSec.Value)
                {
                    return (false, "片尾开始时间必须晚于片头结束时间", null);
                }
            }

            var existing = _itemRepository.GetChapters(item) ?? new List<ChapterInfo>();
            var merged = existing
                .Where(c => c.MarkerType != MarkerType.IntroStart &&
                            c.MarkerType != MarkerType.IntroEnd &&
                            c.MarkerType != MarkerType.CreditsStart)
                .ToList();

            if (introStartSec.HasValue && introEndSec.HasValue)
            {
                merged.Add(new ChapterInfo
                {
                    Name = "Intro",
                    MarkerType = MarkerType.IntroStart,
                    StartPositionTicks = TimeSpan.FromSeconds(introStartSec.Value).Ticks
                });
                merged.Add(new ChapterInfo
                {
                    Name = "Intro End",
                    MarkerType = MarkerType.IntroEnd,
                    StartPositionTicks = TimeSpan.FromSeconds(introEndSec.Value).Ticks
                });
            }

            if (creditsStartSec.HasValue)
            {
                merged.Add(new ChapterInfo
                {
                    Name = "Credits",
                    MarkerType = MarkerType.CreditsStart,
                    StartPositionTicks = TimeSpan.FromSeconds(creditsStartSec.Value).Ticks
                });
            }

            merged.Sort((a, b) => a.StartPositionTicks.CompareTo(b.StartPositionTicks));
            for (var i = 0; i < merged.Count; i++)
            {
                merged[i].ChapterIndex = i;
            }

            _itemRepository.SaveChapters(item.InternalId, true, merged);

            if (_cacheRepository != null)
            {
                var hasFile = !string.IsNullOrWhiteSpace(item.Path) && File.Exists(item.Path);
                var fi = hasFile ? new FileInfo(item.Path) : null;
                var mtime = fi != null ? fi.LastWriteTimeUtc.Ticks : item.DateModified.UtcTicks;
                var size = fi != null ? fi.Length : 0L;
                _cacheRepository.MarkEpisodeAnalyzed(
                    item.InternalId,
                    mtime,
                    size,
                    introStartSec.HasValue && introEndSec.HasValue,
                    creditsStartSec.HasValue,
                    "Manual");
            }

            var parts = new List<string>();
            if (introStartSec.HasValue && introEndSec.HasValue)
            {
                parts.Add($"片头 {MarkerTimeHelper.FormatSeconds(introStartSec)}-{MarkerTimeHelper.FormatSeconds(introEndSec)}");
            }

            if (creditsStartSec.HasValue)
            {
                parts.Add($"片尾 {MarkerTimeHelper.FormatSeconds(creditsStartSec)}");
            }

            var summaryText = parts.Count > 0
                ? $"[手动标注] {string.Join(" | ", parts)}"
                : "[手动标注] 已清除片头与片尾标记";

            var ep = item as Episode;
            var seriesId = ep != null ? (ep.SeriesId > 0 ? ep.SeriesId : (ep.Series?.InternalId ?? 0)) : 0;
            var seriesName = ep?.SeriesName ?? ep?.Series?.Name ?? item.Name ?? string.Empty;
            var epLabel = ep != null ? $"S{(ep.ParentIndexNumber ?? 1):D2}E{(ep.IndexNumber ?? 0):D2} {ep.Name}" : item.Name ?? string.Empty;
            var (_, libName) = ResolveLibrary(item, new Dictionary<string, string>());

            _logRepo?.AddLog(LogCategory.IntroSkip, LogResult.Success, seriesName, summaryText, libName, seriesId, item.InternalId, epLabel);
            RaiseMarkersUpdated();

            var updated = GetEpisodeMarkerDetails(item.InternalId);
            return (true, summaryText, updated);
        }

        public (bool Ok, string Message) ClearEpisodeMarkers(long episodeId)
        {
            if (episodeId <= 0 || _libraryManager == null || _itemRepository == null)
            {
                return (false, "片头片尾服务未就绪或单集 ID 无效");
            }

            var item = _libraryManager.GetItemById(episodeId);
            if (item == null)
            {
                return (false, $"未找到单集 (ID: {episodeId})");
            }

            var existing = _itemRepository.GetChapters(item) ?? new List<ChapterInfo>();
            var remaining = existing
                .Where(c => c.MarkerType != MarkerType.IntroStart &&
                            c.MarkerType != MarkerType.IntroEnd &&
                            c.MarkerType != MarkerType.CreditsStart)
                .OrderBy(c => c.StartPositionTicks)
                .ToList();

            for (var i = 0; i < remaining.Count; i++)
            {
                remaining[i].ChapterIndex = i;
            }

            _itemRepository.SaveChapters(item.InternalId, true, remaining);
            _cacheRepository?.DeleteEpisodeRecord(item.InternalId, deleteFingerprints: true);

            var ep = item as Episode;
            var seriesId = ep != null ? (ep.SeriesId > 0 ? ep.SeriesId : (ep.Series?.InternalId ?? 0)) : 0;
            var seriesName = ep?.SeriesName ?? ep?.Series?.Name ?? item.Name ?? string.Empty;
            var epLabel = ep != null ? $"S{(ep.ParentIndexNumber ?? 1):D2}E{(ep.IndexNumber ?? 0):D2} {ep.Name}" : item.Name ?? string.Empty;
            var (_, libName) = ResolveLibrary(item, new Dictionary<string, string>());

            _logRepo?.AddLog(LogCategory.IntroSkip, LogResult.Success, seriesName, "[手动清除] 已清除本集片头片尾标记与指纹缓存", libName, seriesId, item.InternalId, epLabel);
            RaiseMarkersUpdated();
            return (true, "已清除本集片头片尾标记");
        }

        public (bool Accepted, string Message) StartRedetectEpisode(long episodeId)
        {
            if (episodeId <= 0 || _libraryManager == null)
            {
                return (false, "单集 ID 无效或服务未就绪");
            }

            if (IsRunning)
            {
                return (false, "当前已有片头片尾探测任务正在运行，请稍候完成后再重试");
            }

            var item = _libraryManager.GetItemById(episodeId);
            if (item is not Episode ep)
            {
                return (false, $"未找到对应的剧集单集 (ID: {episodeId})");
            }

            var seriesId = ep.SeriesId > 0 ? ep.SeriesId : (ep.Series?.InternalId ?? 0);
            if (seriesId <= 0)
            {
                return (false, "无法定位该单集所属剧集");
            }

            _cacheRepository?.DeleteEpisodeRecord(episodeId, deleteFingerprints: true);
            _ = Task.Run(() => RedetectEpisodeAsync(episodeId, CancellationToken.None));
            return (true, $"已开始后台重新探测 S{(ep.ParentIndexNumber ?? 1):D2}E{(ep.IndexNumber ?? 0):D2} 的片头片尾");
        }

        public async Task RedetectEpisodeAsync(long episodeId, CancellationToken ct)
        {
            var item = _libraryManager?.GetItemById(episodeId);
            if (item is not Episode ep)
            {
                return;
            }

            var seriesId = ep.SeriesId > 0 ? ep.SeriesId : (ep.Series?.InternalId ?? 0);
            if (seriesId <= 0)
            {
                return;
            }

            _cacheRepository?.DeleteEpisodeRecord(episodeId, deleteFingerprints: true);
            await RunAllAsync(null, ct, new HashSet<long> { seriesId }, forceRedetectEpisodeId: episodeId).ConfigureAwait(false);
            RaiseMarkersUpdated();
        }

        private void RaiseMarkersUpdated()
        {
            try
            {
                MarkersUpdated?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
                // ignore UI callback errors
            }
        }

        public async Task RunAllAsync(
            IProgress<double> externalProgress,
            CancellationToken externalToken,
            HashSet<long> onlySeriesIds = null,
            long? forceRedetectEpisodeId = null)
        {
            if (_disposed)
            {
                return;
            }

            if (!await _runGate.WaitAsync(0, externalToken).ConfigureAwait(false))
            {
                _logger.Info("[Lumina.Emby] Intro/Outro detection is already running; skipping duplicate trigger.");
                return;
            }

            CancellationTokenSource linkedCts;
            lock (_ctsLock)
            {
                _activeCts?.Dispose();
                _activeCts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
                linkedCts = _activeCts;
            }

            var ct = linkedCts.Token;
            var cfg = _configStore.CloneCurrent();

            try
            {
                var groups = CollectSeasonGroups(cfg, onlySeriesIds, ct);
                var analyzedMap = _cacheRepository.GetAllAnalyzedEpisodes();
                var pendingPlans = new List<SeasonWorkPlan>();
                var totalSkippedEpisodes = 0;

                foreach (var group in groups)
                {
                    ct.ThrowIfCancellationRequested();
                    if (forceRedetectEpisodeId.HasValue &&
                        !group.Episodes.Any(e => e.InternalId == forceRedetectEpisodeId.Value))
                    {
                        continue;
                    }

                    var workPlan = PrepareSeasonWorkPlan(group, cfg, analyzedMap, forceRedetectEpisodeId, ct);
                    totalSkippedEpisodes += workPlan.SkippedCount;
                    if (workPlan.PendingCount > 0)
                    {
                        pendingPlans.Add(workPlan);
                    }
                }

                var plan = pendingPlans
                    .Select(p => (p.Group.LibraryId, p.Group.LibraryName, p.Group.SeriesId, p.Group.SeriesName, p.PendingCount))
                    .ToList();

                var totalPendingEpisodes = plan.Sum(p => p.PendingCount);
                if (totalPendingEpisodes == 0)
                {
                    externalProgress?.Report(100);
                    var skipMsg = totalSkippedEpisodes > 0
                        ? $"已跳过全部 {totalSkippedEpisodes} 集（均已有标记或已分析）"
                        : "未发现需要解析的剧集";

                    if (onlySeriesIds == null || onlySeriesIds.Count == 0)
                    {
                        _tracker.BeginRun(cfg.MaxConcurrency, plan);
                        _tracker.CompleteRun(DetectionState.Completed, skipMsg);
                    }

                    _logger?.Info($"[Lumina.Emby] Intro/Outro detection skipped: all {totalSkippedEpisodes} episodes across {groups.Count} seasons are already processed.");
                    return;
                }

                _tracker.BeginRun(cfg.MaxConcurrency, plan);
                _logger?.Info($"[Lumina.Emby] Starting multi-threaded Intro/Outro detection: {pendingPlans.Count} seasons ({totalPendingEpisodes} pending, {totalSkippedEpisodes} skipped), threads={cfg.MaxConcurrency}");

                var doneCounter = 0;
                using var workerSem = new SemaphoreSlim(cfg.MaxConcurrency, cfg.MaxConcurrency);

                // Process seasons sequentially so all MaxConcurrency worker threads focus on finishing
                // one season rapidly at a time, giving smooth real-time progress and clear active visibility.
                foreach (var workPlan in pendingPlans)
                {
                    ct.ThrowIfCancellationRequested();

                    await AnalyzeSeasonAsync(workPlan, cfg, workerSem, () =>
                    {
                        var done = Interlocked.Increment(ref doneCounter);
                        externalProgress?.Report(Math.Min(100.0, done * 100.0 / totalPendingEpisodes));
                    }, ct).ConfigureAwait(false);
                }

                externalProgress?.Report(100);
                var snap = _tracker.GetSnapshot();
                var elapsed = snap.StartedAt.HasValue ? (DateTimeOffset.UtcNow - snap.StartedAt.Value).TotalSeconds : 0;
                var skipSuffix = totalSkippedEpisodes > 0 ? $"，跳过 {totalSkippedEpisodes}" : string.Empty;
                var msg = $"解析完成：{snap.CompletedEpisodes}/{snap.TotalEpisodes} 集（片头 {snap.DetectedIntros}，片尾 {snap.DetectedOutros}{skipSuffix}，耗时 {elapsed:F1}s）";
                _tracker.CompleteRun(DetectionState.Completed, msg);
                _logger?.Info($"[Lumina.Emby] {msg}");
            }
            catch (OperationCanceledException)
            {
                _tracker.CompleteRun(DetectionState.Cancelled, "探测任务已取消");
                _logger?.Info("[Lumina.Emby] Intro/Outro detection cancelled.");
            }
            catch (Exception ex)
            {
                _tracker.CompleteRun(DetectionState.Failed, $"探测异常：{ex.Message}");
                _logger?.ErrorException("[Lumina.Emby] Intro/Outro detection failed.", ex);
            }
            finally
            {
                lock (_ctsLock)
                {
                    _activeCts?.Dispose();
                    _activeCts = null;
                }

                _runGate.Release();
            }
        }

        private sealed class SeasonGroup
        {
            public string LibraryId { get; init; } = string.Empty;
            public string LibraryName { get; init; } = string.Empty;
            public long SeriesId { get; init; }
            public string SeriesName { get; init; } = string.Empty;
            public int SeasonNumber { get; init; }
            public List<Episode> Episodes { get; init; } = new();
        }

        private sealed class SeasonWorkPlan
        {
            public SeasonGroup Group { get; init; }
            public double[] Durations { get; init; }
            public List<ChapterInfo>[] ExistingChapters { get; init; }
            public bool[] HasExistingIntro { get; init; }
            public bool[] HasExistingOutro { get; init; }
            public bool[] WantIntro { get; init; }
            public bool[] WantOutro { get; init; }
            public bool[] ShouldProcess { get; init; }
            public string[] ExistingSource { get; init; }
            public int PendingCount { get; init; }
            public int SkippedCount { get; init; }
        }

        private static readonly int[] PeerOffsets = { 1, -1, 2, -2, 3, -3 };

        private SeasonWorkPlan PrepareSeasonWorkPlan(
            SeasonGroup group,
            PluginConfiguration cfg,
            Dictionary<long, AnalyzedEpisodeRecord> analyzedMap,
            long? forceRedetectEpisodeId,
            CancellationToken ct)
        {
            var episodes = group.Episodes;
            var n = episodes.Count;
            var durations = new double[n];
            var existingChapters = new List<ChapterInfo>[n];
            var hasExistingIntro = new bool[n];
            var hasExistingOutro = new bool[n];
            var wantIntro = new bool[n];
            var wantOutro = new bool[n];
            var shouldProcess = new bool[n];
            var existingSource = new string[n];
            var pendingCount = 0;
            var skippedCount = 0;

            for (var i = 0; i < n; i++)
            {
                ct.ThrowIfCancellationRequested();
                var ep = episodes[i];
                durations[i] = ep.RunTimeTicks.HasValue && ep.RunTimeTicks.Value > 0
                    ? TimeSpan.FromTicks(ep.RunTimeTicks.Value).TotalSeconds
                    : 0;

                existingChapters[i] = _itemRepository.GetChapters(ep) ?? new List<ChapterInfo>();
                hasExistingIntro[i] = existingChapters[i].Any(c => c.MarkerType == MarkerType.IntroStart)
                                      && existingChapters[i].Any(c => c.MarkerType == MarkerType.IntroEnd);
                hasExistingOutro[i] = existingChapters[i].Any(c => c.MarkerType == MarkerType.CreditsStart);

                var fi = new FileInfo(ep.Path);
                var mtime = fi.Exists ? fi.LastWriteTimeUtc.Ticks : ep.DateModified.UtcTicks;
                var size = fi.Exists ? fi.Length : 0L;

                analyzedMap.TryGetValue(ep.InternalId, out var cachedRec);
                var cacheMatchesFile = cachedRec != null && cachedRec.MtimeTicks == mtime && cachedRec.FileSize == size;
                var alreadyAnalyzed = !cfg.OverwriteExistingMarkers && cacheMatchesFile;
                existingSource[i] = cachedRec?.Source ?? string.Empty;

                if (forceRedetectEpisodeId.HasValue)
                {
                    var isTarget = ep.InternalId == forceRedetectEpisodeId.Value;
                    wantIntro[i] = isTarget && cfg.DetectIntro;
                    wantOutro[i] = isTarget && cfg.DetectOutro;
                }
                else
                {
                    wantIntro[i] = cfg.DetectIntro && (cfg.OverwriteExistingMarkers || (!hasExistingIntro[i] && !alreadyAnalyzed));
                    wantOutro[i] = cfg.DetectOutro && (cfg.OverwriteExistingMarkers || (!hasExistingOutro[i] && !alreadyAnalyzed));
                }

                shouldProcess[i] = wantIntro[i] || wantOutro[i];
                if (shouldProcess[i])
                {
                    pendingCount++;
                }
                else
                {
                    skippedCount++;
                    // Backfill cache ONCE for episodes that already have Emby markers without a matching cache row,
                    // without ever overwriting existing cache rows or their original source on subsequent runs.
                    if (!forceRedetectEpisodeId.HasValue &&
                        !cacheMatchesFile &&
                        (hasExistingIntro[i] || hasExistingOutro[i]))
                    {
                        var preservedSource = !string.IsNullOrWhiteSpace(existingSource[i])
                            ? existingSource[i]
                            : "Existing";
                        _cacheRepository.MarkEpisodeAnalyzed(
                            ep.InternalId,
                            mtime,
                            size,
                            hasExistingIntro[i],
                            hasExistingOutro[i],
                            preservedSource);
                    }
                }
            }

            return new SeasonWorkPlan
            {
                Group = group,
                Durations = durations,
                ExistingChapters = existingChapters,
                HasExistingIntro = hasExistingIntro,
                HasExistingOutro = hasExistingOutro,
                WantIntro = wantIntro,
                WantOutro = wantOutro,
                ShouldProcess = shouldProcess,
                ExistingSource = existingSource,
                PendingCount = pendingCount,
                SkippedCount = skippedCount
            };
        }

        private static List<int> ComputeExtractionIndices(bool[] needed, int n)
        {
            var selected = new bool[n];
            for (var i = 0; i < n; i++)
            {
                if (!needed[i])
                {
                    continue;
                }

                selected[i] = true;
                foreach (var off in PeerOffsets)
                {
                    var j = i + off;
                    if (j >= 0 && j < n)
                    {
                        selected[j] = true;
                    }
                }
            }

            var indices = new List<int>(n);
            for (var i = 0; i < n; i++)
            {
                if (selected[i])
                {
                    indices.Add(i);
                }
            }

            return indices;
        }

        private List<SeasonGroup> CollectSeasonGroups(PluginConfiguration cfg, HashSet<long> onlySeriesIds, CancellationToken ct)
        {
            var includedLibs = new HashSet<string>(
                (cfg.IncludedLibraries ?? string.Empty)
                    .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim()),
                StringComparer.OrdinalIgnoreCase);

            var allEpisodes = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Episode" },
                Recursive = true,
                IsVirtualItem = false
            }, ct) ?? Array.Empty<BaseItem>();

            var virtualFolders = _libraryManager.GetVirtualFolders() ?? new List<VirtualFolderInfo>();
            var folderMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var vf in virtualFolders)
            {
                if (!string.IsNullOrEmpty(vf.ItemId))
                {
                    folderMap[vf.ItemId] = vf.Name;
                }
            }

            var grouped = new Dictionary<(string LibId, long SeriesId, int SeasonNum), SeasonGroup>();

            foreach (var raw in allEpisodes)
            {
                if (raw is not Episode ep || string.IsNullOrWhiteSpace(ep.Path) || !File.Exists(ep.Path))
                {
                    continue;
                }

                var seriesId = ep.SeriesId > 0 ? ep.SeriesId : (ep.Series?.InternalId ?? ep.InternalId);
                if (onlySeriesIds != null && onlySeriesIds.Count > 0 && !onlySeriesIds.Contains(seriesId))
                {
                    continue;
                }

                var (libId, libName) = ResolveLibrary(ep, folderMap);
                if (includedLibs.Count > 0 && !includedLibs.Contains(libId) && !includedLibs.Contains(libName))
                {
                    continue;
                }

                var seriesName = ep.SeriesName ?? ep.Series?.Name ?? Path.GetFileName(Path.GetDirectoryName(ep.Path)) ?? "未知剧集";
                var seasonNum = ep.ParentIndexNumber ?? 1;

                var key = (libId, seriesId, seasonNum);
                if (!grouped.TryGetValue(key, out var sg))
                {
                    sg = new SeasonGroup
                    {
                        LibraryId = libId,
                        LibraryName = libName,
                        SeriesId = seriesId,
                        SeriesName = seriesName,
                        SeasonNumber = seasonNum
                    };
                    grouped[key] = sg;
                }

                sg.Episodes.Add(ep);
            }

            foreach (var sg in grouped.Values)
            {
                sg.Episodes.Sort((a, b) => (a.IndexNumber ?? 0).CompareTo(b.IndexNumber ?? 0));
            }

            return grouped.Values
                .OrderBy(g => g.LibraryName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.SeriesName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.SeasonNumber)
                .ToList();
        }

        private (string LibId, string LibName) ResolveLibrary(BaseItem item, Dictionary<string, string> folderMap)
        {
            try
            {
                var cols = _libraryManager.GetCollectionFolders(item);
                if (cols != null && cols.Length > 0 && cols[0] != null)
                {
                    var id = cols[0].InternalId.ToString();
                    return (id, cols[0].Name ?? "媒体库");
                }
            }
            catch
            {
                // fallback below
            }

            var first = folderMap.FirstOrDefault();
            return !string.IsNullOrEmpty(first.Key) ? (first.Key, first.Value) : ("default", "默认媒体库");
        }

        private async Task AnalyzeSeasonAsync(
            SeasonWorkPlan workPlan,
            PluginConfiguration cfg,
            SemaphoreSlim workerSem,
            Action onEpisodeCompleted,
            CancellationToken ct)
        {
            var group = workPlan.Group;
            var episodes = group.Episodes;
            var n = episodes.Count;
            var results = new DetectedMarkers[n];
            var durations = workPlan.Durations;
            var existingChapters = workPlan.ExistingChapters;

            // Separate "needs audio fingerprint extraction" from "needs saving to Emby DB"
            // so Tier-1 named chapter hits ALWAYS get persisted to Emby Chapters3!
            var needExtractIntro = new bool[n];
            var needExtractOutro = new bool[n];
            var shouldSaveIntro = new bool[n];
            var shouldSaveOutro = new bool[n];

            _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 检查内嵌章节 ({workPlan.PendingCount} 集待探测)", DetectionState.Running, forceNotify: true);

            // Step 1: Hydrate preserved markers for partially-existing targets & run Tier-1 named chapters (zero decode!)
            for (var i = 0; i < n; i++)
            {
                ct.ThrowIfCancellationRequested();
                results[i] = new DetectedMarkers();
                if (!workPlan.ShouldProcess[i])
                {
                    continue;
                }

                var wantIntro = workPlan.WantIntro[i];
                var wantOutro = workPlan.WantOutro[i];
                needExtractIntro[i] = wantIntro;
                needExtractOutro[i] = wantOutro;
                shouldSaveIntro[i] = wantIntro;
                shouldSaveOutro[i] = wantOutro;

                if (workPlan.HasExistingIntro[i] && !wantIntro)
                {
                    var s = existingChapters[i].First(c => c.MarkerType == MarkerType.IntroStart);
                    var e = existingChapters[i].First(c => c.MarkerType == MarkerType.IntroEnd);
                    results[i].IntroStartSec = TimeSpan.FromTicks(s.StartPositionTicks).TotalSeconds;
                    results[i].IntroEndSec = TimeSpan.FromTicks(e.StartPositionTicks).TotalSeconds;
                }

                if (workPlan.HasExistingOutro[i] && !wantOutro)
                {
                    var c = existingChapters[i].First(ch => ch.MarkerType == MarkerType.CreditsStart);
                    results[i].CreditsStartSec = TimeSpan.FromTicks(c.StartPositionTicks).TotalSeconds;
                }

                // Tier 1: Named chapter zero-decode detection (still marks shouldSave=true!)
                if (cfg.DetectionStrategy != DetectionStrategy.ChromaprintOnly && (needExtractIntro[i] || needExtractOutro[i]))
                {
                    var chDetected = BoundaryRefiner.TryDetectFromNamedChapters(
                        existingChapters[i],
                        durations[i],
                        cfg.MinSegmentSeconds,
                        cfg.MaxIntroSeconds,
                        cfg.MaxOutroSeconds);

                    if (needExtractIntro[i] && chDetected.IntroStartSec.HasValue && chDetected.IntroEndSec.HasValue)
                    {
                        results[i].IntroStartSec = chDetected.IntroStartSec;
                        results[i].IntroEndSec = chDetected.IntroEndSec;
                        results[i].Source = "Chapter";
                        needExtractIntro[i] = false; // Skip ffmpeg extraction; still saved because shouldSaveIntro[i] == true!
                    }

                    if (needExtractOutro[i] && chDetected.CreditsStartSec.HasValue)
                    {
                        results[i].CreditsStartSec = chDetected.CreditsStartSec;
                        results[i].CreditsEndSec = chDetected.CreditsEndSec;
                        if (string.IsNullOrEmpty(results[i].Source))
                        {
                            results[i].Source = "Chapter";
                        }
                        else if (!results[i].Source.Contains("Chapter", StringComparison.OrdinalIgnoreCase))
                        {
                            results[i].Source += "+Chapter";
                        }

                        needExtractOutro[i] = false; // Skip ffmpeg extraction; still saved because shouldSaveOutro[i] == true!
                    }
                }
            }

            // Step 2: Tier-2 Multi-threaded Chromaprint audio fingerprinting (for seasons with >= 2 episodes)
            var useChromaprint = cfg.DetectionStrategy != DetectionStrategy.ChapterAndBlackFrame && n >= 2;
            var anyNeedIntro = useChromaprint && needExtractIntro.Any(x => x);
            var anyNeedOutro = useChromaprint && needExtractOutro.Any(x => x);

            if (anyNeedIntro)
            {
                var introIndices = ComputeExtractionIndices(needExtractIntro, n);
                var doneIntroFp = 0;
                _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 提取片头指纹 (0/{introIndices.Count})", DetectionState.Running, forceNotify: true);
                var introFps = new (uint[] Samples, double StartSec)[n];

                var tasks = introIndices.Select(async idx =>
                {
                    var ep = episodes[idx];
                    var epLabel = FormatEpisodeLabel(group.SeasonNumber, ep, idx);
                    var dur = durations[idx] > 30 ? Math.Min(cfg.IntroSearchMinutes * 60.0, durations[idx] * 0.45) : cfg.IntroSearchMinutes * 60.0;
                    await workerSem.WaitAsync(ct).ConfigureAwait(false);
                    var workKey = _tracker.BeginEpisodeWork(group.SeriesId, group.LibraryName, group.SeriesName, epLabel, "提取片头指纹");
                    try
                    {
                        introFps[idx] = (await GetOrExtractFingerprintAsync(ep, "intro", 0, dur, ct).ConfigureAwait(false), 0);
                    }
                    finally
                    {
                        var finished = Interlocked.Increment(ref doneIntroFp);
                        _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 提取片头指纹 ({finished}/{introIndices.Count})", DetectionState.Running);
                        _tracker.EndEpisodeWork(workKey, group.SeriesId, countAsExtracted: workPlan.ShouldProcess[idx] && !anyNeedOutro);
                        workerSem.Release();
                    }
                }).ToArray();

                await Task.WhenAll(tasks).ConfigureAwait(false);

                _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 比对片头指纹序列...", DetectionState.Running);
                MatchSeasonSegments(
                    introFps,
                    needExtractIntro,
                    cfg.MinSegmentSeconds,
                    cfg.MaxIntroSeconds,
                    isIntro: true,
                    results);
            }

            if (anyNeedOutro)
            {
                var outroIndices = ComputeExtractionIndices(needExtractOutro, n);
                var doneOutroFp = 0;
                _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 提取片尾指纹 (0/{outroIndices.Count})", DetectionState.Running, forceNotify: true);
                var outroFps = new (uint[] Samples, double StartSec)[n];

                var tasks = outroIndices.Select(async idx =>
                {
                    var ep = episodes[idx];
                    var totalDur = durations[idx];
                    if (totalDur < 120)
                    {
                        Interlocked.Increment(ref doneOutroFp);
                        return;
                    }

                    var epLabel = FormatEpisodeLabel(group.SeasonNumber, ep, idx);
                    var winDur = Math.Min(cfg.OutroSearchMinutes * 60.0, totalDur * 0.40);
                    var startSec = Math.Max(0, totalDur - winDur);

                    await workerSem.WaitAsync(ct).ConfigureAwait(false);
                    var workKey = _tracker.BeginEpisodeWork(group.SeriesId, group.LibraryName, group.SeriesName, epLabel, "提取片尾指纹");
                    try
                    {
                        outroFps[idx] = (await GetOrExtractFingerprintAsync(ep, "outro", startSec, winDur, ct).ConfigureAwait(false), startSec);
                    }
                    finally
                    {
                        var finished = Interlocked.Increment(ref doneOutroFp);
                        _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 提取片尾指纹 ({finished}/{outroIndices.Count})", DetectionState.Running);
                        _tracker.EndEpisodeWork(workKey, group.SeriesId, countAsExtracted: workPlan.ShouldProcess[idx]);
                        workerSem.Release();
                    }
                }).ToArray();

                await Task.WhenAll(tasks).ConfigureAwait(false);

                _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 比对片尾指纹序列...", DetectionState.Running);
                MatchSeasonSegments(
                    outroFps,
                    needExtractOutro,
                    cfg.MinSegmentSeconds,
                    cfg.MaxOutroSeconds,
                    isIntro: false,
                    results);
            }

            // Step 3: Boundary silence refinement + Tier-3 black-frame credits fallback + Save to Emby native Chapters
            // Only finalize, cache, and log episodes that actually needed detection in this run.
            var finalizeTasks = Enumerable.Range(0, n)
                .Where(idx => workPlan.ShouldProcess[idx])
                .Select(async idx =>
            {
                var ep = episodes[idx];
                var epNum = ep.IndexNumber ?? (idx + 1);
                var epLabel = FormatEpisodeLabel(group.SeasonNumber, ep, idx);
                var res = results[idx];
                var totalDur = durations[idx];
                var failed = false;

                try
                {
                    // Tier-3 Blackframe credits fallback for unmatched episodes
                    if (needExtractOutro[idx] && !res.CreditsStartSec.HasValue && cfg.EnableBlackFrameFallback && totalDur >= 120)
                    {
                        await workerSem.WaitAsync(ct).ConfigureAwait(false);
                        var workKey = _tracker.BeginEpisodeWork(group.SeriesId, group.LibraryName, group.SeriesName, epLabel, "片尾黑帧检测");
                        try
                        {
                            var bfStart = await _refiner.DetectCreditsByBlackFrameAsync(
                                ep.Path, totalDur, cfg.OutroSearchMinutes, cfg.MinSegmentSeconds, ct).ConfigureAwait(false);
                            if (bfStart.HasValue)
                            {
                                res.CreditsStartSec = bfStart.Value;
                                res.Source = string.IsNullOrEmpty(res.Source) ? "BlackFrame" : res.Source + "+BlackFrame";
                            }
                        }
                        finally
                        {
                            _tracker.EndEpisodeWork(workKey, group.SeriesId);
                            workerSem.Release();
                        }
                    }

                    // Tier-2 Silence boundary refinement for Chromaprint matches
                    if (cfg.EnableBoundaryRefinement && res.Source.Contains("Chromaprint", StringComparison.OrdinalIgnoreCase))
                    {
                        await workerSem.WaitAsync(ct).ConfigureAwait(false);
                        var workKey = _tracker.BeginEpisodeWork(group.SeriesId, group.LibraryName, group.SeriesName, epLabel, "静音边界精修");
                        try
                        {
                            if (needExtractIntro[idx] && res.IntroStartSec.HasValue && res.IntroEndSec.HasValue)
                            {
                                res.IntroStartSec = await _refiner.SnapToSilenceAsync(ep.Path, res.IntroStartSec.Value, totalDur, preferSilenceEnd: true, ct).ConfigureAwait(false);
                                res.IntroEndSec = await _refiner.SnapToSilenceAsync(ep.Path, res.IntroEndSec.Value, totalDur, preferSilenceEnd: false, ct).ConfigureAwait(false);
                            }

                            if (needExtractOutro[idx] && res.CreditsStartSec.HasValue)
                            {
                                res.CreditsStartSec = await _refiner.SnapToSilenceAsync(ep.Path, res.CreditsStartSec.Value, totalDur, preferSilenceEnd: false, ct).ConfigureAwait(false);
                            }
                        }
                        finally
                        {
                            _tracker.EndEpisodeWork(workKey, group.SeriesId);
                            workerSem.Release();
                        }
                    }

                    // Persist native Emby ChapterInfo markers (for Tier-1 Chapters, Tier-2 Chromaprint, AND Tier-3 BlackFrame!)
                    var updateIntro = shouldSaveIntro[idx] && res.IntroStartSec.HasValue && res.IntroEndSec.HasValue &&
                                      res.IntroEndSec.Value > res.IntroStartSec.Value + 5;
                    var updateOutro = shouldSaveOutro[idx] && res.CreditsStartSec.HasValue && res.CreditsStartSec.Value > 30;

                    if (updateIntro || updateOutro)
                    {
                        SaveNativeMarkers(ep.InternalId, existingChapters[idx], res, updateIntro, updateOutro);
                    }

                    if (string.IsNullOrEmpty(res.Source) &&
                        (res.IntroStartSec.HasValue || res.CreditsStartSec.HasValue))
                    {
                        res.Source = !string.IsNullOrWhiteSpace(workPlan.ExistingSource[idx])
                            ? workPlan.ExistingSource[idx]
                            : "Existing";
                    }

                    if (!failed)
                    {
                        var fiDone = new FileInfo(ep.Path);
                        var doneMtime = fiDone.Exists ? fiDone.LastWriteTimeUtc.Ticks : ep.DateModified.UtcTicks;
                        var doneSize = fiDone.Exists ? fiDone.Length : 0L;
                        _cacheRepository.MarkEpisodeAnalyzed(
                            ep.InternalId,
                            doneMtime,
                            doneSize,
                            res.IntroStartSec.HasValue && res.IntroEndSec.HasValue,
                            res.CreditsStartSec.HasValue,
                            res.Source);
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    failed = true;
                    _logger?.Warn($"[Lumina.Emby] Failed finalizing markers for '{ep.Name}': {ex.Message}");
                }

                var parts = new List<string>();
                if (res.IntroStartSec.HasValue && res.IntroEndSec.HasValue)
                {
                    parts.Add($"片头 {FormatTime(res.IntroStartSec.Value)}-{FormatTime(res.IntroEndSec.Value)}");
                }

                if (res.CreditsStartSec.HasValue)
                {
                    parts.Add($"片尾 {FormatTime(res.CreditsStartSec.Value)}");
                }

                var markerText = parts.Count > 0
                    ? string.Join(" | ", parts) + (string.IsNullOrEmpty(res.Source) ? "" : $" [{res.Source}]")
                    : "未检测到重复片头片尾";

                _tracker.ReportEpisodeDone(
                    group.SeriesId,
                    ep.InternalId,
                    group.SeasonNumber,
                    epNum,
                    epLabel,
                    res.IntroStartSec.HasValue && res.IntroEndSec.HasValue,
                    res.CreditsStartSec.HasValue,
                    markerText,
                    failed);

                _logRepo?.AddLog(
                    LogCategory.IntroSkip,
                    failed ? LogResult.Failed : LogResult.Success,
                    group.SeriesName,
                    markerText,
                    group.LibraryName,
                    group.SeriesId,
                    ep.InternalId,
                    epLabel);

                onEpisodeCompleted();
            }).ToArray();

            await Task.WhenAll(finalizeTasks).ConfigureAwait(false);
        }

        private static string FormatEpisodeLabel(int seasonNumber, Episode ep, int idx)
        {
            return $"S{seasonNumber:D2}E{(ep.IndexNumber ?? (idx + 1)):D2} {ep.Name}";
        }

        private async Task<uint[]> GetOrExtractFingerprintAsync(
            Episode ep,
            string windowKind,
            double startSec,
            double durationSec,
            CancellationToken ct)
        {
            var fi = new FileInfo(ep.Path);
            var mtime = fi.Exists ? fi.LastWriteTimeUtc.Ticks : ep.DateModified.UtcTicks;
            var size = fi.Exists ? fi.Length : 0L;

            if (_cacheRepository.TryGetFingerprint(ep.InternalId, windowKind, startSec, durationSec, mtime, size, out var cached))
            {
                return cached.Samples;
            }

            var samples = await _extractor.ExtractAsync(ep.Path, startSec, durationSec, ct).ConfigureAwait(false);
            if (samples.Length > 0)
            {
                _cacheRepository.SaveFingerprint(ep.InternalId, windowKind, startSec, durationSec, mtime, size, samples);
            }

            return samples;
        }

        private static void MatchSeasonSegments(
            (uint[] Samples, double StartSec)[] fps,
            bool[] needed,
            int minSegSec,
            int maxSegSec,
            bool isIntro,
            DetectedMarkers[] results)
        {
            var n = fps.Length;
            for (var i = 0; i < n; i++)
            {
                if (!needed[i] || fps[i].Samples == null || fps[i].Samples.Length == 0)
                {
                    continue;
                }

                var matches = new List<SegmentMatch>();

                foreach (var off in PeerOffsets)
                {
                    var j = i + off;
                    if (j < 0 || j >= n || fps[j].Samples == null || fps[j].Samples.Length == 0)
                    {
                        continue;
                    }

                    var m = FingerprintMatcher.FindBestMatch(
                        fps[i].Samples, fps[i].StartSec,
                        fps[j].Samples, fps[j].StartSec,
                        minSegSec, maxSegSec);

                    if (m != null)
                    {
                        matches.Add(m);
                        if (matches.Count >= 2 && m.Confidence >= 0.72)
                        {
                            break;
                        }
                    }
                }

                if (matches.Count == 0)
                {
                    continue;
                }

                matches.Sort((a, b) => b.Confidence.CompareTo(a.Confidence));
                var chosen = matches[0];
                if (matches.Count >= 2 && Math.Abs(matches[0].Ep1StartSec - matches[1].Ep1StartSec) <= 3.0)
                {
                    var start = (matches[0].Ep1StartSec + matches[1].Ep1StartSec) / 2.0;
                    var end = (matches[0].Ep1EndSec + matches[1].Ep1EndSec) / 2.0;
                    AssignMatch(results[i], isIntro, start, end);
                }
                else
                {
                    AssignMatch(results[i], isIntro, chosen.Ep1StartSec, chosen.Ep1EndSec);
                }
            }
        }

        private static void AssignMatch(DetectedMarkers res, bool isIntro, double startSec, double endSec)
        {
            if (isIntro)
            {
                res.IntroStartSec = startSec;
                res.IntroEndSec = endSec;
            }
            else
            {
                res.CreditsStartSec = startSec;
                res.CreditsEndSec = endSec;
            }

            if (string.IsNullOrEmpty(res.Source))
            {
                res.Source = "Chromaprint";
            }
            else if (!res.Source.Contains("Chromaprint", StringComparison.OrdinalIgnoreCase))
            {
                res.Source += "+Chromaprint";
            }
        }

        private void SaveNativeMarkers(
            long itemId,
            List<ChapterInfo> existing,
            DetectedMarkers detected,
            bool updateIntro,
            bool updateOutro)
        {
            var updatedTypes = new List<MarkerType>();
            if (updateIntro)
            {
                updatedTypes.Add(MarkerType.IntroStart);
                updatedTypes.Add(MarkerType.IntroEnd);
            }

            if (updateOutro)
            {
                updatedTypes.Add(MarkerType.CreditsStart);
            }

            var merged = new List<ChapterInfo>();
            if (existing != null)
            {
                foreach (var ch in existing)
                {
                    if (!updatedTypes.Contains(ch.MarkerType))
                    {
                        merged.Add(ch);
                    }
                }
            }

            if (updateIntro)
            {
                merged.Add(new ChapterInfo
                {
                    Name = "Intro",
                    MarkerType = MarkerType.IntroStart,
                    StartPositionTicks = TimeSpan.FromSeconds(detected.IntroStartSec.Value).Ticks
                });
                merged.Add(new ChapterInfo
                {
                    Name = "Intro End",
                    MarkerType = MarkerType.IntroEnd,
                    StartPositionTicks = TimeSpan.FromSeconds(detected.IntroEndSec.Value).Ticks
                });
            }

            if (updateOutro)
            {
                merged.Add(new ChapterInfo
                {
                    Name = "Credits",
                    MarkerType = MarkerType.CreditsStart,
                    StartPositionTicks = TimeSpan.FromSeconds(detected.CreditsStartSec.Value).Ticks
                });
            }

            merged.Sort((a, b) => a.StartPositionTicks.CompareTo(b.StartPositionTicks));
            for (var i = 0; i < merged.Count; i++)
            {
                merged[i].ChapterIndex = i;
            }

            _itemRepository.SaveChapters(itemId, true, merged);
        }

        private void OnItemAdded(object sender, ItemChangeEventArgs e)
        {
            if (_disposed || e?.Item is not Episode ep)
            {
                return;
            }

            var cfg = _configStore.Current;
            if (!cfg.EnableIntroOutroTakeover || !cfg.AutoDetectOnNewEpisode)
            {
                return;
            }

            var seriesId = ep.SeriesId > 0 ? ep.SeriesId : (ep.Series?.InternalId ?? 0);
            if (seriesId <= 0)
            {
                return;
            }

            _pendingAutoSeries[seriesId] = 1;
            lock (_autoTimerLock)
            {
                if (_disposed)
                {
                    return;
                }

                if (_autoTimer == null)
                {
                    _autoTimer = new Timer(_ => _ = FlushAutoDetectAsync(), null, 8000, Timeout.Infinite);
                }
                else
                {
                    _autoTimer.Change(8000, Timeout.Infinite);
                }
            }
        }

        private async Task FlushAutoDetectAsync()
        {
            if (_disposed || _pendingAutoSeries.IsEmpty)
            {
                return;
            }

            var ids = new HashSet<long>(_pendingAutoSeries.Keys);
            foreach (var id in ids)
            {
                _pendingAutoSeries.TryRemove(id, out _);
            }

            await RunAllAsync(null, CancellationToken.None, ids).ConfigureAwait(false);
        }

        private static string FormatTime(double seconds)
        {
            var ts = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return ts.TotalHours >= 1 ? ts.ToString(@"hh\:mm\:ss") : ts.ToString(@"mm\:ss");
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _libraryManager.ItemAdded -= OnItemAdded;
            CancelActiveRun();

            lock (_autoTimerLock)
            {
                _autoTimer?.Dispose();
                _autoTimer = null;
            }

            _runGate.Dispose();
        }
    }
}
