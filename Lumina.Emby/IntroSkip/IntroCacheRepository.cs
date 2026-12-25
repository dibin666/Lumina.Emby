using System;
using System.IO;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Common;

namespace Lumina.Emby.IntroSkip
{
    public sealed class CachedFingerprint
    {
        public uint[] Samples { get; set; } = Array.Empty<uint>();
        public double StartSeconds { get; set; }
        public double DurationSeconds { get; set; }
    }

    public sealed class AnalyzedEpisodeRecord
    {
        public long ItemId { get; set; }
        public long MtimeTicks { get; set; }
        public long FileSize { get; set; }
        public bool HasIntro { get; set; }
        public bool HasOutro { get; set; }
        public string Source { get; set; } = string.Empty;
    }

    public sealed class IntroCacheRepository : IDisposable
    {
        private readonly EmbySqliteDb _db;
        private readonly ILogger _logger;

        public IntroCacheRepository(string dataFolderPath, ILogger logger)
        {
            _logger = logger;
            _db = new EmbySqliteDb(Path.Combine(dataFolderPath, "intro_cache.db"));
            InitializeSchema();
        }

        private void InitializeSchema()
        {
            _db.Execute(@"
                CREATE TABLE IF NOT EXISTS fp_cache (
                    item_id INTEGER NOT NULL,
                    window_kind TEXT NOT NULL,
                    start_sec REAL NOT NULL,
                    duration_sec REAL NOT NULL,
                    mtime_ticks INTEGER NOT NULL,
                    file_size INTEGER NOT NULL,
                    fp_base64 TEXT NOT NULL,
                    updated_at INTEGER NOT NULL,
                    PRIMARY KEY (item_id, window_kind)
                );
            ");

            _db.Execute(@"
                CREATE TABLE IF NOT EXISTS analyzed_episodes (
                    item_id INTEGER PRIMARY KEY,
                    mtime_ticks INTEGER NOT NULL,
                    file_size INTEGER NOT NULL,
                    has_intro INTEGER NOT NULL DEFAULT 0,
                    has_outro INTEGER NOT NULL DEFAULT 0,
                    source TEXT DEFAULT '',
                    updated_at INTEGER NOT NULL
                );
            ");
        }

        public bool TryGetFingerprint(
            long itemId,
            string windowKind,
            double expectedStartSec,
            double expectedDurationSec,
            long mtimeTicks,
            long fileSize,
            out CachedFingerprint cached)
        {
            cached = null;
            try
            {
                var rows = _db.Query(
                    @"SELECT start_sec, duration_sec, mtime_ticks, file_size, fp_base64
                      FROM fp_cache
                      WHERE item_id = ? AND window_kind = ?;",
                    r => (
                        Start: r.GetDouble(0),
                        Dur: r.GetDouble(1),
                        Mtime: r.GetInt64(2),
                        Size: r.GetInt64(3),
                        B64: r.GetString(4)),
                    itemId,
                    windowKind);

                if (rows.Count == 0)
                {
                    return false;
                }

                var row = rows[0];
                if (row.Mtime != mtimeTicks ||
                    row.Size != fileSize ||
                    Math.Abs(row.Start - expectedStartSec) > 1.5 ||
                    Math.Abs(row.Dur - expectedDurationSec) > 2.0 ||
                    string.IsNullOrEmpty(row.B64))
                {
                    return false;
                }

                var bytes = Convert.FromBase64String(row.B64);
                if (bytes.Length < 4 || bytes.Length % 4 != 0)
                {
                    return false;
                }

                var samples = new uint[bytes.Length / 4];
                Buffer.BlockCopy(bytes, 0, samples, 0, bytes.Length);
                cached = new CachedFingerprint
                {
                    Samples = samples,
                    StartSeconds = row.Start,
                    DurationSeconds = row.Dur
                };
                return true;
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] Failed reading fp_cache for item {itemId}: {ex.Message}");
                return false;
            }
        }

        public void SaveFingerprint(
            long itemId,
            string windowKind,
            double startSec,
            double durationSec,
            long mtimeTicks,
            long fileSize,
            uint[] samples)
        {
            if (samples == null || samples.Length == 0)
            {
                return;
            }

            try
            {
                var bytes = new byte[samples.Length * 4];
                Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
                var b64 = Convert.ToBase64String(bytes);
                var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

                _db.Execute(
                    @"INSERT OR REPLACE INTO fp_cache (item_id, window_kind, start_sec, duration_sec, mtime_ticks, file_size, fp_base64, updated_at)
                      VALUES (?, ?, ?, ?, ?, ?, ?, ?);",
                    itemId,
                    windowKind,
                    startSec,
                    durationSec,
                    mtimeTicks,
                    fileSize,
                    b64,
                    now);
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] Failed saving fp_cache for item {itemId}: {ex.Message}");
            }
        }

        public void MarkEpisodeAnalyzed(long itemId, long mtimeTicks, long fileSize, bool hasIntro, bool hasOutro, string source)
        {
            try
            {
                var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                _db.Execute(
                    @"INSERT OR REPLACE INTO analyzed_episodes (item_id, mtime_ticks, file_size, has_intro, has_outro, source, updated_at)
                      VALUES (?, ?, ?, ?, ?, COALESCE(?, ''), ?);",
                    itemId,
                    mtimeTicks,
                    fileSize,
                    hasIntro ? 1 : 0,
                    hasOutro ? 1 : 0,
                    source ?? string.Empty,
                    now);
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] Failed marking episode {itemId} analyzed: {ex.Message}");
            }
        }

        public bool IsEpisodeAnalyzed(long itemId, long mtimeTicks, long fileSize)
        {
            try
            {
                var rows = _db.Query(
                    "SELECT mtime_ticks, file_size FROM analyzed_episodes WHERE item_id = ?;",
                    r => (Mtime: r.GetInt64(0), Size: r.GetInt64(1)),
                    itemId);
                return rows.Count > 0 && rows[0].Mtime == mtimeTicks && rows[0].Size == fileSize;
            }
            catch
            {
                return false;
            }
        }

        public (bool Exists, string Source) GetEpisodeAnalyzedInfo(long itemId)
        {
            try
            {
                var rows = _db.Query(
                    "SELECT source FROM analyzed_episodes WHERE item_id = ?;",
                    r => r.GetString(0),
                    itemId);
                if (rows.Count > 0)
                {
                    return (true, rows[0] ?? string.Empty);
                }
            }
            catch
            {
                // ignore
            }

            return (false, string.Empty);
        }

        public void DeleteEpisodeRecord(long itemId, bool deleteFingerprints = true)
        {
            if (itemId <= 0)
            {
                return;
            }

            try
            {
                _db.Execute("DELETE FROM analyzed_episodes WHERE item_id = ?;", itemId);
                if (deleteFingerprints)
                {
                    _db.Execute("DELETE FROM fp_cache WHERE item_id = ?;", itemId);
                }
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] Failed deleting intro cache for episode {itemId}: {ex.Message}");
            }
        }

        public System.Collections.Generic.HashSet<long> GetAllAnalyzedEpisodeIds()
        {
            var set = new System.Collections.Generic.HashSet<long>();
            try
            {
                var ids = _db.Query("SELECT item_id FROM analyzed_episodes;", r => r.GetInt64(0));
                foreach (var id in ids)
                {
                    set.Add(id);
                }
            }
            catch
            {
                // ignore
            }

            return set;
        }

        public System.Collections.Generic.Dictionary<long, AnalyzedEpisodeRecord> GetAllAnalyzedEpisodes()
        {
            var map = new System.Collections.Generic.Dictionary<long, AnalyzedEpisodeRecord>();
            try
            {
                var rows = _db.Query(
                    "SELECT item_id, mtime_ticks, file_size, has_intro, has_outro, source FROM analyzed_episodes;",
                    r => new AnalyzedEpisodeRecord
                    {
                        ItemId = r.GetInt64(0),
                        MtimeTicks = r.GetInt64(1),
                        FileSize = r.GetInt64(2),
                        HasIntro = r.GetInt32(3) != 0,
                        HasOutro = r.GetInt32(4) != 0,
                        Source = r.GetString(5) ?? string.Empty
                    });
                foreach (var row in rows)
                {
                    map[row.ItemId] = row;
                }
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] Failed reading analyzed_episodes snapshot: {ex.Message}");
            }

            return map;
        }

        public void ClearAll()
        {
            _db.Execute("DELETE FROM fp_cache;");
            _db.Execute("DELETE FROM analyzed_episodes;");
        }

        public int GetCachedCount()
        {
            return _db.QueryScalar("SELECT COUNT(*) FROM fp_cache;", 0);
        }

        public void Dispose()
        {
            _db.Dispose();
        }
    }
}
