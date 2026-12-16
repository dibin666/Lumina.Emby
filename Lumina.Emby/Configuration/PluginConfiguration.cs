using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MediaBrowser.Model.Logging;

namespace Lumina.Emby.Configuration
{
    public enum SearchIndexTriggerMode
    {
        NewEpisodeOrMetadataRefresh = 0,
        AllLibraryChanges = 1,
        ScheduledOrManualOnly = 2
    }

    public enum ShuangpinScheme
    {
        Xiaohe = 0,
        Ziranma = 1,
        Microsoft = 2,
        Sogou = 3,
        SmartABC = 4,
        Ziguang = 5,
        PinyinPP = 6,
        AllCommon = 7
    }

    public enum DetectionStrategy
    {
        HybridSmart = 0,
        ChromaprintOnly = 1,
        ChapterAndBlackFrame = 2
    }

    public enum SubtitleApiProvider
    {
        OpenAIChatCompletions = 0,
        OpenAIResponses = 1,
        Anthropic = 2,
        Gemini = 3
    }

    public enum ReasoningEffortLevel
    {
        Auto = 0,
        None = 1,
        Minimal = 2,
        Low = 3,
        Medium = 4,
        High = 5,
        XHigh = 6
    }

    public enum SubtitleOutputMode
    {
        BilingualTranslatedTop = 0,
        BilingualOriginalTop = 1,
        TranslatedOnly = 2
    }

    public enum AutoSubtitleScope
    {
        SelectedSeriesOnly = 0,
        SelectedLibraries = 1,
        AllSeries = 2
    }

    public enum SubtitleSourcePreference
    {
        ExternalThenEmbedded = 0,
        EmbeddedThenExternal = 1,
        ExternalOnly = 2,
        EmbeddedOnly = 3
    }

    public enum SubtitleAssStylePreset
    {
        KeepOriginal = 0,
        CinemaYellowWhite = 1,
        AmberGoldSub = 2,
        NetflixClean = 3,
        Custom = 4
    }

    public sealed class PluginConfiguration
    {
        // --- Chinese Enhanced Search ---
        public bool EnableChineseSearch { get; set; } = true;
        public bool EnableTraditionalSimplified { get; set; } = true;
        public bool EnableEpisodeNameSearch { get; set; } = true;
        public bool EnablePinyin { get; set; } = true;
        public bool EnableFuzzyPinyin { get; set; } = true;
        public bool EnableJyutping { get; set; } = true;
        public bool EnableShuangpin { get; set; } = true;
        public ShuangpinScheme ShuangpinScheme { get; set; } = ShuangpinScheme.Xiaohe;
        public SearchIndexTriggerMode IndexTriggerMode { get; set; } = SearchIndexTriggerMode.NewEpisodeOrMetadataRefresh;
        public string SearchScopeTypes { get; set; } = "Movie,Series,Episode,BoxSet";
        public int IndexDebounceSeconds { get; set; } = 3;

        // --- Intro / Outro Detection Enhancement ---
        public bool EnableIntroOutroTakeover { get; set; } = true;
        public int MaxConcurrency { get; set; } = Math.Clamp(Environment.ProcessorCount / 2, 2, 6);
        public bool DetectIntro { get; set; } = true;
        public bool DetectOutro { get; set; } = true;
        public DetectionStrategy DetectionStrategy { get; set; } = DetectionStrategy.HybridSmart;
        public int IntroSearchMinutes { get; set; } = 6;
        public int OutroSearchMinutes { get; set; } = 6;
        public int MinSegmentSeconds { get; set; } = 15;
        public int MaxIntroSeconds { get; set; } = 150;
        public int MaxOutroSeconds { get; set; } = 240;
        public bool EnableBoundaryRefinement { get; set; } = true;
        public bool EnableBlackFrameFallback { get; set; } = true;
        public bool AutoDetectOnNewEpisode { get; set; } = true;
        public bool OverwriteExistingMarkers { get; set; } = false;
        public string IncludedLibraries { get; set; } = string.Empty;

        // --- Dashboard ---
        public int DashboardSeriesPageSize { get; set; } = 6;

        // --- Subtitle Translation ---
        public bool EnableSubtitleTranslation { get; set; } = true;
        public SubtitleApiProvider SubtitleApiProvider { get; set; } = SubtitleApiProvider.OpenAIChatCompletions;
        public string SubtitleApiBaseUrl { get; set; } = "https://api.openai.com/v1";
        public string SubtitleApiKey { get; set; } = string.Empty;
        public string SubtitleModelName { get; set; } = "gpt-4o-mini";
        public ReasoningEffortLevel SubtitleReasoningEffort { get; set; } = ReasoningEffortLevel.Auto;
        public int SubtitleThinkingBudgetTokens { get; set; } = 0;
        public double SubtitleTemperature { get; set; } = 0.2;
        public int SubtitleBatchSize { get; set; } = 30;
        public int SubtitleTimeoutSeconds { get; set; } = 120;
        public int SubtitleConcurrency { get; set; } = 2;
        public string SubtitleTargetLanguage { get; set; } = "zh-CN";
        public SubtitleOutputMode SubtitleOutputMode { get; set; } = SubtitleOutputMode.BilingualTranslatedTop;
        public SubtitleAssStylePreset SubtitleAssStylePreset { get; set; } = SubtitleAssStylePreset.KeepOriginal;
        public string SubtitleAssPrimaryFont { get; set; } = string.Empty;
        public int SubtitleAssPrimaryFontSize { get; set; } = 0;
        public string SubtitleAssPrimaryColor { get; set; } = "#FFFFFF";
        public string SubtitleAssOutlineColor { get; set; } = "#000000";
        public string SubtitleAssSecondaryColor { get; set; } = "#D0D0D0";
        public int SubtitleAssSecondaryScalePercent { get; set; } = 78;
        public double SubtitleAssOutlineWidth { get; set; } = 2.0;
        public bool SubtitleConvertSrtToAssForStyle { get; set; } = false;
        public bool EnableAutoGlossaryExtraction { get; set; } = true;
        public string SubtitleCustomPrompt { get; set; } = DefaultSubtitlePrompt;

        // --- Exa Search Integration for Subtitle Context ---
        public bool EnableExaSearch { get; set; } = false;
        public string ExaApiBaseUrl { get; set; } = "https://api.exa.ai";
        public string ExaApiKey { get; set; } = string.Empty;
        public int ExaMaxResults { get; set; } = 3;

        // --- Auto / Manual Subtitle Trigger ---
        public bool EnableAutoSubtitleTranslate { get; set; } = false;
        public AutoSubtitleScope AutoSubtitleScope { get; set; } = AutoSubtitleScope.SelectedSeriesOnly;
        public string AutoSubtitleSeriesIds { get; set; } = string.Empty;
        public string AutoSubtitleLibraryIds { get; set; } = string.Empty;
        public bool OverwriteExistingTranslatedSubtitles { get; set; } = false;
        public SubtitleSourcePreference SubtitleSourcePreference { get; set; } = SubtitleSourcePreference.ExternalThenEmbedded;
        public string PreferredSourceLanguages { get; set; } = "ja,jpn,en,eng,ko,kor,und";

        // --- Subtitle Entry User Permissions ---
        public string SubtitleAllowedUserIds { get; set; } = string.Empty;
        public string SubtitleDeniedUserIds { get; set; } = string.Empty;

        // --- Plugin Update ---
        public bool EnableAutoUpdateCheck { get; set; } = true;
        public bool AutoInstallUpdates { get; set; } = false;
        public string GitHubProxyUrl { get; set; } = string.Empty;

        private static readonly Regex NonPortSchemeRegex = new(@"^[a-zA-Z][a-zA-Z0-9+.-]*:(?!\d+(/|$))", RegexOptions.Compiled);

        public void Normalize()
        {
            MaxConcurrency = Math.Clamp(MaxConcurrency, 1, 16);
            IntroSearchMinutes = Math.Clamp(IntroSearchMinutes, 2, 15);
            OutroSearchMinutes = Math.Clamp(OutroSearchMinutes, 2, 15);
            MinSegmentSeconds = Math.Clamp(MinSegmentSeconds, 10, 60);
            MaxIntroSeconds = Math.Clamp(MaxIntroSeconds, 45, 300);
            MaxOutroSeconds = Math.Clamp(MaxOutroSeconds, 45, 420);
            IndexDebounceSeconds = Math.Clamp(IndexDebounceSeconds, 1, 60);
            DashboardSeriesPageSize = Math.Clamp(DashboardSeriesPageSize, 3, 24);
            SubtitleBatchSize = Math.Clamp(SubtitleBatchSize, 5, 100);
            SubtitleTimeoutSeconds = Math.Clamp(SubtitleTimeoutSeconds, 15, 600);
            SubtitleConcurrency = Math.Clamp(SubtitleConcurrency, 1, 8);
            SubtitleThinkingBudgetTokens = Math.Clamp(SubtitleThinkingBudgetTokens, 0, 65536);
            SubtitleTemperature = Math.Clamp(SubtitleTemperature, 0.0, 2.0);
            ExaMaxResults = Math.Clamp(ExaMaxResults, 1, 10);
            SubtitleAssPrimaryFont = (SubtitleAssPrimaryFont ?? string.Empty).Trim();
            SubtitleAssPrimaryFontSize = Math.Clamp(SubtitleAssPrimaryFontSize, 0, 120);
            SubtitleAssPrimaryColor = NormalizeHexColor(SubtitleAssPrimaryColor, "#FFFFFF");
            SubtitleAssOutlineColor = NormalizeHexColor(SubtitleAssOutlineColor, "#000000");
            SubtitleAssSecondaryColor = NormalizeHexColor(SubtitleAssSecondaryColor, "#D0D0D0");
            SubtitleAssSecondaryScalePercent = Math.Clamp(SubtitleAssSecondaryScalePercent, 50, 100);
            SubtitleAssOutlineWidth = Math.Clamp(SubtitleAssOutlineWidth, 0.0, 6.0);

            if (string.IsNullOrWhiteSpace(SearchScopeTypes))
            {
                SearchScopeTypes = "Movie,Series,Episode,BoxSet";
            }

            if (string.IsNullOrWhiteSpace(SubtitleTargetLanguage))
            {
                SubtitleTargetLanguage = "zh-CN";
            }

            if (string.IsNullOrWhiteSpace(SubtitleCustomPrompt))
            {
                SubtitleCustomPrompt = DefaultSubtitlePrompt;
            }

            if (string.IsNullOrWhiteSpace(ExaApiBaseUrl))
            {
                ExaApiBaseUrl = "https://api.exa.ai";
            }

            if (string.IsNullOrWhiteSpace(PreferredSourceLanguages))
            {
                PreferredSourceLanguages = "ja,jpn,en,eng,ko,kor,und";
            }

            SubtitleAllowedUserIds ??= string.Empty;
            SubtitleDeniedUserIds ??= string.Empty;
            GitHubProxyUrl = NormalizeGitHubProxyUrl(GitHubProxyUrl);
        }

        public static string NormalizeGitHubProxyUrl(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            var trimmed = raw.Trim();
            if (!trimmed.Contains("://", StringComparison.Ordinal))
            {
                if (NonPortSchemeRegex.IsMatch(trimmed))
                {
                    return string.Empty;
                }

                trimmed = "https://" + trimmed;
            }

            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
                (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) ||
                string.IsNullOrWhiteSpace(uri.Host))
            {
                return string.Empty;
            }

            if (trimmed.Contains("{url}", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }

            return trimmed.TrimEnd('/') + "/";
        }

        private static readonly Regex HexColor6Regex = new(@"^#?[0-9a-fA-F]{6}$", RegexOptions.Compiled);

        public static string NormalizeHexColor(string raw, string fallback = "#FFFFFF")
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return fallback;
            }

            var trimmed = raw.Trim();
            if (!HexColor6Regex.IsMatch(trimmed))
            {
                return fallback;
            }

            return trimmed.StartsWith("#", StringComparison.Ordinal)
                ? trimmed.ToUpperInvariant()
                : "#" + trimmed.ToUpperInvariant();
        }

        public const string DefaultSubtitlePrompt =
            "你是一位资深影视字幕翻译专家。请将给定字幕精准、自然、地道地翻译为{{target_language}}。\n" +
            "要求：\n" +
            "1. 严格保留所有占位符（例如 ⟪T0⟫、⟪T1⟫、⟪NL⟫），不得删除、改写或颠倒顺序。\n" +
            "2. 译文口语自然、符合角色语气与剧集语境，专有名词与人名保持前后统一。\n" +
            "3. 仅返回严格的 JSON 对象 {\"translations\": [{\"id\": 0, \"text\": \"...\"}]}，不要输出多余解释或 Markdown 代码块。";
    }

    public sealed class ConfigurationStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };

        private readonly object _lock = new();
        private readonly string _configPath;
        private readonly ILogger _logger;
        private PluginConfiguration _current;

        public event EventHandler<PluginConfiguration> ConfigurationChanged;

        public ConfigurationStore(string dataFolderPath, ILogger logger)
        {
            _logger = logger;
            Directory.CreateDirectory(dataFolderPath);
            _configPath = Path.Combine(dataFolderPath, "config.json");
            _current = LoadInternal();
        }

        public PluginConfiguration Current
        {
            get
            {
                lock (_lock)
                {
                    return _current;
                }
            }
        }

        public PluginConfiguration CloneCurrent()
        {
            lock (_lock)
            {
                var json = JsonSerializer.Serialize(_current, JsonOptions);
                return JsonSerializer.Deserialize<PluginConfiguration>(json, JsonOptions) ?? new PluginConfiguration();
            }
        }

        public void Update(Action<PluginConfiguration> updater)
        {
            PluginConfiguration snapshot;
            lock (_lock)
            {
                updater(_current);
                Sanitize(_current);
                SaveInternal(_current);
                snapshot = JsonSerializer.Deserialize<PluginConfiguration>(
                    JsonSerializer.Serialize(_current, JsonOptions), JsonOptions);
            }

            ConfigurationChanged?.Invoke(this, snapshot);
        }

        private PluginConfiguration LoadInternal()
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    var json = File.ReadAllText(_configPath);
                    var cfg = JsonSerializer.Deserialize<PluginConfiguration>(json, JsonOptions);
                    if (cfg != null)
                    {
                        Sanitize(cfg);
                        return cfg;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.ErrorException("[Lumina.Emby] Failed to load config.json, using defaults.", ex);
            }

            var defaults = new PluginConfiguration();
            Sanitize(defaults);
            SaveInternal(defaults);
            return defaults;
        }

        private void SaveInternal(PluginConfiguration config)
        {
            try
            {
                var tempPath = _configPath + ".tmp";
                File.WriteAllText(tempPath, JsonSerializer.Serialize(config, JsonOptions));
                File.Move(tempPath, _configPath, true);
            }
            catch (Exception ex)
            {
                _logger?.ErrorException("[Lumina.Emby] Failed to save config.json.", ex);
            }
        }

        private static void Sanitize(PluginConfiguration cfg)
        {
            cfg.Normalize();
        }
    }
}
