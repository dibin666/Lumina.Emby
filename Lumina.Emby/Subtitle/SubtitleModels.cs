using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.Subtitle
{
    public sealed class ExternalSubtitleTrackInfo
    {
        public string Path { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string Format { get; set; } = string.Empty;
        public string Codec { get; set; } = string.Empty;
        public string Language { get; set; } = string.Empty;
        public string LanguageDisplayName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public bool IsExternal { get; set; } = true;
        public int StreamIndex { get; set; } = -1;
        public bool IsTranslatedByLumina { get; set; }
        public long FileSizeBytes { get; set; }
    }

    public sealed class SubtitleJobRequest
    {
        public long EpisodeId { get; set; }
        public long SeriesId { get; set; }
        public string SubtitlePath { get; set; } = string.Empty;
        public int? StreamIndex { get; set; }
        public string SourceLanguage { get; set; } = string.Empty;
        public string TargetLanguage { get; set; } = string.Empty;
        public SubtitleOutputMode? OutputMode { get; set; }
        public bool? UseExaSearch { get; set; }
        public bool? OverwriteExisting { get; set; }
        public string TriggeredBy { get; set; } = "Manual-Plugin";
    }

    public sealed class LlmUsageStats
    {
        public int PromptTokens { get; set; }
        public int CompletionTokens { get; set; }
        public int TotalTokens { get; set; }
        public bool IsEstimated { get; set; }
        public long ElapsedMs { get; set; }
    }

    public sealed class LlmBatchTranslationResult
    {
        public Dictionary<int, string> Translations { get; set; } = new();
        public LlmUsageStats Usage { get; set; } = new();
    }

    public sealed class SubtitleAssStyleOptions
    {
        public SubtitleAssStylePreset Preset { get; set; } = SubtitleAssStylePreset.KeepOriginal;
        public string PrimaryFont { get; set; } = string.Empty;
        public int PrimaryFontSize { get; set; }
        public string PrimaryColorHex { get; set; } = "#FFFFFF";
        public string OutlineColorHex { get; set; } = "#000000";
        public string SecondaryColorHex { get; set; } = "#D0D0D0";
        public int SecondaryScalePercent { get; set; } = 78;
        public double OutlineWidth { get; set; } = 2.0;
        public double ShadowDepth { get; set; } = 1.0;
        public bool SemiOpaqueBack { get; set; }
        public bool ConvertSrtToAss { get; set; }

        public bool IsStyled => Preset != SubtitleAssStylePreset.KeepOriginal;

        public static SubtitleAssStyleOptions FromConfiguration(
            PluginConfiguration cfg,
            SubtitleAssStylePreset? presetOverride = null)
        {
            var c = cfg ?? new PluginConfiguration();
            var preset = presetOverride ?? c.SubtitleAssStylePreset;
            return preset switch
            {
                SubtitleAssStylePreset.CinemaYellowWhite => new SubtitleAssStyleOptions
                {
                    Preset = preset,
                    PrimaryFont = "Microsoft YaHei",
                    PrimaryFontSize = 0,
                    PrimaryColorHex = "#FFFFFF",
                    OutlineColorHex = "#101010",
                    SecondaryColorHex = "#C8CCD4",
                    SecondaryScalePercent = 76,
                    OutlineWidth = 2.4,
                    ShadowDepth = 1.2,
                    ConvertSrtToAss = c.SubtitleConvertSrtToAssForStyle
                },
                SubtitleAssStylePreset.AmberGoldSub => new SubtitleAssStyleOptions
                {
                    Preset = preset,
                    PrimaryFont = "Microsoft YaHei",
                    PrimaryFontSize = 0,
                    PrimaryColorHex = "#FFD54F",
                    OutlineColorHex = "#141414",
                    SecondaryColorHex = "#E8E8E8",
                    SecondaryScalePercent = 76,
                    OutlineWidth = 2.2,
                    ShadowDepth = 1.0,
                    ConvertSrtToAss = c.SubtitleConvertSrtToAssForStyle
                },
                SubtitleAssStylePreset.NetflixClean => new SubtitleAssStyleOptions
                {
                    Preset = preset,
                    PrimaryFont = "Noto Sans CJK SC",
                    PrimaryFontSize = 0,
                    PrimaryColorHex = "#FAFAFA",
                    OutlineColorHex = "#0B0D12",
                    SecondaryColorHex = "#B8C0CC",
                    SecondaryScalePercent = 74,
                    OutlineWidth = 1.6,
                    ShadowDepth = 2.0,
                    SemiOpaqueBack = true,
                    ConvertSrtToAss = c.SubtitleConvertSrtToAssForStyle
                },
                SubtitleAssStylePreset.Custom => new SubtitleAssStyleOptions
                {
                    Preset = preset,
                    PrimaryFont = (c.SubtitleAssPrimaryFont ?? string.Empty).Trim(),
                    PrimaryFontSize = Math.Clamp(c.SubtitleAssPrimaryFontSize, 0, 120),
                    PrimaryColorHex = PluginConfiguration.NormalizeHexColor(c.SubtitleAssPrimaryColor, "#FFFFFF"),
                    OutlineColorHex = PluginConfiguration.NormalizeHexColor(c.SubtitleAssOutlineColor, "#000000"),
                    SecondaryColorHex = PluginConfiguration.NormalizeHexColor(c.SubtitleAssSecondaryColor, "#D0D0D0"),
                    SecondaryScalePercent = Math.Clamp(c.SubtitleAssSecondaryScalePercent, 50, 100),
                    OutlineWidth = Math.Clamp(c.SubtitleAssOutlineWidth, 0.0, 6.0),
                    ShadowDepth = 1.0,
                    ConvertSrtToAss = c.SubtitleConvertSrtToAssForStyle
                },
                _ => new SubtitleAssStyleOptions
                {
                    Preset = SubtitleAssStylePreset.KeepOriginal,
                    SecondaryScalePercent = 82,
                    ConvertSrtToAss = false
                }
            };
        }

        /// <summary>
        /// Converts HTML #RRGGBB hex to ASS &amp;H00BBGGRR&amp; color syntax (or &amp;HaaBBGGRR for [V4+ Styles]).
        /// </summary>
        public static string HexToAssOverrideColor(string hex, string fallback = "#FFFFFF")
        {
            var norm = PluginConfiguration.NormalizeHexColor(hex, fallback);
            var r = norm.Substring(1, 2);
            var g = norm.Substring(3, 2);
            var b = norm.Substring(5, 2);
            return $"&H00{b}{g}{r}&";
        }

        public static string HexToAssStyleColor(string hex, string alphaHex = "00", string fallback = "#FFFFFF")
        {
            var norm = PluginConfiguration.NormalizeHexColor(hex, fallback);
            var r = norm.Substring(1, 2);
            var g = norm.Substring(3, 2);
            var b = norm.Substring(5, 2);
            return $"&H{alphaHex}{b}{g}{r}";
        }
    }

    public sealed class SubtitlePreviewRequest
    {
        public long EpisodeId { get; set; }
        public string SubtitlePath { get; set; } = string.Empty;
        public int? StreamIndex { get; set; }
        public string SourceLanguage { get; set; } = string.Empty;
        public string TargetLanguage { get; set; } = string.Empty;
        public SubtitleOutputMode? OutputMode { get; set; }
        public bool? UseExaSearch { get; set; }
        public int PreviewLineCount { get; set; } = 15;
    }

    public sealed class SubtitlePreviewLine
    {
        public int Index { get; set; }
        public string Original { get; set; } = string.Empty;
        public string Translated { get; set; } = string.Empty;
    }

    public sealed class SubtitlePreviewResult
    {
        public bool Ok { get; set; }
        public string Message { get; set; } = string.Empty;
        public long EpisodeId { get; set; }
        public string EpisodeLabel { get; set; } = string.Empty;
        public string TrackDisplayName { get; set; } = string.Empty;
        public string Format { get; set; } = string.Empty;
        public string OutputFormat { get; set; } = string.Empty;
        public string TargetLanguage { get; set; } = string.Empty;
        public string OutputMode { get; set; } = string.Empty;
        public string StylePreset { get; set; } = string.Empty;
        public string PrimaryColorHex { get; set; } = "#FFFFFF";
        public string SecondaryColorHex { get; set; } = "#D0D0D0";
        public string OutlineColorHex { get; set; } = "#000000";
        public string ModelName { get; set; } = string.Empty;
        public int TotalSourceLines { get; set; }
        public int PreviewedLines { get; set; }
        public int GlossaryCount { get; set; }
        public bool UsedExa { get; set; }
        public int TotalTokens { get; set; }
        public bool UsageEstimated { get; set; }
        public long ElapsedMs { get; set; }
        public List<SubtitlePreviewLine> Lines { get; set; } = new();
    }

    public sealed class SeriesGlossarySnapshot
    {
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public int Count { get; set; }
        public string RawText { get; set; } = string.Empty;
        public List<GlossaryEntry> Entries { get; set; } = new();
    }

    public sealed class GlossaryExtractResult
    {
        public bool Ok { get; set; }
        public string Message { get; set; } = string.Empty;
        public int ExtractedCount { get; set; }
        public int AddedCount { get; set; }
        public int TotalTokens { get; set; }
        public long ElapsedMs { get; set; }
        public List<GlossaryEntry> ExtractedEntries { get; set; } = new();
        public List<GlossaryEntry> MergedEntries { get; set; } = new();
    }

    public sealed class SubtitleJobSnapshot
    {
        public string JobId { get; set; } = string.Empty;
        public long SeriesId { get; set; }
        public string SeriesName { get; set; } = string.Empty;
        public string LibraryName { get; set; } = string.Empty;
        public long EpisodeId { get; set; }
        public string EpisodeLabel { get; set; } = string.Empty;
        public string SourceFile { get; set; } = string.Empty;
        public string OutputFile { get; set; } = string.Empty;
        public string State { get; set; } = "Queued";
        public string Stage { get; set; } = string.Empty;
        public int Percent { get; set; }
        public int CompletedBatches { get; set; }
        public int TotalBatches { get; set; }
        public int TranslatedLines { get; set; }
        public int TotalLines { get; set; }
        public bool UsedExa { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? FinishedAt { get; set; }

        public SubtitleJobSnapshot Clone()
        {
            return new SubtitleJobSnapshot
            {
                JobId = JobId,
                SeriesId = SeriesId,
                SeriesName = SeriesName,
                LibraryName = LibraryName,
                EpisodeId = EpisodeId,
                EpisodeLabel = EpisodeLabel,
                SourceFile = SourceFile,
                OutputFile = OutputFile,
                State = State,
                Stage = Stage,
                Percent = Percent,
                CompletedBatches = CompletedBatches,
                TotalBatches = TotalBatches,
                TranslatedLines = TranslatedLines,
                TotalLines = TotalLines,
                UsedExa = UsedExa,
                ErrorMessage = ErrorMessage,
                StartedAt = StartedAt,
                FinishedAt = FinishedAt
            };
        }
    }

    public sealed class SubtitleOverallSnapshot
    {
        public bool IsRunning { get; set; }
        public int ActiveCount { get; set; }
        public int RunningCount { get; set; }
        public int QueuedCount { get; set; }
        public int Percent { get; set; }
        public int CompletedCount { get; set; }
        public int FailedCount { get; set; }
        public string StatusMessage { get; set; } = "空闲待命";
        public List<SubtitleJobSnapshot> ActiveJobs { get; set; } = new();
        public List<SubtitleJobSnapshot> RecentJobs { get; set; } = new();
    }

    public static class SubtitleFormatHelper
    {
        private static readonly HashSet<string> ImageSubtitleExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".sup",
            ".pgs",
            ".idx",
            ".dvb",
            ".xsub",
            ".vobsub"
        };

        private static readonly HashSet<string> TextSubtitleExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".ass",
            ".ssa",
            ".srt",
            ".vtt",
            ".lrc",
            ".sbv",
            ".smi",
            ".sami",
            ".ttml",
            ".dfxp",
            ".xml",
            ".txt",
            ".sub"
        };

        private static readonly HashSet<string> KnownLanguageTokens = new(StringComparer.OrdinalIgnoreCase)
        {
            "zh", "zh-cn", "zh-tw", "zh-hk", "zh-hans", "zh-hant", "chi", "zho", "chs", "cht", "sc", "tc", "cn",
            "en", "en-us", "en-gb", "eng",
            "ja", "ja-jp", "jpn", "jp",
            "ko", "ko-kr", "kor", "kr",
            "fr", "fra", "fre",
            "de", "deu", "ger",
            "es", "spa",
            "ru", "rus",
            "pt", "por", "pt-br",
            "it", "ita",
            "ar", "ara",
            "th", "tha",
            "vi", "vie",
            "id", "ind",
            "ms", "msa",
            "und"
        };

        private static readonly Regex AutoTranslatedLabelRegex = new(
            @"(自动翻译-[^.\\/]+)",
            RegexOptions.Compiled);

        private static readonly HashSet<string> ImageSubtitleCodecs = new(StringComparer.OrdinalIgnoreCase)
        {
            "pgssub", "hdmv_pgs_subtitle", "pgs",
            "dvd_subtitle", "dvdsub", "vobsub",
            "dvb_subtitle", "dvbsub",
            "xsub", "dvb_teletext"
        };

        private static readonly HashSet<string> TextSubtitleCodecs = new(StringComparer.OrdinalIgnoreCase)
        {
            "ass", "ssa", "subrip", "srt", "webvtt", "vtt",
            "mov_text", "tx3g", "text", "utf8", "ttml", "dfxp",
            "sami", "smi", "microdvd", "mpl2", "subviewer", "subviewer1",
            "jacosub", "realtext", "stl", "pjs", "vplayer", "eia_608", "cea_608", "cea_708"
        };

        public static bool IsEmbeddedTextSubtitleCodec(string codec, bool? isTextStreamHint = null)
        {
            var c = (codec ?? string.Empty).Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(c))
            {
                if (ImageSubtitleCodecs.Contains(c) || c.Contains("pgs") || c.Contains("dvdsub") || c.Contains("vobsub") || c.Contains("dvbsub"))
                {
                    return false;
                }

                if (TextSubtitleCodecs.Contains(c))
                {
                    return true;
                }
            }

            return isTextStreamHint == true;
        }

        public static string MapCodecToFormat(string codec)
        {
            var c = (codec ?? string.Empty).Trim().ToLowerInvariant();
            return c switch
            {
                "ass" or "ssa" => "ASS",
                "webvtt" or "vtt" => "VTT",
                "ttml" or "dfxp" => "TTML",
                "sami" or "smi" => "SMI",
                _ => "SRT"
            };
        }

        public static string GetLanguageFriendlyName(string langCode)
        {
            if (string.IsNullOrWhiteSpace(langCode))
            {
                return "未知语言";
            }

            var norm = langCode.Trim().Replace('_', '-').ToLowerInvariant();
            return norm switch
            {
                "ja" or "jpn" or "jp" or "ja-jp" => "日语",
                "en" or "eng" or "en-us" or "en-gb" => "英语",
                "ko" or "kor" or "kr" or "ko-kr" => "韩语",
                "zh" or "zh-cn" or "zh-hans" or "chs" or "sc" or "chi" or "zho" => "简体中文",
                "zh-tw" or "zh-hk" or "zh-hant" or "cht" or "tc" => "繁体中文",
                "fr" or "fra" or "fre" => "法语",
                "de" or "deu" or "ger" => "德语",
                "es" or "spa" => "西班牙语",
                "ru" or "rus" => "俄语",
                "pt" or "por" or "pt-br" => "葡萄牙语",
                "it" or "ita" => "意大利语",
                "ar" or "ara" => "阿拉伯语",
                "th" or "tha" => "泰语",
                "vi" or "vie" => "越南语",
                "und" => "未标记",
                _ => langCode.Trim()
            };
        }

        public static bool MatchesLanguageCode(string trackLang, string filterCode)
        {
            if (string.IsNullOrWhiteSpace(filterCode) || string.Equals(filterCode, "AUTO", StringComparison.OrdinalIgnoreCase) || string.Equals(filterCode, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var t = (trackLang ?? "und").Trim().Replace('_', '-').ToLowerInvariant();
            var tokens = filterCode.Split(new[] { ',', ';', '|', '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim().Replace('_', '-').ToLowerInvariant())
                .ToArray();

            foreach (var f in tokens)
            {
                if (t == f) return true;
                if (GetLanguageFamily(t) == GetLanguageFamily(f) && !string.IsNullOrEmpty(GetLanguageFamily(f)))
                {
                    return true;
                }
            }

            return false;
        }

        private static string GetLanguageFamily(string code)
        {
            if (string.IsNullOrEmpty(code)) return string.Empty;
            if (code is "ja" or "jpn" or "jp" || code.StartsWith("ja-", StringComparison.Ordinal)) return "ja";
            if (code is "en" or "eng" || code.StartsWith("en-", StringComparison.Ordinal)) return "en";
            if (code is "ko" or "kor" or "kr" || code.StartsWith("ko-", StringComparison.Ordinal)) return "ko";
            if (code is "zh-tw" or "zh-hk" or "zh-mo" or "zh-hant" or "cht" or "tc") return "zh-hant";
            if (code is "zh" or "zh-cn" or "zh-sg" or "zh-hans" or "chs" or "sc" or "chi" or "zho") return "zh-hans";
            if (code is "fr" or "fra" or "fre" || code.StartsWith("fr-", StringComparison.Ordinal)) return "fr";
            if (code is "de" or "deu" or "ger" || code.StartsWith("de-", StringComparison.Ordinal)) return "de";
            if (code is "es" or "spa" || code.StartsWith("es-", StringComparison.Ordinal)) return "es";
            if (code is "ru" or "rus" || code.StartsWith("ru-", StringComparison.Ordinal)) return "ru";
            return code;
        }

        public static string BuildTranslatedSubtitlePathForFormat(
            string videoPath,
            string format,
            string targetLanguage,
            SubtitleOutputMode mode,
            bool forceAssExtension = false)
        {
            var ext = forceAssExtension
                ? ".ass"
                : (format ?? "SRT").ToUpperInvariant() switch
                {
                    "ASS" => ".ass",
                    "VTT" => ".vtt",
                    "SBV" => ".sbv",
                    "LRC" => ".lrc",
                    "TTML" => ".ttml",
                    "SMI" => ".smi",
                    _ => ".srt"
                };
            return BuildTranslatedSubtitlePath(videoPath, "embedded" + ext, targetLanguage, mode, forceAssExtension);
        }

        public static bool IsImageSubtitleExtension(string ext)
        {
            if (string.IsNullOrWhiteSpace(ext))
            {
                return false;
            }

            var normalized = ext.Trim();
            if (!normalized.StartsWith(".", StringComparison.Ordinal))
            {
                normalized = "." + normalized;
            }

            return ImageSubtitleExtensions.Contains(normalized);
        }

        public static bool IsSupportedTextSubtitleFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var ext = Path.GetExtension(path);
            if (string.IsNullOrWhiteSpace(ext))
            {
                return false;
            }

            if (IsImageSubtitleExtension(ext))
            {
                return false;
            }

            if (!TextSubtitleExtensions.Contains(ext))
            {
                return false;
            }

            if (string.Equals(ext, ".sub", StringComparison.OrdinalIgnoreCase))
            {
                // VobSub image subtitles consist of paired .idx + .sub files
                var idxPath = Path.ChangeExtension(path, ".idx");
                if (!string.IsNullOrEmpty(idxPath) && File.Exists(idxPath))
                {
                    return false;
                }

                // Also check case-variant .IDX on case-sensitive filesystems
                var dir = Path.GetDirectoryName(path);
                var stem = Path.GetFileNameWithoutExtension(path);
                if (!string.IsNullOrEmpty(dir) && !string.IsNullOrEmpty(stem) && Directory.Exists(dir))
                {
                    var idxUpper = Path.Combine(dir, stem + ".IDX");
                    if (File.Exists(idxUpper))
                    {
                        return false;
                    }
                }

                if (File.Exists(path) && LooksLikeBinaryFile(path))
                {
                    return false;
                }
            }

            return true;
        }

        public static bool IsLuminaTranslatedFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var fileName = Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return false;
            }

            return fileName.Contains(".自动翻译-", StringComparison.OrdinalIgnoreCase)
                || fileName.Contains(".lumina-trans.", StringComparison.OrdinalIgnoreCase);
        }

        public static string GetFormatDisplayName(string pathOrExt)
        {
            var ext = Path.GetExtension(pathOrExt ?? string.Empty);
            if (string.IsNullOrEmpty(ext) && !string.IsNullOrWhiteSpace(pathOrExt))
            {
                ext = pathOrExt.StartsWith(".", StringComparison.Ordinal) ? pathOrExt : "." + pathOrExt;
            }

            return (ext ?? string.Empty).ToLowerInvariant() switch
            {
                ".ass" or ".ssa" => "ASS",
                ".srt" => "SRT",
                ".vtt" => "VTT",
                ".lrc" => "LRC",
                ".sbv" => "SBV",
                ".ttml" or ".dfxp" or ".xml" => "TTML",
                ".smi" or ".sami" => "SMI",
                ".sub" => "SUB",
                ".txt" => "TXT",
                _ => string.IsNullOrWhiteSpace(ext) ? "TEXT" : ext.TrimStart('.').ToUpperInvariant()
            };
        }

        public static string GetTargetLanguageDisplayName(string langCode)
        {
            if (string.IsNullOrWhiteSpace(langCode))
            {
                return "简体中文";
            }

            var normalized = langCode.Trim().Replace('_', '-').ToLowerInvariant();
            return normalized switch
            {
                "zh-cn" or "zh-hans" or "zh-sg" or "zh" or "chs" or "sc" or "chi" or "zho" => "简体中文",
                "zh-tw" or "zh-hk" or "zh-mo" or "zh-hant" or "cht" or "tc" => "繁体中文",
                "en" or "en-us" or "en-gb" or "eng" => "英文",
                "ja" or "ja-jp" or "jpn" or "jp" => "日文",
                "ko" or "ko-kr" or "kor" or "kr" => "韩文",
                _ => langCode.Trim()
            };
        }

        public static string GetTargetLanguageIso3(string langCode)
        {
            if (string.IsNullOrWhiteSpace(langCode))
            {
                return "chi";
            }

            var normalized = langCode.Trim().Replace('_', '-').ToLowerInvariant();
            if (normalized.StartsWith("zh", StringComparison.Ordinal) || normalized is "chs" or "cht" or "sc" or "tc" or "chi" or "zho")
            {
                return "chi";
            }

            if (normalized.StartsWith("en", StringComparison.Ordinal) || normalized == "eng")
            {
                return "eng";
            }

            if (normalized.StartsWith("ja", StringComparison.Ordinal) || normalized is "jpn" or "jp")
            {
                return "jpn";
            }

            if (normalized.StartsWith("ko", StringComparison.Ordinal) || normalized is "kor" or "kr")
            {
                return "kor";
            }

            return normalized;
        }

        public static string GetTargetLanguageFileTag(string langCode)
        {
            if (string.IsNullOrWhiteSpace(langCode))
            {
                return "zh";
            }

            var normalized = langCode.Trim().Replace('_', '-').ToLowerInvariant();
            if (normalized.StartsWith("zh", StringComparison.Ordinal) || normalized is "chs" or "cht" or "sc" or "tc" or "chi" or "zho")
            {
                return "zh";
            }

            if (normalized.StartsWith("en", StringComparison.Ordinal) || normalized == "eng")
            {
                return "en";
            }

            if (normalized.StartsWith("ja", StringComparison.Ordinal) || normalized is "jpn" or "jp")
            {
                return "ja";
            }

            if (normalized.StartsWith("ko", StringComparison.Ordinal) || normalized is "kor" or "kr")
            {
                return "ko";
            }

            return SanitizeFileToken(GetTargetLanguageIso3(langCode));
        }

        public static string BuildTranslatedSubtitlePath(
            string videoPath,
            string sourceSubPath,
            string targetLanguage,
            SubtitleOutputMode mode,
            bool forceAssExtension = false)
        {
            var videoDir = !string.IsNullOrWhiteSpace(videoPath)
                ? Path.GetDirectoryName(videoPath)
                : Path.GetDirectoryName(sourceSubPath);

            var videoNameWithoutExt = !string.IsNullOrWhiteSpace(videoPath)
                ? Path.GetFileNameWithoutExtension(videoPath)
                : StripSubtitleExtensions(Path.GetFileName(sourceSubPath ?? "subtitle"));

            if (string.IsNullOrWhiteSpace(videoDir))
            {
                videoDir = ".";
            }

            var modeTag = mode == SubtitleOutputMode.TranslatedOnly ? string.Empty : "双语";
            var langLabel = SanitizeFileToken(GetTargetLanguageDisplayName(targetLanguage));
            var isoTag = GetTargetLanguageFileTag(targetLanguage);

            var sourceExt = Path.GetExtension(sourceSubPath ?? string.Empty).ToLowerInvariant();
            var targetExt = forceAssExtension
                ? ".ass"
                : sourceExt switch
                {
                    ".ass" or ".ssa" => ".ass",
                    ".srt" => ".srt",
                    ".vtt" => ".vtt",
                    "" => ".srt",
                    _ => sourceExt
                };

            var fileName = $"{videoNameWithoutExt}.自动翻译-{modeTag}{langLabel}.{isoTag}{targetExt}";
            return Path.Combine(videoDir, fileName);
        }

        public static string ExtractAutoTranslatedLabel(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            var fileName = Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return string.Empty;
            }

            var match = AutoTranslatedLabelRegex.Match(fileName);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }

            if (fileName.Contains(".lumina-trans.", StringComparison.OrdinalIgnoreCase))
            {
                return "自动翻译";
            }

            return string.Empty;
        }

        public static string InferLanguageFromFileName(string videoPath, string subPath)
        {
            if (string.IsNullOrWhiteSpace(subPath))
            {
                return "und";
            }

            var subName = Path.GetFileNameWithoutExtension(subPath) ?? string.Empty;
            var videoStem = !string.IsNullOrWhiteSpace(videoPath)
                ? Path.GetFileNameWithoutExtension(videoPath) ?? string.Empty
                : string.Empty;

            var remainder = subName;
            if (!string.IsNullOrEmpty(videoStem) &&
                subName.StartsWith(videoStem, StringComparison.OrdinalIgnoreCase))
            {
                remainder = subName.Substring(videoStem.Length);
            }

            var tokens = remainder
                .Split(new[] { '.', '_', ' ', '-', '[', ']', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);

            // Check compound tokens like zh-CN / ja-JP first
            var dotTokens = remainder.Split('.', StringSplitOptions.RemoveEmptyEntries);
            for (var i = dotTokens.Length - 1; i >= 0; i--)
            {
                var t = dotTokens[i].Trim();
                if (KnownLanguageTokens.Contains(t))
                {
                    return t.ToLowerInvariant();
                }
            }

            for (var i = tokens.Length - 1; i >= 0; i--)
            {
                var t = tokens[i].Trim();
                if (KnownLanguageTokens.Contains(t))
                {
                    return t.ToLowerInvariant();
                }
            }

            return "und";
        }

        public static bool LooksLikeBinaryFile(string path)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var buf = new byte[Math.Min(512, fs.Length)];
                var read = fs.Read(buf, 0, buf.Length);
                if (read == 0)
                {
                    return false;
                }

                // UTF-16 or UTF-32 BOM is text, not binary
                if (read >= 2 && ((buf[0] == 0xFF && buf[1] == 0xFE) || (buf[0] == 0xFE && buf[1] == 0xFF)))
                {
                    return false;
                }

                // MPEG-PS pack header used by VobSub .sub files: 00 00 01 BA
                if (read >= 4 && buf[0] == 0x00 && buf[1] == 0x00 && buf[2] == 0x01 && buf[3] == 0xBA)
                {
                    return true;
                }

                var suspicious = 0;
                for (var i = 0; i < read; i++)
                {
                    var b = buf[i];
                    if (b == 0x00)
                    {
                        return true;
                    }

                    if (b < 0x09 || (b > 0x0D && b < 0x20 && b != 0x1B))
                    {
                        suspicious++;
                    }
                }

                return suspicious > Math.Max(4, read / 10);
            }
            catch
            {
                return true;
            }
        }

        private static string StripSubtitleExtensions(string fileName)
        {
            var stem = Path.GetFileNameWithoutExtension(fileName);
            return string.IsNullOrWhiteSpace(stem) ? "subtitle" : stem;
        }

        private static string SanitizeFileToken(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var invalid = Path.GetInvalidFileNameChars();
            var chars = value.Trim().Where(c => !invalid.Contains(c) && c != '.').ToArray();
            return new string(chars);
        }
    }
}
