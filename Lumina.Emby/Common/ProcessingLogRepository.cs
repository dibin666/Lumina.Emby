using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MediaBrowser.Model.Logging;

namespace Lumina.Emby.Common
{
    public enum LogCategory
    {
        IntroSkip = 0,
        Subtitle = 1,
        Search = 2,
        System = 3
    }

    public enum LogResult
    {
        Success = 0,
        Failed = 1,
        Skipped = 2,
        Cancelled = 3
    }

    public sealed class ProcessingLogEntry
    {
        public long Id { get; set; }
        public long CreatedAtMs { get; set; }
        public string CreatedAtText => DateTimeOffset.FromUnixTimeMilliseconds(CreatedAtMs).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        private string _categoryLabel;
        private string _resultLabel;

        public string Category { get; set; } = string.Empty;
        public string CategoryLabel
        {
            get => _categoryLabel ?? LuminaLocalization.CategoryLabel(Category, LuminaLocalization.GetCurrentLanguage());
            set => _categoryLabel = value;
        }
        public string Result { get; set; } = string.Empty;
        public string ResultLabel
        {
            get => _resultLabel ?? LuminaLocalization.ResultLabel(Result, LuminaLocalization.GetCurrentLanguage());
            set => _resultLabel = value;
        }
        public string LibraryName { get; set; } = string.Empty;
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public long EpisodeId { get; set; }
        public string EpisodeLabel { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public long DurationMs { get; set; }
    }

    public sealed class LogPageResult
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public List<ProcessingLogEntry> Items { get; set; } = new();
    }

    public sealed class ApiUsageModelStat
    {
        public string Provider { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public int Jobs { get; set; }
        public int Succeeded { get; set; }
        public int Failed { get; set; }
        public long TotalTokens { get; set; }
        public long AvgDurationMs { get; set; }
        public double FailureRatePercent => Jobs > 0 ? Math.Round(Failed * 100.0 / Jobs, 1) : 0.0;
    }

    public sealed class ApiUsageSummarySnapshot
    {
        public int RecentDays { get; set; } = 7;

        public int RecentJobs { get; set; }
        public int RecentSucceeded { get; set; }
        public int RecentFailed { get; set; }
        public int RecentPreviewCalls { get; set; }
        public long RecentTranslatedLines { get; set; }
        public long RecentPromptTokens { get; set; }
        public long RecentCompletionTokens { get; set; }
        public long RecentTotalTokens { get; set; }
        public long RecentAvgDurationMs { get; set; }
        public bool RecentHasEstimatedTokens { get; set; }
        public double RecentFailureRatePercent => RecentJobs > 0 ? Math.Round(RecentFailed * 100.0 / RecentJobs, 1) : 0.0;

        public int TotalJobs { get; set; }
        public int TotalSucceeded { get; set; }
        public int TotalFailed { get; set; }
        public int TotalPreviewCalls { get; set; }
        public long TotalTranslatedLines { get; set; }
        public long TotalPromptTokens { get; set; }
        public long TotalCompletionTokens { get; set; }
        public long TotalTokens { get; set; }
        public long TotalAvgDurationMs { get; set; }
        public bool TotalHasEstimatedTokens { get; set; }
        public double TotalFailureRatePercent => TotalJobs > 0 ? Math.Round(TotalFailed * 100.0 / TotalJobs, 1) : 0.0;

        public List<ApiUsageModelStat> TopModels { get; set; } = new();
    }

    public sealed class ProcessingLogRepository : IDisposable
    {
        private const int MaxRetainedRows = 5000;
        private const int MaxRetainedUsageRows = 10000;
        private readonly EmbySqliteDb _db;
        private readonly ILogger _logger;
        private long _insertCounter;
        private long _usageInsertCounter;

        public event EventHandler<ProcessingLogEntry> LogAdded;
        public event EventHandler UsageUpdated;

        public ProcessingLogRepository(string dataFolder, ILogger logger)
        {
            _logger = logger;
            var dbPath = Path.Combine(dataFolder, "processing_logs.db");
            _db = new EmbySqliteDb(dbPath);
            InitializeSchema();
        }

        private void InitializeSchema()
        {
            _db.Execute(@"
CREATE TABLE IF NOT EXISTS processing_logs (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    created_at INTEGER NOT NULL,
    category TEXT NOT NULL,
    result TEXT NOT NULL,
    library_name TEXT NOT NULL DEFAULT '',
    series_id INTEGER NOT NULL DEFAULT 0,
    series_name TEXT NOT NULL DEFAULT '',
    episode_id INTEGER NOT NULL DEFAULT 0,
    episode_label TEXT NOT NULL DEFAULT '',
    content TEXT NOT NULL DEFAULT '',
    duration_ms INTEGER NOT NULL DEFAULT 0
);");
            _db.Execute("CREATE INDEX IF NOT EXISTS idx_plogs_created ON processing_logs(created_at DESC);");
            _db.Execute("CREATE INDEX IF NOT EXISTS idx_plogs_cat_res ON processing_logs(category, result);");

            _db.Execute(@"
CREATE TABLE IF NOT EXISTS api_usage_records (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    created_at INTEGER NOT NULL,
    provider TEXT NOT NULL DEFAULT '',
    model TEXT NOT NULL DEFAULT '',
    series_id INTEGER NOT NULL DEFAULT 0,
    episode_id INTEGER NOT NULL DEFAULT 0,
    series_name TEXT NOT NULL DEFAULT '',
    episode_label TEXT NOT NULL DEFAULT '',
    result TEXT NOT NULL DEFAULT 'Success',
    batches INTEGER NOT NULL DEFAULT 0,
    translated_lines INTEGER NOT NULL DEFAULT 0,
    prompt_tokens INTEGER NOT NULL DEFAULT 0,
    completion_tokens INTEGER NOT NULL DEFAULT 0,
    total_tokens INTEGER NOT NULL DEFAULT 0,
    usage_estimated INTEGER NOT NULL DEFAULT 0,
    duration_ms INTEGER NOT NULL DEFAULT 0,
    is_preview INTEGER NOT NULL DEFAULT 0
);");
            _db.Execute("CREATE INDEX IF NOT EXISTS idx_api_usage_created ON api_usage_records(created_at DESC);");
            _db.Execute("CREATE INDEX IF NOT EXISTS idx_api_usage_model ON api_usage_records(provider, model);");
        }

        public void AddLog(
            LogCategory category,
            LogResult result,
            string seriesName,
            string content,
            string libraryName = "",
            long seriesId = 0,
            long episodeId = 0,
            string episodeLabel = "",
            long durationMs = 0)
        {
            try
            {
                var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var entry = new ProcessingLogEntry
                {
                    CreatedAtMs = nowMs,
                    Category = category.ToString(),
                    Result = result.ToString(),
                    LibraryName = libraryName ?? string.Empty,
                    SeriesId = seriesId,
                    SeriesName = seriesName ?? string.Empty,
                    EpisodeId = episodeId,
                    EpisodeLabel = episodeLabel ?? string.Empty,
                    Content = content ?? string.Empty,
                    DurationMs = Math.Max(0, durationMs)
                };

                _db.Execute(
                    @"INSERT INTO processing_logs
                      (created_at, category, result, library_name, series_id, series_name, episode_id, episode_label, content, duration_ms)
                      VALUES (?, COALESCE(?, ''), COALESCE(?, ''), COALESCE(?, ''), ?, COALESCE(?, ''), ?, COALESCE(?, ''), COALESCE(?, ''), ?);",
                    entry.CreatedAtMs,
                    entry.Category,
                    entry.Result,
                    entry.LibraryName,
                    entry.SeriesId,
                    entry.SeriesName,
                    entry.EpisodeId,
                    entry.EpisodeLabel,
                    entry.Content,
                    entry.DurationMs);

                if (++_insertCounter % 200 == 0)
                {
                    PruneOldRows();
                }

                try
                {
                    LogAdded?.Invoke(this, entry);
                }
                catch
                {
                    // ignore UI callback errors
                }
            }
            catch (Exception ex)
            {
                _logger?.ErrorException("[Lumina.Emby] Failed to write processing log entry.", ex);
            }
        }

        public LogPageResult QueryLogs(
            string category = null,
            string result = null,
            string search = null,
            int page = 1,
            int pageSize = 20)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 5, 100);

            var where = new StringBuilder("WHERE 1=1");
            var args = new List<object>();

            if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                where.Append(" AND category = ?");
                args.Add(category.Trim());
            }

            if (!string.IsNullOrWhiteSpace(result) && !string.Equals(result, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                where.Append(" AND result = ?");
                args.Add(result.Trim());
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var pattern = "%" + search.Trim() + "%";
                where.Append(" AND (series_name LIKE ? OR episode_label LIKE ? OR library_name LIKE ? OR content LIKE ?)");
                args.Add(pattern);
                args.Add(pattern);
                args.Add(pattern);
                args.Add(pattern);
            }

            var totalCount = (int)_db.QueryScalar<long>(
                $"SELECT COUNT(*) FROM processing_logs {where};",
                0L,
                args.ToArray());

            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            if (page > totalPages)
            {
                page = totalPages;
            }

            var offset = (page - 1) * pageSize;
            var queryArgs = new List<object>(args) { pageSize, offset };

            var items = _db.Query(
                $@"SELECT id, created_at, category, result, library_name, series_id, series_name, episode_id, episode_label, content, duration_ms
                   FROM processing_logs
                   {where}
                   ORDER BY id DESC
                   LIMIT ? OFFSET ?;",
                r => new ProcessingLogEntry
                {
                    Id = r.GetInt64(0),
                    CreatedAtMs = r.GetInt64(1),
                    Category = r.GetString(2),
                    Result = r.GetString(3),
                    LibraryName = r.GetString(4),
                    SeriesId = r.GetInt64(5),
                    SeriesName = r.GetString(6),
                    EpisodeId = r.GetInt64(7),
                    EpisodeLabel = r.GetString(8),
                    Content = r.GetString(9),
                    DurationMs = r.GetInt64(10)
                },
                queryArgs.ToArray());

            return new LogPageResult
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                Items = items
            };
        }

        public void ClearAll()
        {
            try
            {
                _db.Execute("DELETE FROM processing_logs;");
            }
            catch (Exception ex)
            {
                _logger?.ErrorException("[Lumina.Emby] Failed to clear processing logs.", ex);
            }
        }

        public void RecordApiUsage(
            string provider,
            string model,
            LogResult result,
            int batches,
            int translatedLines,
            long promptTokens,
            long completionTokens,
            long totalTokens,
            bool usageEstimated,
            long durationMs,
            long seriesId = 0,
            long episodeId = 0,
            string seriesName = "",
            string episodeLabel = "",
            bool isPreview = false,
            long? createdAtMsOverride = null)
        {
            try
            {
                var nowMs = createdAtMsOverride ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var safePrompt = Math.Max(0, promptTokens);
                var safeComp = Math.Max(0, completionTokens);
                var safeTotal = totalTokens > 0 ? totalTokens : (safePrompt + safeComp);

                _db.Execute(
                    @"INSERT INTO api_usage_records
                      (created_at, provider, model, series_id, episode_id, series_name, episode_label, result,
                       batches, translated_lines, prompt_tokens, completion_tokens, total_tokens, usage_estimated, duration_ms, is_preview)
                      VALUES (?, COALESCE(?, ''), COALESCE(?, ''), ?, ?, COALESCE(?, ''), COALESCE(?, ''), COALESCE(?, ''), ?, ?, ?, ?, ?, ?, ?, ?);",
                    nowMs,
                    provider ?? string.Empty,
                    model ?? string.Empty,
                    seriesId,
                    episodeId,
                    seriesName ?? string.Empty,
                    episodeLabel ?? string.Empty,
                    result.ToString(),
                    Math.Max(0, batches),
                    Math.Max(0, translatedLines),
                    safePrompt,
                    safeComp,
                    safeTotal,
                    usageEstimated ? 1 : 0,
                    Math.Max(0, durationMs),
                    isPreview ? 1 : 0);

                if (++_usageInsertCounter % 200 == 0)
                {
                    PruneOldUsageRows();
                }

                try
                {
                    UsageUpdated?.Invoke(this, EventArgs.Empty);
                }
                catch
                {
                    // ignore UI callback errors
                }
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina] Failed recording API usage stats: {ex.Message}");
            }
        }

        public ApiUsageSummarySnapshot GetApiUsageSummary(int recentDays = 7)
        {
            var days = Math.Clamp(recentDays, 1, 365);
            var cutoffMs = DateTimeOffset.UtcNow.AddDays(-days).ToUnixTimeMilliseconds();
            var snap = new ApiUsageSummarySnapshot { RecentDays = days };

            try
            {
                var recentRows = _db.Query(
                    @"SELECT
                        SUM(CASE WHEN is_preview = 0 THEN 1 ELSE 0 END),
                        SUM(CASE WHEN is_preview = 0 AND result = 'Success' THEN 1 ELSE 0 END),
                        SUM(CASE WHEN is_preview = 0 AND result = 'Failed' THEN 1 ELSE 0 END),
                        SUM(CASE WHEN is_preview = 1 THEN 1 ELSE 0 END),
                        COALESCE(SUM(CASE WHEN is_preview = 0 THEN translated_lines ELSE 0 END), 0),
                        COALESCE(SUM(prompt_tokens), 0),
                        COALESCE(SUM(completion_tokens), 0),
                        COALESCE(SUM(total_tokens), 0),
                        COALESCE(AVG(CASE WHEN is_preview = 0 AND result = 'Success' AND duration_ms > 0 THEN duration_ms END), 0),
                        MAX(CASE WHEN usage_estimated = 1 THEN 1 ELSE 0 END)
                      FROM api_usage_records
                      WHERE created_at >= ?;",
                    r => (
                        Jobs: r.GetInt32(0),
                        Succ: r.GetInt32(1),
                        Fail: r.GetInt32(2),
                        Previews: r.GetInt32(3),
                        Lines: r.GetInt64(4),
                        Prompt: r.GetInt64(5),
                        Comp: r.GetInt64(6),
                        Total: r.GetInt64(7),
                        AvgMs: (long)Math.Round(r.GetDouble(8)),
                        Est: r.GetInt32(9) != 0),
                    cutoffMs);

                if (recentRows.Count > 0)
                {
                    var rr = recentRows[0];
                    snap.RecentJobs = rr.Jobs;
                    snap.RecentSucceeded = rr.Succ;
                    snap.RecentFailed = rr.Fail;
                    snap.RecentPreviewCalls = rr.Previews;
                    snap.RecentTranslatedLines = rr.Lines;
                    snap.RecentPromptTokens = rr.Prompt;
                    snap.RecentCompletionTokens = rr.Comp;
                    snap.RecentTotalTokens = rr.Total;
                    snap.RecentAvgDurationMs = rr.AvgMs;
                    snap.RecentHasEstimatedTokens = rr.Est;
                }

                var totalRows = _db.Query(
                    @"SELECT
                        SUM(CASE WHEN is_preview = 0 THEN 1 ELSE 0 END),
                        SUM(CASE WHEN is_preview = 0 AND result = 'Success' THEN 1 ELSE 0 END),
                        SUM(CASE WHEN is_preview = 0 AND result = 'Failed' THEN 1 ELSE 0 END),
                        SUM(CASE WHEN is_preview = 1 THEN 1 ELSE 0 END),
                        COALESCE(SUM(CASE WHEN is_preview = 0 THEN translated_lines ELSE 0 END), 0),
                        COALESCE(SUM(prompt_tokens), 0),
                        COALESCE(SUM(completion_tokens), 0),
                        COALESCE(SUM(total_tokens), 0),
                        COALESCE(AVG(CASE WHEN is_preview = 0 AND result = 'Success' AND duration_ms > 0 THEN duration_ms END), 0),
                        MAX(CASE WHEN usage_estimated = 1 THEN 1 ELSE 0 END)
                      FROM api_usage_records;",
                    r => (
                        Jobs: r.GetInt32(0),
                        Succ: r.GetInt32(1),
                        Fail: r.GetInt32(2),
                        Previews: r.GetInt32(3),
                        Lines: r.GetInt64(4),
                        Prompt: r.GetInt64(5),
                        Comp: r.GetInt64(6),
                        Total: r.GetInt64(7),
                        AvgMs: (long)Math.Round(r.GetDouble(8)),
                        Est: r.GetInt32(9) != 0));

                if (totalRows.Count > 0)
                {
                    var tr = totalRows[0];
                    snap.TotalJobs = tr.Jobs;
                    snap.TotalSucceeded = tr.Succ;
                    snap.TotalFailed = tr.Fail;
                    snap.TotalPreviewCalls = tr.Previews;
                    snap.TotalTranslatedLines = tr.Lines;
                    snap.TotalPromptTokens = tr.Prompt;
                    snap.TotalCompletionTokens = tr.Comp;
                    snap.TotalTokens = tr.Total;
                    snap.TotalAvgDurationMs = tr.AvgMs;
                    snap.TotalHasEstimatedTokens = tr.Est;
                }

                snap.TopModels = _db.Query(
                    @"SELECT
                        provider,
                        model,
                        SUM(CASE WHEN is_preview = 0 THEN 1 ELSE 0 END) AS jobs,
                        SUM(CASE WHEN is_preview = 0 AND result = 'Success' THEN 1 ELSE 0 END) AS succ,
                        SUM(CASE WHEN is_preview = 0 AND result = 'Failed' THEN 1 ELSE 0 END) AS fail,
                        COALESCE(SUM(total_tokens), 0) AS toks,
                        COALESCE(AVG(CASE WHEN is_preview = 0 AND result = 'Success' AND duration_ms > 0 THEN duration_ms END), 0) AS avg_ms
                      FROM api_usage_records
                      WHERE model <> ''
                      GROUP BY provider, model
                      ORDER BY toks DESC, jobs DESC
                      LIMIT 3;",
                    r => new ApiUsageModelStat
                    {
                        Provider = r.GetString(0),
                        Model = r.GetString(1),
                        Jobs = r.GetInt32(2),
                        Succeeded = r.GetInt32(3),
                        Failed = r.GetInt32(4),
                        TotalTokens = r.GetInt64(5),
                        AvgDurationMs = (long)Math.Round(r.GetDouble(6))
                    });
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina] Failed querying API usage summary: {ex.Message}");
            }

            return snap;
        }

        public void ClearApiUsage()
        {
            try
            {
                _db.Execute("DELETE FROM api_usage_records;");
                try
                {
                    UsageUpdated?.Invoke(this, EventArgs.Empty);
                }
                catch
                {
                    // ignore UI callback errors
                }
            }
            catch (Exception ex)
            {
                _logger?.ErrorException("[Lumina.Emby] Failed to clear API usage stats.", ex);
            }
        }

        private void PruneOldUsageRows()
        {
            try
            {
                _db.Execute(
                    @"DELETE FROM api_usage_records
                      WHERE id NOT IN (SELECT id FROM api_usage_records ORDER BY id DESC LIMIT ?);",
                    MaxRetainedUsageRows);
            }
            catch
            {
                // ignore prune error
            }
        }

        private void PruneOldRows()
        {
            try
            {
                _db.Execute(
                    @"DELETE FROM processing_logs
                      WHERE id NOT IN (SELECT id FROM processing_logs ORDER BY id DESC LIMIT ?);",
                    MaxRetainedRows);
            }
            catch
            {
                // ignore prune error
            }
        }

        public void Dispose()
        {
            _db?.Dispose();
        }
    }
}
