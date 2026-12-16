using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.Subtitle
{
    public sealed class TextSubtitleEntry
    {
        public int EntryIndex { get; init; }
        public string OriginalText { get; init; } = string.Empty;
        public string PlaceholderText { get; init; } = string.Empty;
        public List<string> InlineTags { get; init; } = new();
    }

    public sealed class ParsedTextSubtitle
    {
        public string Format { get; init; } = "SRT";
        public string RawContent { get; init; } = string.Empty;
        public List<TextSubtitleEntry> Entries { get; init; } = new();
        internal object InternalModel { get; init; }
    }

    /// <summary>
    /// Universal external text subtitle processor supporting SRT, WebVTT, LRC, SBV, TTML/DFXP, SAMI, and MicroDVD text .sub.
    /// Handles smart charset detection and outputs clean UTF-8 (with BOM) preserving formatting tags & timestamps.
    /// </summary>
    public static class SrtVttSubtitleProcessor
    {
        private static readonly Regex SrtInlineTagRegex = new(@"(<[^>]+>|\{[^}]+\})", RegexOptions.Compiled);
        private static readonly Regex PlaceholderRegex = new(@"⟪T(\d+)⟫", RegexOptions.Compiled);
        private static readonly Regex SrtTimeLineRegex = new(@"^\d{1,2}:\d{2}:\d{2}[,\.]\d{1,3}\s*-->\s*\d{1,2}:\d{2}:\d{2}[,\.]\d{1,3}", RegexOptions.Compiled);
        private static readonly Regex VttTimeLineRegex = new(@"^(?:\d{1,2}:)?\d{2}:\d{2}\.\d{3}\s*-->\s*(?:\d{1,2}:)?\d{2}:\d{2}\.\d{3}", RegexOptions.Compiled);
        private static readonly Regex SbvTimeLineRegex = new(@"^\d{1,2}:\d{2}:\d{2}\.\d{3},\d{1,2}:\d{2}:\d{2}\.\d{3}\s*$", RegexOptions.Compiled);
        private static readonly Regex LrcLineRegex = new(@"^((?:\[\d{1,2}:\d{2}(?:[\.:]\d{1,3})?\])+)(.*)$", RegexOptions.Compiled);
        private static readonly Regex MicroDvdLineRegex = new(@"^(\{\d+\}\{\d+\})(.*)$", RegexOptions.Compiled);
        private static readonly Regex TtmlParagraphRegex = new(@"(<p\b[^>]*>)(.*?)(</p>)", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);
        private static readonly Regex SamiTextRegex = new(@"(<SYNC\b[^>]*>(?:\s*<P\b[^>]*>)?)(.*?)(?=<SYNC\b|</BODY>|\z)", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

        static SrtVttSubtitleProcessor()
        {
            try
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            }
            catch
            {
                // optional codepage provider
            }
        }

        public static string ReadSubtitleFileWithEncoding(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length == 0)
            {
                return string.Empty;
            }

            // BOM checks
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }

            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            }

            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            }

            // Strict UTF-8 check
            try
            {
                var strictUtf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);
                return strictUtf8.GetString(bytes);
            }
            catch
            {
                // Fallback to GB18030 -> Shift_JIS -> UTF-8 permissive
                foreach (var name in new[] { "GB18030", "gb2312", "shift_jis", "big5", "windows-1252" })
                {
                    try
                    {
                        var enc = Encoding.GetEncoding(name);
                        return enc.GetString(bytes);
                    }
                    catch
                    {
                        // try next
                    }
                }

                return Encoding.UTF8.GetString(bytes);
            }
        }

        public static void WriteSubtitleFileUtf8(string path, string content)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tmp = path + ".lumina.tmp";
            File.WriteAllText(tmp, content ?? string.Empty, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            File.Move(tmp, path, overwrite: true);
        }

        public static ParsedTextSubtitle Parse(string path, string content)
        {
            var ext = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
            return ext switch
            {
                ".vtt" => ParseVtt(content),
                ".srt" => ParseSrt(content),
                ".sbv" => ParseSbv(content),
                ".lrc" => ParseLrc(content),
                ".ttml" or ".dfxp" or ".xml" => ParseTtml(content),
                ".smi" or ".sami" => ParseSami(content),
                ".sub" => ParseMicroDvd(content),
                _ => content.TrimStart().StartsWith("WEBVTT", StringComparison.OrdinalIgnoreCase)
                    ? ParseVtt(content)
                    : ParseSrt(content)
            };
        }

        public static string ApplyTranslations(
            ParsedTextSubtitle parsed,
            IReadOnlyDictionary<int, string> translations,
            SubtitleOutputMode mode)
        {
            return parsed.Format switch
            {
                "SRT" => ApplySrt(parsed, translations, mode),
                "VTT" => ApplyVtt(parsed, translations, mode),
                "SBV" => ApplySbv(parsed, translations, mode),
                "LRC" => ApplyLineBased(parsed, translations, mode),
                "SUB" => ApplyLineBased(parsed, translations, mode),
                "TTML" => ApplyRegexSpan(parsed, translations, mode, "<br/>"),
                "SMI" => ApplyRegexSpan(parsed, translations, mode, "<br>"),
                _ => ApplySrt(parsed, translations, mode)
            };
        }

        public static bool CanExportStyledAss(ParsedTextSubtitle parsed)
        {
            return parsed != null &&
                   (string.Equals(parsed.Format, "SRT", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(parsed.Format, "VTT", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(parsed.Format, "SBV", StringComparison.OrdinalIgnoreCase)) &&
                   parsed.InternalModel is List<SrtCueBlock>;
        }

        /// <summary>
        /// Exports an SRT / WebVTT / SBV subtitle with translations into a clean 1920x1080 ASS file
        /// using the configured bilingual style template.
        /// </summary>
        public static string ExportAsStyledAss(
            ParsedTextSubtitle parsed,
            IReadOnlyDictionary<int, string> translations,
            SubtitleOutputMode mode,
            SubtitleAssStyleOptions style)
        {
            if (!CanExportStyledAss(parsed))
            {
                return ApplyTranslations(parsed, translations, mode);
            }

            var s = style ?? new SubtitleAssStyleOptions();
            var fontName = !string.IsNullOrWhiteSpace(s.PrimaryFont)
                ? AssSubtitleProcessor.SanitizeAssFontName(s.PrimaryFont)
                : "Microsoft YaHei";
            var primarySize = s.PrimaryFontSize > 0 ? Math.Clamp(s.PrimaryFontSize, 20, 120) : 64;
            var secondarySize = Math.Max(18, (int)Math.Round(primarySize * Math.Clamp(s.SecondaryScalePercent, 50, 100) / 100.0));
            var primaryColor = SubtitleAssStyleOptions.HexToAssStyleColor(s.PrimaryColorHex, "00", "#FFFFFF");
            var secondaryColor = SubtitleAssStyleOptions.HexToAssStyleColor(s.SecondaryColorHex, "00", "#D0D0D0");
            var outlineColor = SubtitleAssStyleOptions.HexToAssStyleColor(s.OutlineColorHex, "00", "#000000");
            var backColor = s.SemiOpaqueBack ? "&H90000000" : "&H80000000";
            var borderStyle = s.SemiOpaqueBack ? 3 : 1;
            var outlineWidth = Math.Clamp(s.OutlineWidth, 0.0, 6.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var secOutline = Math.Max(0.8, Math.Round(Math.Clamp(s.OutlineWidth, 0.0, 6.0) * 0.75, 2))
                .ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var shadow = Math.Clamp(s.ShadowDepth, 0.0, 6.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

            var sb = new StringBuilder(4096);
            sb.AppendLine("[Script Info]");
            sb.AppendLine("Title: Lumina Translated Subtitle");
            sb.AppendLine("ScriptType: v4.00+");
            sb.AppendLine("PlayResX: 1920");
            sb.AppendLine("PlayResY: 1080");
            sb.AppendLine("WrapStyle: 0");
            sb.AppendLine("ScaledBorderAndShadow: yes");
            sb.AppendLine();
            sb.AppendLine("[V4+ Styles]");
            sb.AppendLine("Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding");
            sb.AppendLine($"Style: LuminaPrimary,{fontName},{primarySize},{primaryColor},&H000000FF,{outlineColor},{backColor},0,0,0,0,100,100,0,0,{borderStyle},{outlineWidth},{shadow},2,60,60,42,1");
            sb.AppendLine($"Style: LuminaSecondary,{fontName},{secondarySize},{secondaryColor},&H000000FF,{outlineColor},{backColor},0,0,0,0,100,100,0,0,{borderStyle},{secOutline},{shadow},2,60,60,42,1");
            sb.AppendLine();
            sb.AppendLine("[Events]");
            sb.AppendLine("Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text");

            var secOverride = $"{{\\fs{secondarySize}\\1c{SubtitleAssStyleOptions.HexToAssOverrideColor(s.SecondaryColorHex, "#D0D0D0")}}}";
            var priOverride = $"{{\\fs{primarySize}\\1c{SubtitleAssStyleOptions.HexToAssOverrideColor(s.PrimaryColorHex, "#FFFFFF")}}}";

            var blocks = (List<SrtCueBlock>)parsed.InternalModel;
            foreach (var b in blocks)
            {
                if (b.EntryIndex < 0)
                {
                    continue;
                }

                if (!TryExtractCueAssTimestamps(b.HeaderLines, out var startAss, out var endAss))
                {
                    continue;
                }

                var entry = parsed.Entries[b.EntryIndex];
                var origClean = ConvertCueTextToAss(entry.OriginalText);
                string finalText;

                if (!translations.TryGetValue(b.EntryIndex, out var rawTrans) || string.IsNullOrWhiteSpace(rawTrans))
                {
                    finalText = origClean;
                }
                else
                {
                    var restored = RestorePlaceholders(rawTrans, entry.InlineTags);
                    var transClean = ConvertCueTextToAss(restored);
                    finalText = mode switch
                    {
                        SubtitleOutputMode.TranslatedOnly => transClean,
                        SubtitleOutputMode.BilingualOriginalTop => $"{secOverride}{origClean}\\N{priOverride}{transClean}",
                        _ => $"{transClean}\\N{secOverride}{origClean}"
                    };
                }

                sb.Append("Dialogue: 0,")
                    .Append(startAss).Append(',')
                    .Append(endAss).Append(",LuminaPrimary,,0,0,0,,")
                    .AppendLine(finalText);
            }

            return sb.ToString();
        }

        private static readonly Regex CueTimeRangeRegex = new(
            @"(?:(\d{1,2}):)?(\d{2}):(\d{2})[,\.](\d{1,3})\s*(?:-->|,)\s*(?:(\d{1,2}):)?(\d{2}):(\d{2})[,\.](\d{1,3})",
            RegexOptions.Compiled);

        private static bool TryExtractCueAssTimestamps(string headerLines, out string startAss, out string endAss)
        {
            startAss = string.Empty;
            endAss = string.Empty;
            if (string.IsNullOrWhiteSpace(headerLines))
            {
                return false;
            }

            var m = CueTimeRangeRegex.Match(headerLines);
            if (!m.Success)
            {
                return false;
            }

            startAss = FormatAssTimestamp(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, m.Groups[4].Value);
            endAss = FormatAssTimestamp(m.Groups[5].Value, m.Groups[6].Value, m.Groups[7].Value, m.Groups[8].Value);
            return true;
        }

        private static string FormatAssTimestamp(string hRaw, string mRaw, string sRaw, string msRaw)
        {
            var h = string.IsNullOrEmpty(hRaw) ? 0 : int.Parse(hRaw, System.Globalization.CultureInfo.InvariantCulture);
            var min = int.Parse(mRaw, System.Globalization.CultureInfo.InvariantCulture);
            var sec = int.Parse(sRaw, System.Globalization.CultureInfo.InvariantCulture);
            var msPadded = msRaw.PadRight(3, '0').Substring(0, 3);
            var cs = int.Parse(msPadded, System.Globalization.CultureInfo.InvariantCulture) / 10;
            return $"{h}:{min:D2}:{sec:D2}.{cs:D2}";
        }

        private static string ConvertCueTextToAss(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var cleaned = Regex.Replace(text, @"</?i>", m => m.Value.StartsWith("</", StringComparison.Ordinal) ? "{\\i0}" : "{\\i1}", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"</?b>", m => m.Value.StartsWith("</", StringComparison.Ordinal) ? "{\\b0}" : "{\\b1}", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"</?u>", m => m.Value.StartsWith("</", StringComparison.Ordinal) ? "{\\u0}" : "{\\u1}", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"<[^>]+>", string.Empty);
            return cleaned
                .Replace("\r\n", @"\N")
                .Replace("\r", @"\N")
                .Replace("\n", @"\N")
                .Trim();
        }

        #region SRT
        private sealed class SrtCueBlock
        {
            public string RawBlock { get; init; } = string.Empty;
            public string HeaderLines { get; init; } = string.Empty;
            public int EntryIndex { get; init; } = -1;
        }

        private static ParsedTextSubtitle ParseSrt(string content)
        {
            var norm = content.Replace("\r\n", "\n").Replace("\r", "\n");
            var rawBlocks = Regex.Split(norm, @"\n{2,}");
            var blocks = new List<SrtCueBlock>(rawBlocks.Length);
            var entries = new List<TextSubtitleEntry>();

            foreach (var raw in rawBlocks)
            {
                var lines = raw.Split('\n');
                var timeIdx = -1;
                for (var i = 0; i < lines.Length; i++)
                {
                    if (SrtTimeLineRegex.IsMatch(lines[i].Trim()))
                    {
                        timeIdx = i;
                        break;
                    }
                }

                if (timeIdx < 0 || timeIdx + 1 >= lines.Length)
                {
                    blocks.Add(new SrtCueBlock { RawBlock = raw, EntryIndex = -1 });
                    continue;
                }

                var header = string.Join("\n", lines.Take(timeIdx + 1));
                var text = string.Join("\n", lines.Skip(timeIdx + 1)).Trim();
                if (string.IsNullOrWhiteSpace(text))
                {
                    blocks.Add(new SrtCueBlock { RawBlock = raw, EntryIndex = -1 });
                    continue;
                }

                var entry = CreateEntry(entries.Count, text);
                entries.Add(entry);
                blocks.Add(new SrtCueBlock
                {
                    RawBlock = raw,
                    HeaderLines = header,
                    EntryIndex = entry.EntryIndex
                });
            }

            return new ParsedTextSubtitle
            {
                Format = "SRT",
                RawContent = content,
                Entries = entries,
                InternalModel = blocks
            };
        }

        private static string ApplySrt(ParsedTextSubtitle parsed, IReadOnlyDictionary<int, string> translations, SubtitleOutputMode mode)
        {
            var blocks = (List<SrtCueBlock>)parsed.InternalModel;
            var sb = new StringBuilder();

            for (var i = 0; i < blocks.Count; i++)
            {
                var b = blocks[i];
                if (i > 0) sb.Append("\r\n\r\n");

                if (b.EntryIndex < 0 || !translations.TryGetValue(b.EntryIndex, out var rawTrans) || string.IsNullOrWhiteSpace(rawTrans))
                {
                    sb.Append(b.RawBlock.Replace("\n", "\r\n"));
                    continue;
                }

                var entry = parsed.Entries[b.EntryIndex];
                var restored = RestorePlaceholders(rawTrans, entry.InlineTags);
                var merged = MergeBilingual(restored, entry.OriginalText, mode, "\r\n");
                sb.Append(b.HeaderLines.Replace("\n", "\r\n"));
                sb.Append("\r\n");
                sb.Append(merged);
            }

            return sb.ToString();
        }
        #endregion

        #region WebVTT
        private static ParsedTextSubtitle ParseVtt(string content)
        {
            var norm = content.Replace("\r\n", "\n").Replace("\r", "\n");
            var rawBlocks = Regex.Split(norm, @"\n{2,}");
            var blocks = new List<SrtCueBlock>(rawBlocks.Length);
            var entries = new List<TextSubtitleEntry>();

            foreach (var raw in rawBlocks)
            {
                var trimmed = raw.TrimStart();
                if (trimmed.StartsWith("WEBVTT", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("STYLE", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("REGION", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("NOTE", StringComparison.OrdinalIgnoreCase))
                {
                    blocks.Add(new SrtCueBlock { RawBlock = raw, EntryIndex = -1 });
                    continue;
                }

                var lines = raw.Split('\n');
                var timeIdx = -1;
                for (var i = 0; i < lines.Length; i++)
                {
                    if (VttTimeLineRegex.IsMatch(lines[i].Trim()))
                    {
                        timeIdx = i;
                        break;
                    }
                }

                if (timeIdx < 0 || timeIdx + 1 >= lines.Length)
                {
                    blocks.Add(new SrtCueBlock { RawBlock = raw, EntryIndex = -1 });
                    continue;
                }

                var header = string.Join("\n", lines.Take(timeIdx + 1));
                var text = string.Join("\n", lines.Skip(timeIdx + 1)).Trim();
                if (string.IsNullOrWhiteSpace(text))
                {
                    blocks.Add(new SrtCueBlock { RawBlock = raw, EntryIndex = -1 });
                    continue;
                }

                var entry = CreateEntry(entries.Count, text);
                entries.Add(entry);
                blocks.Add(new SrtCueBlock
                {
                    RawBlock = raw,
                    HeaderLines = header,
                    EntryIndex = entry.EntryIndex
                });
            }

            return new ParsedTextSubtitle
            {
                Format = "VTT",
                RawContent = content,
                Entries = entries,
                InternalModel = blocks
            };
        }

        private static string ApplyVtt(ParsedTextSubtitle parsed, IReadOnlyDictionary<int, string> translations, SubtitleOutputMode mode)
        {
            var blocks = (List<SrtCueBlock>)parsed.InternalModel;
            var sb = new StringBuilder();

            for (var i = 0; i < blocks.Count; i++)
            {
                var b = blocks[i];
                if (i > 0) sb.Append("\n\n");

                if (b.EntryIndex < 0 || !translations.TryGetValue(b.EntryIndex, out var rawTrans) || string.IsNullOrWhiteSpace(rawTrans))
                {
                    sb.Append(b.RawBlock);
                    continue;
                }

                var entry = parsed.Entries[b.EntryIndex];
                var restored = RestorePlaceholders(rawTrans, entry.InlineTags);
                var merged = MergeBilingual(restored, entry.OriginalText, mode, "\n");
                sb.Append(b.HeaderLines);
                sb.Append('\n');
                sb.Append(merged);
            }

            return sb.ToString();
        }
        #endregion

        #region SBV
        private static ParsedTextSubtitle ParseSbv(string content)
        {
            var norm = content.Replace("\r\n", "\n").Replace("\r", "\n");
            var rawBlocks = Regex.Split(norm, @"\n{2,}");
            var blocks = new List<SrtCueBlock>(rawBlocks.Length);
            var entries = new List<TextSubtitleEntry>();

            foreach (var raw in rawBlocks)
            {
                var lines = raw.Split('\n');
                if (lines.Length >= 2 && SbvTimeLineRegex.IsMatch(lines[0].Trim()))
                {
                    var text = string.Join("\n", lines.Skip(1)).Trim();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        var entry = CreateEntry(entries.Count, text);
                        entries.Add(entry);
                        blocks.Add(new SrtCueBlock { RawBlock = raw, HeaderLines = lines[0], EntryIndex = entry.EntryIndex });
                        continue;
                    }
                }

                blocks.Add(new SrtCueBlock { RawBlock = raw, EntryIndex = -1 });
            }

            return new ParsedTextSubtitle { Format = "SBV", RawContent = content, Entries = entries, InternalModel = blocks };
        }

        private static string ApplySbv(ParsedTextSubtitle parsed, IReadOnlyDictionary<int, string> translations, SubtitleOutputMode mode)
        {
            return ApplyVtt(parsed, translations, mode);
        }
        #endregion

        #region LRC & MicroDVD (.sub text)
        private sealed class LineBasedModel
        {
            public List<string> Lines { get; init; } = new();
            public Dictionary<int, (int EntryIndex, string Prefix)> Mapped { get; init; } = new();
            public string Separator { get; init; } = " / ";
        }

        private static ParsedTextSubtitle ParseLrc(string content)
        {
            return ParseLineRegex(content, "LRC", LrcLineRegex, " / ");
        }

        private static ParsedTextSubtitle ParseMicroDvd(string content)
        {
            return ParseLineRegex(content, "SUB", MicroDvdLineRegex, "|");
        }

        private static ParsedTextSubtitle ParseLineRegex(string content, string format, Regex regex, string sep)
        {
            var lines = content.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n').ToList();
            var entries = new List<TextSubtitleEntry>();
            var mapped = new Dictionary<int, (int, string)>();

            for (var i = 0; i < lines.Count; i++)
            {
                var m = regex.Match(lines[i]);
                if (!m.Success) continue;

                var prefix = m.Groups[1].Value;
                var text = m.Groups[2].Value.Trim();
                if (string.IsNullOrWhiteSpace(text)) continue;

                var entry = CreateEntry(entries.Count, text);
                entries.Add(entry);
                mapped[i] = (entry.EntryIndex, prefix);
            }

            return new ParsedTextSubtitle
            {
                Format = format,
                RawContent = content,
                Entries = entries,
                InternalModel = new LineBasedModel { Lines = lines, Mapped = mapped, Separator = sep }
            };
        }

        private static string ApplyLineBased(ParsedTextSubtitle parsed, IReadOnlyDictionary<int, string> translations, SubtitleOutputMode mode)
        {
            var model = (LineBasedModel)parsed.InternalModel;
            var outLines = new List<string>(model.Lines);

            foreach (var kv in model.Mapped)
            {
                var lineIdx = kv.Key;
                var (entryIdx, prefix) = kv.Value;
                if (!translations.TryGetValue(entryIdx, out var rawTrans) || string.IsNullOrWhiteSpace(rawTrans))
                {
                    continue;
                }

                var entry = parsed.Entries[entryIdx];
                var restored = RestorePlaceholders(rawTrans, entry.InlineTags).Replace("\r\n", " ").Replace("\n", " ").Trim();
                var merged = MergeBilingual(restored, entry.OriginalText, mode, model.Separator);
                outLines[lineIdx] = prefix + merged;
            }

            return string.Join("\n", outLines);
        }
        #endregion

        #region TTML & SAMI
        private sealed class RegexSpanModel
        {
            public List<(int Start, int Length, string Open, string Close, int EntryIndex)> Spans { get; init; } = new();
        }

        private static ParsedTextSubtitle ParseTtml(string content) => ParseRegexSpan(content, "TTML", TtmlParagraphRegex);
        private static ParsedTextSubtitle ParseSami(string content) => ParseRegexSpan(content, "SMI", SamiTextRegex);

        private static ParsedTextSubtitle ParseRegexSpan(string content, string format, Regex regex)
        {
            var entries = new List<TextSubtitleEntry>();
            var spans = new List<(int, int, string, string, int)>();

            foreach (Match m in regex.Matches(content))
            {
                var open = m.Groups[1].Value;
                var inner = m.Groups[2].Value;
                var close = m.Groups.Count > 3 ? m.Groups[3].Value : string.Empty;
                var plain = Regex.Replace(inner, "<[^>]+>", string.Empty).Replace("&nbsp;", " ").Trim();
                if (string.IsNullOrWhiteSpace(plain)) continue;

                var entry = CreateEntry(entries.Count, inner.Trim());
                entries.Add(entry);
                spans.Add((m.Index, m.Length, open, close, entry.EntryIndex));
            }

            return new ParsedTextSubtitle
            {
                Format = format,
                RawContent = content,
                Entries = entries,
                InternalModel = new RegexSpanModel { Spans = spans }
            };
        }

        private static string ApplyRegexSpan(ParsedTextSubtitle parsed, IReadOnlyDictionary<int, string> translations, SubtitleOutputMode mode, string brTag)
        {
            var model = (RegexSpanModel)parsed.InternalModel;
            var sb = new StringBuilder(parsed.RawContent.Length + 1024);
            var cursor = 0;

            foreach (var (start, length, open, close, entryIdx) in model.Spans)
            {
                if (start > cursor)
                {
                    sb.Append(parsed.RawContent, cursor, start - cursor);
                }

                if (translations.TryGetValue(entryIdx, out var rawTrans) && !string.IsNullOrWhiteSpace(rawTrans))
                {
                    var entry = parsed.Entries[entryIdx];
                    var restored = RestorePlaceholders(rawTrans, entry.InlineTags).Replace("\r\n", brTag).Replace("\n", brTag);
                    var merged = MergeBilingual(restored, entry.OriginalText, mode, brTag);
                    sb.Append(open).Append(merged).Append(close);
                }
                else
                {
                    sb.Append(parsed.RawContent, start, length);
                }

                cursor = start + length;
            }

            if (cursor < parsed.RawContent.Length)
            {
                sb.Append(parsed.RawContent, cursor, parsed.RawContent.Length - cursor);
            }

            return sb.ToString();
        }
        #endregion

        private static TextSubtitleEntry CreateEntry(int index, string text)
        {
            var tags = new List<string>();
            var placeholderText = SrtInlineTagRegex.Replace(text, m =>
            {
                var idx = tags.Count;
                tags.Add(m.Value);
                return $"⟪T{idx}⟫";
            }).Replace("\n", "⟪NL⟫");

            return new TextSubtitleEntry
            {
                EntryIndex = index,
                OriginalText = text,
                PlaceholderText = placeholderText,
                InlineTags = tags
            };
        }

        private static string RestorePlaceholders(string translated, List<string> tags)
        {
            var res = translated.Replace("⟪NL⟫", "\n");
            res = PlaceholderRegex.Replace(res, m =>
            {
                if (int.TryParse(m.Groups[1].Value, out var idx) && idx >= 0 && idx < tags.Count)
                {
                    return tags[idx];
                }

                return string.Empty;
            });
            return res.Trim();
        }

        private static string MergeBilingual(string translated, string original, SubtitleOutputMode mode, string lineSep)
        {
            var normTrans = translated.Replace("\r\n", "\n").Replace("\n", lineSep);
            var normOrig = original.Replace("\r\n", "\n").Replace("\n", lineSep);
            return mode switch
            {
                SubtitleOutputMode.TranslatedOnly => normTrans,
                SubtitleOutputMode.BilingualOriginalTop => $"{normOrig}{lineSep}{normTrans}",
                _ => $"{normTrans}{lineSep}{normOrig}"
            };
        }
    }
}
