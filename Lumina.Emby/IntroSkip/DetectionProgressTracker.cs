using System;
using System.Collections.Generic;
using System.Linq;

namespace Lumina.Emby.IntroSkip
{
    public enum DetectionState
    {
        Idle = 0,
        Queued = 1,
        Running = 2,
        Completed = 3,
        Failed = 4,
        Cancelled = 5
    }

    public sealed class ActiveWorkerItem
    {
        public string Key { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public string SeriesName { get; set; } = string.Empty;
        public string EpisodeLabel { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    public sealed class EpisodeMarkerSummary
    {
        public long EpisodeId { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public string Label { get; set; } = string.Empty;
        public string MarkerText { get; set; } = string.Empty;
        public DetectionState State { get; set; }
    }

    public sealed class SeriesProgressSnapshot
    {
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public string LibraryId { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public int TotalEpisodes { get; set; }
        public int CompletedEpisodes { get; set; }
        public int ExtractedEpisodes { get; set; }
        public int DetectedIntros { get; set; }
        public int DetectedOutros { get; set; }
        public DetectionState State { get; set; }
        public string CurrentStep { get; set; } = string.Empty;
        public List<EpisodeMarkerSummary> Episodes { get; set; } = new();

        public int Percent
        {
            get
            {
                if (TotalEpisodes <= 0)
                {
                    return 0;
                }

                // Blend completed episodes (100% weight) + in-progress extracted episodes (60% weight)
                var effective = CompletedEpisodes + Math.Max(0, ExtractedEpisodes - CompletedEpisodes) * 0.6;
                var pct = (int)Math.Floor(effective * 100.0 / TotalEpisodes);
                if (CompletedEpisodes >= TotalEpisodes)
                {
                    return 100;
                }

                return Math.Clamp(pct, 0, 99);
            }
        }
    }

    public sealed class LibraryProgressSnapshot
    {
        public string LibraryId { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public int TotalSeries { get; set; }
        public int CompletedSeries { get; set; }
        public int TotalEpisodes { get; set; }
        public int CompletedEpisodes { get; set; }
        public int DetectedIntros { get; set; }
        public int DetectedOutros { get; set; }
        public DetectionState State { get; set; }
        public int Percent => TotalEpisodes <= 0 ? 0 : (int)Math.Clamp(CompletedEpisodes * 100.0 / TotalEpisodes, 0, 100);
    }

    public sealed class OverallProgressSnapshot
    {
        public bool IsRunning { get; set; }
        public DetectionState State { get; set; }
        public string StatusMessage { get; set; } = "空闲待命";
        public string CurrentSeriesSummary { get; set; } = string.Empty;
        public int TotalEpisodes { get; set; }
        public int CompletedEpisodes { get; set; }
        public int ExtractedEpisodes { get; set; }
        public int DetectedIntros { get; set; }
        public int DetectedOutros { get; set; }
        public int FailedEpisodes { get; set; }
        public int MaxConcurrency { get; set; }
        public int ActiveWorkers { get; set; }
        public DateTimeOffset? StartedAt { get; set; }
        public DateTimeOffset? FinishedAt { get; set; }
        public List<ActiveWorkerItem> ActiveItems { get; set; } = new();
        public List<LibraryProgressSnapshot> Libraries { get; set; } = new();
        public List<SeriesProgressSnapshot> Series { get; set; } = new();

        public int Percent
        {
            get
            {
                if (TotalEpisodes <= 0)
                {
                    return State == DetectionState.Completed ? 100 : 0;
                }

                if (CompletedEpisodes >= TotalEpisodes)
                {
                    return 100;
                }

                var effective = CompletedEpisodes + Math.Max(0, ExtractedEpisodes - CompletedEpisodes) * 0.5;
                var pct = (int)Math.Floor(effective * 100.0 / TotalEpisodes);
                return IsRunning ? Math.Clamp(pct, 1, 99) : Math.Clamp(pct, 0, 100);
            }
        }
    }

    /// <summary>
    /// Thread-safe hierarchical progress tracker (Overall -> Active Workers -> Library -> Series -> Episode)
    /// with throttled live notifications for the Emby Dashboard UI.
    /// </summary>
    public sealed class DetectionProgressTracker
    {
        private readonly object _lock = new();
        private readonly Dictionary<string, LibraryProgressSnapshot> _libraries = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<long, SeriesProgressSnapshot> _series = new();
        private readonly Dictionary<string, ActiveWorkerItem> _activeItems = new(StringComparer.Ordinal);

        private bool _isRunning;
        private DetectionState _state = DetectionState.Idle;
        private string _statusMessage = "空闲待命";
        private string _currentSeriesSummary = string.Empty;
        private int _totalEpisodes;
        private int _completedEpisodes;
        private int _extractedEpisodes;
        private int _detectedIntros;
        private int _detectedOutros;
        private int _failedEpisodes;
        private int _maxConcurrency;
        private int _activeWorkers;
        private DateTimeOffset? _startedAt;
        private DateTimeOffset? _finishedAt;
        private long _lastNotifyTicks;

        public event EventHandler<OverallProgressSnapshot> ProgressUpdated;

        public void BeginRun(int maxConcurrency, IReadOnlyList<(string LibraryId, string LibraryName, long SeriesId, string SeriesName, int EpisodeCount)> plan)
        {
            lock (_lock)
            {
                _libraries.Clear();
                _series.Clear();
                _activeItems.Clear();
                _isRunning = true;
                _state = DetectionState.Running;
                _statusMessage = $"多线程解析中（并发 {maxConcurrency} 线程）";
                _currentSeriesSummary = string.Empty;
                _maxConcurrency = maxConcurrency;
                _activeWorkers = 0;
                _completedEpisodes = 0;
                _extractedEpisodes = 0;
                _detectedIntros = 0;
                _detectedOutros = 0;
                _failedEpisodes = 0;
                _totalEpisodes = 0;
                _startedAt = DateTimeOffset.UtcNow;
                _finishedAt = null;

                foreach (var item in plan)
                {
                    if (!_libraries.TryGetValue(item.LibraryId, out var lib))
                    {
                        lib = new LibraryProgressSnapshot
                        {
                            LibraryId = item.LibraryId,
                            LibraryName = item.LibraryName,
                            State = DetectionState.Queued
                        };
                        _libraries[item.LibraryId] = lib;
                    }

                    if (!_series.TryGetValue(item.SeriesId, out var ser))
                    {
                        ser = new SeriesProgressSnapshot
                        {
                            SeriesId = item.SeriesId,
                            SeriesName = item.SeriesName,
                            LibraryId = item.LibraryId,
                            LibraryName = item.LibraryName,
                            State = DetectionState.Queued,
                            CurrentStep = "排队等待中"
                        };
                        _series[item.SeriesId] = ser;
                        lib.TotalSeries++;
                    }

                    ser.TotalEpisodes += item.EpisodeCount;
                    lib.TotalEpisodes += item.EpisodeCount;
                    _totalEpisodes += item.EpisodeCount;
                }
            }

            Notify(force: true);
        }

        public void SetSeriesStep(long seriesId, string step, DetectionState state, bool forceNotify = false)
        {
            lock (_lock)
            {
                if (_series.TryGetValue(seriesId, out var ser))
                {
                    ser.CurrentStep = step;
                    ser.State = state;
                    if (state == DetectionState.Running)
                    {
                        _currentSeriesSummary = $"{ser.SeriesName} [{ser.LibraryName}] · {step}";
                    }

                    if (_libraries.TryGetValue(ser.LibraryId, out var lib) && lib.State == DetectionState.Queued && state == DetectionState.Running)
                    {
                        lib.State = DetectionState.Running;
                    }
                }
            }

            Notify(force: forceNotify);
        }

        public string BeginEpisodeWork(long seriesId, string libraryName, string seriesName, string episodeLabel, string action)
        {
            var key = $"{seriesId}:{episodeLabel}:{Guid.NewGuid():N}";
            lock (_lock)
            {
                _activeWorkers++;
                _activeItems[key] = new ActiveWorkerItem
                {
                    Key = key,
                    LibraryName = libraryName,
                    SeriesName = seriesName,
                    EpisodeLabel = episodeLabel,
                    Action = action,
                    StartedAt = DateTimeOffset.UtcNow
                };
            }

            Notify(force: false);
            return key;
        }

        public void EndEpisodeWork(string workKey, long seriesId, bool countAsExtracted = false)
        {
            lock (_lock)
            {
                _activeWorkers = Math.Max(0, _activeWorkers - 1);
                if (!string.IsNullOrEmpty(workKey))
                {
                    _activeItems.Remove(workKey);
                }

                if (countAsExtracted)
                {
                    _extractedEpisodes = Math.Min(_totalEpisodes, _extractedEpisodes + 1);
                    if (_series.TryGetValue(seriesId, out var ser))
                    {
                        ser.ExtractedEpisodes = Math.Min(ser.TotalEpisodes, ser.ExtractedEpisodes + 1);
                    }
                }
            }

            Notify(force: false);
        }

        public void ReportEpisodeDone(
            long seriesId,
            long episodeId,
            int seasonNumber,
            int episodeNumber,
            string episodeLabel,
            bool hasIntro,
            bool hasOutro,
            string markerText,
            bool failed)
        {
            var seriesJustFinished = false;
            lock (_lock)
            {
                _completedEpisodes++;
                if (_extractedEpisodes < _completedEpisodes)
                {
                    _extractedEpisodes = _completedEpisodes;
                }

                if (hasIntro) _detectedIntros++;
                if (hasOutro) _detectedOutros++;
                if (failed) _failedEpisodes++;

                if (_series.TryGetValue(seriesId, out var ser))
                {
                    ser.CompletedEpisodes = Math.Min(ser.TotalEpisodes, ser.CompletedEpisodes + 1);
                    if (ser.ExtractedEpisodes < ser.CompletedEpisodes)
                    {
                        ser.ExtractedEpisodes = ser.CompletedEpisodes;
                    }

                    if (hasIntro) ser.DetectedIntros++;
                    if (hasOutro) ser.DetectedOutros++;

                    var existing = ser.Episodes.FirstOrDefault(e => e.EpisodeId == episodeId);
                    if (existing == null)
                    {
                        ser.Episodes.Add(new EpisodeMarkerSummary
                        {
                            EpisodeId = episodeId,
                            SeasonNumber = seasonNumber,
                            EpisodeNumber = episodeNumber,
                            Label = episodeLabel,
                            MarkerText = markerText,
                            State = failed ? DetectionState.Failed : DetectionState.Completed
                        });
                    }
                    else
                    {
                        existing.MarkerText = markerText;
                        existing.State = failed ? DetectionState.Failed : DetectionState.Completed;
                    }

                    if (_libraries.TryGetValue(ser.LibraryId, out var lib))
                    {
                        lib.CompletedEpisodes = Math.Min(lib.TotalEpisodes, lib.CompletedEpisodes + 1);
                        if (hasIntro) lib.DetectedIntros++;
                        if (hasOutro) lib.DetectedOutros++;
                        if (lib.CompletedEpisodes >= lib.TotalEpisodes && lib.TotalEpisodes > 0)
                        {
                            lib.State = DetectionState.Completed;
                        }
                    }

                    if (ser.CompletedEpisodes >= ser.TotalEpisodes && ser.TotalEpisodes > 0)
                    {
                        ser.State = DetectionState.Completed;
                        ser.CurrentStep = $"完成（片头 {ser.DetectedIntros} / 片尾 {ser.DetectedOutros}）";
                        seriesJustFinished = true;
                        if (_libraries.TryGetValue(ser.LibraryId, out var lib2))
                        {
                            lib2.CompletedSeries = Math.Min(lib2.TotalSeries, lib2.CompletedSeries + 1);
                        }
                    }
                }
            }

            Notify(force: seriesJustFinished);
        }

        public void CompleteRun(DetectionState finalState, string message)
        {
            lock (_lock)
            {
                _isRunning = false;
                _state = finalState;
                _statusMessage = message;
                _currentSeriesSummary = string.Empty;
                _activeWorkers = 0;
                _activeItems.Clear();
                _finishedAt = DateTimeOffset.UtcNow;

                foreach (var lib in _libraries.Values)
                {
                    if (lib.State is DetectionState.Running or DetectionState.Queued)
                    {
                        lib.State = finalState;
                    }
                }

                foreach (var ser in _series.Values)
                {
                    if (ser.State is DetectionState.Running or DetectionState.Queued)
                    {
                        ser.State = finalState;
                    }
                }
            }

            Notify(force: true);
        }

        public OverallProgressSnapshot GetSnapshot()
        {
            lock (_lock)
            {
                return new OverallProgressSnapshot
                {
                    IsRunning = _isRunning,
                    State = _state,
                    StatusMessage = _statusMessage,
                    CurrentSeriesSummary = _currentSeriesSummary,
                    TotalEpisodes = _totalEpisodes,
                    CompletedEpisodes = _completedEpisodes,
                    ExtractedEpisodes = _extractedEpisodes,
                    DetectedIntros = _detectedIntros,
                    DetectedOutros = _detectedOutros,
                    FailedEpisodes = _failedEpisodes,
                    MaxConcurrency = _maxConcurrency,
                    ActiveWorkers = _activeWorkers,
                    StartedAt = _startedAt,
                    FinishedAt = _finishedAt,
                    ActiveItems = _activeItems.Values
                        .OrderBy(a => a.StartedAt)
                        .Select(a => new ActiveWorkerItem
                        {
                            Key = a.Key,
                            LibraryName = a.LibraryName,
                            SeriesName = a.SeriesName,
                            EpisodeLabel = a.EpisodeLabel,
                            Action = a.Action,
                            StartedAt = a.StartedAt
                        })
                        .ToList(),
                    Libraries = _libraries.Values
                        .Select(l => new LibraryProgressSnapshot
                        {
                            LibraryId = l.LibraryId,
                            LibraryName = l.LibraryName,
                            TotalSeries = l.TotalSeries,
                            CompletedSeries = l.CompletedSeries,
                            TotalEpisodes = l.TotalEpisodes,
                            CompletedEpisodes = l.CompletedEpisodes,
                            DetectedIntros = l.DetectedIntros,
                            DetectedOutros = l.DetectedOutros,
                            State = l.State
                        })
                        .OrderBy(l => l.LibraryName, StringComparer.OrdinalIgnoreCase)
                        .ToList(),
                    Series = _series.Values
                        .Select(s => new SeriesProgressSnapshot
                        {
                            SeriesId = s.SeriesId,
                            SeriesName = s.SeriesName,
                            LibraryId = s.LibraryId,
                            LibraryName = s.LibraryName,
                            TotalEpisodes = s.TotalEpisodes,
                            CompletedEpisodes = s.CompletedEpisodes,
                            ExtractedEpisodes = s.ExtractedEpisodes,
                            DetectedIntros = s.DetectedIntros,
                            DetectedOutros = s.DetectedOutros,
                            State = s.State,
                            CurrentStep = s.CurrentStep,
                            Episodes = s.Episodes
                                .OrderBy(e => e.SeasonNumber)
                                .ThenBy(e => e.EpisodeNumber)
                                .Select(e => new EpisodeMarkerSummary
                                {
                                    EpisodeId = e.EpisodeId,
                                    SeasonNumber = e.SeasonNumber,
                                    EpisodeNumber = e.EpisodeNumber,
                                    Label = e.Label,
                                    MarkerText = e.MarkerText,
                                    State = e.State
                                }).ToList()
                        })
                        .OrderBy(s => s.State == DetectionState.Running ? 0 : (s.State == DetectionState.Queued ? 1 : 2))
                        .ThenBy(s => s.LibraryName, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(s => s.SeriesName, StringComparer.OrdinalIgnoreCase)
                        .ToList()
                };
            }
        }

        private void Notify(bool force)
        {
            var now = DateTime.UtcNow.Ticks;
            if (!force && (now - _lastNotifyTicks) < TimeSpan.FromMilliseconds(900).Ticks)
            {
                return;
            }

            _lastNotifyTicks = now;
            var handler = ProgressUpdated;
            if (handler == null)
            {
                return;
            }

            try
            {
                handler.Invoke(this, GetSnapshot());
            }
            catch
            {
                // ignore UI callback errors
            }
        }
    }
}
