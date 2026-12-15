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

    public sealed class ProcessingLogRepository : IDisposable
    {
        private const int MaxRetainedRows = 5000;
        private readonly EmbySqliteDb _db;
        private readonly ILogger _logger;
        private long _insertCounter;

        public event EventHandler<ProcessingLogEntry> LogAdded;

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
                      VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?);",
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
