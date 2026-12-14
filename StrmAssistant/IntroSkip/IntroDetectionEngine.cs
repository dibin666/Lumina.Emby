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
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Logging;
using StrmAssistant.Configuration;

namespace StrmAssistant.IntroSkip
{
    public sealed class IntroDetectionEngine : IDisposable
    {
        private readonly ILibraryManager _libraryManager;
        private readonly IItemRepository _itemRepository;
        private readonly ConfigurationStore _configStore;
        private readonly IntroCacheRepository _cacheRepository;
        private readonly ChromaprintExtractor _extractor;
        private readonly BoundaryRefiner _refiner;
        private readonly DetectionProgressTracker _tracker;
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

        public IntroDetectionEngine(
            ILibraryManager libraryManager,
            IItemRepository itemRepository,
            IMediaEncoder mediaEncoder,
            ConfigurationStore configStore,
            IntroCacheRepository cacheRepository,
            ILogger logger)
        {
            _libraryManager = libraryManager;
            _itemRepository = itemRepository;
            _configStore = configStore;
            _cacheRepository = cacheRepository;
            _logger = logger;

#pragma warning disable CS0618
            var ffmpegPath = mediaEncoder?.FfmpegConfig?.EncoderPath ?? mediaEncoder?.EncoderPath;
#pragma warning restore CS0618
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

        public async Task RunAllAsync(IProgress<double> externalProgress, CancellationToken externalToken, HashSet<long> onlySeriesIds = null)
        {
            if (_disposed)
            {
                return;
            }

            if (!await _runGate.WaitAsync(0, externalToken).ConfigureAwait(false))
            {
                _logger.Info("[StrmAssistant] Intro/Outro detection is already running; skipping duplicate trigger.");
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
                var plan = groups
                    .Select(g => (g.LibraryId, g.LibraryName, g.SeriesId, g.SeriesName, g.Episodes.Count))
                    .ToList();

                var totalEpisodes = plan.Sum(p => p.Count);
                _tracker.BeginRun(cfg.MaxConcurrency, plan);

                if (totalEpisodes == 0)
                {
                    externalProgress?.Report(100);
                    _tracker.CompleteRun(DetectionState.Completed, "未发现需要解析的剧集");
                    return;
                }

                _logger.Info($"[StrmAssistant] Starting multi-threaded Intro/Outro detection: {groups.Count} seasons, {totalEpisodes} episodes, threads={cfg.MaxConcurrency}");

                var doneCounter = 0;
                using var workerSem = new SemaphoreSlim(cfg.MaxConcurrency, cfg.MaxConcurrency);

                // Process seasons concurrently (bounded by MaxConcurrency) and also parallelize fingerprint extraction inside each season
                var seasonTasks = groups.Select(async group =>
                {
                    await AnalyzeSeasonAsync(group, cfg, workerSem, () =>
                    {
                        var done = Interlocked.Increment(ref doneCounter);
                        externalProgress?.Report(Math.Min(100.0, done * 100.0 / totalEpisodes));
                    }, ct).ConfigureAwait(false);
                }).ToArray();

                await Task.WhenAll(seasonTasks).ConfigureAwait(false);

                externalProgress?.Report(100);
                var snap = _tracker.GetSnapshot();
                var elapsed = snap.StartedAt.HasValue ? (DateTimeOffset.UtcNow - snap.StartedAt.Value).TotalSeconds : 0;
                var msg = $"解析完成：{snap.CompletedEpisodes}/{snap.TotalEpisodes} 集（片头 {snap.DetectedIntros}，片尾 {snap.DetectedOutros}，耗时 {elapsed:F1}s）";
                _tracker.CompleteRun(DetectionState.Completed, msg);
                _logger.Info($"[StrmAssistant] {msg}");
            }
            catch (OperationCanceledException)
            {
                _tracker.CompleteRun(DetectionState.Cancelled, "探测任务已取消");
                _logger.Info("[StrmAssistant] Intro/Outro detection cancelled.");
            }
            catch (Exception ex)
            {
                _tracker.CompleteRun(DetectionState.Failed, $"探测异常：{ex.Message}");
                _logger.ErrorException("[StrmAssistant] Intro/Outro detection failed.", ex);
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

            // Map library folders for each episode
            var virtualFolders = _libraryManager.GetVirtualFolders() ?? new List<MediaBrowser.Model.Entities.VirtualFolderInfo>();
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
            SeasonGroup group,
            PluginConfiguration cfg,
            SemaphoreSlim workerSem,
            Action onEpisodeCompleted,
            CancellationToken ct)
        {
            var episodes = group.Episodes;
            var n = episodes.Count;
            var results = new DetectedMarkers[n];
            var durations = new double[n];
            var existingChapters = new List<ChapterInfo>[n];
            var needIntro = new bool[n];
            var needOutro = new bool[n];

            _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 检查已有标记与章节...", DetectionState.Running);

            // Step 1: Check existing markers & Tier-1 named chapters (zero decode!)
            for (var i = 0; i < n; i++)
            {
                ct.ThrowIfCancellationRequested();
                var ep = episodes[i];
                durations[i] = ep.RunTimeTicks.HasValue && ep.RunTimeTicks.Value > 0
                    ? TimeSpan.FromTicks(ep.RunTimeTicks.Value).TotalSeconds
                    : 0;

                existingChapters[i] = _itemRepository.GetChapters(ep) ?? new List<ChapterInfo>();
                var hasExistingIntro = existingChapters[i].Any(c => c.MarkerType == MarkerType.IntroStart)
                                       && existingChapters[i].Any(c => c.MarkerType == MarkerType.IntroEnd);
                var hasExistingOutro = existingChapters[i].Any(c => c.MarkerType == MarkerType.CreditsStart);

                results[i] = new DetectedMarkers();
                needIntro[i] = cfg.DetectIntro && (cfg.OverwriteExistingMarkers || !hasExistingIntro);
                needOutro[i] = cfg.DetectOutro && (cfg.OverwriteExistingMarkers || !hasExistingOutro);

                if (hasExistingIntro && !needIntro[i])
                {
                    var s = existingChapters[i].First(c => c.MarkerType == MarkerType.IntroStart);
                    var e = existingChapters[i].First(c => c.MarkerType == MarkerType.IntroEnd);
                    results[i].IntroStartSec = TimeSpan.FromTicks(s.StartPositionTicks).TotalSeconds;
                    results[i].IntroEndSec = TimeSpan.FromTicks(e.StartPositionTicks).TotalSeconds;
                    results[i].Source = "Existing";
                }

                if (hasExistingOutro && !needOutro[i])
                {
                    var c = existingChapters[i].First(ch => ch.MarkerType == MarkerType.CreditsStart);
                    results[i].CreditsStartSec = TimeSpan.FromTicks(c.StartPositionTicks).TotalSeconds;
                    results[i].Source = string.IsNullOrEmpty(results[i].Source) ? "Existing" : results[i].Source;
                }

                // Tier 1: Named chapter zero-decode detection
                if (cfg.DetectionStrategy != DetectionStrategy.ChromaprintOnly && (needIntro[i] || needOutro[i]))
                {
                    var chDetected = BoundaryRefiner.TryDetectFromNamedChapters(
                        existingChapters[i],
                        durations[i],
                        cfg.MinSegmentSeconds,
                        cfg.MaxIntroSeconds,
                        cfg.MaxOutroSeconds);

                    if (needIntro[i] && chDetected.IntroStartSec.HasValue && chDetected.IntroEndSec.HasValue)
                    {
                        results[i].IntroStartSec = chDetected.IntroStartSec;
                        results[i].IntroEndSec = chDetected.IntroEndSec;
                        results[i].Source = "Chapter";
                        needIntro[i] = false;
                    }

                    if (needOutro[i] && chDetected.CreditsStartSec.HasValue)
                    {
                        results[i].CreditsStartSec = chDetected.CreditsStartSec;
                        results[i].CreditsEndSec = chDetected.CreditsEndSec;
                        results[i].Source = string.IsNullOrEmpty(results[i].Source) ? "Chapter" : results[i].Source + "+Chapter";
                        needOutro[i] = false;
                    }
                }
            }

            // Step 2: Tier-2 Multi-threaded Chromaprint audio fingerprinting (for seasons with >= 2 episodes)
            var useChromaprint = cfg.DetectionStrategy != DetectionStrategy.ChapterAndBlackFrame && n >= 2;
            var anyNeedIntro = useChromaprint && needIntro.Any(x => x);
            var anyNeedOutro = useChromaprint && needOutro.Any(x => x);

            if (anyNeedIntro)
            {
                _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 多线程提取片头音频指纹 ({n} 集)...", DetectionState.Running);
                var introFps = new (uint[] Samples, double StartSec)[n];

                var tasks = Enumerable.Range(0, n).Select(async idx =>
                {
                    var ep = episodes[idx];
                    var dur = durations[idx] > 30 ? Math.Min(cfg.IntroSearchMinutes * 60.0, durations[idx] * 0.45) : cfg.IntroSearchMinutes * 60.0;
                    await workerSem.WaitAsync(ct).ConfigureAwait(false);
                    _tracker.AdjustActiveWorkers(1);
                    try
                    {
                        introFps[idx] = (await GetOrExtractFingerprintAsync(ep, "intro", 0, dur, ct).ConfigureAwait(false), 0);
                    }
                    finally
                    {
                        _tracker.AdjustActiveWorkers(-1);
                        workerSem.Release();
                    }
                }).ToArray();

                await Task.WhenAll(tasks).ConfigureAwait(false);

                _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 比对片头指纹序列...", DetectionState.Running);
                MatchSeasonSegments(
                    introFps,
                    needIntro,
                    cfg.MinSegmentSeconds,
                    cfg.MaxIntroSeconds,
                    isIntro: true,
                    results);
            }

            if (anyNeedOutro)
            {
                _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 多线程提取片尾音频指纹 ({n} 集)...", DetectionState.Running);
                var outroFps = new (uint[] Samples, double StartSec)[n];

                var tasks = Enumerable.Range(0, n).Select(async idx =>
                {
                    var ep = episodes[idx];
                    var totalDur = durations[idx];
                    if (totalDur < 120)
                    {
                        return;
                    }

                    var winDur = Math.Min(cfg.OutroSearchMinutes * 60.0, totalDur * 0.40);
                    var startSec = Math.Max(0, totalDur - winDur);

                    await workerSem.WaitAsync(ct).ConfigureAwait(false);
                    _tracker.AdjustActiveWorkers(1);
                    try
                    {
                        outroFps[idx] = (await GetOrExtractFingerprintAsync(ep, "outro", startSec, winDur, ct).ConfigureAwait(false), startSec);
                    }
                    finally
                    {
                        _tracker.AdjustActiveWorkers(-1);
                        workerSem.Release();
                    }
                }).ToArray();

                await Task.WhenAll(tasks).ConfigureAwait(false);

                _tracker.SetSeriesStep(group.SeriesId, $"S{group.SeasonNumber:D2} 比对片尾指纹序列...", DetectionState.Running);
                MatchSeasonSegments(
                    outroFps,
                    needOutro,
                    cfg.MinSegmentSeconds,
                    cfg.MaxOutroSeconds,
                    isIntro: false,
                    results);
            }

            // Step 3: Boundary silence refinement + Tier-3 black-frame credits fallback + Save to Emby native Chapters
            var finalizeTasks = Enumerable.Range(0, n).Select(async idx =>
            {
                var ep = episodes[idx];
                var res = results[idx];
                var totalDur = durations[idx];
                var failed = false;

                try
                {
                    // Tier-3 Blackframe credits fallback for unmatched episodes
                    if (needOutro[idx] && !res.CreditsStartSec.HasValue && cfg.EnableBlackFrameFallback && totalDur >= 120)
                    {
                        await workerSem.WaitAsync(ct).ConfigureAwait(false);
                        _tracker.AdjustActiveWorkers(1);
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
                            _tracker.AdjustActiveWorkers(-1);
                            workerSem.Release();
                        }
                    }

                    // Tier-2 Silence boundary refinement for Chromaprint matches
                    if (cfg.EnableBoundaryRefinement && res.Source.Contains("Chromaprint", StringComparison.OrdinalIgnoreCase))
                    {
                        await workerSem.WaitAsync(ct).ConfigureAwait(false);
                        _tracker.AdjustActiveWorkers(1);
                        try
                        {
                            if (needIntro[idx] && res.IntroStartSec.HasValue && res.IntroEndSec.HasValue)
                            {
                                res.IntroStartSec = await _refiner.SnapToSilenceAsync(ep.Path, res.IntroStartSec.Value, totalDur, preferSilenceEnd: true, ct).ConfigureAwait(false);
                                res.IntroEndSec = await _refiner.SnapToSilenceAsync(ep.Path, res.IntroEndSec.Value, totalDur, preferSilenceEnd: false, ct).ConfigureAwait(false);
                            }

                            if (needOutro[idx] && res.CreditsStartSec.HasValue)
                            {
                                res.CreditsStartSec = await _refiner.SnapToSilenceAsync(ep.Path, res.CreditsStartSec.Value, totalDur, preferSilenceEnd: false, ct).ConfigureAwait(false);
                            }
                        }
                        finally
                        {
                            _tracker.AdjustActiveWorkers(-1);
                            workerSem.Release();
                        }
                    }

                    // Persist native Emby ChapterInfo markers if anything new was detected
                    var updateIntro = needIntro[idx] && res.IntroStartSec.HasValue && res.IntroEndSec.HasValue &&
                                      res.IntroEndSec.Value > res.IntroStartSec.Value + 5;
                    var updateOutro = needOutro[idx] && res.CreditsStartSec.HasValue && res.CreditsStartSec.Value > 30;

                    if (updateIntro || updateOutro)
                    {
                        SaveNativeMarkers(ep.InternalId, existingChapters[idx], res, updateIntro, updateOutro);
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    failed = true;
                    _logger.Warn($"[StrmAssistant] Failed finalizing markers for '{ep.Name}': {ex.Message}");
                }

                var label = $"S{group.SeasonNumber:D2}E{(ep.IndexNumber ?? (idx + 1)):D2} {ep.Name}";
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
                    label,
                    res.IntroStartSec.HasValue && res.IntroEndSec.HasValue,
                    res.CreditsStartSec.HasValue,
                    markerText,
                    failed);

                onEpisodeCompleted();
            }).ToArray();

            await Task.WhenAll(finalizeTasks).ConfigureAwait(false);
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

                // Pair with up to 4 nearest episodes (adjacent first: handles multi-OP/ED anime arcs cleanly)
                var peerOffsets = new[] { 1, -1, 2, -2, 3, -3 };
                var matches = new List<SegmentMatch>();

                foreach (var off in peerOffsets)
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
                        // High-confidence consensus from 2 peers is sufficient — saves extra pairwise comparisons!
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

                // Multi-peer consensus: prefer median/highest-confidence alignment
                matches.Sort((a, b) => b.Confidence.CompareTo(a.Confidence));
                var chosen = matches[0];
                if (matches.Count >= 2 && Math.Abs(matches[0].Ep1StartSec - matches[1].Ep1StartSec) <= 3.0)
                {
                    // Average closely agreeing peers for sub-second precision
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
