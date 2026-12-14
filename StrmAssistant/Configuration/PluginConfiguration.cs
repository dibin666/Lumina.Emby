using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediaBrowser.Model.Logging;

namespace StrmAssistant.Configuration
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
                _logger?.ErrorException("[StrmAssistant] Failed to load config.json, using defaults.", ex);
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
                _logger?.ErrorException("[StrmAssistant] Failed to save config.json.", ex);
            }
        }

        private static void Sanitize(PluginConfiguration cfg)
        {
            cfg.MaxConcurrency = Math.Clamp(cfg.MaxConcurrency, 1, 16);
            cfg.IntroSearchMinutes = Math.Clamp(cfg.IntroSearchMinutes, 2, 15);
            cfg.OutroSearchMinutes = Math.Clamp(cfg.OutroSearchMinutes, 2, 15);
            cfg.MinSegmentSeconds = Math.Clamp(cfg.MinSegmentSeconds, 10, 60);
            cfg.MaxIntroSeconds = Math.Clamp(cfg.MaxIntroSeconds, 45, 300);
            cfg.MaxOutroSeconds = Math.Clamp(cfg.MaxOutroSeconds, 45, 420);
            cfg.IndexDebounceSeconds = Math.Clamp(cfg.IndexDebounceSeconds, 1, 60);
            if (string.IsNullOrWhiteSpace(cfg.SearchScopeTypes))
            {
                cfg.SearchScopeTypes = "Movie,Series,Episode,BoxSet";
            }
        }
    }
}
