using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.Subtitle
{
    /// <summary>
    /// Exa Search API client with SQLite + in-memory per-series caching for subtitle translation context
    /// (character names, official localized terminology, and show synopsis).
    /// </summary>
    public sealed class ExaSearchClient : IDisposable
    {
        private const int MaxFormattedContextChars = 3200;
        private static readonly long CacheTtlMs = (long)TimeSpan.FromDays(30).TotalMilliseconds;

        private readonly HttpClient _httpClient;
        private readonly EmbySqliteDb _db;
        private readonly ILogger _logger;
        private readonly ConcurrentDictionary<string, string> _memoryCache = new(StringComparer.Ordinal);
        private volatile bool _disposed;

        public ExaSearchClient(string dataFolder, ILogger logger)
        {
            _logger = logger;
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(30)
            };

            try
            {
                if (!string.IsNullOrWhiteSpace(dataFolder))
                {
                    var dbPath = Path.Combine(dataFolder, "subtitle_exa_cache.db");
                    _db = new EmbySqliteDb(dbPath);
                    InitializeSchema();
                }
            }
            catch (Exception ex)
            {
                _logger?.ErrorException("[Lumina.Emby] Failed to initialize subtitle_exa_cache.db; falling back to in-memory cache.", ex);
                _db = null;
            }
        }

        private void InitializeSchema()
        {
            _db?.Execute(@"
CREATE TABLE IF NOT EXISTS exa_series_cache (
    cache_key TEXT PRIMARY KEY,
    series_name TEXT NOT NULL DEFAULT '',
    target_language TEXT NOT NULL DEFAULT '',
    context_text TEXT NOT NULL DEFAULT '',
    updated_at INTEGER NOT NULL
);");
        }

        public async Task<string> SearchContextAsync(
            PluginConfiguration cfg,
            string seriesName,
            string originalTitle,
            int? year,
            string episodeTitle,
            CancellationToken ct)
        {
            if (_disposed || cfg == null || !cfg.EnableExaSearch)
            {
                return string.Empty;
            }

            if (string.IsNullOrWhiteSpace(cfg.ExaApiKey))
            {
                return string.Empty;
            }

            var primaryTitle = !string.IsNullOrWhiteSpace(seriesName) ? seriesName.Trim() : originalTitle?.Trim();
            if (string.IsNullOrWhiteSpace(primaryTitle))
            {
                return string.Empty;
            }

            var targetLang = string.IsNullOrWhiteSpace(cfg.SubtitleTargetLanguage) ? "zh-CN" : cfg.SubtitleTargetLanguage.Trim();
            var cacheKey = BuildCacheKey(primaryTitle, originalTitle, year, targetLang);

            if (_memoryCache.TryGetValue(cacheKey, out var memCached))
            {
                return memCached;
            }

            var dbCached = TryReadSqliteCache(cacheKey);
            if (dbCached != null)
            {
                _memoryCache[cacheKey] = dbCached;
                return dbCached;
            }

            try
            {
                var query = BuildSearchQuery(primaryTitle, originalTitle, year, targetLang);
                var numResults = Math.Clamp(cfg.ExaMaxResults, 1, 10);

                var (ok, context, error) = await ExecuteSearchAsync(cfg, query, numResults, ct).ConfigureAwait(false);
                if (!ok)
                {
                    _logger?.Warn($"[Lumina.Emby] Exa search failed for '{primaryTitle}': {error}");
                    return string.Empty;
                }

                // Cache even empty results in memory for this run if search succeeded with 0 hits;
                // persist non-empty results in SQLite so subsequent episodes reuse them.
                _memoryCache[cacheKey] = context;
                if (!string.IsNullOrWhiteSpace(context))
                {
                    WriteSqliteCache(cacheKey, primaryTitle, targetLang, context);
                }

                return context;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] Exa search exception for '{primaryTitle}': {ex.Message}");
                return string.Empty;
            }
        }

        public async Task<(bool Ok, string Message)> TestConnectionAsync(PluginConfiguration cfg, CancellationToken ct)
        {
            if (cfg == null)
            {
                return (false, "配置为空");
            }

            if (string.IsNullOrWhiteSpace(cfg.ExaApiBaseUrl))
            {
                return (false, "请填写 Exa API 地址");
            }

            if (string.IsNullOrWhiteSpace(cfg.ExaApiKey))
            {
                return (false, "请填写 Exa API Key");
            }

            var sw = Stopwatch.StartNew();
            try
            {
                var (ok, context, error) = await ExecuteSearchAsync(
                    cfg,
                    "Spirited Away Studio Ghibli characters official Chinese names",
                    1,
                    ct).ConfigureAwait(false);

                sw.Stop();
                if (!ok)
                {
                    return (false, $"连接失败（{sw.ElapsedMilliseconds}ms）：{error}");
                }

                var preview = string.IsNullOrWhiteSpace(context)
                    ? "接口响应正常（0 条摘要）"
                    : $"返回 {context.Length} 字符参考摘要";
                return (true, $"Exa 接口连接成功（{sw.ElapsedMilliseconds}ms），{preview}");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return (false, "测试已取消");
            }
            catch (Exception ex)
            {
                sw.Stop();
                return (false, $"请求异常（{sw.ElapsedMilliseconds}ms）：{ex.Message}");
            }
        }

        private async Task<(bool Ok, string Context, string Error)> ExecuteSearchAsync(
            PluginConfiguration cfg,
            string query,
            int numResults,
            CancellationToken ct)
        {
            var baseUrl = string.IsNullOrWhiteSpace(cfg.ExaApiBaseUrl)
                ? "https://api.exa.ai"
                : cfg.ExaApiBaseUrl.Trim().TrimEnd('/');

            var endpoint = baseUrl.EndsWith("/search", StringComparison.OrdinalIgnoreCase)
                ? baseUrl
                : baseUrl + "/search";

            var payload = new
            {
                query,
                numResults,
                contents = new
                {
                    highlights = new
                    {
                        maxCharacters = 1500
                    }
                }
            };

            var jsonBody = JsonSerializer.Serialize(payload);
            using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
            req.Headers.TryAddWithoutValidation("x-api-key", cfg.ExaApiKey.Trim());
            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

            using var resp = await _httpClient.SendAsync(req, ct).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                var snippet = Truncate(body, 280);
                return (false, string.Empty, $"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}: {snippet}");
            }

            var formatted = FormatExaResponse(body);
            return (true, formatted, string.Empty);
        }

        private static string FormatExaResponse(string responseJson)
        {
            if (string.IsNullOrWhiteSpace(responseJson))
            {
                return string.Empty;
            }

            try
            {
                using var doc = JsonDocument.Parse(responseJson);
                if (!doc.RootElement.TryGetProperty("results", out var resultsEl) ||
                    resultsEl.ValueKind != JsonValueKind.Array)
                {
                    return string.Empty;
                }

                var sb = new StringBuilder();
                var idx = 0;

                foreach (var item in resultsEl.EnumerateArray())
                {
                    if (sb.Length >= MaxFormattedContextChars)
                    {
                        break;
                    }

                    var title = item.TryGetProperty("title", out var tEl) && tEl.ValueKind == JsonValueKind.String
                        ? tEl.GetString()?.Trim()
                        : string.Empty;

                    var snippets = new List<string>();
                    if (item.TryGetProperty("highlights", out var hlEl) && hlEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var hl in hlEl.EnumerateArray())
                        {
                            if (hl.ValueKind == JsonValueKind.String)
                            {
                                var s = CollapseWhitespace(hl.GetString());
                                if (!string.IsNullOrWhiteSpace(s))
                                {
                                    snippets.Add(s);
                                }
                            }
                        }
                    }

                    if (snippets.Count == 0 &&
                        item.TryGetProperty("text", out var textEl) &&
                        textEl.ValueKind == JsonValueKind.String)
                    {
                        var s = CollapseWhitespace(textEl.GetString());
                        if (!string.IsNullOrWhiteSpace(s))
                        {
                            snippets.Add(Truncate(s, 900));
                        }
                    }

                    if (snippets.Count == 0 && string.IsNullOrWhiteSpace(title))
                    {
                        continue;
                    }

                    idx++;
                    if (sb.Length > 0)
                    {
                        sb.AppendLine();
                    }

                    if (!string.IsNullOrWhiteSpace(title))
                    {
                        sb.Append('[').Append(idx).Append("] ").AppendLine(title);
                    }
                    else
                    {
                        sb.Append('[').Append(idx).AppendLine("]");
                    }

                    foreach (var s in snippets)
                    {
                        if (sb.Length >= MaxFormattedContextChars)
                        {
                            break;
                        }

                        var remaining = MaxFormattedContextChars - sb.Length;
                        sb.AppendLine(s.Length > remaining ? s.Substring(0, remaining) : s);
                    }
                }

                return sb.ToString().Trim();
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string BuildSearchQuery(string seriesName, string originalTitle, int? year, string targetLang)
        {
            var sb = new StringBuilder();
            sb.Append('"').Append(seriesName).Append('"');

            if (!string.IsNullOrWhiteSpace(originalTitle) &&
                !string.Equals(originalTitle.Trim(), seriesName, StringComparison.OrdinalIgnoreCase))
            {
                sb.Append(' ').Append('"').Append(originalTitle.Trim()).Append('"');
            }

            if (year.HasValue && year.Value > 1900 && year.Value < 2100)
            {
                sb.Append(' ').Append(year.Value);
            }

            var langDisplay = SubtitleFormatHelper.GetTargetLanguageDisplayName(targetLang);
            if (targetLang.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            {
                sb.Append(" 角色 人物 译名 术语 设定 简介 ").Append(langDisplay);
            }
            else
            {
                sb.Append(" characters cast terminology synopsis ").Append(langDisplay);
            }

            return sb.ToString();
        }

        private static string BuildCacheKey(string seriesName, string originalTitle, int? year, string targetLang)
        {
            var s = (seriesName ?? string.Empty).Trim().ToLowerInvariant();
            var o = (originalTitle ?? string.Empty).Trim().ToLowerInvariant();
            var y = year?.ToString() ?? string.Empty;
            var l = (targetLang ?? string.Empty).Trim().ToLowerInvariant();
            return $"{s}|{o}|{y}|{l}";
        }

        private string TryReadSqliteCache(string cacheKey)
        {
            if (_db == null)
            {
                return null;
            }

            try
            {
                var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var rows = _db.Query(
                    "SELECT context_text, updated_at FROM exa_series_cache WHERE cache_key = ? LIMIT 1;",
                    r => (Text: r.GetString(0), UpdatedAt: r.GetInt64(1)),
                    cacheKey);

                if (rows.Count == 0)
                {
                    return null;
                }

                if (nowMs - rows[0].UpdatedAt > CacheTtlMs)
                {
                    return null;
                }

                return rows[0].Text;
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] Failed reading Exa SQLite cache: {ex.Message}");
                return null;
            }
        }

        private void WriteSqliteCache(string cacheKey, string seriesName, string targetLang, string contextText)
        {
            if (_db == null)
            {
                return;
            }

            try
            {
                var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                _db.Execute(
                    @"INSERT OR REPLACE INTO exa_series_cache (cache_key, series_name, target_language, context_text, updated_at)
                      VALUES (?, ?, ?, ?, ?);",
                    cacheKey,
                    seriesName ?? string.Empty,
                    targetLang ?? string.Empty,
                    contextText ?? string.Empty,
                    nowMs);
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] Failed writing Exa SQLite cache: {ex.Message}");
            }
        }

        private static string CollapseWhitespace(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(input.Length);
            var prevSpace = false;
            foreach (var ch in input.Trim())
            {
                if (char.IsWhiteSpace(ch))
                {
                    if (!prevSpace)
                    {
                        sb.Append(' ');
                        prevSpace = true;
                    }
                }
                else
                {
                    sb.Append(ch);
                    prevSpace = false;
                }
            }

            return sb.ToString();
        }

        private static string Truncate(string value, int maxLen)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLen)
            {
                return value ?? string.Empty;
            }

            return value.Substring(0, maxLen) + "...";
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _httpClient?.Dispose();
            _db?.Dispose();
        }
    }
}
