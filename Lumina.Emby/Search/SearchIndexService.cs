using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.Search
{
    public sealed class SearchIndexService : IDisposable
    {
        private readonly ILibraryManager _libraryManager;
        private readonly IProviderManager _providerManager;
        private readonly ConfigurationStore _configStore;
        private readonly SearchIndexRepository _repository;
        private readonly ProcessingLogRepository _logRepo;
        private readonly ILogger _logger;

        private readonly ConcurrentDictionary<long, byte> _pendingUpserts = new();
        private readonly ConcurrentDictionary<long, byte> _pendingDeletes = new();
        private readonly SemaphoreSlim _indexLock = new(1, 1);
        private readonly object _timerLock = new();
        private Timer _debounceTimer;
        private volatile bool _isIndexing;
        private volatile bool _disposed;

        public event EventHandler<SearchIndexStats> StatsChanged;

        public SearchIndexRepository Repository => _repository;
        public bool IsIndexing => _isIndexing;

        public SearchIndexService(
            ILibraryManager libraryManager,
            IProviderManager providerManager,
            ConfigurationStore configStore,
            SearchIndexRepository repository,
            ILogger logger,
            ProcessingLogRepository logRepo = null)
        {
            _libraryManager = libraryManager;
            _providerManager = providerManager;
            _configStore = configStore;
            _repository = repository;
            _logRepo = logRepo;
            _logger = logger;

            _libraryManager.ItemAdded += OnItemAdded;
            _libraryManager.ItemUpdated += OnItemUpdated;
            _libraryManager.ItemRemoved += OnItemRemoved;
            _providerManager.RefreshCompleted += OnProviderRefreshCompleted;
        }

        public SearchIndexStats GetStats()
        {
            return _repository.GetStats(_isIndexing);
        }

        public void EnsureInitialIndexInBackground()
        {
            var cfg = _configStore.Current;
            if (!cfg.EnableChineseSearch)
            {
                return;
            }

            var stats = _repository.GetStats(false);
            if (stats.TotalItems == 0)
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
                    if (!_disposed)
                    {
                        await RebuildFullIndexAsync(null, CancellationToken.None).ConfigureAwait(false);
                    }
                });
            }
        }

        public async Task RebuildFullIndexAsync(IProgress<double> progress, CancellationToken cancellationToken)
        {
            if (_disposed)
            {
                return;
            }

            await _indexLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            _isIndexing = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            NotifyStatsChanged();
            try
            {
                var cfg = _configStore.Current;
                var scopeTypes = ParseScopeTypes(cfg);
                _logger.Info($"[Lumina.Emby] Starting full Chinese search index rebuild (types={string.Join(",", scopeTypes)})...");

                var query = new InternalItemsQuery
                {
                    IncludeItemTypes = scopeTypes,
                    Recursive = true,
                    IsVirtualItem = false
                };

                var items = _libraryManager.GetItemList(query, cancellationToken) ?? Array.Empty<BaseItem>();
                var docs = new List<SearchDocument>(items.Length);
                var total = Math.Max(items.Length, 1);

                for (var i = 0; i < items.Length; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var doc = ToSearchDocument(items[i], cfg);
                    if (doc != null)
                    {
                        docs.Add(doc);
                    }

                    if (progress != null && (i % 50 == 0 || i == items.Length - 1))
                    {
                        progress.Report((i + 1) * 70.0 / total);
                    }
                }

                _repository.ReplaceAll(docs, cfg);
                progress?.Report(100.0);
                sw.Stop();
                _logger.Info($"[Lumina.Emby] Full Chinese search index rebuilt: {docs.Count} items indexed.");
                _logRepo?.AddLog(
                    LogCategory.Search,
                    LogResult.Success,
                    "全库搜索索引",
                    $"重建中文增强搜索索引完成，共索引 {docs.Count} 条媒体项（类型：{string.Join(",", scopeTypes)}）",
                    durationMs: sw.ElapsedMilliseconds);
            }
            catch (OperationCanceledException)
            {
                _logger.Info("[Lumina.Emby] Search index rebuild cancelled.");
                _logRepo?.AddLog(LogCategory.Search, LogResult.Cancelled, "全库搜索索引", "重建中文搜索索引被取消", durationMs: sw.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                _logger.ErrorException("[Lumina.Emby] Full Chinese search index rebuild failed.", ex);
                _logRepo?.AddLog(LogCategory.Search, LogResult.Failed, "全库搜索索引", $"索引重建失败：{ex.Message}", durationMs: sw.ElapsedMilliseconds);
            }
            finally
            {
                _isIndexing = false;
                _indexLock.Release();
                NotifyStatsChanged();
            }
        }

        private void OnItemAdded(object sender, ItemChangeEventArgs e)
        {
            HandleItemChange(e?.Item, e?.UpdateReason ?? ItemUpdateType.None, isAdded: true);
        }

        private void OnItemUpdated(object sender, ItemChangeEventArgs e)
        {
            HandleItemChange(e?.Item, e?.UpdateReason ?? ItemUpdateType.None, isAdded: false);
        }

        private void OnItemRemoved(object sender, ItemChangeEventArgs e)
        {
            var item = e?.Item;
            if (_disposed || item == null || item.InternalId <= 0)
            {
                return;
            }

            var cfg = _configStore.Current;
            if (!cfg.EnableChineseSearch || cfg.IndexTriggerMode == SearchIndexTriggerMode.ScheduledOrManualOnly)
            {
                return;
            }

            _pendingDeletes[item.InternalId] = 1;
            _pendingUpserts.TryRemove(item.InternalId, out _);
            ScheduleFlush(cfg.IndexDebounceSeconds);
        }

        private void OnProviderRefreshCompleted(object sender, MediaBrowser.Model.Events.GenericEventArgs<RefreshProgressInfo> e)
        {
            if (_disposed)
            {
                return;
            }

            var cfg = _configStore.Current;
            if (!cfg.EnableChineseSearch || cfg.IndexTriggerMode == SearchIndexTriggerMode.ScheduledOrManualOnly)
            {
                return;
            }

            var item = e?.Argument?.Item;
            if (item == null || item.InternalId <= 0)
            {
                return;
            }

            // Default trigger mode: index when a Series/Episode metadata refresh finishes
            if (cfg.IndexTriggerMode == SearchIndexTriggerMode.NewEpisodeOrMetadataRefresh)
            {
                if (item is Series || item is Season || item is Episode)
                {
                    EnqueueItemAndParent(item);
                    ScheduleFlush(cfg.IndexDebounceSeconds);
                }
            }
            else if (cfg.IndexTriggerMode == SearchIndexTriggerMode.AllLibraryChanges)
            {
                if (IsItemInScope(item, cfg))
                {
                    _pendingUpserts[item.InternalId] = 1;
                    ScheduleFlush(cfg.IndexDebounceSeconds);
                }
            }
        }

        private void HandleItemChange(BaseItem item, ItemUpdateType updateReason, bool isAdded)
        {
            if (_disposed || item == null || item.InternalId <= 0)
            {
                return;
            }

            var cfg = _configStore.Current;
            if (!cfg.EnableChineseSearch || cfg.IndexTriggerMode == SearchIndexTriggerMode.ScheduledOrManualOnly)
            {
                return;
            }

            if (cfg.IndexTriggerMode == SearchIndexTriggerMode.NewEpisodeOrMetadataRefresh)
            {
                var isSeriesOrEpisode = item is Series || item is Episode;
                var isMetadataRefresh = (updateReason & (
                    ItemUpdateType.MetadataDownload |
                    ItemUpdateType.MetadataImport |
                    ItemUpdateType.MetadataEdit |
                    ItemUpdateType.ImageUpdate)) != 0;

                if (isAdded && isSeriesOrEpisode)
                {
                    EnqueueItemAndParent(item);
                    ScheduleFlush(cfg.IndexDebounceSeconds);
                }
                else if (!isAdded && isSeriesOrEpisode && (isMetadataRefresh || updateReason == ItemUpdateType.None))
                {
                    EnqueueItemAndParent(item);
                    ScheduleFlush(cfg.IndexDebounceSeconds);
                }
                else if (isAdded && IsItemInScope(item, cfg))
                {
                    _pendingUpserts[item.InternalId] = 1;
                    ScheduleFlush(cfg.IndexDebounceSeconds);
                }
            }
            else if (cfg.IndexTriggerMode == SearchIndexTriggerMode.AllLibraryChanges)
            {
                if (IsItemInScope(item, cfg))
                {
                    _pendingUpserts[item.InternalId] = 1;
                    ScheduleFlush(cfg.IndexDebounceSeconds);
                }
            }
        }

        private void EnqueueItemAndParent(BaseItem item)
        {
            _pendingUpserts[item.InternalId] = 1;
            if (item is Episode ep && ep.Series != null && ep.Series.InternalId > 0)
            {
                _pendingUpserts[ep.Series.InternalId] = 1;
            }
        }

        private void ScheduleFlush(int debounceSeconds)
        {
            lock (_timerLock)
            {
                if (_disposed)
                {
                    return;
                }

                var delayMs = Math.Clamp(debounceSeconds, 1, 60) * 1000;
                if (_debounceTimer == null)
                {
                    _debounceTimer = new Timer(_ => _ = FlushPendingAsync(), null, delayMs, Timeout.Infinite);
                }
                else
                {
                    _debounceTimer.Change(delayMs, Timeout.Infinite);
                }
            }
        }

        private async Task FlushPendingAsync()
        {
            if (_disposed)
            {
                return;
            }

            if (_pendingUpserts.IsEmpty && _pendingDeletes.IsEmpty)
            {
                return;
            }

            await _indexLock.WaitAsync().ConfigureAwait(false);
            _isIndexing = true;
            NotifyStatsChanged();
            try
            {
                var cfg = _configStore.Current;
                var deleteIds = _pendingDeletes.Keys.ToList();
                foreach (var id in deleteIds)
                {
                    _pendingDeletes.TryRemove(id, out _);
                    _repository.DeleteItem(id);
                }

                var upsertIds = _pendingUpserts.Keys.ToList();
                var docs = new List<SearchDocument>(upsertIds.Count);
                foreach (var id in upsertIds)
                {
                    _pendingUpserts.TryRemove(id, out _);
                    var item = _libraryManager.GetItemById(id);
                    if (item == null || !IsItemInScope(item, cfg))
                    {
                        continue;
                    }

                    var doc = ToSearchDocument(item, cfg);
                    if (doc != null)
                    {
                        docs.Add(doc);
                    }
                }

                if (docs.Count > 0)
                {
                    _repository.UpsertBatch(docs, cfg);
                    _logger.Info($"[Lumina.Emby] Incremental Chinese search index updated: +{docs.Count} / -{deleteIds.Count} items.");
                }
            }
            catch (Exception ex)
            {
                _logger.ErrorException("[Lumina.Emby] Incremental search index flush failed.", ex);
            }
            finally
            {
                _isIndexing = false;
                _indexLock.Release();
                NotifyStatsChanged();
            }
        }

        private static string[] ParseScopeTypes(PluginConfiguration cfg)
        {
            var set = new HashSet<string>(
                (cfg.SearchScopeTypes ?? "Movie,Series,Episode,BoxSet")
                    .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim()),
                StringComparer.OrdinalIgnoreCase);

            if (cfg.EnableEpisodeNameSearch)
            {
                set.Add("Episode");
            }
            else
            {
                set.Remove("Episode");
            }

            if (set.Count == 0)
            {
                set.Add("Movie");
                set.Add("Series");
                set.Add("Episode");
            }

            return set.ToArray();
        }

        private static bool IsItemInScope(BaseItem item, PluginConfiguration cfg)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Name))
            {
                return false;
            }

            var typeName = item.GetType().Name;
            var scope = ParseScopeTypes(cfg);
            return scope.Any(t => string.Equals(t, typeName, StringComparison.OrdinalIgnoreCase));
        }

        private static SearchDocument ToSearchDocument(BaseItem item, PluginConfiguration cfg)
        {
            if (item == null || item.InternalId <= 0 || string.IsNullOrWhiteSpace(item.Name))
            {
                return null;
            }

            var typeName = item.GetType().Name;
            if (typeName == "Episode" && !cfg.EnableEpisodeNameSearch)
            {
                return null;
            }

            var seriesName = string.Empty;
            var extraContext = string.Empty;

            if (item is Episode ep)
            {
                seriesName = ep.SeriesName ?? ep.Series?.Name ?? string.Empty;
                var sNum = ep.ParentIndexNumber ?? 0;
                var eNum = ep.IndexNumber ?? 0;
                if (sNum > 0 || eNum > 0)
                {
                    extraContext = $"S{sNum:D2}E{eNum:D2} S{sNum}E{eNum} 第{eNum}集 EP{eNum:D2} E{eNum:D2}";
                }
            }
            else if (item is Season season)
            {
                seriesName = season.SeriesName ?? season.Series?.Name ?? string.Empty;
            }

            return new SearchDocument
            {
                ItemId = item.InternalId,
                ItemType = typeName,
                Name = item.Name,
                OriginalTitle = item.OriginalTitle ?? string.Empty,
                SeriesName = seriesName,
                ExtraContext = extraContext,
                DateModifiedTicks = item.DateModified.UtcTicks
            };
        }

        private void NotifyStatsChanged()
        {
            try
            {
                StatsChanged?.Invoke(this, GetStats());
            }
            catch
            {
                // ignore UI callback errors
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _libraryManager.ItemAdded -= OnItemAdded;
            _libraryManager.ItemUpdated -= OnItemUpdated;
            _libraryManager.ItemRemoved -= OnItemRemoved;
            _providerManager.RefreshCompleted -= OnProviderRefreshCompleted;

            lock (_timerLock)
            {
                _debounceTimer?.Dispose();
                _debounceTimer = null;
            }

            _indexLock.Dispose();
        }
    }
}
