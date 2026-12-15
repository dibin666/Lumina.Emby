using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.Subtitle
{
    public sealed class AssTranslatableEntry
    {
        public int EntryIndex { get; init; }
        public int LineIndex { get; init; }
        public string PrefixBeforeText { get; init; } = string.Empty;
        public string LeadingTags { get; init; } = string.Empty;
        public string OriginalBodyWithTags { get; init; } = string.Empty;
        public string OriginalPlainText { get; init; } = string.Empty;
        public string PlaceholderText { get; init; } = string.Empty;
        public List<string> InlineTags { get; init; } = new();
        public bool HasKaraokeTags { get; init; }
    }

    public sealed class AssDocument
    {
        public List<string> Lines { get; init; } = new();
        public string NewLine { get; init; } = "\r\n";
        public List<AssTranslatableEntry> Entries { get; init; } = new();
    }

    /// <summary>
    /// Effect-preserving ASS/SSA subtitle processor.
    /// Keeps all non-event sections ([Script Info], [V4+ Styles], [Fonts], [Graphics], etc.),
    /// Comment lines, vector drawings (\p1/\p2/\p4...), and ALL ASS override effects (\pos, \move,
    /// \fad, \t, \frz, \c, \bord, \shad, \blur, \an, \clip, inline colors, karaoke style/fade) intact.
    /// </summary>
    public static class AssSubtitleProcessor
    {
        private static readonly Regex OverrideBlockRegex = new(@"\{[^}]*\}", RegexOptions.Compiled);
        private static readonly Regex VectorDrawingTagRegex = new(@"\\p([1-9]\d*)", RegexOptions.Compiled);
        private static readonly Regex KaraokeTagRegex = new(@"\\(?:kf|ko|kt|k|K)\d+", RegexOptions.Compiled);
        private static readonly Regex PlaceholderRegex = new(@"⟪T(\d+)⟫", RegexOptions.Compiled);
        private static readonly Regex NewLinePlaceholderRegex = new(@"⟪NL⟫", RegexOptions.Compiled);

        public static AssDocument Parse(string content)
        {
            var newLine = content.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var rawLines = content.Replace("\r\n", "\n").Split('\n');
            var lines = new List<string>(rawLines);
            var entries = new List<AssTranslatableEntry>();

            var inEvents = false;
            var textFieldIndex = 9; // Default ASS v4+: Layer,Start,End,Style,Name,MarginL,MarginR,MarginV,Effect,Text

            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                var trimmed = line.Trim();

                if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
                {
                    inEvents = string.Equals(trimmed, "[Events]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                if (!inEvents)
                {
                    continue;
                }

                if (trimmed.StartsWith("Format:", StringComparison.OrdinalIgnoreCase))
                {
                    var fmtFields = trimmed.Substring("Format:".Length)
                        .Split(',')
                        .Select(f => f.Trim())
                        .ToArray();
                    for (var f = 0; f < fmtFields.Length; f++)
                    {
                        if (string.Equals(fmtFields[f], "Text", StringComparison.OrdinalIgnoreCase))
                        {
                            textFieldIndex = f;
                            break;
                        }
                    }

                    continue;
                }

                if (!trimmed.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase))
                {
                    continue; // Preserve Comment:, Picture:, Sound:, Movie:, Command: verbatim
                }

                if (!TrySplitDialogueLine(line, textFieldIndex, out var prefixBeforeText, out var rawText))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(rawText))
                {
                    continue;
                }

                // Skip ASS vector drawings (\p1, \p2, \p4...) verbatim — never translate shape paths!
                if (IsVectorDrawingLine(rawText))
                {
                    continue;
                }

                // Extract consecutive leading override blocks e.g. {\an8\pos(640,120)}{\fad(250,250)}
                var leadingLen = 0;
                while (leadingLen < rawText.Length && rawText[leadingLen] == '{')
                {
                    var closeIdx = rawText.IndexOf('}', leadingLen + 1);
                    if (closeIdx < 0)
                    {
                        break;
                    }

                    leadingLen = closeIdx + 1;
                }

                var rawLeading = rawText.Substring(0, leadingLen);
                var body = rawText.Substring(leadingLen);

                // Detect karaoke tags (\k, \kf, \ko, \K) in either leading or body
                var hasKaraoke = KaraokeTagRegex.IsMatch(rawLeading) || KaraokeTagRegex.IsMatch(body);

                // Keep non-karaoke leading effects intact; if karaoke, strip only \k timing from leading while keeping \fad, \pos, \c, \an, etc.
                var preservedLeading = hasKaraoke ? StripKaraokeTagsFromOverride(rawLeading) : rawLeading;

                string placeholderText;
                var inlineTags = new List<string>();
                string plainText;

                if (hasKaraoke)
                {
                    // For karaoke lines, strip \k timing blocks from body so LLM translates coherent lyrics
                    var stripped = OverrideBlockRegex.Replace(body, m =>
                    {
                        var cleaned = StripKaraokeTagsFromOverride(m.Value);
                        return cleaned;
                    });
                    plainText = OverrideBlockRegex.Replace(body, string.Empty).Replace(@"\N", "\n").Replace(@"\n", "\n").Trim();
                    placeholderText = BuildPlaceholderText(stripped, inlineTags);
                }
                else
                {
                    plainText = OverrideBlockRegex.Replace(body, string.Empty).Replace(@"\N", "\n").Replace(@"\n", "\n").Trim();
                    placeholderText = BuildPlaceholderText(body, inlineTags);
                }

                // Skip lines with no visible text (pure override tags or whitespace)
                if (string.IsNullOrWhiteSpace(plainText))
                {
                    continue;
                }

                entries.Add(new AssTranslatableEntry
                {
                    EntryIndex = entries.Count,
                    LineIndex = i,
                    PrefixBeforeText = prefixBeforeText,
                    LeadingTags = preservedLeading,
                    OriginalBodyWithTags = body,
                    OriginalPlainText = plainText,
                    PlaceholderText = placeholderText,
                    InlineTags = inlineTags,
                    HasKaraokeTags = hasKaraoke
                });
            }

            return new AssDocument
            {
                Lines = lines,
                NewLine = newLine,
                Entries = entries
            };
        }

        public static string ApplyTranslations(
            AssDocument doc,
            IReadOnlyDictionary<int, string> translations,
            SubtitleOutputMode mode)
        {
            var outputLines = new List<string>(doc.Lines);

            foreach (var entry in doc.Entries)
            {
                if (!translations.TryGetValue(entry.EntryIndex, out var rawTranslated) ||
                    string.IsNullOrWhiteSpace(rawTranslated))
                {
                    continue;
                }

                var restoredTranslated = RestoreInlineTags(rawTranslated, entry.InlineTags);
                restoredTranslated = SanitizeAssLineText(restoredTranslated);

                // Clean original body for secondary line in bilingual mode
                var cleanOriginalForBilingual = entry.HasKaraokeTags
                    ? SanitizeAssLineText(entry.OriginalPlainText.Replace("\n", @"\N"))
                    : SanitizeAssLineText(entry.OriginalBodyWithTags);

                string finalText;
                switch (mode)
                {
                    case SubtitleOutputMode.TranslatedOnly:
                        finalText = entry.LeadingTags + restoredTranslated;
                        break;

                    case SubtitleOutputMode.BilingualOriginalTop:
                        finalText = $"{entry.LeadingTags}{cleanOriginalForBilingual}\\N{{\\fscx82\\fscy82}}{restoredTranslated}";
                        break;

                    case SubtitleOutputMode.BilingualTranslatedTop:
                    default:
                        finalText = $"{entry.LeadingTags}{restoredTranslated}\\N{{\\fscx82\\fscy82}}{cleanOriginalForBilingual}";
                        break;
                }

                outputLines[entry.LineIndex] = entry.PrefixBeforeText + finalText;
            }

            return string.Join(doc.NewLine, outputLines);
        }

        private static bool TrySplitDialogueLine(string line, int textFieldIndex, out string prefixBeforeText, out string text)
        {
            prefixBeforeText = string.Empty;
            text = string.Empty;

            var colonIdx = line.IndexOf(':');
            if (colonIdx < 0)
            {
                return false;
            }

            var commaCount = 0;
            var pos = colonIdx + 1;
            while (pos < line.Length && commaCount < textFieldIndex)
            {
                if (line[pos] == ',')
                {
                    commaCount++;
                }

                pos++;
            }

            if (commaCount < textFieldIndex)
            {
                return false;
            }

            prefixBeforeText = line.Substring(0, pos);
            text = line.Substring(pos);
            return true;
        }

        private static bool IsVectorDrawingLine(string rawText)
        {
            foreach (Match m in OverrideBlockRegex.Matches(rawText))
            {
                if (VectorDrawingTagRegex.IsMatch(m.Value))
                {
                    return true;
                }
            }

            return false;
        }

        private static string StripKaraokeTagsFromOverride(string block)
        {
            if (string.IsNullOrEmpty(block))
            {
                return string.Empty;
            }

            var cleaned = KaraokeTagRegex.Replace(block, string.Empty);
            // Remove empty {} blocks left behind after stripping karaoke timing
            cleaned = cleaned.Replace("{}", string.Empty);
            return cleaned;
        }

        private static string BuildPlaceholderText(string body, List<string> inlineTags)
        {
            var withTagPlaceholders = OverrideBlockRegex.Replace(body, m =>
            {
                var idx = inlineTags.Count;
                inlineTags.Add(m.Value);
                return $"⟪T{idx}⟫";
            });

            return withTagPlaceholders
                .Replace(@"\N", "⟪NL⟫")
                .Replace(@"\n", "⟪NL⟫");
        }

        private static string RestoreInlineTags(string translated, List<string> inlineTags)
        {
            var result = NewLinePlaceholderRegex.Replace(translated, @"\N");
            result = PlaceholderRegex.Replace(result, m =>
            {
                if (int.TryParse(m.Groups[1].Value, out var idx) && idx >= 0 && idx < inlineTags.Count)
                {
                    return inlineTags[idx];
                }

                return string.Empty;
            });

            // Remove any stray unindexed placeholder markers
            result = result.Replace("⟪NL⟫", @"\N");
            return result;
        }

        private static string SanitizeAssLineText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            // Never allow literal CR/LF inside an ASS Dialogue line — convert to \N
            return text
                .Replace("\r\n", @"\N")
                .Replace("\r", @"\N")
                .Replace("\n", @"\N")
                .Trim();
        }
    }
}
