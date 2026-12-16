using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Common;

namespace Lumina.Emby.Subtitle
{
    public sealed class GlossaryEntry
    {
        public string SourceTerm { get; set; } = string.Empty;
        public string TargetTerm { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public bool AutoExtracted { get; set; }
        public long UpdatedAtMs { get; set; }
    }

    /// <summary>
    /// SQLite-backed per-series glossary repository for consistent character names,
    /// places, factions, and signature terms across episodes during AI subtitle translation.
    /// </summary>
    public sealed class SeriesGlossaryRepository : IDisposable
    {
        public const int MaxEntriesPerSeries = 200;

        private readonly EmbySqliteDb _db;
        private readonly ILogger _logger;

        public event EventHandler<long> GlossaryChanged;

        public SeriesGlossaryRepository(string dataFolder, ILogger logger)
        {
            _logger = logger;
            var dbPath = Path.Combine(dataFolder, "glossaries.db");
            _db = new EmbySqliteDb(dbPath);
            InitializeSchema();
        }

        private void InitializeSchema()
        {
            _db.Execute(@"
CREATE TABLE IF NOT EXISTS series_glossaries (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    series_id INTEGER NOT NULL,
    source_term TEXT NOT NULL,
    target_term TEXT NOT NULL,
    note TEXT NOT NULL DEFAULT '',
    auto_extracted INTEGER NOT NULL DEFAULT 0,
    updated_at INTEGER NOT NULL,
    UNIQUE(series_id, source_term COLLATE NOCASE)
);");
            _db.Execute("CREATE INDEX IF NOT EXISTS idx_glossary_series ON series_glossaries(series_id);");
        }

        public List<GlossaryEntry> ListEntries(long seriesId)
        {
            if (seriesId <= 0)
            {
                return new List<GlossaryEntry>();
            }

            try
            {
                return _db.Query(
                    @"SELECT source_term, target_term, note, auto_extracted, updated_at
                      FROM series_glossaries
                      WHERE series_id = ?
                      ORDER BY auto_extracted ASC, id ASC;",
                    r => new GlossaryEntry
                    {
                        SourceTerm = r.GetString(0),
                        TargetTerm = r.GetString(1),
                        Note = r.GetString(2),
                        AutoExtracted = r.GetInt32(3) != 0,
                        UpdatedAtMs = r.GetInt64(4)
                    },
                    seriesId);
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina] Failed listing glossary for series {seriesId}: {ex.Message}");
                return new List<GlossaryEntry>();
            }
        }

        public int GetCount(long seriesId)
        {
            if (seriesId <= 0)
            {
                return 0;
            }

            try
            {
                return (int)_db.QueryScalar<long>(
                    "SELECT COUNT(*) FROM series_glossaries WHERE series_id = ?;",
                    0L,
                    seriesId);
            }
            catch
            {
                return 0;
            }
        }

        public Dictionary<long, int> GetCountsBySeries()
        {
            var result = new Dictionary<long, int>();
            try
            {
                var rows = _db.Query(
                    "SELECT series_id, COUNT(*) FROM series_glossaries GROUP BY series_id;",
                    r => (SeriesId: r.GetInt64(0), Count: r.GetInt32(1)));
                foreach (var row in rows)
                {
                    result[row.SeriesId] = row.Count;
                }
            }
            catch
            {
                // ignore
            }

            return result;
        }

        public int ReplaceSeriesGlossary(long seriesId, IReadOnlyList<GlossaryEntry> entries)
        {
            if (seriesId <= 0)
            {
                return 0;
            }

            var cleaned = DeduplicateEntries(entries);
            var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            _db.RunInTransaction(tx =>
            {
                tx.Execute("DELETE FROM series_glossaries WHERE series_id = ?;", seriesId);
                foreach (var entry in cleaned)
                {
                    tx.Execute(
                        @"INSERT INTO series_glossaries (series_id, source_term, target_term, note, auto_extracted, updated_at)
                          VALUES (?, COALESCE(?, ''), COALESCE(?, ''), COALESCE(?, ''), ?, ?);",
                        seriesId,
                        entry.SourceTerm,
                        entry.TargetTerm,
                        entry.Note ?? string.Empty,
                        entry.AutoExtracted ? 1 : 0,
                        nowMs);
                }
            });

            RaiseChanged(seriesId);
            return cleaned.Count;
        }

        /// <summary>
        /// Merges auto-extracted terms without overwriting any existing entry for the same source term.
        /// Returns the number of newly added terms.
        /// </summary>
        public int MergeExtractedTerms(long seriesId, IReadOnlyList<GlossaryEntry> extracted)
        {
            if (seriesId <= 0 || extracted == null || extracted.Count == 0)
            {
                return 0;
            }

            var existing = ListEntries(seriesId);
            var existingKeys = new HashSet<string>(
                existing.Select(e => e.SourceTerm.Trim()),
                StringComparer.OrdinalIgnoreCase);

            var remainingSlots = Math.Max(0, MaxEntriesPerSeries - existing.Count);
            if (remainingSlots == 0)
            {
                return 0;
            }

            var toInsert = new List<GlossaryEntry>();
            foreach (var raw in DeduplicateEntries(extracted))
            {
                if (existingKeys.Contains(raw.SourceTerm))
                {
                    continue;
                }

                existingKeys.Add(raw.SourceTerm);
                toInsert.Add(new GlossaryEntry
                {
                    SourceTerm = raw.SourceTerm,
                    TargetTerm = raw.TargetTerm,
                    Note = raw.Note ?? string.Empty,
                    AutoExtracted = true
                });

                if (toInsert.Count >= remainingSlots)
                {
                    break;
                }
            }

            if (toInsert.Count == 0)
            {
                return 0;
            }

            var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            _db.RunInTransaction(tx =>
            {
                foreach (var entry in toInsert)
                {
                    tx.Execute(
                        @"INSERT OR IGNORE INTO series_glossaries (series_id, source_term, target_term, note, auto_extracted, updated_at)
                          VALUES (?, COALESCE(?, ''), COALESCE(?, ''), COALESCE(?, ''), 1, ?);",
                        seriesId,
                        entry.SourceTerm,
                        entry.TargetTerm,
                        entry.Note ?? string.Empty,
                        nowMs);
                }
            });

            RaiseChanged(seriesId);
            return toInsert.Count;
        }

        public void ClearSeriesGlossary(long seriesId)
        {
            if (seriesId <= 0)
            {
                return;
            }

            _db.Execute("DELETE FROM series_glossaries WHERE series_id = ?;", seriesId);
            RaiseChanged(seriesId);
        }

        public static List<GlossaryEntry> ParseGlossaryText(string rawText)
        {
            var result = new List<GlossaryEntry>();
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return result;
            }

            var lines = rawText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) ||
                    line.StartsWith("#", StringComparison.Ordinal) ||
                    line.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                var note = string.Empty;
                var hashIdx = line.IndexOf('#');
                if (hashIdx > 0)
                {
                    note = line.Substring(hashIdx + 1).Trim();
                    line = line.Substring(0, hashIdx).Trim();
                }

                if (!TrySplitTermLine(line, out var source, out var target))
                {
                    continue;
                }

                result.Add(new GlossaryEntry
                {
                    SourceTerm = source,
                    TargetTerm = target,
                    Note = note,
                    AutoExtracted = false
                });
            }

            return DeduplicateEntries(result);
        }

        public static string FormatGlossaryText(IReadOnlyList<GlossaryEntry> entries)
        {
            if (entries == null || entries.Count == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            foreach (var entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry?.SourceTerm) || string.IsNullOrWhiteSpace(entry.TargetTerm))
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.AppendLine();
                }

                sb.Append(entry.SourceTerm.Trim()).Append(" = ").Append(entry.TargetTerm.Trim());
                if (!string.IsNullOrWhiteSpace(entry.Note))
                {
                    sb.Append(" # ").Append(entry.Note.Trim());
                }
            }

            return sb.ToString();
        }

        public static string FormatPromptBlock(IReadOnlyList<GlossaryEntry> entries)
        {
            if (entries == null || entries.Count == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            foreach (var entry in entries.Take(100))
            {
                if (string.IsNullOrWhiteSpace(entry?.SourceTerm) || string.IsNullOrWhiteSpace(entry.TargetTerm))
                {
                    continue;
                }

                sb.Append("- ").Append(entry.SourceTerm.Trim()).Append(" => ").Append(entry.TargetTerm.Trim());
                if (!string.IsNullOrWhiteSpace(entry.Note))
                {
                    sb.Append(" (").Append(entry.Note.Trim()).Append(')');
                }

                sb.AppendLine();
            }

            return sb.ToString().TrimEnd();
        }

        private static bool TrySplitTermLine(string line, out string source, out string target)
        {
            source = string.Empty;
            target = string.Empty;
            if (string.IsNullOrWhiteSpace(line))
            {
                return false;
            }

            string[] separators = { "=>", "->", "＝", "=", "\t", "：", ":" };
            foreach (var sep in separators)
            {
                var idx = line.IndexOf(sep, StringComparison.Ordinal);
                if (idx <= 0 || idx + sep.Length >= line.Length)
                {
                    continue;
                }

                var left = line.Substring(0, idx).Trim();
                var right = line.Substring(idx + sep.Length).Trim();
                if (!string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right))
                {
                    source = left;
                    target = right;
                    return true;
                }
            }

            return false;
        }

        private static List<GlossaryEntry> DeduplicateEntries(IReadOnlyList<GlossaryEntry> entries)
        {
            var list = new List<GlossaryEntry>();
            if (entries == null)
            {
                return list;
            }

            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                var src = (entry?.SourceTerm ?? string.Empty).Trim();
                var tgt = (entry?.TargetTerm ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(src) || string.IsNullOrEmpty(tgt))
                {
                    continue;
                }

                var normalized = new GlossaryEntry
                {
                    SourceTerm = src.Length > 120 ? src.Substring(0, 120) : src,
                    TargetTerm = tgt.Length > 120 ? tgt.Substring(0, 120) : tgt,
                    Note = (entry.Note ?? string.Empty).Trim(),
                    AutoExtracted = entry.AutoExtracted,
                    UpdatedAtMs = entry.UpdatedAtMs
                };

                if (normalized.Note.Length > 120)
                {
                    normalized.Note = normalized.Note.Substring(0, 120);
                }

                if (seen.TryGetValue(normalized.SourceTerm, out var existingIdx))
                {
                    list[existingIdx] = normalized;
                }
                else
                {
                    if (list.Count >= MaxEntriesPerSeries)
                    {
                        break;
                    }

                    seen[normalized.SourceTerm] = list.Count;
                    list.Add(normalized);
                }
            }

            return list;
        }

        private void RaiseChanged(long seriesId)
        {
            try
            {
                GlossaryChanged?.Invoke(this, seriesId);
            }
            catch
            {
                // ignore UI callback errors
            }
        }

        public void Dispose()
        {
            _db?.Dispose();
        }
    }
}
