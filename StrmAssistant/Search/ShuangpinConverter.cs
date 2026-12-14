using System;
using System.Collections.Generic;
using StrmAssistant.Configuration;

namespace StrmAssistant.Search
{
    /// <summary>
    /// Deterministic Mandarin Pinyin -> Shuangpin (双拼) encoder supporting all 7 mainstream layouts:
    /// 小鹤 (Xiaohe), 自然码 (Ziranma), 微软 (Microsoft), 搜狗 (Sogou), 智能ABC (SmartABC), 紫光 (Ziguang), 拼音加加 (PinyinPP).
    /// </summary>
    public static class ShuangpinConverter
    {
        private sealed class LayoutTable
        {
            public Dictionary<string, char> Initials { get; init; }
            public Dictionary<string, char> Finals { get; init; }
            public Dictionary<string, string> ZeroInitials { get; init; }
        }

        private static readonly Dictionary<ShuangpinScheme, LayoutTable> Layouts = BuildLayouts();

        private static readonly ShuangpinScheme[] CommonSchemes =
        {
            ShuangpinScheme.Xiaohe,
            ShuangpinScheme.Ziranma,
            ShuangpinScheme.Microsoft,
            ShuangpinScheme.Sogou
        };

        public static IEnumerable<ShuangpinScheme> ExpandSchemes(ShuangpinScheme scheme)
        {
            if (scheme == ShuangpinScheme.AllCommon)
            {
                return CommonSchemes;
            }

            return new[] { scheme };
        }

        /// <summary>
        /// Converts a lowercase toneless Mandarin Pinyin syllable (e.g., "xue", "sheng", "ang", "lv")
        /// into its 2-letter Shuangpin code for the specified scheme.
        /// </summary>
        public static string EncodeSyllable(string rawSyllable, ShuangpinScheme scheme)
        {
            if (string.IsNullOrWhiteSpace(rawSyllable) || !Layouts.TryGetValue(scheme, out var layout))
            {
                return string.Empty;
            }

            var s = rawSyllable.Trim().ToLowerInvariant().Replace("ü", "v").Replace("u:", "v");
            if (s.Length == 0)
            {
                return string.Empty;
            }

            // Zero-initial syllables (a, ai, an, ang, ao, e, ei, en, eng, er, o, ou)
            if (layout.ZeroInitials.TryGetValue(s, out var zeroCode))
            {
                return zeroCode;
            }

            string initial;
            string final;

            if (s.StartsWith("zh", StringComparison.Ordinal) ||
                s.StartsWith("ch", StringComparison.Ordinal) ||
                s.StartsWith("sh", StringComparison.Ordinal))
            {
                initial = s.Substring(0, 2);
                final = s.Substring(2);
            }
            else if (s[0] is 'b' or 'p' or 'm' or 'f' or 'd' or 't' or 'n' or 'l' or
                     'g' or 'k' or 'h' or 'j' or 'q' or 'x' or 'r' or 'z' or 'c' or 's' or 'y' or 'w')
            {
                initial = s.Substring(0, 1);
                final = s.Substring(1);
            }
            else
            {
                return s.Length == 2 ? s : string.Empty;
            }

            if (string.IsNullOrEmpty(final))
            {
                return string.Empty;
            }

            // Normalize j/q/x/y + u -> v rules for schemes that map ü differently, while keeping u/ue/uan/un consistent
            if ((initial is "j" or "q" or "x" or "y") && final == "ue")
            {
                final = "ue";
            }
            else if ((initial is "n" or "l") && final == "ve")
            {
                final = "ve";
            }

            if (!layout.Initials.TryGetValue(initial, out var initKey))
            {
                initKey = initial[0];
            }

            if (!layout.Finals.TryGetValue(final, out var finalKey))
            {
                // Fallback v <-> u equivalence
                var alt = final.Replace('v', 'u');
                if (!layout.Finals.TryGetValue(alt, out finalKey))
                {
                    return string.Empty;
                }
            }

            return new string(new[] { initKey, finalKey });
        }

        public static List<string> EncodeSyllables(IReadOnlyList<string> syllables, ShuangpinScheme scheme)
        {
            var result = new List<string>(syllables.Count);
            foreach (var syl in syllables)
            {
                var code = EncodeSyllable(syl, scheme);
                if (!string.IsNullOrEmpty(code))
                {
                    result.Add(code);
                }
            }

            return result;
        }

        private static Dictionary<ShuangpinScheme, LayoutTable> BuildLayouts()
        {
            var map = new Dictionary<ShuangpinScheme, LayoutTable>();

            // 1. 小鹤双拼 (Xiaohe)
            map[ShuangpinScheme.Xiaohe] = new LayoutTable
            {
                Initials = new Dictionary<string, char>
                {
                    ["zh"] = 'v', ["ch"] = 'i', ["sh"] = 'u'
                },
                Finals = new Dictionary<string, char>
                {
                    ["a"] = 'a', ["o"] = 'o', ["e"] = 'e', ["i"] = 'i', ["u"] = 'u', ["v"] = 'v',
                    ["iu"] = 'q', ["ei"] = 'w', ["uan"] = 'r', ["ue"] = 't', ["ve"] = 't', ["un"] = 'y',
                    ["uo"] = 'o', ["ie"] = 'p', ["ong"] = 's', ["iong"] = 's', ["ai"] = 'd',
                    ["en"] = 'f', ["eng"] = 'g', ["ang"] = 'h', ["an"] = 'j', ["uai"] = 'k',
                    ["ing"] = 'k', ["uang"] = 'l', ["iang"] = 'l', ["ou"] = 'z', ["ia"] = 'x',
                    ["ua"] = 'x', ["ao"] = 'c', ["ui"] = 'v', ["in"] = 'b', ["iao"] = 'n', ["ian"] = 'm'
                },
                ZeroInitials = new Dictionary<string, string>
                {
                    ["a"] = "aa", ["ai"] = "ai", ["an"] = "an", ["ang"] = "ah", ["ao"] = "ao",
                    ["e"] = "ee", ["ei"] = "ei", ["en"] = "en", ["eng"] = "eg", ["er"] = "er",
                    ["o"] = "oo", ["ou"] = "ou"
                }
            };

            // 2. 自然码 (Ziranma)
            map[ShuangpinScheme.Ziranma] = new LayoutTable
            {
                Initials = new Dictionary<string, char>
                {
                    ["zh"] = 'v', ["ch"] = 'i', ["sh"] = 'u'
                },
                Finals = new Dictionary<string, char>
                {
                    ["a"] = 'a', ["o"] = 'o', ["e"] = 'e', ["i"] = 'i', ["u"] = 'u', ["v"] = 'v',
                    ["iu"] = 'q', ["ia"] = 'w', ["ua"] = 'w', ["uan"] = 'r', ["ue"] = 't', ["ve"] = 't',
                    ["uai"] = 'y', ["ing"] = 'y', ["uo"] = 'o', ["un"] = 'p', ["ong"] = 's', ["iong"] = 's',
                    ["uang"] = 'd', ["iang"] = 'd', ["en"] = 'f', ["eng"] = 'g', ["ang"] = 'h',
                    ["an"] = 'j', ["ao"] = 'k', ["ai"] = 'l', ["ei"] = 'z', ["ie"] = 'x',
                    ["iao"] = 'c', ["ui"] = 'v', ["ou"] = 'b', ["in"] = 'n', ["ian"] = 'm'
                },
                ZeroInitials = new Dictionary<string, string>
                {
                    ["a"] = "aa", ["ai"] = "ai", ["an"] = "an", ["ang"] = "ah", ["ao"] = "ao",
                    ["e"] = "ee", ["ei"] = "ei", ["en"] = "en", ["eng"] = "eg", ["er"] = "er",
                    ["o"] = "oo", ["ou"] = "ou"
                }
            };

            // 3. 微软双拼 (Microsoft)
            map[ShuangpinScheme.Microsoft] = new LayoutTable
            {
                Initials = new Dictionary<string, char>
                {
                    ["zh"] = 'v', ["ch"] = 'i', ["sh"] = 'u'
                },
                Finals = new Dictionary<string, char>
                {
                    ["a"] = 'a', ["o"] = 'o', ["e"] = 'e', ["i"] = 'i', ["u"] = 'u', ["v"] = 'y',
                    ["iu"] = 'q', ["ia"] = 'w', ["ua"] = 'w', ["er"] = 'r', ["uan"] = 'r',
                    ["ue"] = 't', ["ve"] = 't', ["uai"] = 'y', ["uo"] = 'o', ["un"] = 'p',
                    ["ong"] = 's', ["iong"] = 's', ["uang"] = 'd', ["iang"] = 'd', ["en"] = 'f',
                    ["eng"] = 'g', ["ang"] = 'h', ["an"] = 'j', ["ao"] = 'k', ["ai"] = 'l',
                    ["ing"] = ';', ["ei"] = 'z', ["ie"] = 'x', ["iao"] = 'c', ["ui"] = 'v',
                    ["ou"] = 'b', ["in"] = 'n', ["ian"] = 'm'
                },
                ZeroInitials = new Dictionary<string, string>
                {
                    ["a"] = "oa", ["ai"] = "ol", ["an"] = "oj", ["ang"] = "oh", ["ao"] = "ok",
                    ["e"] = "oe", ["ei"] = "oz", ["en"] = "of", ["eng"] = "og", ["er"] = "or",
                    ["o"] = "oo", ["ou"] = "ob"
                }
            };

            // 4. 搜狗双拼 (Sogou - nearly identical to Ziranma with o-leading zero initials)
            map[ShuangpinScheme.Sogou] = new LayoutTable
            {
                Initials = map[ShuangpinScheme.Ziranma].Initials,
                Finals = new Dictionary<string, char>(map[ShuangpinScheme.Ziranma].Finals)
                {
                    ["v"] = 'y', ["ing"] = ';'
                },
                ZeroInitials = new Dictionary<string, string>
                {
                    ["a"] = "oa", ["ai"] = "ol", ["an"] = "oj", ["ang"] = "oh", ["ao"] = "ok",
                    ["e"] = "oe", ["ei"] = "oz", ["en"] = "of", ["eng"] = "og", ["er"] = "or",
                    ["o"] = "oo", ["ou"] = "ob"
                }
            };

            // 5. 智能ABC (SmartABC)
            map[ShuangpinScheme.SmartABC] = new LayoutTable
            {
                Initials = new Dictionary<string, char>
                {
                    ["zh"] = 'a', ["ch"] = 'e', ["sh"] = 'v'
                },
                Finals = new Dictionary<string, char>
                {
                    ["a"] = 'a', ["o"] = 'o', ["e"] = 'e', ["i"] = 'i', ["u"] = 'u', ["v"] = 'v',
                    ["ei"] = 'q', ["ian"] = 'w', ["iu"] = 'r', ["uang"] = 't', ["iang"] = 't',
                    ["ing"] = 'y', ["uo"] = 'o', ["uan"] = 'p', ["ong"] = 's', ["iong"] = 's',
                    ["ia"] = 'd', ["ua"] = 'd', ["en"] = 'f', ["eng"] = 'g', ["ang"] = 'h',
                    ["an"] = 'j', ["ao"] = 'k', ["ai"] = 'l', ["iao"] = 'z', ["ie"] = 'x',
                    ["in"] = 'c', ["uai"] = 'c', ["ue"] = 'm', ["ve"] = 'm', ["ui"] = 'm',
                    ["ou"] = 'b', ["un"] = 'n'
                },
                ZeroInitials = new Dictionary<string, string>
                {
                    ["a"] = "oa", ["ai"] = "ol", ["an"] = "oj", ["ang"] = "oh", ["ao"] = "ok",
                    ["e"] = "oe", ["ei"] = "oq", ["en"] = "of", ["eng"] = "og", ["er"] = "or",
                    ["o"] = "oo", ["ou"] = "ob"
                }
            };

            // 6. 紫光双拼 (Ziguang)
            map[ShuangpinScheme.Ziguang] = new LayoutTable
            {
                Initials = new Dictionary<string, char>
                {
                    ["zh"] = 'u', ["ch"] = 'a', ["sh"] = 'i'
                },
                Finals = new Dictionary<string, char>
                {
                    ["a"] = 'a', ["o"] = 'o', ["e"] = 'e', ["i"] = 'i', ["u"] = 'u', ["v"] = 'v',
                    ["ao"] = 'q', ["en"] = 'w', ["an"] = 'r', ["eng"] = 't', ["in"] = 'y',
                    ["uai"] = 'y', ["uo"] = 'o', ["ai"] = 'p', ["ang"] = 's', ["ie"] = 'd',
                    ["ian"] = 'f', ["iang"] = 'g', ["uang"] = 'g', ["ong"] = 'h', ["iong"] = 'h',
                    ["er"] = 'j', ["iu"] = 'j', ["ei"] = 'k', ["uan"] = 'l', ["ou"] = 'z',
                    ["ia"] = 'x', ["ua"] = 'x', ["iao"] = 'b', ["ui"] = 'n', ["ue"] = 'n',
                    ["ve"] = 'n', ["un"] = 'm', ["ing"] = ';'
                },
                ZeroInitials = new Dictionary<string, string>
                {
                    ["a"] = "oa", ["ai"] = "op", ["an"] = "or", ["ang"] = "os", ["ao"] = "oq",
                    ["e"] = "oe", ["ei"] = "ok", ["en"] = "ow", ["eng"] = "ot", ["er"] = "oj",
                    ["o"] = "oo", ["ou"] = "oz"
                }
            };

            // 7. 拼音加加 (PinyinPP)
            map[ShuangpinScheme.PinyinPP] = new LayoutTable
            {
                Initials = new Dictionary<string, char>
                {
                    ["zh"] = 'v', ["ch"] = 'u', ["sh"] = 'i'
                },
                Finals = new Dictionary<string, char>
                {
                    ["a"] = 'a', ["o"] = 'o', ["e"] = 'e', ["i"] = 'i', ["u"] = 'u', ["v"] = 'v',
                    ["er"] = 'q', ["ing"] = 'q', ["ei"] = 'w', ["en"] = 'r', ["eng"] = 't',
                    ["ong"] = 'y', ["iong"] = 'y', ["uo"] = 'o', ["ou"] = 'p', ["ai"] = 's',
                    ["ao"] = 'd', ["an"] = 'f', ["ang"] = 'g', ["iang"] = 'h', ["uang"] = 'h',
                    ["ian"] = 'j', ["iao"] = 'k', ["in"] = 'l', ["un"] = 'z', ["uai"] = 'x',
                    ["ue"] = 'x', ["ve"] = 'x', ["uan"] = 'c', ["ui"] = 'v', ["ia"] = 'b',
                    ["ua"] = 'b', ["iu"] = 'n', ["ie"] = 'm'
                },
                ZeroInitials = new Dictionary<string, string>
                {
                    ["a"] = "aa", ["ai"] = "as", ["an"] = "af", ["ang"] = "ag", ["ao"] = "ad",
                    ["e"] = "ee", ["ei"] = "ew", ["en"] = "er", ["eng"] = "et", ["er"] = "eq",
                    ["o"] = "oo", ["ou"] = "op"
                }
            };

            return map;
        }
    }
}
