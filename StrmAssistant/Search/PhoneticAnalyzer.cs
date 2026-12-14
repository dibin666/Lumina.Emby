using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using StrmAssistant.Configuration;
using ToolGood.Words;

namespace StrmAssistant.Search
{
    public sealed class IndexedDocumentTokens
    {
        public string TitleExact { get; set; } = string.Empty;
        public string CjkWords { get; set; } = string.Empty;
        public string CjkNgrams { get; set; } = string.Empty;
        public string Pinyin { get; set; } = string.Empty;
        public string Jyutping { get; set; } = string.Empty;
        public string Shuangpin { get; set; } = string.Empty;
        public string ContextText { get; set; } = string.Empty;
    }

    /// <summary>
    /// Full Chinese search analyzer combining:
    /// - Simplified/Traditional normalization (ToolGood.Words)
    /// - Jieba DAG word segmentation + CJK Bigram-Edge n-grams
    /// - Mandarin Pinyin (full, suffix-prefixes, initials, polyphones, fuzzy tones/consonants)
    /// - Cantonese Jyutping (full, suffix-prefixes, initials)
    /// - Multi-layout Shuangpin (full, suffix-prefixes, syllable codes)
    /// </summary>
    public static class PhoneticAnalyzer
    {
        private static readonly Regex PunctStripRegex = new(@"[\p{P}\p{S}\s]+", RegexOptions.Compiled);

        public static string NormalizeText(string text, bool enableTraditionalSimplified)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var cleaned = text.Trim().Normalize(NormalizationForm.FormKC);
            if (enableTraditionalSimplified)
            {
                cleaned = WordsHelper.ToSimplifiedChinese(cleaned);
            }

            return cleaned.ToLowerInvariant();
        }

        public static IndexedDocumentTokens AnalyzeForIndex(
            string name,
            string originalTitle,
            string seriesName,
            string extraContext,
            PluginConfiguration config)
        {
            var doc = new IndexedDocumentTokens();
            var normName = NormalizeText(name, config.EnableTraditionalSimplified);
            var normOrig = NormalizeText(originalTitle, config.EnableTraditionalSimplified);
            var normSeries = NormalizeText(seriesName, config.EnableTraditionalSimplified);

            var exactTokens = new HashSet<string>(StringComparer.Ordinal);
            AddExactVariants(exactTokens, name, normName);
            if (!string.IsNullOrEmpty(normOrig) && normOrig != normName)
            {
                AddExactVariants(exactTokens, originalTitle, normOrig);
            }

            doc.TitleExact = string.Join(' ', exactTokens);

            var combinedPrimary = string.IsNullOrEmpty(normOrig) || normOrig == normName
                ? normName
                : normName + " " + normOrig;

            // 1. Jieba Search-Mode Segmentation
            var jiebaWords = JiebaTokenizer.Instance.CutForSearch(combinedPrimary);
            doc.CjkWords = string.Join(' ', jiebaWords);

            // 2. CJK Bigrams + Edge Unigrams (100% substring recall)
            var ngrams = JiebaTokenizer.ExtractCjkNgrams(combinedPrimary);
            doc.CjkNgrams = string.Join(' ', ngrams);

            // 3. Mandarin Pinyin (Full + Suffixes + Initials + Fuzzy)
            var syllables = ExtractPinyinSyllables(normName);
            if (config.EnablePinyin)
            {
                var pyTokens = new HashSet<string>(StringComparer.Ordinal);
                AddSyllableIndexTokens(pyTokens, syllables, includeInitials: true);

                if (config.EnableFuzzyPinyin)
                {
                    var fuzzySyls = syllables.Select(ApplyFuzzyPinyin).ToList();
                    AddSyllableIndexTokens(pyTokens, fuzzySyls, includeInitials: true);
                }

                // Also add polyphone character alternate syllables
                AddPolyphoneTokens(pyTokens, normName);

                if (!string.IsNullOrEmpty(normOrig) && normOrig != normName)
                {
                    var origSyls = ExtractPinyinSyllables(normOrig);
                    AddSyllableIndexTokens(pyTokens, origSyls, includeInitials: true);
                }

                doc.Pinyin = string.Join(' ', pyTokens);
            }

            // 4. Cantonese Jyutping (Full + Suffixes + Initials across common polyphonic variants)
            if (config.EnableJyutping)
            {
                var jpTokens = new HashSet<string>(StringComparer.Ordinal);
                foreach (var variant in JyutpingConverter.Instance.ConvertVariants(name ?? string.Empty))
                {
                    AddSyllableIndexTokens(jpTokens, variant, includeInitials: true);
                }

                if (!string.IsNullOrEmpty(originalTitle) && originalTitle != name)
                {
                    foreach (var variant in JyutpingConverter.Instance.ConvertVariants(originalTitle, maxVariants: 4))
                    {
                        AddSyllableIndexTokens(jpTokens, variant, includeInitials: true);
                    }
                }

                doc.Jyutping = string.Join(' ', jpTokens);
            }

            // 5. Shuangpin (Configured scheme or AllCommon)
            if (config.EnableShuangpin && syllables.Count > 0)
            {
                var spTokens = new HashSet<string>(StringComparer.Ordinal);
                foreach (var scheme in ShuangpinConverter.ExpandSchemes(config.ShuangpinScheme))
                {
                    var spCodes = ShuangpinConverter.EncodeSyllables(syllables, scheme);
                    AddSyllableIndexTokens(spTokens, spCodes, includeInitials: false);
                }

                doc.Shuangpin = string.Join(' ', spTokens);
            }

            // 6. Context (Series Name, Episode code S01E01, etc.)
            var ctxTokens = new HashSet<string>(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(normSeries))
            {
                AddExactVariants(ctxTokens, seriesName, normSeries);
                foreach (var w in JiebaTokenizer.Instance.CutForSearch(normSeries))
                {
                    ctxTokens.Add(w);
                }

                foreach (var ng in JiebaTokenizer.ExtractCjkNgrams(normSeries))
                {
                    ctxTokens.Add(ng);
                }

                var seriesSyls = ExtractPinyinSyllables(normSeries);
                if (config.EnablePinyin)
                {
                    AddSyllableIndexTokens(ctxTokens, seriesSyls, includeInitials: true);
                }

                if (config.EnableJyutping)
                {
                    foreach (var variant in JyutpingConverter.Instance.ConvertVariants(seriesName, maxVariants: 4))
                    {
                        AddSyllableIndexTokens(ctxTokens, variant, includeInitials: true);
                    }
                }

                if (config.EnableShuangpin && seriesSyls.Count > 0)
                {
                    foreach (var scheme in ShuangpinConverter.ExpandSchemes(config.ShuangpinScheme))
                    {
                        AddSyllableIndexTokens(ctxTokens, ShuangpinConverter.EncodeSyllables(seriesSyls, scheme), includeInitials: false);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(extraContext))
            {
                foreach (var part in extraContext.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    ctxTokens.Add(part);
                }
            }

            doc.ContextText = string.Join(' ', ctxTokens);
            return doc;
        }

        /// <summary>
        /// Builds an FTS5 MATCH query string for the given user search term.
        /// </summary>
        public static string BuildFtsQuery(string rawQuery, PluginConfiguration config)
        {
            if (string.IsNullOrWhiteSpace(rawQuery))
            {
                return string.Empty;
            }

            // Clean input method apostrophes (e.g. "xue'sheng'hui" -> "xueshenghui")
            var cleaned = rawQuery.Replace("'", "").Replace("’", "").Trim();
            var normalized = NormalizeText(cleaned, config.EnableTraditionalSimplified);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return string.Empty;
            }

            // Split into contiguous CJK runs and ASCII/alphanumeric words
            var clauses = new List<string>();
            var i = 0;
            var n = normalized.Length;

            while (i < n)
            {
                if (JiebaTokenizer.IsCjkChar(normalized[i]))
                {
                    var start = i;
                    while (i < n && JiebaTokenizer.IsCjkChar(normalized[i]))
                    {
                        i++;
                    }

                    var cjkRun = normalized.Substring(start, i - start);
                    var subClause = BuildCjkClause(cjkRun);
                    if (!string.IsNullOrEmpty(subClause))
                    {
                        clauses.Add(subClause);
                    }
                }
                else if (char.IsLetterOrDigit(normalized[i]) || normalized[i] == ';')
                {
                    var start = i;
                    while (i < n && !JiebaTokenizer.IsCjkChar(normalized[i]) &&
                           (char.IsLetterOrDigit(normalized[i]) || normalized[i] == ';'))
                    {
                        i++;
                    }

                    var word = normalized.Substring(start, i - start);
                    var asciiClause = BuildAsciiClause(word, config);
                    if (!string.IsNullOrEmpty(asciiClause))
                    {
                        clauses.Add(asciiClause);
                    }
                }
                else
                {
                    i++;
                }
            }

            return clauses.Count == 0 ? string.Empty : string.Join(" AND ", clauses);
        }

        private static string BuildCjkClause(string cjkRun)
        {
            if (cjkRun.Length == 1)
            {
                return $"\"{EscapeFts(cjkRun)}\"";
            }

            // Require all overlapping bigrams so exact substring order & continuity are enforced with 100% recall
            var parts = new List<string>();
            for (var k = 0; k < cjkRun.Length - 1; k++)
            {
                var bi = cjkRun.Substring(k, 2);
                parts.Add($"\"{EscapeFts(bi)}\"");
            }

            return parts.Count == 1 ? parts[0] : "(" + string.Join(" AND ", parts) + ")";
        }

        private static string BuildAsciiClause(string word, PluginConfiguration config)
        {
            // Keep letters, digits, and semicolon (Microsoft/Sogou shuangpin uses ';')
            var safe = new string(word.Where(c => char.IsLetterOrDigit(c)).ToArray());
            if (string.IsNullOrEmpty(safe))
            {
                return string.Empty;
            }

            var variants = new HashSet<string>(StringComparer.Ordinal) { safe };
            if (config.EnableFuzzyPinyin && safe.All(char.IsLetter))
            {
                var fuzzy = ApplyFuzzyPinyin(safe);
                if (!string.IsNullOrEmpty(fuzzy))
                {
                    variants.Add(fuzzy);
                }
            }

            if (variants.Count == 1)
            {
                return $"\"{EscapeFts(safe)}\"*";
            }

            return "(" + string.Join(" OR ", variants.Select(v => $"\"{EscapeFts(v)}\"*")) + ")";
        }

        private static string EscapeFts(string token)
        {
            return token.Replace("\"", "\"\"");
        }

        private static void AddExactVariants(HashSet<string> target, string raw, string norm)
        {
            if (!string.IsNullOrWhiteSpace(norm))
            {
                target.Add(norm);
                var stripped = PunctStripRegex.Replace(norm, "");
                if (!string.IsNullOrEmpty(stripped))
                {
                    target.Add(stripped);
                }
            }

            if (!string.IsNullOrWhiteSpace(raw))
            {
                var lowerRaw = raw.Trim().ToLowerInvariant();
                if (lowerRaw != norm)
                {
                    target.Add(lowerRaw);
                }
            }
        }

        private static List<string> ExtractPinyinSyllables(string text)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return list;
            }

            // Use ToolGood.Words phrase-aware Pinyin (space-separated) for high polyphone accuracy
            var sb = new StringBuilder();
            foreach (var c in text)
            {
                if (JiebaTokenizer.IsCjkChar(c))
                {
                    sb.Append(c);
                }
                else if (sb.Length > 0)
                {
                    FlushPinyinChunk(sb.ToString(), list);
                    sb.Clear();
                }
            }

            if (sb.Length > 0)
            {
                FlushPinyinChunk(sb.ToString(), list);
            }

            return list;
        }

        private static void FlushPinyinChunk(string cjkChunk, List<string> target)
        {
            var pyStr = WordsHelper.GetPinyin(cjkChunk, " ");
            if (string.IsNullOrWhiteSpace(pyStr))
            {
                return;
            }

            foreach (var part in pyStr.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var clean = part.Trim().ToLowerInvariant();
                if (clean.Length > 0 && clean.All(c => c >= 'a' && c <= 'z'))
                {
                    target.Add(clean);
                }
            }
        }

        private static void AddPolyphoneTokens(HashSet<string> target, string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var count = 0;
            foreach (var c in text)
            {
                if (!JiebaTokenizer.IsCjkChar(c))
                {
                    continue;
                }

                var all = WordsHelper.GetAllPinyin(c);
                if (all == null || all.Count <= 1)
                {
                    continue;
                }

                foreach (var py in all)
                {
                    var clean = py.Trim().ToLowerInvariant();
                    if (clean.Length > 0)
                    {
                        target.Add(clean);
                    }
                }

                if (++count >= 24)
                {
                    break;
                }
            }
        }

        /// <summary>
        /// Emits individual syllables + concatenated suffix tokens starting at each syllable position
        /// (up to 16 positions) + initial-letter suffix tokens so FTS5 prefix queries ("term*") match
        /// from ANY syllable boundary instantaneously without LIKE scans!
        /// </summary>
        private static void AddSyllableIndexTokens(HashSet<string> target, IReadOnlyList<string> syllables, bool includeInitials)
        {
            if (syllables == null || syllables.Count == 0)
            {
                return;
            }

            var count = Math.Min(syllables.Count, 24);
            for (var i = 0; i < count; i++)
            {
                if (!string.IsNullOrEmpty(syllables[i]))
                {
                    target.Add(syllables[i]);
                }
            }

            // Suffix concatenations for arbitrary starting-character matching
            var sb = new StringBuilder();
            for (var start = 0; start < Math.Min(count, 16); start++)
            {
                sb.Clear();
                for (var j = start; j < count; j++)
                {
                    sb.Append(syllables[j]);
                    if (sb.Length >= 48)
                    {
                        break;
                    }
                }

                if (sb.Length > 0)
                {
                    // Replace ';' with '' or keep alphanumeric-friendly variant for FTS5 unicode61
                    var full = sb.ToString();
                    target.Add(full);
                    if (full.Contains(';'))
                    {
                        target.Add(full.Replace(";", ""));
                    }
                }
            }

            if (includeInitials)
            {
                var initials = new char[count];
                for (var i = 0; i < count; i++)
                {
                    initials[i] = syllables[i].Length > 0 ? syllables[i][0] : '\0';
                }

                var initStr = new string(initials.Where(c => c != '\0').ToArray());
                if (initStr.Length > 0)
                {
                    for (var start = 0; start < Math.Min(initStr.Length, 16); start++)
                    {
                        var sub = initStr.Substring(start);
                        if (sub.Length >= 2 || start == 0)
                        {
                            target.Add(sub);
                        }
                    }
                }
            }
        }

        public static string ApplyFuzzyPinyin(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return s;
            }

            var r = s;
            if (r.StartsWith("zh", StringComparison.Ordinal)) r = "z" + r.Substring(2);
            else if (r.StartsWith("ch", StringComparison.Ordinal)) r = "c" + r.Substring(2);
            else if (r.StartsWith("sh", StringComparison.Ordinal)) r = "s" + r.Substring(2);

            if (r.EndsWith("ang", StringComparison.Ordinal)) r = r.Substring(0, r.Length - 1);
            else if (r.EndsWith("eng", StringComparison.Ordinal)) r = r.Substring(0, r.Length - 1);
            else if (r.EndsWith("ing", StringComparison.Ordinal)) r = r.Substring(0, r.Length - 1);

            return r;
        }
    }
}
