using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.Subtitle
{
    public sealed class SubtitleTranslationItem
    {
        public int Id { get; set; }
        public string Text { get; set; } = string.Empty;
    }

    /// <summary>
    /// Multi-protocol LLM subtitle translation client supporting OpenAI Chat Completions,
    /// OpenAI Responses, Anthropic Messages, and Google Gemini generateContent with
    /// reasoning/thinking effort controls, rolling context windows, retries, and resilient JSON parsing.
    /// </summary>
    public sealed class LlmTranslationClient : IDisposable
    {
        private const int MaxRetries = 3;

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private static readonly Regex VersionPathSegmentRegex = new(
            @"/v\d+(?:beta\d*|alpha\d*)?$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex CodeFenceRegex = new(
            @"```(?:json)?\s*([\s\S]*?)```",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex FallbackItemRegex = new(
            @"""(?:id|index)""\s*:\s*""?(\d+)""?\s*,\s*""(?:text|translation|translated)""\s*:\s*""((?:[^""\\]|\\.)*)""",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly HttpClient _httpClient;
        private readonly ILogger _logger;
        private volatile bool _disposed;

        public LlmTranslationClient(ILogger logger, HttpMessageHandler httpHandler = null)
        {
            _logger = logger;
            _httpClient = httpHandler != null
                ? new HttpClient(httpHandler, disposeHandler: false)
                {
                    Timeout = Timeout.InfiniteTimeSpan
                }
                : new HttpClient
                {
                    Timeout = Timeout.InfiniteTimeSpan
                };
        }

        public async Task<Dictionary<int, string>> TranslateBatchAsync(
            PluginConfiguration cfg,
            IReadOnlyList<SubtitleTranslationItem> batch,
            IReadOnlyList<string> prevContext,
            IReadOnlyList<string> nextContext,
            string targetLanguage,
            string seriesName,
            string episodeTitle,
            string exaContext,
            CancellationToken ct)
        {
            var detailed = await TranslateBatchDetailedAsync(
                cfg,
                batch,
                prevContext,
                nextContext,
                targetLanguage,
                seriesName,
                episodeTitle,
                exaContext,
                glossaryContext: null,
                ct).ConfigureAwait(false);
            return detailed.Translations;
        }

        public async Task<LlmBatchTranslationResult> TranslateBatchDetailedAsync(
            PluginConfiguration cfg,
            IReadOnlyList<SubtitleTranslationItem> batch,
            IReadOnlyList<string> prevContext,
            IReadOnlyList<string> nextContext,
            string targetLanguage,
            string seriesName,
            string episodeTitle,
            string exaContext,
            string glossaryContext,
            CancellationToken ct)
        {
            if (cfg == null)
            {
                throw new ArgumentNullException(nameof(cfg));
            }

            if (batch == null || batch.Count == 0)
            {
                return new LlmBatchTranslationResult();
            }

            var effectiveLang = string.IsNullOrWhiteSpace(targetLanguage)
                ? (string.IsNullOrWhiteSpace(cfg.SubtitleTargetLanguage) ? "zh-CN" : cfg.SubtitleTargetLanguage)
                : targetLanguage;

            var langDisplay = SubtitleFormatHelper.GetTargetLanguageDisplayName(effectiveLang);
            var systemPrompt = RenderSystemPrompt(cfg, langDisplay, seriesName, episodeTitle, exaContext, glossaryContext);
            var userPrompt = BuildBatchUserPrompt(batch, prevContext, nextContext, langDisplay, seriesName, episodeTitle);

            var sw = Stopwatch.StartNew();
            var (rawResponse, usage) = await SendWithRetryDetailedAsync(cfg, systemPrompt, userPrompt, ct).ConfigureAwait(false);
            sw.Stop();
            usage.ElapsedMs = sw.ElapsedMilliseconds;

            var expectedIds = new HashSet<int>(batch.Select(b => b.Id));
            var parsed = ParseTranslationsJson(rawResponse, expectedIds);

            if (parsed.Count == 0)
            {
                throw new InvalidOperationException($"模型返回内容无法解析为有效翻译 JSON：{Truncate(rawResponse, 300)}");
            }

            return new LlmBatchTranslationResult
            {
                Translations = parsed,
                Usage = usage
            };
        }

        /// <summary>
        /// Extracts series-specific recurring character names, places, organizations, and signature terms
        /// from a sample of subtitle lines (original + optional translated pairs).
        /// </summary>
        public async Task<(List<GlossaryEntry> Entries, LlmUsageStats Usage)> ExtractGlossaryTermsAsync(
            PluginConfiguration cfg,
            IReadOnlyList<(string Original, string Translated)> samplePairs,
            string targetLanguage,
            string seriesName,
            CancellationToken ct)
        {
            if (cfg == null)
            {
                throw new ArgumentNullException(nameof(cfg));
            }

            if (samplePairs == null || samplePairs.Count == 0)
            {
                return (new List<GlossaryEntry>(), new LlmUsageStats());
            }

            var effectiveLang = string.IsNullOrWhiteSpace(targetLanguage)
                ? (string.IsNullOrWhiteSpace(cfg.SubtitleTargetLanguage) ? "zh-CN" : cfg.SubtitleTargetLanguage)
                : targetLanguage;
            var langDisplay = SubtitleFormatHelper.GetTargetLanguageDisplayName(effectiveLang);

            var systemPrompt =
                $"你是一位影视术语整理专家。请从给定剧集字幕样本中提取最重要的专有名词对照表（角色人名、昵称、地名、组织、招式/技能名等），译名目标语言为{langDisplay}。\n" +
                "要求：\n" +
                "1. 只保留具有跨集复用价值的专有名词（最多 25 条），不要提取普通词汇或常见寒暄。\n" +
                "2. 如果样本里已有译文，请优先提取样本中一致使用的译名；若仅有原文，请给出最符合该剧通行译法的译名。\n" +
                "3. 严格返回 JSON 对象：{\"terms\": [{\"source\": \"原文\", \"target\": \"译文\", \"note\": \"简短说明(可选)\"}]}，不要输出其他文本或代码块。";

            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(seriesName))
            {
                sb.AppendLine($"剧集名称：{seriesName}");
            }

            sb.AppendLine("【字幕样本】");
            foreach (var (orig, trans) in samplePairs.Take(80))
            {
                if (string.IsNullOrWhiteSpace(orig)) continue;
                var o = orig.Replace("\r", " ").Replace("\n", " ").Trim();
                if (!string.IsNullOrWhiteSpace(trans))
                {
                    var t = trans.Replace("\r", " ").Replace("\n", " ").Trim();
                    sb.Append("- ").Append(o).Append(" || ").AppendLine(t);
                }
                else
                {
                    sb.Append("- ").AppendLine(o);
                }
            }

            var sw = Stopwatch.StartNew();
            var (rawResponse, usage) = await SendWithRetryDetailedAsync(cfg, systemPrompt, sb.ToString(), ct).ConfigureAwait(false);
            sw.Stop();
            usage.ElapsedMs = sw.ElapsedMilliseconds;

            var entries = ParseGlossaryJson(rawResponse);
            return (entries, usage);
        }

        public async Task<(bool Ok, string Message)> TestConnectionAsync(PluginConfiguration cfg, CancellationToken ct)
        {
            if (cfg == null)
            {
                return (false, "配置为空");
            }

            if (string.IsNullOrWhiteSpace(cfg.SubtitleApiBaseUrl))
            {
                return (false, "请填写翻译 API 地址 (Base URL)");
            }

            if (string.IsNullOrWhiteSpace(cfg.SubtitleModelName))
            {
                return (false, "请填写模型名称 (Model)");
            }

            var sw = Stopwatch.StartNew();
            try
            {
                var targetLang = string.IsNullOrWhiteSpace(cfg.SubtitleTargetLanguage) ? "zh-CN" : cfg.SubtitleTargetLanguage;
                var testBatch = new List<SubtitleTranslationItem>
                {
                    new() { Id = 0, Text = "Hello, world! ⟪T0⟫Nice to meet you." }
                };

                var result = await TranslateBatchAsync(
                    cfg,
                    testBatch,
                    Array.Empty<string>(),
                    Array.Empty<string>(),
                    targetLang,
                    "ConnectionTest",
                    "S01E01",
                    string.Empty,
                    ct).ConfigureAwait(false);

                sw.Stop();
                if (result.TryGetValue(0, out var translated) && !string.IsNullOrWhiteSpace(translated))
                {
                    return (true, $"连接成功（{cfg.SubtitleApiProvider} / {cfg.SubtitleModelName}，{sw.ElapsedMilliseconds}ms），示例译文：{Truncate(translated, 80)}");
                }

                return (false, $"接口已响应（{sw.ElapsedMilliseconds}ms），但未返回预期翻译条目");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return (false, "测试已取消");
            }
            catch (Exception ex)
            {
                sw.Stop();
                return (false, $"连接失败（{sw.ElapsedMilliseconds}ms）：{ex.Message}");
            }
        }

        private async Task<(string Text, LlmUsageStats Usage)> SendWithRetryDetailedAsync(
            PluginConfiguration cfg,
            string systemPrompt,
            string userPrompt,
            CancellationToken ct)
        {
            var timeoutSeconds = Math.Clamp(cfg.SubtitleTimeoutSeconds, 15, 600);
            Exception lastException = null;

            for (var attempt = 0; attempt <= MaxRetries; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

                try
                {
                    using var request = BuildHttpRequest(cfg, systemPrompt, userPrompt);
                    using var response = await _httpClient.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
                    var body = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);

                    if (response.IsSuccessStatusCode)
                    {
                        var text = ExtractModelText(cfg.SubtitleApiProvider, body);
                        if (string.IsNullOrWhiteSpace(text))
                        {
                            throw new InvalidOperationException($"模型返回空内容：{Truncate(body, 280)}");
                        }

                        var usage = ExtractUsageStats(cfg.SubtitleApiProvider, body, systemPrompt, userPrompt, text);
                        return (text, usage);
                    }

                    var statusCode = (int)response.StatusCode;
                    var isRetryable = statusCode == 429 || statusCode == 408 || (statusCode >= 500 && statusCode <= 599);
                    var errorMsg = $"HTTP {statusCode} {response.ReasonPhrase}: {ExtractApiErrorSnippet(body)}";

                    if (!isRetryable || attempt == MaxRetries)
                    {
                        throw new HttpRequestException(errorMsg, null, response.StatusCode);
                    }

                    var delay = ComputeRetryDelay(attempt, response);
                    _logger?.Warn($"[Lumina.Emby] LLM API returned {statusCode} (attempt {attempt + 1}/{MaxRetries + 1}), retrying in {delay.TotalSeconds:F1}s...");
                    await Task.Delay(delay, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
                {
                    lastException = new TimeoutException($"请求超时（超过 {timeoutSeconds}s）", ex);
                    if (attempt == MaxRetries)
                    {
                        throw lastException;
                    }

                    var delay = TimeSpan.FromSeconds(Math.Min(15, Math.Pow(2, attempt + 1)));
                    _logger?.Warn($"[Lumina.Emby] LLM API request timed out (attempt {attempt + 1}/{MaxRetries + 1}), retrying in {delay.TotalSeconds:F1}s...");
                    await Task.Delay(delay, ct).ConfigureAwait(false);
                }
                catch (HttpRequestException ex) when (attempt < MaxRetries && IsRetryableHttpException(ex))
                {
                    lastException = ex;
                    var delay = TimeSpan.FromSeconds(Math.Min(15, Math.Pow(2, attempt + 1)));
                    _logger?.Warn($"[Lumina.Emby] LLM API network error (attempt {attempt + 1}/{MaxRetries + 1}): {ex.Message}; retrying in {delay.TotalSeconds:F1}s...");
                    await Task.Delay(delay, ct).ConfigureAwait(false);
                }
            }

            throw lastException ?? new InvalidOperationException("LLM 请求失败");
        }

        private static bool IsRetryableHttpException(HttpRequestException ex)
        {
            if (!ex.StatusCode.HasValue)
            {
                return true; // Network/socket/DNS error
            }

            var code = (int)ex.StatusCode.Value;
            return code == 429 || code == 408 || (code >= 500 && code <= 599);
        }

        private static TimeSpan ComputeRetryDelay(int attempt, HttpResponseMessage response)
        {
            if (response?.Headers?.RetryAfter != null)
            {
                if (response.Headers.RetryAfter.Delta.HasValue)
                {
                    var d = response.Headers.RetryAfter.Delta.Value;
                    if (d > TimeSpan.Zero && d <= TimeSpan.FromSeconds(30))
                    {
                        return d;
                    }
                }
                else if (response.Headers.RetryAfter.Date.HasValue)
                {
                    var d = response.Headers.RetryAfter.Date.Value - DateTimeOffset.UtcNow;
                    if (d > TimeSpan.Zero && d <= TimeSpan.FromSeconds(30))
                    {
                        return d;
                    }
                }
            }

            var seconds = Math.Min(20, Math.Pow(2, attempt + 1));
            return TimeSpan.FromSeconds(seconds);
        }

        private static HttpRequestMessage BuildHttpRequest(
            PluginConfiguration cfg,
            string systemPrompt,
            string userPrompt)
        {
            return cfg.SubtitleApiProvider switch
            {
                SubtitleApiProvider.OpenAIChatCompletions => BuildOpenAiChatRequest(cfg, systemPrompt, userPrompt),
                SubtitleApiProvider.OpenAIResponses => BuildOpenAiResponsesRequest(cfg, systemPrompt, userPrompt),
                SubtitleApiProvider.Anthropic => BuildAnthropicRequest(cfg, systemPrompt, userPrompt),
                SubtitleApiProvider.Gemini => BuildGeminiRequest(cfg, systemPrompt, userPrompt),
                _ => BuildOpenAiChatRequest(cfg, systemPrompt, userPrompt)
            };
        }

        private static HttpRequestMessage BuildOpenAiChatRequest(
            PluginConfiguration cfg,
            string systemPrompt,
            string userPrompt)
        {
            var url = ResolveOpenAiEndpoint(cfg.SubtitleApiBaseUrl, "https://api.openai.com/v1", "/chat/completions");
            var body = new Dictionary<string, object>
            {
                ["model"] = cfg.SubtitleModelName.Trim(),
                ["messages"] = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                }
            };

            var effort = MapReasoningEffortName(cfg.SubtitleReasoningEffort);
            if (!string.IsNullOrEmpty(effort))
            {
                body["reasoning_effort"] = effort;
            }

            // Omit temperature when active reasoning effort is enabled or on o1/o3/o4 models
            var includeTemp = (cfg.SubtitleReasoningEffort == ReasoningEffortLevel.Auto ||
                               cfg.SubtitleReasoningEffort == ReasoningEffortLevel.None)
                              && !IsLikelyReasoningOnlyModel(cfg.SubtitleModelName);
            if (includeTemp)
            {
                body["temperature"] = Math.Clamp(cfg.SubtitleTemperature, 0.0, 2.0);
            }

            var req = new HttpRequestMessage(HttpMethod.Post, url);
            if (!string.IsNullOrWhiteSpace(cfg.SubtitleApiKey))
            {
                req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + cfg.SubtitleApiKey.Trim());
            }

            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            req.Content = new StringContent(JsonSerializer.Serialize(body, SerializerOptions), Encoding.UTF8, "application/json");
            return req;
        }

        private static HttpRequestMessage BuildOpenAiResponsesRequest(
            PluginConfiguration cfg,
            string systemPrompt,
            string userPrompt)
        {
            var url = ResolveOpenAiEndpoint(cfg.SubtitleApiBaseUrl, "https://api.openai.com/v1", "/responses");
            var body = new Dictionary<string, object>
            {
                ["model"] = cfg.SubtitleModelName.Trim(),
                ["instructions"] = systemPrompt,
                ["input"] = userPrompt
            };

            var effort = MapReasoningEffortName(cfg.SubtitleReasoningEffort);
            if (!string.IsNullOrEmpty(effort))
            {
                body["reasoning"] = new Dictionary<string, object>
                {
                    ["effort"] = effort
                };
            }

            var includeTemp = (cfg.SubtitleReasoningEffort == ReasoningEffortLevel.Auto ||
                               cfg.SubtitleReasoningEffort == ReasoningEffortLevel.None)
                              && !IsLikelyReasoningOnlyModel(cfg.SubtitleModelName);
            if (includeTemp)
            {
                body["temperature"] = Math.Clamp(cfg.SubtitleTemperature, 0.0, 2.0);
            }

            var req = new HttpRequestMessage(HttpMethod.Post, url);
            if (!string.IsNullOrWhiteSpace(cfg.SubtitleApiKey))
            {
                req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + cfg.SubtitleApiKey.Trim());
            }

            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            req.Content = new StringContent(JsonSerializer.Serialize(body, SerializerOptions), Encoding.UTF8, "application/json");
            return req;
        }

        private static HttpRequestMessage BuildAnthropicRequest(
            PluginConfiguration cfg,
            string systemPrompt,
            string userPrompt)
        {
            var url = ResolveOpenAiEndpoint(cfg.SubtitleApiBaseUrl, "https://api.anthropic.com", "/messages");

            var thinkingEnabled = cfg.SubtitleReasoningEffort != ReasoningEffortLevel.None &&
                                  (cfg.SubtitleReasoningEffort is ReasoningEffortLevel.Minimal
                                      or ReasoningEffortLevel.Low
                                      or ReasoningEffortLevel.Medium
                                      or ReasoningEffortLevel.High
                                      or ReasoningEffortLevel.XHigh
                                   || cfg.SubtitleThinkingBudgetTokens > 0);

            var budget = 0;
            if (thinkingEnabled)
            {
                budget = cfg.SubtitleThinkingBudgetTokens > 0
                    ? Math.Max(1024, cfg.SubtitleThinkingBudgetTokens)
                    : MapAnthropicThinkingBudget(cfg.SubtitleReasoningEffort);
            }

            var maxTokens = thinkingEnabled ? Math.Max(8192, budget + 4096) : 8192;

            var body = new Dictionary<string, object>
            {
                ["model"] = cfg.SubtitleModelName.Trim(),
                ["max_tokens"] = maxTokens,
                ["system"] = systemPrompt,
                ["messages"] = new object[]
                {
                    new { role = "user", content = userPrompt }
                }
            };

            if (thinkingEnabled)
            {
                body["thinking"] = new Dictionary<string, object>
                {
                    ["type"] = "enabled",
                    ["budget_tokens"] = budget
                };
                // Anthropic API rule: temperature MUST be omitted when extended thinking is enabled
            }
            else
            {
                body["temperature"] = Math.Clamp(cfg.SubtitleTemperature, 0.0, 1.0);
            }

            var req = new HttpRequestMessage(HttpMethod.Post, url);
            if (!string.IsNullOrWhiteSpace(cfg.SubtitleApiKey))
            {
                req.Headers.TryAddWithoutValidation("x-api-key", cfg.SubtitleApiKey.Trim());
            }

            req.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            req.Content = new StringContent(JsonSerializer.Serialize(body, SerializerOptions), Encoding.UTF8, "application/json");
            return req;
        }

        private static HttpRequestMessage BuildGeminiRequest(
            PluginConfiguration cfg,
            string systemPrompt,
            string userPrompt)
        {
            var url = ResolveGeminiEndpoint(cfg.SubtitleApiBaseUrl, cfg.SubtitleModelName, cfg.SubtitleApiKey);

            var generationConfig = new Dictionary<string, object>
            {
                ["temperature"] = Math.Clamp(cfg.SubtitleTemperature, 0.0, 2.0)
            };

            if (cfg.SubtitleReasoningEffort != ReasoningEffortLevel.Auto || cfg.SubtitleThinkingBudgetTokens > 0)
            {
                int thinkingBudget;
                if (cfg.SubtitleReasoningEffort == ReasoningEffortLevel.None)
                {
                    thinkingBudget = 0;
                }
                else if (cfg.SubtitleThinkingBudgetTokens > 0)
                {
                    thinkingBudget = cfg.SubtitleThinkingBudgetTokens;
                }
                else
                {
                    thinkingBudget = MapGeminiThinkingBudget(cfg.SubtitleReasoningEffort);
                }

                generationConfig["thinkingConfig"] = new Dictionary<string, object>
                {
                    ["thinkingBudget"] = thinkingBudget
                };
            }

            var body = new Dictionary<string, object>
            {
                ["systemInstruction"] = new
                {
                    parts = new object[]
                    {
                        new { text = systemPrompt }
                    }
                },
                ["contents"] = new object[]
                {
                    new
                    {
                        role = "user",
                        parts = new object[]
                        {
                            new { text = userPrompt }
                        }
                    }
                },
                ["generationConfig"] = generationConfig
            };

            var req = new HttpRequestMessage(HttpMethod.Post, url);
            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            req.Content = new StringContent(JsonSerializer.Serialize(body, SerializerOptions), Encoding.UTF8, "application/json");
            return req;
        }

        private static string ResolveOpenAiEndpoint(string rawBaseUrl, string defaultBase, string suffix)
        {
            var baseUrl = string.IsNullOrWhiteSpace(rawBaseUrl) ? defaultBase : rawBaseUrl.Trim().TrimEnd('/');
            if (baseUrl.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return baseUrl;
            }

            if (VersionPathSegmentRegex.IsMatch(baseUrl))
            {
                return baseUrl + suffix;
            }

            return baseUrl + "/v1" + suffix;
        }

        private static string ResolveGeminiEndpoint(string rawBaseUrl, string modelName, string apiKey)
        {
            var baseUrl = string.IsNullOrWhiteSpace(rawBaseUrl)
                ? "https://generativelanguage.googleapis.com"
                : rawBaseUrl.Trim().TrimEnd('/');

            var model = (modelName ?? string.Empty).Trim();
            if (model.StartsWith("models/", StringComparison.OrdinalIgnoreCase))
            {
                model = model.Substring("models/".Length);
            }

            string url;
            if (baseUrl.Contains(":generateContent", StringComparison.OrdinalIgnoreCase))
            {
                url = baseUrl;
            }
            else if (VersionPathSegmentRegex.IsMatch(baseUrl))
            {
                url = $"{baseUrl}/models/{Uri.EscapeDataString(model)}:generateContent";
            }
            else
            {
                url = $"{baseUrl}/v1beta/models/{Uri.EscapeDataString(model)}:generateContent";
            }

            if (!string.IsNullOrWhiteSpace(apiKey) &&
                !url.Contains("key=", StringComparison.OrdinalIgnoreCase))
            {
                var sep = url.Contains('?') ? "&" : "?";
                url += $"{sep}key={Uri.EscapeDataString(apiKey.Trim())}";
            }

            return url;
        }

        private static string MapReasoningEffortName(ReasoningEffortLevel level)
        {
            return level switch
            {
                ReasoningEffortLevel.None => "none",
                ReasoningEffortLevel.Minimal => "minimal",
                ReasoningEffortLevel.Low => "low",
                ReasoningEffortLevel.Medium => "medium",
                ReasoningEffortLevel.High => "high",
                ReasoningEffortLevel.XHigh => "xhigh",
                _ => null
            };
        }

        private static int MapAnthropicThinkingBudget(ReasoningEffortLevel level)
        {
            return level switch
            {
                ReasoningEffortLevel.Minimal => 1024,
                ReasoningEffortLevel.Low => 2048,
                ReasoningEffortLevel.Medium => 6144,
                ReasoningEffortLevel.High => 12288,
                ReasoningEffortLevel.XHigh => 24576,
                _ => 2048
            };
        }

        private static int MapGeminiThinkingBudget(ReasoningEffortLevel level)
        {
            return level switch
            {
                ReasoningEffortLevel.None => 0,
                ReasoningEffortLevel.Minimal => 512,
                ReasoningEffortLevel.Low => 2048,
                ReasoningEffortLevel.Medium => 6144,
                ReasoningEffortLevel.High => 12288,
                ReasoningEffortLevel.XHigh => 24576,
                _ => 0
            };
        }

        private static bool IsLikelyReasoningOnlyModel(string modelName)
        {
            if (string.IsNullOrWhiteSpace(modelName))
            {
                return false;
            }

            var m = modelName.Trim().ToLowerInvariant();
            return m.StartsWith("o1", StringComparison.Ordinal)
                || m.StartsWith("o3", StringComparison.Ordinal)
                || m.StartsWith("o4", StringComparison.Ordinal);
        }

        private static string ExtractModelText(SubtitleApiProvider provider, string responseJson)
        {
            using var doc = JsonDocument.Parse(responseJson);
            var root = doc.RootElement;

            switch (provider)
            {
                case SubtitleApiProvider.OpenAIChatCompletions:
                    if (root.TryGetProperty("choices", out var choices) &&
                        choices.ValueKind == JsonValueKind.Array &&
                        choices.GetArrayLength() > 0)
                    {
                        var first = choices[0];
                        if (first.TryGetProperty("message", out var msg) &&
                            msg.TryGetProperty("content", out var content))
                        {
                            if (content.ValueKind == JsonValueKind.String)
                            {
                                return content.GetString() ?? string.Empty;
                            }

                            if (content.ValueKind == JsonValueKind.Array)
                            {
                                var sb = new StringBuilder();
                                foreach (var part in content.EnumerateArray())
                                {
                                    if (part.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                                    {
                                        sb.Append(t.GetString());
                                    }
                                }

                                return sb.ToString();
                            }
                        }
                    }

                    return string.Empty;

                case SubtitleApiProvider.OpenAIResponses:
                    if (root.TryGetProperty("output_text", out var outputText) &&
                        outputText.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(outputText.GetString()))
                    {
                        return outputText.GetString();
                    }

                    if (root.TryGetProperty("output", out var outputArr) &&
                        outputArr.ValueKind == JsonValueKind.Array)
                    {
                        var sb = new StringBuilder();
                        foreach (var item in outputArr.EnumerateArray())
                        {
                            if (item.TryGetProperty("content", out var contentArr) &&
                                contentArr.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var c in contentArr.EnumerateArray())
                                {
                                    if (c.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                                    {
                                        sb.Append(t.GetString());
                                    }
                                }
                            }
                        }

                        return sb.ToString();
                    }

                    return string.Empty;

                case SubtitleApiProvider.Anthropic:
                    if (root.TryGetProperty("content", out var anthContent) &&
                        anthContent.ValueKind == JsonValueKind.Array)
                    {
                        var sb = new StringBuilder();
                        foreach (var block in anthContent.EnumerateArray())
                        {
                            var blockType = block.TryGetProperty("type", out var typeEl) && typeEl.ValueKind == JsonValueKind.String
                                ? typeEl.GetString()
                                : string.Empty;

                            if (string.Equals(blockType, "text", StringComparison.OrdinalIgnoreCase) &&
                                block.TryGetProperty("text", out var textEl) &&
                                textEl.ValueKind == JsonValueKind.String)
                            {
                                sb.Append(textEl.GetString());
                            }
                        }

                        return sb.ToString();
                    }

                    return string.Empty;

                case SubtitleApiProvider.Gemini:
                    if (root.TryGetProperty("candidates", out var candidates) &&
                        candidates.ValueKind == JsonValueKind.Array &&
                        candidates.GetArrayLength() > 0)
                    {
                        var cand = candidates[0];
                        if (cand.TryGetProperty("content", out var gemContent) &&
                            gemContent.TryGetProperty("parts", out var parts) &&
                            parts.ValueKind == JsonValueKind.Array)
                        {
                            var sb = new StringBuilder();
                            foreach (var part in parts.EnumerateArray())
                            {
                                if (part.TryGetProperty("thought", out var thoughtEl) &&
                                    thoughtEl.ValueKind == JsonValueKind.True)
                                {
                                    continue;
                                }

                                if (part.TryGetProperty("text", out var textEl) &&
                                    textEl.ValueKind == JsonValueKind.String)
                                {
                                    sb.Append(textEl.GetString());
                                }
                            }

                            return sb.ToString();
                        }
                    }

                    return string.Empty;

                default:
                    return string.Empty;
            }
        }

        public static LlmUsageStats ExtractUsageStats(
            SubtitleApiProvider provider,
            string responseJson,
            string systemPrompt,
            string userPrompt,
            string responseText)
        {
            try
            {
                using var doc = JsonDocument.Parse(responseJson);
                var root = doc.RootElement;
                var prompt = 0;
                var completion = 0;
                var total = 0;
                var found = false;

                if (provider == SubtitleApiProvider.Gemini)
                {
                    if (root.TryGetProperty("usageMetadata", out var um) && um.ValueKind == JsonValueKind.Object)
                    {
                        if (TryReadInt(um, "promptTokenCount", out var p)) { prompt = p; found = true; }
                        if (TryReadInt(um, "candidatesTokenCount", out var c)) { completion = c; found = true; }
                        if (TryReadInt(um, "thoughtsTokenCount", out var th) && th > 0) { completion += th; found = true; }
                        if (TryReadInt(um, "totalTokenCount", out var t)) { total = t; found = true; }
                    }
                }
                else
                {
                    if (root.TryGetProperty("usage", out var usageEl) && usageEl.ValueKind == JsonValueKind.Object)
                    {
                        if (TryReadInt(usageEl, "prompt_tokens", out var pt) || TryReadInt(usageEl, "input_tokens", out pt))
                        {
                            prompt = pt;
                            found = true;
                        }

                        if (TryReadInt(usageEl, "completion_tokens", out var ct) || TryReadInt(usageEl, "output_tokens", out ct))
                        {
                            completion = ct;
                            found = true;
                        }

                        if (TryReadInt(usageEl, "total_tokens", out var tt))
                        {
                            total = tt;
                            found = true;
                        }
                    }
                }

                if (found && (prompt > 0 || completion > 0 || total > 0))
                {
                    if (total <= 0)
                    {
                        total = prompt + completion;
                    }

                    return new LlmUsageStats
                    {
                        PromptTokens = Math.Max(0, prompt),
                        CompletionTokens = Math.Max(0, completion),
                        TotalTokens = Math.Max(0, total),
                        IsEstimated = false
                    };
                }
            }
            catch
            {
                // fall back to heuristic estimation
            }

            var estPrompt = EstimateTokenCount(systemPrompt) + EstimateTokenCount(userPrompt);
            var estCompletion = EstimateTokenCount(responseText);
            return new LlmUsageStats
            {
                PromptTokens = estPrompt,
                CompletionTokens = estCompletion,
                TotalTokens = estPrompt + estCompletion,
                IsEstimated = true
            };
        }

        private static bool TryReadInt(JsonElement obj, string propName, out int value)
        {
            value = 0;
            if (obj.TryGetProperty(propName, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out value))
            {
                return true;
            }

            return false;
        }

        internal static int EstimateTokenCount(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            double sum = 0;
            foreach (var ch in text)
            {
                sum += ch > 0x7F ? 1.5 : 0.28;
            }

            return Math.Max(1, (int)Math.Ceiling(sum));
        }

        internal static List<GlossaryEntry> ParseGlossaryJson(string rawResponse)
        {
            var result = new List<GlossaryEntry>();
            if (string.IsNullOrWhiteSpace(rawResponse))
            {
                return result;
            }

            var candidates = new List<string>();
            var trimmed = rawResponse.Trim();
            var fenceMatch = CodeFenceRegex.Match(trimmed);
            if (fenceMatch.Success)
            {
                candidates.Add(fenceMatch.Groups[1].Value.Trim());
            }

            candidates.Add(trimmed);
            var firstBrace = trimmed.IndexOf('{');
            var lastBrace = trimmed.LastIndexOf('}');
            if (firstBrace >= 0 && lastBrace > firstBrace)
            {
                candidates.Add(trimmed.Substring(firstBrace, lastBrace - firstBrace + 1));
            }

            var firstBracket = trimmed.IndexOf('[');
            var lastBracket = trimmed.LastIndexOf(']');
            if (firstBracket >= 0 && lastBracket > firstBracket)
            {
                candidates.Add(trimmed.Substring(firstBracket, lastBracket - firstBracket + 1));
            }

            foreach (var candidate in candidates)
            {
                try
                {
                    using var doc = JsonDocument.Parse(candidate);
                    var root = doc.RootElement;
                    JsonElement arr;
                    if (root.ValueKind == JsonValueKind.Array)
                    {
                        arr = root;
                    }
                    else if (root.ValueKind == JsonValueKind.Object &&
                             (TryGetPropertyCaseInsensitive(root, "terms", out arr) ||
                              TryGetPropertyCaseInsensitive(root, "glossary", out arr) ||
                              TryGetPropertyCaseInsensitive(root, "items", out arr)) &&
                             arr.ValueKind == JsonValueKind.Array)
                    {
                        // matched array
                    }
                    else
                    {
                        continue;
                    }

                    foreach (var item in arr.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object) continue;
                        var src = TryGetStringField(item, "source", "term", "original", "key");
                        var tgt = TryGetStringField(item, "target", "translation", "translated", "value");
                        var note = TryGetStringField(item, "note", "desc", "category", "role");
                        if (!string.IsNullOrWhiteSpace(src) && !string.IsNullOrWhiteSpace(tgt))
                        {
                            result.Add(new GlossaryEntry
                            {
                                SourceTerm = src.Trim(),
                                TargetTerm = tgt.Trim(),
                                Note = (note ?? string.Empty).Trim(),
                                AutoExtracted = true
                            });
                        }
                    }

                    if (result.Count > 0)
                    {
                        return result;
                    }
                }
                catch
                {
                    // try next candidate
                }
            }

            return result;
        }

        private static string TryGetStringField(JsonElement obj, params string[] names)
        {
            foreach (var n in names)
            {
                if (TryGetPropertyCaseInsensitive(obj, n, out var el) && el.ValueKind == JsonValueKind.String)
                {
                    return el.GetString();
                }
            }

            return null;
        }

        internal static string RenderSystemPrompt(
            PluginConfiguration cfg,
            string targetLanguageDisplay,
            string seriesName,
            string episodeTitle,
            string exaContext,
            string glossaryContext = null)
        {
            var template = string.IsNullOrWhiteSpace(cfg.SubtitleCustomPrompt)
                ? PluginConfiguration.DefaultSubtitlePrompt
                : cfg.SubtitleCustomPrompt;

            var hasExaPlaceholder = template.Contains("{{exa_context}}", StringComparison.Ordinal);
            var hasGlossaryPlaceholder = template.Contains("{{glossary}}", StringComparison.Ordinal);

            var rendered = template
                .Replace("{{target_language}}", targetLanguageDisplay ?? string.Empty)
                .Replace("{{series_name}}", seriesName ?? string.Empty)
                .Replace("{{episode_title}}", episodeTitle ?? string.Empty)
                .Replace("{{exa_context}}", exaContext ?? string.Empty)
                .Replace("{{glossary}}", glossaryContext ?? string.Empty);

            if (!hasExaPlaceholder && !string.IsNullOrWhiteSpace(exaContext))
            {
                rendered = rendered.TrimEnd() +
                           "\n\n【剧集背景与专有名词参考（Exa 搜索）】\n" +
                           exaContext.Trim();
            }

            if (!hasGlossaryPlaceholder && !string.IsNullOrWhiteSpace(glossaryContext))
            {
                rendered = rendered.TrimEnd() +
                           "\n\n【本剧专属术语与角色名对照表（请严格遵循，保持全剧译名一致）】\n" +
                           glossaryContext.Trim();
            }

            return rendered;
        }

        private static string BuildBatchUserPrompt(
            IReadOnlyList<SubtitleTranslationItem> batch,
            IReadOnlyList<string> prevContext,
            IReadOnlyList<string> nextContext,
            string targetLanguageDisplay,
            string seriesName,
            string episodeTitle)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"目标语言：{targetLanguageDisplay}");
            if (!string.IsNullOrWhiteSpace(seriesName))
            {
                sb.AppendLine($"剧集名称：{seriesName}");
            }

            if (!string.IsNullOrWhiteSpace(episodeTitle))
            {
                sb.AppendLine($"当前单集：{episodeTitle}");
            }

            if (prevContext != null && prevContext.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("【前文只读上下文（仅供参考语气与指代，请勿翻译或输出到 JSON）】");
                foreach (var line in prevContext)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        sb.Append("- ").AppendLine(line);
                    }
                }
            }

            sb.AppendLine();
            sb.AppendLine("【待翻译字幕条目（请逐条翻译并保留原 id 及所有 ⟪T*⟫ / ⟪NL⟫ 占位符）】");
            var itemsPayload = batch.Select(b => new { id = b.Id, text = b.Text }).ToList();
            sb.AppendLine(JsonSerializer.Serialize(itemsPayload, SerializerOptions));

            if (nextContext != null && nextContext.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("【后文只读上下文（仅供参考语气与衔接，请勿翻译或输出到 JSON）】");
                foreach (var line in nextContext)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        sb.Append("- ").AppendLine(line);
                    }
                }
            }

            sb.AppendLine();
            sb.AppendLine("请严格返回 JSON 对象：{\"translations\": [{\"id\": 0, \"text\": \"译文\"}]}，不要包含任何额外解释或 Markdown 代码块。");
            return sb.ToString();
        }

        internal static Dictionary<int, string> ParseTranslationsJson(string rawResponse, HashSet<int> expectedIds)
        {
            var result = new Dictionary<int, string>();
            if (string.IsNullOrWhiteSpace(rawResponse))
            {
                return result;
            }

            var candidates = new List<string>();
            var trimmed = rawResponse.Trim();

            var fenceMatch = CodeFenceRegex.Match(trimmed);
            if (fenceMatch.Success)
            {
                candidates.Add(fenceMatch.Groups[1].Value.Trim());
            }

            candidates.Add(trimmed);

            var firstBrace = trimmed.IndexOf('{');
            var lastBrace = trimmed.LastIndexOf('}');
            if (firstBrace >= 0 && lastBrace > firstBrace)
            {
                candidates.Add(trimmed.Substring(firstBrace, lastBrace - firstBrace + 1));
            }

            var firstBracket = trimmed.IndexOf('[');
            var lastBracket = trimmed.LastIndexOf(']');
            if (firstBracket >= 0 && lastBracket > firstBracket)
            {
                candidates.Add(trimmed.Substring(firstBracket, lastBracket - firstBracket + 1));
            }

            foreach (var candidate in candidates)
            {
                if (TryParseJsonCandidate(candidate, expectedIds, result) && result.Count > 0)
                {
                    return result;
                }
            }

            // Regex fallback in case response was slightly truncated or contained trailing noise
            foreach (Match m in FallbackItemRegex.Matches(trimmed))
            {
                if (!int.TryParse(m.Groups[1].Value, out var id))
                {
                    continue;
                }

                if (expectedIds != null && expectedIds.Count > 0 && !expectedIds.Contains(id))
                {
                    continue;
                }

                var rawText = m.Groups[2].Value;
                try
                {
                    var unescaped = JsonSerializer.Deserialize<string>("\"" + rawText + "\"");
                    if (unescaped != null)
                    {
                        result[id] = unescaped;
                    }
                }
                catch
                {
                    result[id] = rawText.Replace("\\n", "\n").Replace("\\\"", "\"");
                }
            }

            return result;
        }

        private static bool TryParseJsonCandidate(string json, HashSet<int> expectedIds, Dictionary<int, string> output)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                JsonElement arrayEl;
                if (root.ValueKind == JsonValueKind.Array)
                {
                    arrayEl = root;
                }
                else if (root.ValueKind == JsonValueKind.Object)
                {
                    if (TryGetPropertyCaseInsensitive(root, "translations", out var tArr) && tArr.ValueKind == JsonValueKind.Array)
                    {
                        arrayEl = tArr;
                    }
                    else if (TryGetPropertyCaseInsensitive(root, "items", out var iArr) && iArr.ValueKind == JsonValueKind.Array)
                    {
                        arrayEl = iArr;
                    }
                    else if (TryGetPropertyCaseInsensitive(root, "lines", out var lArr) && lArr.ValueKind == JsonValueKind.Array)
                    {
                        arrayEl = lArr;
                    }
                    else
                    {
                        // Handle map format {"0": "text", "1": "text"}
                        var foundMap = false;
                        foreach (var prop in root.EnumerateObject())
                        {
                            if (int.TryParse(prop.Name, out var keyId) && prop.Value.ValueKind == JsonValueKind.String)
                            {
                                if (expectedIds == null || expectedIds.Count == 0 || expectedIds.Contains(keyId))
                                {
                                    output[keyId] = prop.Value.GetString() ?? string.Empty;
                                    foundMap = true;
                                }
                            }
                        }

                        return foundMap;
                    }
                }
                else
                {
                    return false;
                }

                foreach (var item in arrayEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    if (!TryExtractId(item, out var id))
                    {
                        continue;
                    }

                    if (expectedIds != null && expectedIds.Count > 0 && !expectedIds.Contains(id))
                    {
                        continue;
                    }

                    if (TryExtractText(item, out var text))
                    {
                        output[id] = text;
                    }
                }

                return output.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryExtractId(JsonElement obj, out int id)
        {
            id = -1;
            if (TryGetPropertyCaseInsensitive(obj, "id", out var el) ||
                TryGetPropertyCaseInsensitive(obj, "index", out el))
            {
                if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out id))
                {
                    return true;
                }

                if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out id))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryExtractText(JsonElement obj, out string text)
        {
            text = null;
            if ((TryGetPropertyCaseInsensitive(obj, "text", out var el) ||
                 TryGetPropertyCaseInsensitive(obj, "translation", out el) ||
                 TryGetPropertyCaseInsensitive(obj, "translated", out el)) &&
                el.ValueKind == JsonValueKind.String)
            {
                text = el.GetString() ?? string.Empty;
                return true;
            }

            return false;
        }

        private static bool TryGetPropertyCaseInsensitive(JsonElement obj, string name, out JsonElement value)
        {
            if (obj.TryGetProperty(name, out value))
            {
                return true;
            }

            foreach (var prop in obj.EnumerateObject())
            {
                if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = prop.Value;
                    return true;
                }
            }

            value = default;
            return false;
        }

        private static string ExtractApiErrorSnippet(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return "(empty body)";
            }

            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("error", out var err))
                {
                    if (err.ValueKind == JsonValueKind.Object &&
                        err.TryGetProperty("message", out var msg) &&
                        msg.ValueKind == JsonValueKind.String)
                    {
                        return Truncate(msg.GetString(), 280);
                    }

                    if (err.ValueKind == JsonValueKind.String)
                    {
                        return Truncate(err.GetString(), 280);
                    }
                }
            }
            catch
            {
                // fall back to raw snippet
            }

            return Truncate(body.Replace('\r', ' ').Replace('\n', ' '), 280);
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
        }
    }
}
