using System;
using System.Collections.Generic;
using System.Linq;

namespace Lumina.Emby.Subtitle
{
    /// <summary>
    /// Thread-safe progress tracker for subtitle translation jobs with throttled live notifications.
    /// </summary>
    public sealed class SubtitleProgressTracker
    {
        private const int MaxRecentJobs = 50;

        private readonly object _lock = new();
        private readonly Dictionary<string, SubtitleJobSnapshot> _activeJobs = new(StringComparer.Ordinal);
        private readonly LinkedList<SubtitleJobSnapshot> _recentJobs = new();

        private int _completedCount;
        private int _failedCount;
        private int _workloadTotal;
        private int _workloadFinished;
        private string _statusMessage = "空闲待命";
        private long _lastNotifyTicks;

        public event EventHandler<SubtitleOverallSnapshot> ProgressUpdated;

        public void RegisterJob(SubtitleJobSnapshot job)
        {
            if (job == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(job.JobId))
            {
                job.JobId = Guid.NewGuid().ToString("N");
            }

            lock (_lock)
            {
                if (_activeJobs.Count == 0)
                {
                    _workloadTotal = 0;
                    _workloadFinished = 0;
                }
                if (!_activeJobs.ContainsKey(job.JobId)) _workloadTotal++;
                var snapshot = job.Clone();
                snapshot.Percent = Math.Clamp(snapshot.Percent, 0, 100);
                _activeJobs[job.JobId] = snapshot;
                UpdateStatusMessageUnlocked();
            }

            Notify(force: true);
        }

        public void UpdateJob(string jobId, Action<SubtitleJobSnapshot> updater, bool forceNotify = false)
        {
            if (string.IsNullOrWhiteSpace(jobId) || updater == null)
            {
                return;
            }

            var updated = false;
            lock (_lock)
            {
                if (_activeJobs.TryGetValue(jobId, out var job))
                {
                    updater(job);
                    job.Percent = Math.Clamp(job.Percent, 0, 100);
                    UpdateStatusMessageUnlocked();
                    updated = true;
                }
            }

            if (updated)
            {
                Notify(force: forceNotify);
            }
        }

        public void CompleteJob(
            string jobId,
            string finalState,
            string stage = null,
            string outputFile = null,
            string errorMessage = null)
        {
            if (string.IsNullOrWhiteSpace(jobId))
            {
                return;
            }

            lock (_lock)
            {
                if (!_activeJobs.TryGetValue(jobId, out var job))
                {
                    return;
                }

                _activeJobs.Remove(jobId);
                _workloadFinished++;

                job.State = string.IsNullOrWhiteSpace(finalState) ? "Completed" : finalState;
                if (!string.IsNullOrWhiteSpace(stage))
                {
                    job.Stage = stage;
                }

                if (!string.IsNullOrWhiteSpace(outputFile))
                {
                    job.OutputFile = outputFile;
                }

                if (errorMessage != null)
                {
                    job.ErrorMessage = errorMessage;
                }

                if (string.Equals(job.State, "Completed", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(job.State, "Skipped", StringComparison.OrdinalIgnoreCase))
                {
                    job.Percent = 100;
                    _completedCount++;
                }
                else if (string.Equals(job.State, "Failed", StringComparison.OrdinalIgnoreCase))
                {
                    _failedCount++;
                }

                job.FinishedAt = DateTimeOffset.UtcNow;

                _recentJobs.AddFirst(job.Clone());
                while (_recentJobs.Count > MaxRecentJobs)
                {
                    _recentJobs.RemoveLast();
                }

                UpdateStatusMessageUnlocked();
            }

            Notify(force: true);
        }

        public SubtitleOverallSnapshot GetSnapshot()
        {
            lock (_lock)
            {
                var active = _activeJobs.Values
                    .OrderBy(j => string.Equals(j.State, "Running", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .ThenBy(j => j.StartedAt)
                    .Select(j => j.Clone())
                    .ToList();

                var running = active.Count(j => string.Equals(j.State, "Running", StringComparison.OrdinalIgnoreCase));
                var queued = active.Count - running;
                var percent = GetWorkloadPercentUnlocked();

                return new SubtitleOverallSnapshot
                {
                    IsRunning = active.Count > 0,
                    ActiveCount = active.Count,
                    RunningCount = running,
                    QueuedCount = queued,
                    Percent = percent,
                    CompletedCount = _completedCount,
                    FailedCount = _failedCount,
                    StatusMessage = _statusMessage,
                    ActiveJobs = active,
                    RecentJobs = _recentJobs
                        .Select(j => j.Clone())
                        .ToList()
                };
            }
        }

        public List<SubtitleJobSnapshot> GetActiveJobsForEpisode(long episodeId)
        {
            if (episodeId <= 0)
            {
                return new List<SubtitleJobSnapshot>();
            }

            lock (_lock)
            {
                return _activeJobs.Values
                    .Where(j => j.EpisodeId == episodeId)
                    .OrderBy(j => string.Equals(j.State, "Running", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .ThenBy(j => j.StartedAt)
                    .Select(j => j.Clone())
                    .ToList();
            }
        }

        public SubtitleJobSnapshot GetJob(string jobId)
        {
            if (string.IsNullOrWhiteSpace(jobId))
            {
                return null;
            }

            lock (_lock)
            {
                if (_activeJobs.TryGetValue(jobId, out var active))
                {
                    return active.Clone();
                }

                var recent = _recentJobs.FirstOrDefault(j => string.Equals(j.JobId, jobId, StringComparison.Ordinal));
                return recent?.Clone();
            }
        }

        private int GetWorkloadPercentUnlocked()
        {
            if (_workloadTotal == 0) return 0;
            // Keep finished jobs in the denominator so removing a completed job never resets progress.
            return (int)Math.Clamp((_workloadFinished * 100.0 + _activeJobs.Values.Sum(j => j.Percent)) / _workloadTotal, 0, 100);
        }

        private void UpdateStatusMessageUnlocked()
        {
            if (_activeJobs.Count > 0)
            {
                var running = _activeJobs.Values.Count(j => string.Equals(j.State, "Running", StringComparison.OrdinalIgnoreCase));
                var queued = _activeJobs.Count - running;
                var percent = GetWorkloadPercentUnlocked();

                if (_activeJobs.Count == 1)
                {
                    var only = _activeJobs.Values.First();
                    var title = !string.IsNullOrWhiteSpace(only.EpisodeLabel) &&
                                !string.Equals(only.EpisodeLabel, only.SeriesName, StringComparison.OrdinalIgnoreCase)
                        ? $"{only.SeriesName} {only.EpisodeLabel}"
                        : (!string.IsNullOrWhiteSpace(only.SeriesName) ? only.SeriesName : only.EpisodeLabel ?? string.Empty);
                    var stage = string.IsNullOrWhiteSpace(only.Stage) ? "处理中" : only.Stage;
                    _statusMessage = string.IsNullOrWhiteSpace(title)
                        ? $"{stage} ({only.Percent}%)"
                        : $"{title} · {stage} ({only.Percent}%)";
                }
                else
                {
                    _statusMessage = queued > 0
                        ? $"后台翻译 {percent}%：运行 {running} / 排队 {queued}（累计完成 {_completedCount}，失败 {_failedCount}）"
                        : $"后台翻译 {percent}%：运行 {running} 项（累计完成 {_completedCount}，失败 {_failedCount}）";
                }
            }
            else if (_completedCount > 0 || _failedCount > 0)
            {
                _statusMessage = $"空闲待命（累计完成 {_completedCount}，失败 {_failedCount}）";
            }
            else
            {
                _statusMessage = "空闲待命";
            }
        }

        private void Notify(bool force)
        {
            var now = DateTime.UtcNow.Ticks;
            if (!force && (now - _lastNotifyTicks) < TimeSpan.FromMilliseconds(600).Ticks)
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
