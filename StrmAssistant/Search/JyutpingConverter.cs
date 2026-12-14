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
        /// Converts a Chinese text into primary Jyutping syllable sequence plus alternate readings for polyphones.
        /// </summary>
        public (List<string> PrimarySyllables, List<string> AllSyllables) Convert(string text)
        {
            var primary = new List<string>();
            var all = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return (primary, all);
            }

            // Convert phrase to Traditional first for better Cantonese character mapping
            var tradText = WordsHelper.ToTraditionalChinese(text);
            var useTrad = tradText.Length == text.Length;

            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (!JiebaTokenizer.IsCjkChar(ch))
                {
                    continue;
                }

                string[] jps = null;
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

                primary.Add(jps[0]);
                // Keep up to top 2 common readings to avoid excessive noise
                var take = Math.Min(jps.Length, 2);
                for (var k = 0; k < take; k++)
                {
                    all.Add(jps[k]);
                }
            }

            return (primary, all);
        }
    }
}
