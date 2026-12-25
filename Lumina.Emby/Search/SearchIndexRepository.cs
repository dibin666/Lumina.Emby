using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.Search
{
    public sealed class SearchIndexStats
    {
        public int TotalItems { get; set; }
        public int SeriesCount { get; set; }
        public int EpisodeCount { get; set; }
        public int MovieCount { get; set; }
        public long DatabaseSizeBytes { get; set; }
        public DateTimeOffset? LastIndexedAt { get; set; }
        public bool IsIndexing { get; set; }
    }

    public sealed class SearchDocument
    {
        public long ItemId { get; set; }
        public string ItemType { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string OriginalTitle { get; set; } = string.Empty;
        public string SeriesName { get; set; } = string.Empty;
        public string ExtraContext { get; set; } = string.Empty;
        public long DateModifiedTicks { get; set; }
    }

    /// <summary>
    /// Plugin-owned SQLite FTS5 repository stored in DataFolderPath/search_index.db.
    /// Completely isolated from Emby's library.db so installation/uninstallation is 100% risk-free.
    /// </summary>
    public sealed class SearchIndexRepository : IDisposable
    {
        private readonly EmbySqliteDb _db;
        private readonly ILogger _logger;

        public string DatabasePath => _db.DatabasePath;

        public SearchIndexRepository(string dataFolderPath, ILogger logger)
        {
            _logger = logger;
            _db = new EmbySqliteDb(Path.Combine(dataFolderPath, "search_index.db"));
            InitializeSchema();
        }

        private void InitializeSchema()
        {
            _db.Execute(@"
                CREATE TABLE IF NOT EXISTS indexed_items (
                    item_id INTEGER PRIMARY KEY,
                    item_type TEXT DEFAULT '',
                    name TEXT DEFAULT '',
                    series_name TEXT DEFAULT '',
                    date_modified INTEGER NOT NULL DEFAULT 0,
                    updated_at INTEGER NOT NULL
                );
            ");

            _db.Execute(@"
                CREATE INDEX IF NOT EXISTS idx_indexed_items_type ON indexed_items(item_type);
            ");

            _db.Execute(@"
                CREATE VIRTUAL TABLE IF NOT EXISTS search_fts USING fts5(
                    item_id UNINDEXED,
                    item_type UNINDEXED,
                    title_exact,
                    cjk_words,
                    cjk_ngrams,
                    pinyin,
                    jyutping,
                    shuangpin,
                    context_text,
                    tokenize = 'unicode61 remove_diacritics 2'
                );
            ");
        }

        public int UpsertBatch(IReadOnlyList<SearchDocument> docs, PluginConfiguration config)
        {
            if (docs == null || docs.Count == 0)
            {
                return 0;
            }

            var existingMap = new Dictionary<long, (string ItemType, string Name, string SeriesName, long DateModified)>();
            try
            {
                var rows = _db.Query(
                    "SELECT item_id, item_type, name, series_name, date_modified FROM indexed_items;",
                    r => (
                        Id: r.GetInt64(0),
                        ItemType: r.GetString(1) ?? string.Empty,
                        Name: r.GetString(2) ?? string.Empty,
                        SeriesName: r.GetString(3) ?? string.Empty,
                        DateModified: r.GetInt64(4)));
                foreach (var row in rows)
                {
                    existingMap[row.Id] = (row.ItemType, row.Name, row.SeriesName, row.DateModified);
                }
            }
            catch
            {
                // fallback: upsert all docs
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var prepared = new List<(SearchDocument Doc, IndexedDocumentTokens Tokens)>(docs.Count);
            foreach (var doc in docs)
            {
                if (doc == null || doc.ItemId <= 0 || string.IsNullOrWhiteSpace(doc.Name))
                {
                    continue;
                }

                if (existingMap.TryGetValue(doc.ItemId, out var existing) &&
                    string.Equals(existing.ItemType, doc.ItemType ?? string.Empty, StringComparison.Ordinal) &&
                    string.Equals(existing.Name, doc.Name ?? string.Empty, StringComparison.Ordinal) &&
                    string.Equals(existing.SeriesName, doc.SeriesName ?? string.Empty, StringComparison.Ordinal) &&
                    existing.DateModified == doc.DateModifiedTicks)
                {
                    continue;
                }

                var tokens = PhoneticAnalyzer.AnalyzeForIndex(
                    doc.Name,
                    doc.OriginalTitle,
                    doc.SeriesName,
                    doc.ExtraContext,
                    config);
                prepared.Add((doc, tokens));
            }

            if (prepared.Count == 0)
            {
                return 0;
            }

            _db.RunInTransaction(tx =>
            {
                foreach (var (doc, tokens) in prepared)
                {
                    tx.Execute("DELETE FROM search_fts WHERE item_id = ?;", doc.ItemId);
                    tx.Execute(
                        @"INSERT INTO search_fts (item_id, item_type, title_exact, cjk_words, cjk_ngrams, pinyin, jyutping, shuangpin, context_text)
                          VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?);",
                        doc.ItemId,
                        doc.ItemType,
                        tokens.TitleExact,
                        tokens.CjkWords,
                        tokens.CjkNgrams,
                        tokens.Pinyin,
                        tokens.Jyutping,
                        tokens.Shuangpin,
                        tokens.ContextText);

                    tx.Execute(
                        @"INSERT OR REPLACE INTO indexed_items (item_id, item_type, name, series_name, date_modified, updated_at)
                          VALUES (?, ?, ?, COALESCE(?, ''), ?, ?);",
                        doc.ItemId,
                        doc.ItemType,
                        doc.Name,
                        doc.SeriesName ?? string.Empty,
                        doc.DateModifiedTicks,
                        now);
                }
            });

            return prepared.Count;
        }

        public void ReplaceAll(IReadOnlyList<SearchDocument> docs, PluginConfiguration config)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var prepared = new List<(SearchDocument Doc, IndexedDocumentTokens Tokens)>(docs.Count);
            foreach (var doc in docs)
            {
                if (doc == null || doc.ItemId <= 0 || string.IsNullOrWhiteSpace(doc.Name))
                {
                    continue;
                }

                var tokens = PhoneticAnalyzer.AnalyzeForIndex(
                    doc.Name,
                    doc.OriginalTitle,
                    doc.SeriesName,
                    doc.ExtraContext,
                    config);
                prepared.Add((doc, tokens));
            }

            _db.RunInTransaction(tx =>
            {
                tx.Execute("DELETE FROM search_fts;");
                tx.Execute("DELETE FROM indexed_items;");

                foreach (var (doc, tokens) in prepared)
                {
                    tx.Execute(
                        @"INSERT INTO search_fts (item_id, item_type, title_exact, cjk_words, cjk_ngrams, pinyin, jyutping, shuangpin, context_text)
                          VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?);",
                        doc.ItemId,
                        doc.ItemType,
                        tokens.TitleExact,
                        tokens.CjkWords,
                        tokens.CjkNgrams,
                        tokens.Pinyin,
                        tokens.Jyutping,
                        tokens.Shuangpin,
                        tokens.ContextText);

                    tx.Execute(
                        @"INSERT INTO indexed_items (item_id, item_type, name, series_name, date_modified, updated_at)
                          VALUES (?, ?, ?, COALESCE(?, ''), ?, ?);",
                        doc.ItemId,
                        doc.ItemType,
                        doc.Name,
                        doc.SeriesName ?? string.Empty,
                        doc.DateModifiedTicks,
                        now);
                }
            });
        }

        public void DeleteItem(long itemId)
        {
            _db.RunInTransaction(tx =>
            {
                tx.Execute("DELETE FROM search_fts WHERE item_id = ?;", itemId);
                tx.Execute("DELETE FROM indexed_items WHERE item_id = ?;", itemId);
            });
        }

        /// <summary>
        /// Searches the FTS5 index and returns matched Emby internal ItemIds ordered by weighted BM25 relevance.
        /// </summary>
        public long[] Search(string rawQuery, string[] includeItemTypes, PluginConfiguration config, int maxResults = 300)
        {
            var ftsQuery = PhoneticAnalyzer.BuildFtsQuery(rawQuery, config);
            if (string.IsNullOrEmpty(ftsQuery))
            {
                return Array.Empty<long>();
            }

            try
            {
                var typeFilter = includeItemTypes?
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                var sql = @"
                    SELECT item_id
                    FROM search_fts
                    WHERE search_fts MATCH ?";

                var args = new List<object> { ftsQuery };

                if (typeFilter != null && typeFilter.Length > 0)
                {
                    var placeholders = string.Join(",", typeFilter.Select(_ => "?"));
                    sql += $" AND item_type IN ({placeholders})";
                    foreach (var t in typeFilter)
                    {
                        args.Add(t);
                    }
                }
                else if (!config.EnableEpisodeNameSearch)
                {
                    sql += " AND item_type != 'Episode'";
                }

                // BM25 weights: item_id(0), item_type(0), title_exact(14), cjk_words(9), cjk_ngrams(3.5), pinyin(5.5), jyutping(5), shuangpin(5), context_text(2.5)
                sql += " ORDER BY bm25(search_fts, 0.0, 0.0, 14.0, 9.0, 3.5, 5.5, 5.0, 5.0, 2.5) ASC LIMIT ?;";
                args.Add(maxResults);

                var ids = _db.Query(sql, r => r.GetInt64(0), args.ToArray());
                return ids.Count == 0 ? Array.Empty<long>() : ids.ToArray();
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] FTS5 search failed for query '{rawQuery}' (expr='{ftsQuery}'): {ex.Message}");
                return Array.Empty<long>();
            }
        }

        public SearchIndexStats GetStats(bool isIndexing)
        {
            var stats = new SearchIndexStats { IsIndexing = isIndexing };
            try
            {
                stats.TotalItems = _db.QueryScalar("SELECT COUNT(*) FROM indexed_items;", 0);
                stats.SeriesCount = _db.QueryScalar("SELECT COUNT(*) FROM indexed_items WHERE item_type = 'Series';", 0);
                stats.EpisodeCount = _db.QueryScalar("SELECT COUNT(*) FROM indexed_items WHERE item_type = 'Episode';", 0);
                stats.MovieCount = _db.QueryScalar("SELECT COUNT(*) FROM indexed_items WHERE item_type = 'Movie';", 0);
                var maxTs = _db.QueryScalar("SELECT COALESCE(MAX(updated_at), 0) FROM indexed_items;", 0L);
                if (maxTs > 0)
                {
                    stats.LastIndexedAt = DateTimeOffset.FromUnixTimeSeconds(maxTs);
                }

                if (File.Exists(_db.DatabasePath))
                {
                    stats.DatabaseSizeBytes = new FileInfo(_db.DatabasePath).Length;
                }
            }
            catch
            {
                // ignore transient stat errors
            }

            return stats;
        }

        public void Dispose()
        {
            _db.Dispose();
        }
    }
}
