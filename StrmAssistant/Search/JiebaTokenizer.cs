using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace StrmAssistant.Search
{
    /// <summary>
    /// High-accuracy hybrid Chinese tokenizer:
    /// 1. Embedded Jieba DAG maximum-probability segmentation (dict.txt.big, 568k+ Simplified & Traditional words)
    /// 2. Search-engine subword decomposition (CutForSearch)
    /// 3. CJK Bigram + Edge Unigram expansion (top-ranked in cjk-fts-bench for 100% exact substring recall)
    /// </summary>
    public sealed class JiebaTokenizer
    {
        private static readonly Lazy<JiebaTokenizer> LazyInstance = new(() => new JiebaTokenizer());
        public static JiebaTokenizer Instance => LazyInstance.Value;

        private readonly Dictionary<string, double> _logProb = new(StringComparer.Ordinal);
        private readonly HashSet<string> _prefixes = new(StringComparer.Ordinal);
        private readonly double _minLogProb;
        private readonly int _maxWordLen;

        private JiebaTokenizer()
        {
            var rawFreqs = new Dictionary<string, long>(600000, StringComparer.Ordinal);
            long totalFreq = 0;
            var maxLen = 2;

            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("StrmAssistant.Resources.jieba_dict.txt.gz");
            if (stream != null)
            {
                using var gzip = new GZipStream(stream, CompressionMode.Decompress);
                using var reader = new StreamReader(gzip, Encoding.UTF8);
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var sp = line.IndexOf(' ');
                    if (sp <= 0)
                    {
                        continue;
                    }

                    var word = line.Substring(0, sp);
                    if (!long.TryParse(line.AsSpan(sp + 1), out var freq) || freq <= 0)
                    {
                        continue;
                    }

                    rawFreqs[word] = freq;
                    totalFreq += freq;
                    if (word.Length > maxLen)
                    {
                        maxLen = word.Length;
                    }
                }
            }

            _maxWordLen = Math.Min(maxLen, 8);
            var logTotal = Math.Log(Math.Max(totalFreq, 1));
            var minProb = -20.0;

            foreach (var kv in rawFreqs)
            {
                var lp = Math.Log(kv.Value) - logTotal;
                _logProb[kv.Key] = lp;
                if (lp < minProb)
                {
                    minProb = lp;
                }

                for (var len = 1; len < kv.Key.Length; len++)
                {
                    _prefixes.Add(kv.Key.Substring(0, len));
                }
            }

            _minLogProb = minProb - 2.0;
        }

        public static bool IsCjkChar(char c)
        {
            return (c >= '\u4E00' && c <= '\u9FFF')
                || (c >= '\u3400' && c <= '\u4DBF')
                || (c >= '\uF900' && c <= '\uFAFF');
        }

        /// <summary>
        /// DAG dynamic-programming maximum-probability segmentation for a pure CJK span.
        /// </summary>
        public List<string> CutCjkSpan(string span)
        {
            var result = new List<string>();
            var n = span.Length;
            if (n == 0)
            {
                return result;
            }

            if (n == 1)
            {
                result.Add(span);
                return result;
            }

            // Build DAG edges: for each index i, list of valid end indices (exclusive)
            var dag = new List<int>[n];
            for (var i = 0; i < n; i++)
            {
                var edges = new List<int>(4) { i + 1 };
                var maxEnd = Math.Min(n, i + _maxWordLen);
                for (var end = i + 2; end <= maxEnd; end++)
                {
                    var sub = span.Substring(i, end - i);
                    if (_logProb.ContainsKey(sub))
                    {
                        edges.Add(end);
                    }
                    else if (!_prefixes.Contains(sub))
                    {
                        break;
                    }
                }

                dag[i] = edges;
            }

            // Reverse DP to find maximum-probability path
            var bestScore = new double[n + 1];
            var bestNext = new int[n];
            bestScore[n] = 0.0;

            for (var i = n - 1; i >= 0; i--)
            {
                var maxScore = double.NegativeInfinity;
                var chosenEnd = i + 1;
                foreach (var end in dag[i])
                {
                    double wordProb;
                    if (end == i + 1)
                    {
                        wordProb = _minLogProb;
                    }
                    else
                    {
                        wordProb = _logProb.TryGetValue(span.Substring(i, end - i), out var p) ? p : _minLogProb;
                    }

                    var score = wordProb + bestScore[end];
                    if (score > maxScore)
                    {
                        maxScore = score;
                        chosenEnd = end;
                    }
                }

                bestScore[i] = maxScore;
                bestNext[i] = chosenEnd;
            }

            var pos = 0;
            while (pos < n)
            {
                var next = bestNext[pos];
                result.Add(span.Substring(pos, next - pos));
                pos = next;
            }

            return result;
        }

        /// <summary>
        /// Search-engine mode segmentation: emits DAG words + internal 2/3-char dictionary subwords
        /// and ASCII/digit tokens.
        /// </summary>
        public List<string> CutForSearch(string text)
        {
            var tokens = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return tokens;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var i = 0;
            var n = text.Length;

            while (i < n)
            {
                if (IsCjkChar(text[i]))
                {
                    var start = i;
                    while (i < n && IsCjkChar(text[i]))
                    {
                        i++;
                    }

                    var span = text.Substring(start, i - start);
                    var words = CutCjkSpan(span);
                    foreach (var w in words)
                    {
                        if (seen.Add(w))
                        {
                            tokens.Add(w);
                        }

                        if (w.Length > 2)
                        {
                            for (var j = 0; j <= w.Length - 2; j++)
                            {
                                var sub2 = w.Substring(j, 2);
                                if (_logProb.ContainsKey(sub2) && seen.Add(sub2))
                                {
                                    tokens.Add(sub2);
                                }
                            }
                        }

                        if (w.Length > 3)
                        {
                            for (var j = 0; j <= w.Length - 3; j++)
                            {
                                var sub3 = w.Substring(j, 3);
                                if (_logProb.ContainsKey(sub3) && seen.Add(sub3))
                                {
                                    tokens.Add(sub3);
                                }
                            }
                        }
                    }
                }
                else if (char.IsLetterOrDigit(text[i]))
                {
                    var start = i;
                    while (i < n && !IsCjkChar(text[i]) && char.IsLetterOrDigit(text[i]))
                    {
                        i++;
                    }

                    var word = text.Substring(start, i - start).ToLowerInvariant();
                    if (seen.Add(word))
                    {
                        tokens.Add(word);
                    }
                }
                else
                {
                    i++;
                }
            }

            return tokens;
        }

        /// <summary>
        /// Produces overlapping CJK bigrams + individual unigrams (app_bigram_edge) to guarantee
        /// 100% exact substring recall even for rare names or single-character queries.
        /// </summary>
        public static List<string> ExtractCjkNgrams(string text)
        {
            var tokens = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return tokens;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var i = 0;
            var n = text.Length;
            while (i < n)
            {
                if (!IsCjkChar(text[i]))
                {
                    i++;
                    continue;
                }

                var start = i;
                while (i < n && IsCjkChar(text[i]))
                {
                    i++;
                }

                var len = i - start;
                for (var k = 0; k < len; k++)
                {
                    var uni = text.Substring(start + k, 1);
                    if (seen.Add(uni))
                    {
                        tokens.Add(uni);
                    }

                    if (k + 1 < len)
                    {
                        var bi = text.Substring(start + k, 2);
                        if (seen.Add(bi))
                        {
                            tokens.Add(bi);
                        }
                    }
                }
            }

            return tokens;
        }
    }
}
