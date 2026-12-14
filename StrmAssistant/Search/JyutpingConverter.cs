using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using ToolGood.Words;

namespace StrmAssistant.Search
{
    /// <summary>
    /// Cantonese Jyutping (粤拼) converter backed by embedded Rime jyut6ping3.chars dictionary (25,000+ chars).
    /// Automatically resolves both Simplified and Traditional Hanzi.
    /// </summary>
    public sealed class JyutpingConverter
    {
        private static readonly Lazy<JyutpingConverter> LazyInstance = new(() => new JyutpingConverter());
        public static JyutpingConverter Instance => LazyInstance.Value;

        private readonly Dictionary<char, string[]> _charMap = new(26000);

        private JyutpingConverter()
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("StrmAssistant.Resources.jyutping.txt.gz");
            if (stream == null)
            {
                return;
            }

            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip, Encoding.UTF8);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                var tab = line.IndexOf('\t');
                if (tab != 1)
                {
                    continue;
                }

                var ch = line[0];
                var vals = line.Substring(2).Split(',', StringSplitOptions.RemoveEmptyEntries);
                if (vals.Length > 0)
                {
                    _charMap[ch] = vals;
                }
            }
        }

        public string[] GetCharJyutpings(char ch)
        {
            if (_charMap.TryGetValue(ch, out var direct))
            {
                return direct;
            }

            // Try converting Simplified -> Traditional (Rime Cantonese dictionary is primarily Traditional)
            var trad = WordsHelper.ToTraditionalChinese(ch.ToString());
            if (!string.IsNullOrEmpty(trad) && trad[0] != ch && _charMap.TryGetValue(trad[0], out var fromTrad))
            {
                return fromTrad;
            }

            // Try converting Traditional -> Simplified as fallback
            var simp = WordsHelper.ToSimplifiedChinese(ch.ToString());
            if (!string.IsNullOrEmpty(simp) && simp[0] != ch && _charMap.TryGetValue(simp[0], out var fromSimp))
            {
                return fromSimp;
            }

            return Array.Empty<string>();
        }

        /// <summary>
        /// Converts a Chinese text into up to maxVariants Cantonese Jyutping syllable sequences
        /// (handling common polyphonic characters like 生=saang/sang, 來=loi/lai).
        /// </summary>
        public List<List<string>> ConvertVariants(string text, int maxVariants = 8)
        {
            var sequences = new List<List<string>> { new List<string>() };
            if (string.IsNullOrWhiteSpace(text))
            {
                return new List<List<string>>();
            }

            var tradText = WordsHelper.ToTraditionalChinese(text);
            var useTrad = tradText.Length == text.Length;

            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (!JiebaTokenizer.IsCjkChar(ch))
                {
                    continue;
                }

                string[] jps;
                if (useTrad && _charMap.TryGetValue(tradText[i], out var tVals))
                {
                    jps = tVals;
                }
                else
                {
                    jps = GetCharJyutpings(ch);
                }

                if (jps.Length == 0)
                {
                    continue;
                }

                if (jps.Length == 1 || sequences.Count >= maxVariants)
                {
                    foreach (var seq in sequences)
                    {
                        seq.Add(jps[0]);
                    }
                }
                else
                {
                    var next = new List<List<string>>(Math.Min(sequences.Count * 2, maxVariants));
                    var take = Math.Min(jps.Length, 2);
                    foreach (var seq in sequences)
                    {
                        for (var k = 0; k < take && next.Count < maxVariants; k++)
                        {
                            var copy = new List<string>(seq.Count + 1);
                            copy.AddRange(seq);
                            copy.Add(jps[k]);
                            next.Add(copy);
                        }
                    }

                    sequences = next;
                }
            }

            return sequences[0].Count == 0 ? new List<List<string>>() : sequences;
        }
    }
}
