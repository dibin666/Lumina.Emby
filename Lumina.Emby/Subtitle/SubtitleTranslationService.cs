using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.Subtitle
{
    public sealed class SubtitleTranslationService : IDisposable
    {
        private readonly ILibraryManager _libraryManager;
        private readonly IProviderManager _providerManager;
        private readonly IMediaSourceManager _mediaSourceManager;
        private readonly ConfigurationStore _configStore;
        private readonly ProcessingLogRepository _logRepo;
        private readonly SeriesGlossaryRepository _glossaryRepo;
        private readonly ExaSearchClient _exaClient;
        private readonly LlmTranslationClient _llmClient;
        private readonly SubtitleProgressTracker _tracker;
        private readonly string _ffmpegPath;
        private readonly ILogger _logger;

        private readonly SemaphoreSlim _concurrencySem;
        private readonly ConcurrentDictionary<long, byte> _pendingAutoEpisodes = new();
        private readonly ConcurrentDictionary<string, byte> _inFlightSourcePaths = new(StringComparer.OrdinalIgnoreCase);
        private readonly object _autoTimerLock = new();
        private Timer _autoTimer;
        private volatile bool _disposed;

        public SubtitleProgressTracker ProgressTracker => _tracker;
        public SeriesGlossaryRepository GlossaryRepository => _glossaryRepo;
        public event EventHandler SubtitleCompleted;

        public SubtitleTranslationService(
            ILibraryManager libraryManager,
            IProviderManager providerManager,
            IMediaSourceManager mediaSourceManager,
            ConfigurationStore configStore,
            ProcessingLogRepository logRepo,
            string dataFolder,
            ILogger logger,
            string ffmpegPath = null,
            SeriesGlossaryRepository glossaryRepo = null,
            System.Net.Http.HttpMessageHandler llmHttpHandler = null)
        {
            _libraryManager = libraryManager;
            _providerManager = providerManager;
            _mediaSourceManager = mediaSourceManager;
            _configStore = configStore;
            _logRepo = logRepo;
            _glossaryRepo = glossaryRepo;
            _logger = logger;
            _ffmpegPath = !string.IsNullOrWhiteSpace(ffmpegPath)
                ? ffmpegPath
                : (File.Exists("/bin/ffmpeg") ? "/bin/ffmpeg" : "ffmpeg");

            _exaClient = new ExaSearchClient(dataFolder, logger);
            _llmClient = new LlmTranslationClient(logger, llmHttpHandler);
            _tracker = new SubtitleProgressTracker();

            var maxConc = Math.Clamp(_configStore?.Current?.SubtitleConcurrency ?? 2, 1, 8);
            _concurrencySem = new SemaphoreSlim(maxConc, 8);

            if (_libraryManager != null)
            {
                _libraryManager.ItemAdded += OnLibraryItemChanged;
                _libraryManager.ItemUpdated += OnLibraryItemChanged;
            }
        }

        public List<ExternalSubtitleTrackInfo> ListEpisodeExternalSubtitles(long episodeId)
        {
            var item = _libraryManager?.GetItemById(episodeId);
            if (item == null || string.IsNullOrWhiteSpace(item.Path))
            {
                return new List<ExternalSubtitleTrackInfo>();
            }

            return ListEpisodeSubtitlesInternal(item, dirFileCache: null);
        }

        internal List<ExternalSubtitleTrackInfo> ListEpisodeSubtitlesInternal(
            BaseItem item,
            Dictionary<string, string[]> dirFileCache)
        {
            var result = new List<ExternalSubtitleTrackInfo>();
            if (item == null || string.IsNullOrWhiteSpace(item.Path))
            {
                return result;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Collect BOTH External AND Embedded text subtitle streams from Emby MediaStreams
            try
            {
                var streams = _mediaSourceManager?.GetMediaStreams(item.InternalId) ?? new List<MediaStream>();
                foreach (var ms in streams)
                {
                    if (ms == null || ms.Type != MediaStreamType.Subtitle)
                    {
                        continue;
                    }

                    if (ms.IsExternal)
                    {
                        if (string.IsNullOrWhiteSpace(ms.Path)) continue;
                        if (!ms.IsTextSubtitleStream || !SubtitleFormatHelper.IsSupportedTextSubtitleFile(ms.Path)) continue;
                        if (File.Exists(ms.Path) && seen.Add(ms.Path))
                        {
                            result.Add(BuildTrackInfo(item.Path, ms.Path, ms.Language, ms.DisplayTitle, ms.Title, ms.Codec));
                        }
                    }
                    else
                    {
                        // Embedded text subtitle stream (ASS / SSA / SRT / SubRip / WebVTT / mov_text / etc.)
                        if (!SubtitleFormatHelper.IsEmbeddedTextSubtitleCodec(ms.Codec, ms.IsTextSubtitleStream))
                        {
                            continue;
                        }

                        var key = $"embedded:{ms.Index}";
                        if (seen.Add(key))
                        {
                            result.Add(BuildEmbeddedTrackInfo(ms));
                        }
                    }
                }
            }
            catch
            {
                // fallback to filesystem scan below
            }

            // 2. Scan sibling external subtitle files (using optional directory cache to avoid N*FS scans)
            try
            {
                var dir = Path.GetDirectoryName(item.Path);
                var videoStem = Path.GetFileNameWithoutExtension(item.Path);
                if (!string.IsNullOrEmpty(dir) && !string.IsNullOrEmpty(videoStem))
                {
                    string[] dirFiles;
                    if (dirFileCache != null)
                    {
                        if (!dirFileCache.TryGetValue(dir, out dirFiles))
                        {
                            dirFiles = Directory.Exists(dir) ? Directory.GetFiles(dir) : Array.Empty<string>();
                            dirFileCache[dir] = dirFiles;
                        }
                    }
                    else
                    {
                        dirFiles = Directory.Exists(dir) ? Directory.GetFiles(dir) : Array.Empty<string>();
                    }

                    foreach (var file in dirFiles)
                    {
                        if (string.Equals(file, item.Path, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var fileName = Path.GetFileName(file);
                        if (!fileName.StartsWith(videoStem, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (fileName.Length > videoStem.Length)
                        {
                            var nextCh = fileName[videoStem.Length];
                            if (nextCh != '.' && nextCh != '_' && nextCh != ' ' && nextCh != '-' && nextCh != '[' && nextCh != '(')
                            {
                                continue;
                            }
                        }

                        if (!SubtitleFormatHelper.IsSupportedTextSubtitleFile(file))
                        {
                            continue;
                        }

                        if (seen.Add(file))
                        {
                            result.Add(BuildTrackInfo(item.Path, file, null, null, null, null));
                        }
                    }
                }
            }
            catch
            {
                // ignore directory enumeration issues
            }

            return result
                .OrderBy(t => t.IsTranslatedByLumina ? 2 : (t.IsExternal ? 0 : 1))
                .ThenBy(t => t.StreamIndex)
                .ThenBy(t => t.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public (int ExternalSourceCount, int EmbeddedSourceCount, int TranslatedCount) CountEpisodeListSubtitlesFast(
            IReadOnlyList<BaseItem> episodes,
            Dictionary<string, string[]> dirFileCache)
        {
            if (episodes == null || episodes.Count == 0)
            {
                return (0, 0, 0);
            }

            var extCount = 0;
            var embCount = 0;
            var transCount = 0;
            foreach (var ep in episodes)
            {
                var tracks = ListEpisodeSubtitlesInternal(ep, dirFileCache);
                foreach (var t in tracks)
                {
                    if (t.IsTranslatedByLumina) transCount++;
                    else if (t.IsExternal) extCount++;
                    else embCount++;
                }
            }

            return (extCount, embCount, transCount);
        }

        public (int SourceCount, int TranslatedCount) CountSeriesSubtitles(long seriesId)
        {
            if (_libraryManager == null || seriesId <= 0)
            {
                return (0, 0);
            }

            try
            {
                var eps = _libraryManager.GetItemList(new InternalItemsQuery
                {
                    IncludeItemTypes = new[] { "Episode" },
                    AncestorIds = new[] { seriesId },
                    Recursive = true,
                    IsVirtualItem = false
                }) ?? Array.Empty<BaseItem>();

                var sourceCount = 0;
                var translatedCount = 0;
                foreach (var ep in eps)
                {
                    var tracks = ListEpisodeExternalSubtitles(ep.InternalId);
                    sourceCount += tracks.Count(t => !t.IsTranslatedByLumina);
                    translatedCount += tracks.Count(t => t.IsTranslatedByLumina);
                }

                return (sourceCount, translatedCount);
            }
            catch
            {
                return (0, 0);
            }
        }

        public bool IsSeriesAutoEnabled(long seriesId)
        {
            if (seriesId <= 0) return false;
            var cfg = _configStore?.Current;
            if (cfg == null) return false;

            var ids = ParseIdSet(cfg.AutoSubtitleSeriesIds);
            return ids.Contains(seriesId.ToString());
        }

        public void SetSeriesAutoEnabled(long seriesId, bool enabled)
        {
            if (seriesId <= 0 || _configStore == null) return;
            var idStr = seriesId.ToString();

            _configStore.Update(cfg =>
            {
                var set = ParseIdSet(cfg.AutoSubtitleSeriesIds);
                if (enabled)
                {
                    set.Add(idStr);
                    cfg.EnableAutoSubtitleTranslate = true;
                }
                else
                {
                    set.Remove(idStr);
                }

                cfg.AutoSubtitleSeriesIds = string.Join(",", set.OrderBy(x => x, StringComparer.Ordinal));
            });
        }

        public SubtitleJobSnapshot StartManualEpisodeTranslation(SubtitleJobRequest request)
        {
            var item = _libraryManager?.GetItemById(request.EpisodeId);
            if (item == null)
            {
                var failSnap = new SubtitleJobSnapshot
                {
                    JobId = Guid.NewGuid().ToString("N"),
                    EpisodeId = request.EpisodeId,
                    State = "Failed",
                    Stage = "未找到对应的单集/影片",
                    ErrorMessage = $"Item {request.EpisodeId} not found",
                    StartedAt = DateTimeOffset.UtcNow,
                    FinishedAt = DateTimeOffset.UtcNow
                };
                return failSnap;
            }

            var (libName, seriesId, seriesName, epLabel) = ResolveItemMeta(item);
            var jobId = Guid.NewGuid().ToString("N");
            var initial = new SubtitleJobSnapshot
            {
                JobId = jobId,
                SeriesId = seriesId,
                SeriesName = seriesName,
                LibraryName = libName,
                EpisodeId = item.InternalId,
                EpisodeLabel = epLabel,
                SourceFile = !string.IsNullOrWhiteSpace(request.SubtitlePath) ? Path.GetFileName(request.SubtitlePath) : string.Empty,
                State = "Queued",
                Stage = "排队等待翻译...",
                Percent = 0,
                StartedAt = DateTimeOffset.UtcNow
            };

            _tracker.RegisterJob(initial);
            _ = Task.Run(() => ExecuteEpisodeJobAsync(jobId, item, request, CancellationToken.None));
            return initial;
        }

        public List<SubtitleJobSnapshot> StartManualSeriesTranslation(
            long seriesId,
            string targetLanguage = null,
            SubtitleOutputMode? outputMode = null,
            bool? useExa = null,
            bool? overwrite = null,
            string sourceLanguage = null)
        {
            var jobs = new List<SubtitleJobSnapshot>();
            if (_libraryManager == null || seriesId <= 0)
            {
                return jobs;
            }

            var eps = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Episode" },
                AncestorIds = new[] { seriesId },
                Recursive = true,
                IsVirtualItem = false
            }) ?? Array.Empty<BaseItem>();

            foreach (var ep in eps.OfType<Episode>()
                         .OrderBy(e => e.ParentIndexNumber ?? 1)
                         .ThenBy(e => e.IndexNumber ?? 0))
            {
                var tracks = ListEpisodeExternalSubtitles(ep.InternalId);
                if (!tracks.Any(t => !t.IsTranslatedByLumina))
                {
                    continue;
                }

                var snap = StartManualEpisodeTranslation(new SubtitleJobRequest
                {
                    EpisodeId = ep.InternalId,
                    SeriesId = seriesId,
                    SourceLanguage = sourceLanguage,
                    TargetLanguage = targetLanguage,
                    OutputMode = outputMode,
                    UseExaSearch = useExa,
                    OverwriteExisting = overwrite,
                    TriggeredBy = "Manual-Series"
                });
                jobs.Add(snap);
            }

            return jobs;
        }

        public void StartAutoScanBackground()
        {
            _ = Task.Run(() => RunAutoScanAsync(null, CancellationToken.None));
        }

        public async Task RunAutoScanAsync(IProgress<double> progress, CancellationToken ct)
        {
            if (_disposed || _libraryManager == null)
            {
                return;
            }

            var cfg = _configStore.CloneCurrent();
            if (!cfg.EnableSubtitleTranslation || !cfg.EnableAutoSubtitleTranslate)
            {
                progress?.Report(100);
                return;
            }

            var allEps = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Episode" },
                Recursive = true,
                IsVirtualItem = false
            }, ct) ?? Array.Empty<BaseItem>();

            var eligible = new List<BaseItem>();
            foreach (var raw in allEps)
            {
                if (raw is Episode ep && IsEpisodeEligibleForAuto(ep, cfg))
                {
                    var tracks = ListEpisodeExternalSubtitles(ep.InternalId);
                    var hasSource = tracks.Any(t => !t.IsTranslatedByLumina);
                    var hasTrans = tracks.Any(t => t.IsTranslatedByLumina);
                    if (hasSource && (cfg.OverwriteExistingTranslatedSubtitles || !hasTrans))
                    {
                        eligible.Add(ep);
                    }
                }
            }

            if (eligible.Count == 0)
            {
                progress?.Report(100);
                return;
            }

            var epPercents = new Dictionary<string, int>(StringComparer.Ordinal);
            var progressLock = new object();
            void ReportEpisodeProgress(string jobId, int percent)
            {
                lock (progressLock)
                {
                    epPercents[jobId] = Math.Clamp(percent, 0, 100);
                    progress?.Report(Math.Clamp(epPercents.Values.Sum() / (double)eligible.Count, 0.0, 100.0));
                }
            }

            var tasks = eligible.Select(async ep =>
            {
                var req = new SubtitleJobRequest
                {
                    EpisodeId = ep.InternalId,
                    TriggeredBy = "Auto"
                };
                var (libName, seriesId, seriesName, epLabel) = ResolveItemMeta(ep);
                var jobId = Guid.NewGuid().ToString("N");
                _tracker.RegisterJob(new SubtitleJobSnapshot
                {
                    JobId = jobId,
                    SeriesId = seriesId,
                    SeriesName = seriesName,
                    LibraryName = libName,
                    EpisodeId = ep.InternalId,
                    EpisodeLabel = epLabel,
                    State = "Queued",
                    Stage = "自动翻译排队中...",
                    Percent = 0,
                    StartedAt = DateTimeOffset.UtcNow
                });

                await ExecuteEpisodeJobAsync(jobId, ep, req, ct, pct => ReportEpisodeProgress(jobId, pct)).ConfigureAwait(false);
                ReportEpisodeProgress(jobId, 100);
            }).ToArray();

            await Task.WhenAll(tasks).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            progress?.Report(100);
        }

        public Task<(bool Ok, string Message)> TestLlmApiAsync(CancellationToken ct)
        {
            var cfg = _configStore?.CloneCurrent() ?? new PluginConfiguration();
            return _llmClient.TestConnectionAsync(cfg, ct);
        }

        public Task<(bool Ok, string Message)> TestLlmApiAsync(PluginConfiguration overrideCfg, CancellationToken ct)
        {
            var cfg = overrideCfg ?? _configStore?.CloneCurrent() ?? new PluginConfiguration();
            return _llmClient.TestConnectionAsync(cfg, ct);
        }

        public Task<(bool Ok, string Message)> TestExaApiAsync(CancellationToken ct)
        {
            var cfg = _configStore?.CloneCurrent() ?? new PluginConfiguration();
            return _exaClient.TestConnectionAsync(cfg, ct);
        }

        public Task<(bool Ok, string Message)> TestExaApiAsync(PluginConfiguration overrideCfg, CancellationToken ct)
        {
            var cfg = overrideCfg ?? _configStore?.CloneCurrent() ?? new PluginConfiguration();
            return _exaClient.TestConnectionAsync(cfg, ct);
        }

        /// <summary>
        /// Dry-run preview: translates only the first N lines (default 15) without writing any file to disk.
        /// Applies series glossary and optional Exa context, and records preview API usage.
        /// </summary>
        public async Task<SubtitlePreviewResult> PreviewEpisodeTranslationAsync(
            SubtitlePreviewRequest request,
            CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            if (request == null || request.EpisodeId <= 0)
            {
                return new SubtitlePreviewResult { Ok = false, Message = "未指定待预览的单集或影片" };
            }

            var item = _libraryManager?.GetItemById(request.EpisodeId);
            if (item == null)
            {
                return new SubtitlePreviewResult { Ok = false, EpisodeId = request.EpisodeId, Message = $"未找到对应的单集/影片 (ID: {request.EpisodeId})" };
            }

            var cfg = _configStore?.CloneCurrent() ?? new PluginConfiguration();
            var (_, seriesId, seriesName, epLabel) = ResolveItemMeta(item);
            var targetLang = !string.IsNullOrWhiteSpace(request.TargetLanguage) ? request.TargetLanguage.Trim() : cfg.SubtitleTargetLanguage;
            var outputMode = request.OutputMode ?? cfg.SubtitleOutputMode;
            var useExa = request.UseExaSearch ?? cfg.EnableExaSearch;
            var maxLines = Math.Clamp(request.PreviewLineCount <= 0 ? 15 : request.PreviewLineCount, 5, 25);
            var styleOpts = SubtitleAssStyleOptions.FromConfiguration(cfg);

            string tempExtractedPath = null;
            try
            {
                var tracks = ListEpisodeExternalSubtitles(item.InternalId);
                var explicitKey = request.SubtitlePath;
                if (string.IsNullOrWhiteSpace(explicitKey) && request.StreamIndex.HasValue && request.StreamIndex.Value >= 0)
                {
                    explicitKey = $"embedded:{request.StreamIndex.Value}";
                }

                var sourceTrack = SelectSourceTrack(
                    tracks,
                    explicitKey,
                    request.SourceLanguage,
                    cfg.PreferredSourceLanguages,
                    cfg.SubtitleSourcePreference);
                if (sourceTrack == null)
                {
                    return new SubtitlePreviewResult
                    {
                        Ok = false,
                        EpisodeId = item.InternalId,
                        EpisodeLabel = epLabel,
                        Message = "未找到可预览的外挂或内嵌文本字幕"
                    };
                }

                string workingPath;
                if (sourceTrack.IsExternal)
                {
                    workingPath = sourceTrack.Path;
                }
                else
                {
                    tempExtractedPath = await ExtractEmbeddedSubtitleAsync(item.Path, sourceTrack, ct).ConfigureAwait(false);
                    workingPath = tempExtractedPath;
                }

                var rawContent = SrtVttSubtitleProcessor.ReadSubtitleFileWithEncoding(workingPath);
                var isAss = string.Equals(sourceTrack.Format, "ASS", StringComparison.OrdinalIgnoreCase);

                List<SubtitleTranslationItem> allItems;
                List<string> plainOriginals;
                bool canConvertToAss;

                if (isAss)
                {
                    var assDoc = AssSubtitleProcessor.Parse(rawContent);
                    allItems = assDoc.Entries
                        .Select(e => new SubtitleTranslationItem { Id = e.EntryIndex, Text = e.PlaceholderText })
                        .ToList();
                    plainOriginals = assDoc.Entries.Select(e => e.OriginalPlainText).ToList();
                    canConvertToAss = false;
                }
                else
                {
                    var textDoc = SrtVttSubtitleProcessor.Parse(workingPath, rawContent);
                    allItems = textDoc.Entries
                        .Select(e => new SubtitleTranslationItem { Id = e.EntryIndex, Text = e.PlaceholderText })
                        .ToList();
                    plainOriginals = textDoc.Entries.Select(e => e.OriginalText).ToList();
                    canConvertToAss = styleOpts.IsStyled && styleOpts.ConvertSrtToAss && SrtVttSubtitleProcessor.CanExportStyledAss(textDoc);
                }

                if (allItems.Count == 0)
                {
                    return new SubtitlePreviewResult
                    {
                        Ok = false,
                        EpisodeId = item.InternalId,
                        EpisodeLabel = epLabel,
                        TrackDisplayName = sourceTrack.DisplayName,
                        Message = "该字幕文件没有可翻译文本条目"
                    };
                }

                var sampleCount = Math.Min(maxLines, allItems.Count);
                var batch = allItems.Take(sampleCount).ToList();
                var nextCtx = allItems.Skip(sampleCount).Take(3).Select(x => x.Text).ToList();

                var exaContext = string.Empty;
                var usedExa = false;
                if (useExa && !string.IsNullOrWhiteSpace(cfg.ExaApiKey))
                {
                    var seriesItem = seriesId > 0 ? _libraryManager.GetItemById(seriesId) : null;
                    exaContext = await _exaClient.SearchContextAsync(
                        cfg,
                        seriesName,
                        seriesItem?.OriginalTitle ?? item.OriginalTitle,
                        seriesItem?.ProductionYear ?? item.ProductionYear,
                        epLabel,
                        ct).ConfigureAwait(false);
                    usedExa = !string.IsNullOrWhiteSpace(exaContext);
                }

                var glossaryEntries = seriesId > 0 && _glossaryRepo != null
                    ? _glossaryRepo.ListEntries(seriesId)
                    : new List<GlossaryEntry>();
                var glossaryContext = SeriesGlossaryRepository.FormatPromptBlock(glossaryEntries);

                var batchRes = await _llmClient.TranslateBatchDetailedAsync(
                    cfg,
                    batch,
                    Array.Empty<string>(),
                    nextCtx,
                    targetLang,
                    seriesName,
                    epLabel,
                    exaContext,
                    glossaryContext,
                    ct).ConfigureAwait(false);

                sw.Stop();
                _logRepo?.RecordApiUsage(
                    cfg.SubtitleApiProvider.ToString(),
                    cfg.SubtitleModelName,
                    LogResult.Success,
                    batches: 1,
                    translatedLines: batchRes.Translations.Count,
                    promptTokens: batchRes.Usage.PromptTokens,
                    completionTokens: batchRes.Usage.CompletionTokens,
                    totalTokens: batchRes.Usage.TotalTokens,
                    usageEstimated: batchRes.Usage.IsEstimated,
                    durationMs: sw.ElapsedMilliseconds,
                    seriesId: seriesId,
                    episodeId: item.InternalId,
                    seriesName: seriesName,
                    episodeLabel: epLabel,
                    isPreview: true);

                var previewLines = new List<SubtitlePreviewLine>(sampleCount);
                for (var i = 0; i < sampleCount; i++)
                {
                    var id = batch[i].Id;
                    var orig = i < plainOriginals.Count ? plainOriginals[i] : batch[i].Text;
                    batchRes.Translations.TryGetValue(id, out var translatedRaw);
                    var cleanTranslated = StripPreviewPlaceholders(translatedRaw ?? string.Empty);
                    previewLines.Add(new SubtitlePreviewLine
                    {
                        Index = i + 1,
                        Original = orig.Replace("\r\n", " ").Replace("\n", " / ").Trim(),
                        Translated = cleanTranslated
                    });
                }

                var outFmt = isAss || canConvertToAss ? "ASS" : sourceTrack.Format;
                return new SubtitlePreviewResult
                {
                    Ok = true,
                    Message = $"试翻完成：{previewLines.Count}/{allItems.Count} 行（耗时 {sw.ElapsedMilliseconds / 1000.0:F1}s）",
                    EpisodeId = item.InternalId,
                    EpisodeLabel = epLabel,
                    TrackDisplayName = sourceTrack.IsExternal ? sourceTrack.FileName : sourceTrack.DisplayName,
                    Format = sourceTrack.Format,
                    OutputFormat = outFmt,
                    TargetLanguage = targetLang,
                    OutputMode = outputMode.ToString(),
                    StylePreset = styleOpts.Preset.ToString(),
                    PrimaryColorHex = styleOpts.PrimaryColorHex,
                    SecondaryColorHex = styleOpts.SecondaryColorHex,
                    OutlineColorHex = styleOpts.OutlineColorHex,
                    ModelName = cfg.SubtitleModelName,
                    TotalSourceLines = allItems.Count,
                    PreviewedLines = previewLines.Count,
                    GlossaryCount = glossaryEntries.Count,
                    UsedExa = usedExa,
                    TotalTokens = batchRes.Usage.TotalTokens,
                    UsageEstimated = batchRes.Usage.IsEstimated,
                    ElapsedMs = sw.ElapsedMilliseconds,
                    Lines = previewLines
                };
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                sw.Stop();
                return new SubtitlePreviewResult { Ok = false, EpisodeId = item.InternalId, EpisodeLabel = epLabel, Message = "试翻预览已取消" };
            }
            catch (Exception ex)
            {
                sw.Stop();
                _logRepo?.RecordApiUsage(
                    cfg.SubtitleApiProvider.ToString(),
                    cfg.SubtitleModelName,
                    LogResult.Failed,
                    batches: 1,
                    translatedLines: 0,
                    promptTokens: 0,
                    completionTokens: 0,
                    totalTokens: 0,
                    usageEstimated: false,
                    durationMs: sw.ElapsedMilliseconds,
                    seriesId: seriesId,
                    episodeId: item.InternalId,
                    seriesName: seriesName,
                    episodeLabel: epLabel,
                    isPreview: true);
                return new SubtitlePreviewResult
                {
                    Ok = false,
                    EpisodeId = item.InternalId,
                    EpisodeLabel = epLabel,
                    Message = $"试翻失败：{ex.Message}"
                };
            }
            finally
            {
                if (!string.IsNullOrEmpty(tempExtractedPath))
                {
                    try { if (File.Exists(tempExtractedPath)) File.Delete(tempExtractedPath); } catch { }
                }
            }
        }

        /// <summary>
        /// Uses the configured LLM to extract recurring character names, places, and signature terms
        /// from a series' first available subtitle track and merges them into the series glossary.
        /// </summary>
        public async Task<GlossaryExtractResult> ExtractSeriesGlossaryAsync(
            long seriesId,
            CancellationToken ct,
            bool saveToRepository = true)
        {
            var sw = Stopwatch.StartNew();
            if (seriesId <= 0 || _libraryManager == null)
            {
                return new GlossaryExtractResult { Ok = false, Message = "剧集 ID 无效或媒体库服务未就绪" };
            }

            var cfg = _configStore?.CloneCurrent() ?? new PluginConfiguration();
            var seriesItem = _libraryManager.GetItemById(seriesId);
            var seriesName = seriesItem?.Name ?? $"Series #{seriesId}";

            var eps = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "Episode" },
                AncestorIds = new[] { seriesId },
                Recursive = true,
                IsVirtualItem = false
            }) ?? Array.Empty<BaseItem>();

            var orderedEps = eps.OfType<Episode>()
                .OrderBy(e => e.ParentIndexNumber ?? 1)
                .ThenBy(e => e.IndexNumber ?? 0)
                .ToList();

            Episode chosenEp = null;
            ExternalSubtitleTrackInfo chosenTrack = null;
            foreach (var ep in orderedEps)
            {
                var tracks = ListEpisodeExternalSubtitles(ep.InternalId);
                var tr = SelectSourceTrack(tracks, null, null, cfg.PreferredSourceLanguages, cfg.SubtitleSourcePreference);
                if (tr != null)
                {
                    chosenEp = ep;
                    chosenTrack = tr;
                    break;
                }
            }

            if (chosenEp == null || chosenTrack == null)
            {
                return new GlossaryExtractResult { Ok = false, Message = "该剧集下未找到可供提取术语的文本字幕" };
            }

            string tempExtractedPath = null;
            try
            {
                var workingPath = chosenTrack.IsExternal
                    ? chosenTrack.Path
                    : (tempExtractedPath = await ExtractEmbeddedSubtitleAsync(chosenEp.Path, chosenTrack, ct).ConfigureAwait(false));

                var rawContent = SrtVttSubtitleProcessor.ReadSubtitleFileWithEncoding(workingPath);
                var isAss = string.Equals(chosenTrack.Format, "ASS", StringComparison.OrdinalIgnoreCase);

                List<string> lines;
                if (isAss)
                {
                    lines = AssSubtitleProcessor.Parse(rawContent).Entries.Select(e => e.OriginalPlainText).ToList();
                }
                else
                {
                    lines = SrtVttSubtitleProcessor.Parse(workingPath, rawContent).Entries.Select(e => e.OriginalText).ToList();
                }

                if (lines.Count == 0)
                {
                    return new GlossaryExtractResult { Ok = false, Message = "首集字幕无有效文本内容" };
                }

                // Sample evenly up to 80 lines across the episode to capture intro, mid-episode, and outro names
                var samplePairs = SampleLinesEvenly(lines, 80)
                    .Select(l => (Original: l, Translated: string.Empty))
                    .ToList();

                var (extracted, usage) = await _llmClient.ExtractGlossaryTermsAsync(
                    cfg,
                    samplePairs,
                    cfg.SubtitleTargetLanguage,
                    seriesName,
                    ct).ConfigureAwait(false);

                sw.Stop();
                _logRepo?.RecordApiUsage(
                    cfg.SubtitleApiProvider.ToString(),
                    cfg.SubtitleModelName,
                    LogResult.Success,
                    batches: 1,
                    translatedLines: extracted.Count,
                    promptTokens: usage.PromptTokens,
                    completionTokens: usage.CompletionTokens,
                    totalTokens: usage.TotalTokens,
                    usageEstimated: usage.IsEstimated,
                    durationMs: sw.ElapsedMilliseconds,
                    seriesId: seriesId,
                    episodeId: chosenEp.InternalId,
                    seriesName: seriesName,
                    episodeLabel: $"Glossary-Extract S{(chosenEp.ParentIndexNumber ?? 1):D2}E{(chosenEp.IndexNumber ?? 0):D2}",
                    isPreview: true);

                var added = 0;
                var merged = extracted;
                if (saveToRepository && _glossaryRepo != null)
                {
                    added = _glossaryRepo.MergeExtractedTerms(seriesId, extracted);
                    merged = _glossaryRepo.ListEntries(seriesId);
                }

                return new GlossaryExtractResult
                {
                    Ok = true,
                    Message = extracted.Count > 0
                        ? $"已提取 {extracted.Count} 条术语（新增 {added} 条，现有共 {merged.Count} 条）"
                        : "未在首集字幕中识别出需要固定的专有名词",
                    ExtractedCount = extracted.Count,
                    AddedCount = added,
                    TotalTokens = usage.TotalTokens,
                    ElapsedMs = sw.ElapsedMilliseconds,
                    ExtractedEntries = extracted,
                    MergedEntries = merged
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                return new GlossaryExtractResult
                {
                    Ok = false,
                    ElapsedMs = sw.ElapsedMilliseconds,
                    Message = $"术语提取失败：{ex.Message}"
                };
            }
            finally
            {
                if (!string.IsNullOrEmpty(tempExtractedPath))
                {
                    try { if (File.Exists(tempExtractedPath)) File.Delete(tempExtractedPath); } catch { }
                }
            }
        }

        private static string StripPreviewPlaceholders(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var cleaned = System.Text.RegularExpressions.Regex.Replace(text, @"⟪T\d+⟫", string.Empty);
            return cleaned.Replace("⟪NL⟫", " / ").Replace("\r\n", " / ").Replace("\n", " / ").Trim();
        }

        private static List<string> SampleLinesEvenly(IReadOnlyList<string> lines, int maxSamples)
        {
            if (lines.Count <= maxSamples)
            {
                return lines.ToList();
            }

            var result = new List<string>(maxSamples);
            var step = (lines.Count - 1) / (double)(maxSamples - 1);
            for (var i = 0; i < maxSamples; i++)
            {
                var idx = Math.Clamp((int)Math.Round(i * step), 0, lines.Count - 1);
                result.Add(lines[idx]);
            }

            return result;
        }

        private async Task ExecuteEpisodeJobAsync(
            string jobId,
            BaseItem item,
            SubtitleJobRequest request,
            CancellationToken ct,
            Action<int> onPercentChanged = null)
        {
            var sw = Stopwatch.StartNew();
            var cfg = _configStore.CloneCurrent();
            var (libName, seriesId, seriesName, epLabel) = ResolveItemMeta(item);
            var targetLang = !string.IsNullOrWhiteSpace(request.TargetLanguage) ? request.TargetLanguage.Trim() : cfg.SubtitleTargetLanguage;
            var outputMode = request.OutputMode ?? cfg.SubtitleOutputMode;
            var useExa = request.UseExaSearch ?? cfg.EnableExaSearch;
            var overwrite = request.OverwriteExisting ?? cfg.OverwriteExistingTranslatedSubtitles;

            void ReportStep(int pct, Action<SubtitleJobSnapshot> updater, bool forceNotify = true)
            {
                var clamped = Math.Clamp(pct, 0, 100);
                _tracker.UpdateJob(jobId, j =>
                {
                    j.Percent = clamped;
                    updater?.Invoke(j);
                }, forceNotify: forceNotify);
                try { onPercentChanged?.Invoke(clamped); } catch { }
            }

            string acquiredSourcePath = null;
            string tempExtractedPath = null;
            var acquiredSlot = false;
            var styleOpts = SubtitleAssStyleOptions.FromConfiguration(cfg);
            long totalPromptTokens = 0;
            long totalCompletionTokens = 0;
            long totalTokensUsed = 0;
            var anyUsageEstimated = false;
            var executedBatches = 0;
            var translatedLineCount = 0;
            var llmAttempted = false;
            try
            {
                await _concurrencySem.WaitAsync(ct).ConfigureAwait(false);
                acquiredSlot = true;
                ReportStep(5, j =>
                {
                    j.State = "Running";
                    j.Stage = "扫描外挂与内嵌文本字幕...";
                });

                var tracks = ListEpisodeExternalSubtitles(item.InternalId);
                var explicitKey = request.SubtitlePath;
                if (string.IsNullOrWhiteSpace(explicitKey) && request.StreamIndex.HasValue && request.StreamIndex.Value >= 0)
                {
                    explicitKey = $"embedded:{request.StreamIndex.Value}";
                }

                var sourceTrack = SelectSourceTrack(
                    tracks,
                    explicitKey,
                    request.SourceLanguage,
                    cfg.PreferredSourceLanguages,
                    cfg.SubtitleSourcePreference);
                if (sourceTrack == null)
                {
                    var msg = !string.IsNullOrWhiteSpace(request.SourceLanguage)
                        ? $"未找到源语言为「{request.SourceLanguage}」的可用文本字幕（已忽略图片字幕与已翻译字幕）"
                        : "未找到可用的外挂或内嵌文本字幕（已自动忽略图片字幕与已翻译字幕）";
                    _tracker.CompleteJob(jobId, "Skipped", msg);
                    _logRepo?.AddLog(LogCategory.Subtitle, LogResult.Skipped, seriesName, msg, libName, seriesId, item.InternalId, epLabel, sw.ElapsedMilliseconds);
                    return;
                }

                var sourceKey = sourceTrack.IsExternal ? sourceTrack.Path : $"{item.Path}::{sourceTrack.Path}";
                if (!_inFlightSourcePaths.TryAdd(sourceKey, 1))
                {
                    var msg = $"该字幕正在翻译中，跳过重复任务：{sourceTrack.DisplayName}";
                    _tracker.CompleteJob(jobId, "Skipped", msg);
                    return;
                }
                acquiredSourcePath = sourceKey;

                var isAssSource = string.Equals(sourceTrack.Format, "ASS", StringComparison.OrdinalIgnoreCase);
                var convertTextToStyledAss = !isAssSource &&
                                             styleOpts.IsStyled &&
                                             styleOpts.ConvertSrtToAss &&
                                             (string.Equals(sourceTrack.Format, "SRT", StringComparison.OrdinalIgnoreCase) ||
                                              string.Equals(sourceTrack.Format, "VTT", StringComparison.OrdinalIgnoreCase) ||
                                              string.Equals(sourceTrack.Format, "SBV", StringComparison.OrdinalIgnoreCase));

                var outputPath = sourceTrack.IsExternal
                    ? SubtitleFormatHelper.BuildTranslatedSubtitlePath(item.Path, sourceTrack.Path, targetLang, outputMode, forceAssExtension: convertTextToStyledAss)
                    : SubtitleFormatHelper.BuildTranslatedSubtitlePathForFormat(item.Path, sourceTrack.Format, targetLang, outputMode, forceAssExtension: convertTextToStyledAss);
                var outputFileName = Path.GetFileName(outputPath);

                _tracker.UpdateJob(jobId, j =>
                {
                    j.SourceFile = sourceTrack.IsExternal ? sourceTrack.FileName : sourceTrack.DisplayName;
                    j.OutputFile = outputFileName;
                });

                if (!overwrite && File.Exists(outputPath))
                {
                    var msg = $"目标翻译字幕已存在（未开启覆盖）：{outputFileName}";
                    _tracker.CompleteJob(jobId, "Skipped", msg, outputFileName);
                    _logRepo?.AddLog(LogCategory.Subtitle, LogResult.Skipped, seriesName, msg, libName, seriesId, item.InternalId, epLabel, sw.ElapsedMilliseconds);
                    return;
                }

                // Step 1: Load external file OR extract embedded text subtitle track via ffmpeg
                string workingSubtitlePath;
                if (sourceTrack.IsExternal)
                {
                    workingSubtitlePath = sourceTrack.Path;
                }
                else
                {
                    ReportStep(10, j =>
                    {
                        j.Stage = $"提取内嵌 {sourceTrack.Format} 字幕（Track #{sourceTrack.StreamIndex} · {sourceTrack.LanguageDisplayName}）...";
                    });

                    tempExtractedPath = await ExtractEmbeddedSubtitleAsync(item.Path, sourceTrack, ct).ConfigureAwait(false);
                    workingSubtitlePath = tempExtractedPath;
                }

                ReportStep(15, j =>
                {
                    j.Stage = $"解析 {sourceTrack.Format} 字幕：{(sourceTrack.IsExternal ? sourceTrack.FileName : sourceTrack.DisplayName)}";
                });

                var rawContent = SrtVttSubtitleProcessor.ReadSubtitleFileWithEncoding(workingSubtitlePath);
                var isAss = isAssSource;

                AssDocument assDoc = null;
                ParsedTextSubtitle textDoc = null;
                List<SubtitleTranslationItem> translatableItems;

                if (isAss)
                {
                    assDoc = AssSubtitleProcessor.Parse(rawContent);
                    translatableItems = assDoc.Entries
                        .Select(e => new SubtitleTranslationItem { Id = e.EntryIndex, Text = e.PlaceholderText })
                        .ToList();
                }
                else
                {
                    textDoc = SrtVttSubtitleProcessor.Parse(workingSubtitlePath, rawContent);
                    translatableItems = textDoc.Entries
                        .Select(e => new SubtitleTranslationItem { Id = e.EntryIndex, Text = e.PlaceholderText })
                        .ToList();
                }

                if (translatableItems.Count == 0)
                {
                    var msg = $"字幕文件 {sourceTrack.FileName} 无可翻译文本条目";
                    _tracker.CompleteJob(jobId, "Skipped", msg);
                    _logRepo?.AddLog(LogCategory.Subtitle, LogResult.Skipped, seriesName, msg, libName, seriesId, item.InternalId, epLabel, sw.ElapsedMilliseconds);
                    return;
                }

                // Step 2: Optional Exa search + series glossary lookup
                var exaContext = string.Empty;
                var usedExa = false;
                if (useExa && !string.IsNullOrWhiteSpace(cfg.ExaApiKey))
                {
                    ReportStep(20, j =>
                    {
                        j.TotalLines = translatableItems.Count;
                        j.Stage = "调用 Exa 搜索剧集背景与专有名词...";
                    });

                    var seriesItem = seriesId > 0 ? _libraryManager.GetItemById(seriesId) : null;
                    exaContext = await _exaClient.SearchContextAsync(
                        cfg,
                        seriesName,
                        seriesItem?.OriginalTitle ?? item.OriginalTitle,
                        seriesItem?.ProductionYear ?? item.ProductionYear,
                        epLabel,
                        ct).ConfigureAwait(false);
                    usedExa = !string.IsNullOrWhiteSpace(exaContext);
                }

                var glossaryEntries = seriesId > 0 && _glossaryRepo != null
                    ? _glossaryRepo.ListEntries(seriesId)
                    : new List<GlossaryEntry>();
                var glossaryContext = SeriesGlossaryRepository.FormatPromptBlock(glossaryEntries);

                // Step 3: Batch LLM translation with rolling context window
                var batchSize = Math.Clamp(cfg.SubtitleBatchSize, 5, 100);
                var totalBatches = (int)Math.Ceiling(translatableItems.Count / (double)batchSize);
                var translations = new Dictionary<int, string>(translatableItems.Count);

                ReportStep(24, j =>
                {
                    j.TotalLines = translatableItems.Count;
                    j.TotalBatches = totalBatches;
                    j.CompletedBatches = 0;
                    j.TranslatedLines = 0;
                    j.UsedExa = usedExa;
                    j.Stage = $"准备 AI 翻译（{cfg.SubtitleModelName}，共 {totalBatches} 批 / {translatableItems.Count} 条）";
                });

                for (var b = 0; b < totalBatches; b++)
                {
                    ct.ThrowIfCancellationRequested();
                    var start = b * batchSize;
                    var count = Math.Min(batchSize, translatableItems.Count - start);
                    var batch = translatableItems.GetRange(start, count);

                    var prevCtx = translatableItems
                        .Skip(Math.Max(0, start - 3))
                        .Take(Math.Min(3, start))
                        .Select(x => x.Text)
                        .ToList();
                    var nextCtx = translatableItems
                        .Skip(start + count)
                        .Take(3)
                        .Select(x => x.Text)
                        .ToList();

                    var startPct = 25 + (int)Math.Floor(b * 65.0 / Math.Max(1, totalBatches));
                    ReportStep(startPct, j =>
                    {
                        j.Stage = $"AI 翻译第 {b + 1}/{totalBatches} 批（已译 {translations.Count}/{translatableItems.Count} 条）";
                    });

                    llmAttempted = true;
                    var batchDetailed = await _llmClient.TranslateBatchDetailedAsync(
                        cfg,
                        batch,
                        prevCtx,
                        nextCtx,
                        targetLang,
                        seriesName,
                        epLabel,
                        exaContext,
                        glossaryContext,
                        ct).ConfigureAwait(false);

                    executedBatches++;
                    if (batchDetailed.Usage != null)
                    {
                        totalPromptTokens += batchDetailed.Usage.PromptTokens;
                        totalCompletionTokens += batchDetailed.Usage.CompletionTokens;
                        totalTokensUsed += batchDetailed.Usage.TotalTokens;
                        if (batchDetailed.Usage.IsEstimated)
                        {
                            anyUsageEstimated = true;
                        }
                    }

                    foreach (var kv in batchDetailed.Translations)
                    {
                        translations[kv.Key] = kv.Value;
                    }

                    translatedLineCount = translations.Count;

                    var endPct = 25 + (int)Math.Floor((b + 1) * 65.0 / Math.Max(1, totalBatches));
                    ReportStep(endPct, j =>
                    {
                        j.CompletedBatches = b + 1;
                        j.TranslatedLines = translations.Count;
                        j.Stage = b + 1 < totalBatches
                            ? $"已完成第 {b + 1}/{totalBatches} 批（已译 {translations.Count}/{translatableItems.Count} 条）"
                            : $"AI 翻译完成（共 {totalBatches} 批 / {translations.Count} 条）";
                    });
                }

                // Step 3b: Optional automatic glossary extraction for episodes in a series with sparse glossary
                var autoGlossaryAdded = 0;
                if (cfg.EnableAutoGlossaryExtraction &&
                    seriesId > 0 &&
                    _glossaryRepo != null &&
                    glossaryEntries.Count < 40 &&
                    translations.Count >= 5)
                {
                    try
                    {
                        var pairs = new List<(string Original, string Translated)>();
                        var sampleIndexes = SampleLineIndices(translatableItems.Count, 60);
                        foreach (var idx in sampleIndexes)
                        {
                            var orig = isAss ? assDoc.Entries[idx].OriginalPlainText : textDoc.Entries[idx].OriginalText;
                            if (translations.TryGetValue(translatableItems[idx].Id, out var trVal) && !string.IsNullOrWhiteSpace(trVal))
                            {
                                pairs.Add((orig, StripPreviewPlaceholders(trVal)));
                            }
                        }

                        if (pairs.Count >= 5)
                        {
                            var (extractedTerms, extUsage) = await _llmClient.ExtractGlossaryTermsAsync(
                                cfg, pairs, targetLang, seriesName, ct).ConfigureAwait(false);
                            if (extUsage != null)
                            {
                                totalPromptTokens += extUsage.PromptTokens;
                                totalCompletionTokens += extUsage.CompletionTokens;
                                totalTokensUsed += extUsage.TotalTokens;
                                if (extUsage.IsEstimated) anyUsageEstimated = true;
                            }

                            if (extractedTerms.Count > 0)
                            {
                                autoGlossaryAdded = _glossaryRepo.MergeExtractedTerms(seriesId, extractedTerms);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.Warn($"[Lumina] Non-fatal auto glossary extraction failed for {seriesName}: {ex.Message}");
                    }
                }

                // Step 4: Reconstruct subtitle preserving all effects/tags & write UTF-8 file
                ReportStep(93, j =>
                {
                    j.Stage = $"写入译文字幕：{outputFileName}";
                });

                string finalContent;
                if (isAss)
                {
                    finalContent = AssSubtitleProcessor.ApplyTranslations(assDoc, translations, outputMode, styleOpts);
                }
                else if (convertTextToStyledAss && SrtVttSubtitleProcessor.CanExportStyledAss(textDoc))
                {
                    finalContent = SrtVttSubtitleProcessor.ExportAsStyledAss(textDoc, translations, outputMode, styleOpts);
                }
                else
                {
                    finalContent = SrtVttSubtitleProcessor.ApplyTranslations(textDoc, translations, outputMode);
                }

                SrtVttSubtitleProcessor.WriteSubtitleFileUtf8(outputPath, finalContent);

                // Step 5: Refresh Emby item so new external subtitle immediately appears in Emby subtitle dropdown!
                ReportStep(97, j =>
                {
                    j.Stage = "刷新 Emby 媒体流信息以载入新字幕...";
                });

                await RefreshEpisodeSubtitlesInEmbyAsync(item, ct).ConfigureAwait(false);

                sw.Stop();
                var modeLabel = outputMode == SubtitleOutputMode.TranslatedOnly ? "仅译文" : "双语";
                var originTag = sourceTrack.IsExternal ? "外挂" : $"内嵌#{sourceTrack.StreamIndex}";
                var exaLabel = usedExa ? "+Exa搜索" : string.Empty;
                var glossaryLabel = glossaryEntries.Count > 0
                    ? $"+术语({glossaryEntries.Count})"
                    : (autoGlossaryAdded > 0 ? $"+自动提取术语({autoGlossaryAdded})" : string.Empty);
                var tokenLabel = totalTokensUsed > 0 ? $"，{(anyUsageEstimated ? "~" : string.Empty)}{totalTokensUsed} tokens" : string.Empty;
                var summary = $"[{request.TriggeredBy}] [{originTag} {sourceTrack.Format}/{sourceTrack.LanguageDisplayName}] {(sourceTrack.IsExternal ? sourceTrack.FileName : sourceTrack.DisplayName)} -> {outputFileName}（{modeLabel}/{targetLang}，{cfg.SubtitleApiProvider}:{cfg.SubtitleModelName}{exaLabel}{glossaryLabel}，译文 {translations.Count}/{translatableItems.Count} 条{tokenLabel}）";

                _tracker.CompleteJob(jobId, "Completed", $"翻译完成：{outputFileName}", outputFileName);
                try { onPercentChanged?.Invoke(100); } catch { }
                _logRepo?.AddLog(LogCategory.Subtitle, LogResult.Success, seriesName, summary, libName, seriesId, item.InternalId, epLabel, sw.ElapsedMilliseconds);
                _logRepo?.RecordApiUsage(
                    cfg.SubtitleApiProvider.ToString(),
                    cfg.SubtitleModelName,
                    LogResult.Success,
                    batches: executedBatches,
                    translatedLines: translatedLineCount,
                    promptTokens: totalPromptTokens,
                    completionTokens: totalCompletionTokens,
                    totalTokens: totalTokensUsed,
                    usageEstimated: anyUsageEstimated,
                    durationMs: sw.ElapsedMilliseconds,
                    seriesId: seriesId,
                    episodeId: item.InternalId,
                    seriesName: seriesName,
                    episodeLabel: epLabel,
                    isPreview: false);
                _logger?.Info($"[Lumina.Emby] Subtitle translated: {summary} ({sw.ElapsedMilliseconds}ms)");
                try { SubtitleCompleted?.Invoke(this, EventArgs.Empty); } catch { }
            }
            catch (OperationCanceledException)
            {
                sw.Stop();
                _tracker.CompleteJob(jobId, "Cancelled", "翻译任务已取消");
                _logRepo?.AddLog(LogCategory.Subtitle, LogResult.Cancelled, seriesName, "字幕翻译任务被取消", libName, seriesId, item.InternalId, epLabel, sw.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                sw.Stop();
                var errMsg = $"翻译失败：{ex.Message}";
                _tracker.CompleteJob(jobId, "Failed", errMsg, errorMessage: ex.Message);
                _logRepo?.AddLog(LogCategory.Subtitle, LogResult.Failed, seriesName, errMsg, libName, seriesId, item.InternalId, epLabel, sw.ElapsedMilliseconds);
                if (llmAttempted)
                {
                    _logRepo?.RecordApiUsage(
                        cfg.SubtitleApiProvider.ToString(),
                        cfg.SubtitleModelName,
                        LogResult.Failed,
                        batches: Math.Max(1, executedBatches),
                        translatedLines: translatedLineCount,
                        promptTokens: totalPromptTokens,
                        completionTokens: totalCompletionTokens,
                        totalTokens: totalTokensUsed,
                        usageEstimated: anyUsageEstimated,
                        durationMs: sw.ElapsedMilliseconds,
                        seriesId: seriesId,
                        episodeId: item.InternalId,
                        seriesName: seriesName,
                        episodeLabel: epLabel,
                        isPreview: false);
                }
                _logger?.ErrorException($"[Lumina.Emby] Subtitle translation failed for {seriesName} {epLabel}.", ex);
            }
            finally
            {
                if (!string.IsNullOrEmpty(tempExtractedPath))
                {
                    try { if (File.Exists(tempExtractedPath)) File.Delete(tempExtractedPath); } catch { }
                }

                if (!string.IsNullOrEmpty(acquiredSourcePath))
                {
                    _inFlightSourcePaths.TryRemove(acquiredSourcePath, out _);
                }

                if (acquiredSlot) _concurrencySem.Release();
            }
        }

        private async Task<string> ExtractEmbeddedSubtitleAsync(string videoPath, ExternalSubtitleTrackInfo track, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(videoPath))
            {
                throw new InvalidOperationException("视频文件路径为空，无法提取内嵌字幕。");
            }

            var isAss = string.Equals(track.Format, "ASS", StringComparison.OrdinalIgnoreCase);
            var isVtt = string.Equals(track.Format, "VTT", StringComparison.OrdinalIgnoreCase);
            var ext = isAss ? ".ass" : (isVtt ? ".vtt" : ".srt");
            var tempPath = Path.Combine(Path.GetTempPath(), $"lumina_sub_{Guid.NewGuid():N}{ext}");

            // First try lossless copy for ASS/SSA (preserves 100% styles/fonts/effects); convert for others
            var primaryCodec = isAss ? "copy" : (isVtt ? "webvtt" : "srt");
            var ok = await RunFfmpegExtractAsync(videoPath, track.StreamIndex, primaryCodec, tempPath, ct).ConfigureAwait(false);
            if (!ok || !File.Exists(tempPath) || new FileInfo(tempPath).Length == 0)
            {
                var fallbackCodec = isAss ? "ass" : (isVtt ? "webvtt" : "srt");
                ok = await RunFfmpegExtractAsync(videoPath, track.StreamIndex, fallbackCodec, tempPath, ct).ConfigureAwait(false);
            }

            if (!ok || !File.Exists(tempPath) || new FileInfo(tempPath).Length == 0)
            {
                throw new InvalidOperationException($"无法通过 ffmpeg 提取内嵌字幕轨道 #{track.StreamIndex}（codec={track.Codec}）");
            }

            return tempPath;
        }

        private async Task<bool> RunFfmpegExtractAsync(string videoPath, int streamIndex, string codecArg, string outputPath, CancellationToken ct)
        {
            var psi = new ProcessStartInfo
            {
                FileName = _ffmpegPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            psi.ArgumentList.Add("-y");
            psi.ArgumentList.Add("-hide_banner");
            psi.ArgumentList.Add("-loglevel");
            psi.ArgumentList.Add("error");
            psi.ArgumentList.Add("-i");
            psi.ArgumentList.Add(videoPath);
            psi.ArgumentList.Add("-map");
            psi.ArgumentList.Add($"0:{streamIndex}");
            psi.ArgumentList.Add("-c:s");
            psi.ArgumentList.Add(codecArg);
            psi.ArgumentList.Add(outputPath);

            using var proc = Process.Start(psi);
            if (proc == null) return false;

            var stderrTask = proc.StandardError.ReadToEndAsync(ct);
            using var reg = ct.Register(() => { try { if (!proc.HasExited) proc.Kill(true); } catch { } });
            await proc.WaitForExitAsync(ct).ConfigureAwait(false);
            var stderr = await stderrTask.ConfigureAwait(false);
            if (proc.ExitCode != 0 && !string.IsNullOrWhiteSpace(stderr))
            {
                _logger?.Warn($"[Lumina.Emby] ffmpeg subtitle extract ({codecArg}) exited {proc.ExitCode}: {stderr.Trim()}");
            }

            return proc.ExitCode == 0;
        }

        private async Task RefreshEpisodeSubtitlesInEmbyAsync(BaseItem item, CancellationToken ct)
        {
            try
            {
                if (_providerManager == null || item == null)
                {
                    return;
                }

                // Safely construct MetadataRefreshOptions via DirectoryService or default constructor
                var fileSystem = GetServiceOrNull<IFileSystem>();
                var dirService = fileSystem != null ? new DirectoryService(fileSystem) : null;
                var options = dirService != null
                    ? new MetadataRefreshOptions(dirService)
                    : (MetadataRefreshOptions)Activator.CreateInstance(typeof(MetadataRefreshOptions), new object[] { null });

                options.MetadataRefreshMode = MetadataRefreshMode.Default;
                options.ImageRefreshMode = MetadataRefreshMode.ValidationOnly;
                options.ReplaceAllMetadata = false;
                options.ReplaceAllImages = false;
                options.ForceSave = true;

                var collectionFolders = _libraryManager?.GetCollectionFolders(item) ?? Array.Empty<Folder>();
                var libOptions = _libraryManager?.GetLibraryOptions(item);
                await _providerManager.RefreshSingleItem(item, options, collectionFolders, libOptions, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] Non-fatal: RefreshSingleItem after subtitle write failed: {ex.Message}");
            }
        }

        private T GetServiceOrNull<T>() where T : class
        {
            try
            {
                var prop = _providerManager?.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (prop != null)
                {
                    foreach (var f in prop)
                    {
                        if (typeof(T).IsAssignableFrom(f.FieldType))
                        {
                            return f.GetValue(_providerManager) as T;
                        }
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private void OnLibraryItemChanged(object sender, ItemChangeEventArgs e)
        {
            if (_disposed || e?.Item is not Episode ep || ep.InternalId <= 0)
            {
                return;
            }

            var cfg = _configStore?.Current;
            if (cfg == null || !cfg.EnableSubtitleTranslation || !cfg.EnableAutoSubtitleTranslate)
            {
                return;
            }

            if (!IsEpisodeEligibleForAuto(ep, cfg))
            {
                return;
            }

            _pendingAutoEpisodes[ep.InternalId] = 1;
            lock (_autoTimerLock)
            {
                _autoTimer?.Dispose();
                _autoTimer = new Timer(_ => FlushPendingAutoEpisodes(), null, TimeSpan.FromSeconds(5), Timeout.InfiniteTimeSpan);
            }
        }

        private void FlushPendingAutoEpisodes()
        {
            if (_disposed) return;

            var epIds = _pendingAutoEpisodes.Keys.ToList();
            foreach (var id in epIds)
            {
                _pendingAutoEpisodes.TryRemove(id, out _);
            }

            if (epIds.Count == 0) return;

            var cfg = _configStore.CloneCurrent();
            if (!cfg.EnableSubtitleTranslation || !cfg.EnableAutoSubtitleTranslate) return;

            foreach (var id in epIds)
            {
                var item = _libraryManager?.GetItemById(id);
                if (item is not Episode ep || !IsEpisodeEligibleForAuto(ep, cfg)) continue;

                var tracks = ListEpisodeExternalSubtitles(ep.InternalId);
                var hasSource = tracks.Any(t => !t.IsTranslatedByLumina);
                var hasTrans = tracks.Any(t => t.IsTranslatedByLumina);
                if (hasSource && (cfg.OverwriteExistingTranslatedSubtitles || !hasTrans))
                {
                    StartManualEpisodeTranslation(new SubtitleJobRequest
                    {
                        EpisodeId = ep.InternalId,
                        TriggeredBy = "Auto-Event"
                    });
                }
            }
        }

        private bool IsEpisodeEligibleForAuto(Episode ep, PluginConfiguration cfg)
        {
            if (ep == null || string.IsNullOrWhiteSpace(ep.Path)) return false;

            switch (cfg.AutoSubtitleScope)
            {
                case AutoSubtitleScope.AllSeries:
                    return true;

                case AutoSubtitleScope.SelectedLibraries:
                    var libSet = ParseIdSet(cfg.AutoSubtitleLibraryIds);
                    if (libSet.Count == 0) return false;
                    var cols = _libraryManager?.GetCollectionFolders(ep);
                    if (cols == null) return false;
                    return cols.Any(c => c != null && (libSet.Contains(c.InternalId.ToString()) || libSet.Contains(c.Name)));

                case AutoSubtitleScope.SelectedSeriesOnly:
                default:
                    var serSet = ParseIdSet(cfg.AutoSubtitleSeriesIds);
                    if (serSet.Count == 0) return false;
                    var sid = ep.SeriesId > 0 ? ep.SeriesId : (ep.Series?.InternalId ?? 0);
                    return sid > 0 && serSet.Contains(sid.ToString());
            }
        }

        private static ExternalSubtitleTrackInfo SelectSourceTrack(
            List<ExternalSubtitleTrackInfo> tracks,
            string explicitPath,
            string requestedSourceLanguage,
            string preferredLanguagesCsv,
            SubtitleSourcePreference sourcePreference)
        {
            var candidates = tracks.Where(t => !t.IsTranslatedByLumina).ToList();
            if (candidates.Count == 0)
            {
                return null;
            }

            // 1. Explicit track chosen by user (external path OR "embedded:<streamIndex>")
            if (!string.IsNullOrWhiteSpace(explicitPath))
            {
                var exact = candidates.FirstOrDefault(t => string.Equals(t.Path, explicitPath, StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact;
            }

            // 2. Apply external/embedded source preference filter
            if (sourcePreference == SubtitleSourcePreference.ExternalOnly)
            {
                candidates = candidates.Where(t => t.IsExternal).ToList();
            }
            else if (sourcePreference == SubtitleSourcePreference.EmbeddedOnly)
            {
                candidates = candidates.Where(t => !t.IsExternal).ToList();
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            // 3. Apply explicit source language filter if user picked a specific language (e.g. "ja,jpn" or "en,eng")
            if (!string.IsNullOrWhiteSpace(requestedSourceLanguage) &&
                !string.Equals(requestedSourceLanguage, "AUTO", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(requestedSourceLanguage, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                candidates = candidates
                    .Where(t => SubtitleFormatHelper.MatchesLanguageCode(t.Language, requestedSourceLanguage))
                    .ToList();
                if (candidates.Count == 0)
                {
                    return null;
                }
            }

            var prefLangs = (preferredLanguagesCsv ?? string.Empty)
                .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim().ToLowerInvariant())
                .ToList();

            int SourceOrder(ExternalSubtitleTrackInfo t) => sourcePreference == SubtitleSourcePreference.EmbeddedThenExternal
                ? (t.IsExternal ? 1 : 0)
                : (t.IsExternal ? 0 : 1);

            int FormatScore(string fmt) => (fmt ?? string.Empty).ToUpperInvariant() switch
            {
                "ASS" => 0,
                "SRT" => 1,
                "VTT" => 2,
                _ => 3
            };

            return candidates
                .OrderBy(t =>
                {
                    for (var i = 0; i < prefLangs.Count; i++)
                    {
                        if (SubtitleFormatHelper.MatchesLanguageCode(t.Language, prefLangs[i]))
                        {
                            return i;
                        }
                    }

                    return prefLangs.Count + 10;
                })
                .ThenBy(SourceOrder)
                .ThenBy(t => FormatScore(t.Format))
                .ThenBy(t => t.StreamIndex)
                .FirstOrDefault();
        }

        private static ExternalSubtitleTrackInfo BuildEmbeddedTrackInfo(MediaStream ms)
        {
            var format = SubtitleFormatHelper.MapCodecToFormat(ms.Codec);
            var lang = string.IsNullOrWhiteSpace(ms.Language) ? "und" : ms.Language.Trim().ToLowerInvariant();
            var langName = SubtitleFormatHelper.GetLanguageFriendlyName(lang);
            var title = (ms.Title ?? string.Empty).Trim();
            var display = !string.IsNullOrWhiteSpace(title)
                ? $"{langName} ({lang}) · {title}"
                : (!string.IsNullOrWhiteSpace(ms.DisplayTitle) ? ms.DisplayTitle : $"{langName} ({lang}) · Track #{ms.Index}");

            return new ExternalSubtitleTrackInfo
            {
                Path = $"embedded:{ms.Index}",
                FileName = $"Track #{ms.Index} ({format})",
                Format = format,
                Codec = ms.Codec ?? format.ToLowerInvariant(),
                Language = lang,
                LanguageDisplayName = langName,
                Title = title,
                DisplayName = display,
                IsExternal = false,
                StreamIndex = ms.Index,
                IsTranslatedByLumina = false,
                FileSizeBytes = 0
            };
        }

        private static ExternalSubtitleTrackInfo BuildTrackInfo(string videoPath, string subPath, string lang, string displayTitle, string title, string codec)
        {
            var fileName = Path.GetFileName(subPath);
            var format = SubtitleFormatHelper.GetFormatDisplayName(subPath);
            var isLumina = SubtitleFormatHelper.IsLuminaTranslatedFile(subPath);
            var inferredLang = !string.IsNullOrWhiteSpace(lang) ? lang : SubtitleFormatHelper.InferLanguageFromFileName(videoPath, subPath);
            var langName = SubtitleFormatHelper.GetLanguageFriendlyName(inferredLang);

            var display = displayTitle;
            if (isLumina)
            {
                var label = SubtitleFormatHelper.ExtractAutoTranslatedLabel(subPath);
                display = string.IsNullOrWhiteSpace(label) ? $"自动翻译-字幕 ({format})" : $"{label} ({format})";
            }
            else if (string.IsNullOrWhiteSpace(display))
            {
                display = $"{fileName} [{format}]";
            }

            long size = 0;
            try
            {
                var fi = new FileInfo(subPath);
                if (fi.Exists) size = fi.Length;
            }
            catch
            {
                // ignore
            }

            return new ExternalSubtitleTrackInfo
            {
                Path = subPath,
                FileName = fileName,
                Format = format,
                Codec = codec ?? format.ToLowerInvariant(),
                Language = inferredLang,
                LanguageDisplayName = langName,
                Title = title ?? string.Empty,
                DisplayName = display,
                IsExternal = true,
                StreamIndex = -1,
                IsTranslatedByLumina = isLumina,
                FileSizeBytes = size
            };
        }

        private (string LibraryName, long SeriesId, string SeriesName, string EpisodeLabel) ResolveItemMeta(BaseItem item)
        {
            var cols = _libraryManager?.GetCollectionFolders(item);
            var libName = cols != null && cols.Length > 0 && cols[0] != null ? cols[0].Name : "默认媒体库";

            if (item is Episode ep)
            {
                var sid = ep.SeriesId > 0 ? ep.SeriesId : (ep.Series?.InternalId ?? ep.InternalId);
                var sName = ep.SeriesName ?? ep.Series?.Name ?? "未知剧集";
                var label = $"S{(ep.ParentIndexNumber ?? 1):D2}E{(ep.IndexNumber ?? 0):D2} {ep.Name}";
                return (libName, sid, sName, label);
            }

            return (libName, item.InternalId, item.Name ?? "未知影片", item.Name ?? string.Empty);
        }

        private static List<int> SampleLineIndices(int total, int maxSamples)
        {
            if (total <= maxSamples)
            {
                return Enumerable.Range(0, total).ToList();
            }

            var list = new List<int>(maxSamples);
            var step = (total - 1) / (double)(maxSamples - 1);
            for (var i = 0; i < maxSamples; i++)
            {
                list.Add(Math.Clamp((int)Math.Round(i * step), 0, total - 1));
            }

            return list;
        }

        private static HashSet<string> ParseIdSet(string raw)
        {
            return new HashSet<string>(
                (raw ?? string.Empty)
                    .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0),
                StringComparer.OrdinalIgnoreCase);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_libraryManager != null)
            {
                _libraryManager.ItemAdded -= OnLibraryItemChanged;
                _libraryManager.ItemUpdated -= OnLibraryItemChanged;
            }

            lock (_autoTimerLock)
            {
                _autoTimer?.Dispose();
                _autoTimer = null;
            }

            _exaClient?.Dispose();
            _llmClient?.Dispose();
            _concurrencySem?.Dispose();
        }
    }
}
