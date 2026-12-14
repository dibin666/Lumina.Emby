using System;
using System.Collections.Generic;
using System.Numerics;

namespace StrmAssistant.IntroSkip
{
    public sealed class SegmentMatch
    {
        public double Ep1StartSec { get; init; }
        public double Ep1EndSec { get; init; }
        public double Ep2StartSec { get; init; }
        public double Ep2EndSec { get; init; }
        public double DurationSec => Ep1EndSec - Ep1StartSec;
        public double Confidence { get; init; }
        public double AvgBitDiff { get; init; }
    }

    /// <summary>
    /// High-speed Chromaprint audio alignment engine:
    /// Uses inverted-index coarse shift voting + hardware BitOperations.PopCount Hamming distance
    /// with sliding-window smoothing and gap tolerance to detect intros and outros in milliseconds.
    /// </summary>
    public static class FingerprintMatcher
    {
        private const double Rate = ChromaprintExtractor.SecondsPerSample;

        /// <summary>
        /// Finds the strongest shared audio segment between two fingerprint windows.
        /// </summary>
        public static SegmentMatch FindBestMatch(
            uint[] fp1,
            double base1Sec,
            uint[] fp2,
            double base2Sec,
            int minDurationSec,
            int maxDurationSec,
            int maxBitDiff = 10,
            int maxGapSamples = 22)
        {
            if (fp1 == null || fp2 == null || fp1.Length == 0 || fp2.Length == 0)
            {
                return null;
            }

            var minSamples = Math.Max(40, (int)Math.Floor(minDurationSec / Rate));
            var maxSamples = (int)Math.Ceiling(maxDurationSec / Rate);
            var n1 = fp1.Length;
            var n2 = fp2.Length;
            if (n1 < minSamples || n2 < minSamples)
            {
                return null;
            }

            // Step 1: Collect candidate shifts via fast sub-band inverted index + local neighborhood around 0
            var candidateShifts = FindCandidateShifts(fp1, fp2, minSamples);

            // Step 2: Score each candidate shift with BitOperations.PopCount
            SegmentMatch best = null;
            foreach (var shift in candidateShifts)
            {
                var match = EvaluateShift(fp1, base1Sec, fp2, base2Sec, shift, minSamples, maxSamples, maxBitDiff, maxGapSamples);
                if (match == null)
                {
                    continue;
                }

                if (best == null || CompareMatchScore(match, best) > 0)
                {
                    best = match;
                }
            }

            // Fallback: if sub-band voting missed due to heavy audio compression/noise, do a strided full sweep
            if (best == null)
            {
                var minShift = -(n2 - minSamples);
                var maxShift = n1 - minSamples;
                for (var shift = minShift; shift <= maxShift; shift += 2)
                {
                    var match = EvaluateShift(fp1, base1Sec, fp2, base2Sec, shift, minSamples, maxSamples, maxBitDiff + 1, maxGapSamples);
                    if (match != null && (best == null || CompareMatchScore(match, best) > 0))
                    {
                        best = match;
                    }
                }

                // Fine-tune +-2 around best shift found in strided sweep
                if (best != null)
                {
                    var approxShift = (int)Math.Round(((best.Ep1StartSec - base1Sec) - (best.Ep2StartSec - base2Sec)) / Rate);
                    for (var s = approxShift - 2; s <= approxShift + 2; s++)
                    {
                        var refined = EvaluateShift(fp1, base1Sec, fp2, base2Sec, s, minSamples, maxSamples, maxBitDiff + 1, maxGapSamples);
                        if (refined != null && CompareMatchScore(refined, best) > 0)
                        {
                            best = refined;
                        }
                    }
                }
            }

            return best;
        }

        private static List<int> FindCandidateShifts(uint[] fp1, uint[] fp2, int minSamples)
        {
            var n1 = fp1.Length;
            var n2 = fp2.Length;
            var minShift = -(n2 - minSamples);
            var maxShift = n1 - minSamples;
            var shiftSpan = maxShift - minShift + 1;
            var votes = new int[shiftSpan];

            // Build 2 complementary 12-bit sub-band hash buckets for fp1 (tolerant to random bit flips)
            const int bucketCount = 1 << 12;
            var bucketsA = new List<int>[bucketCount];
            var bucketsB = new List<int>[bucketCount];

            for (var i = 0; i < n1; i += 2)
            {
                var v = fp1[i];
                var ka = (int)(v & 0xFFFu);
                var kb = (int)((v >> 12) & 0xFFFu);
                (bucketsA[ka] ??= new List<int>(2)).Add(i);
                (bucketsB[kb] ??= new List<int>(2)).Add(i);
            }

            for (var j = 0; j < n2; j += 2)
            {
                var v = fp2[j];
                var ka = (int)(v & 0xFFFu);
                var kb = (int)((v >> 12) & 0xFFFu);

                var listA = bucketsA[ka];
                if (listA != null && listA.Count <= 32)
                {
                    foreach (var i in listA)
                    {
                        var sh = i - j;
                        if (sh >= minShift && sh <= maxShift)
                        {
                            votes[sh - minShift]++;
                        }
                    }
                }

                var listB = bucketsB[kb];
                if (listB != null && listB.Count <= 32)
                {
                    foreach (var i in listB)
                    {
                        var sh = i - j;
                        if (sh >= minShift && sh <= maxShift)
                        {
                            votes[sh - minShift]++;
                        }
                    }
                }
            }

            // Pick top 48 voted shifts plus +-1 neighborhood around each peak
            var top = new List<(int Shift, int Votes)>(64);
            for (var idx = 0; idx < shiftSpan; idx++)
            {
                var vc = votes[idx];
                if (vc >= 4)
                {
                    top.Add((idx + minShift, vc));
                }
            }

            top.Sort((a, b) => b.Votes.CompareTo(a.Votes));

            var unique = new HashSet<int>();
            var limit = Math.Min(top.Count, 40);
            for (var k = 0; k < limit; k++)
            {
                var s = top[k].Shift;
                for (var d = -1; d <= 1; d++)
                {
                    var cand = s + d;
                    if (cand >= minShift && cand <= maxShift)
                    {
                        unique.Add(cand);
                    }
                }
            }

            // Always include shifts near 0 (episodes with same cold-open length)
            for (var s = Math.Max(minShift, -20); s <= Math.Min(maxShift, 20); s++)
            {
                unique.Add(s);
            }

            return new List<int>(unique);
        }

        private static SegmentMatch EvaluateShift(
            uint[] fp1,
            double base1Sec,
            uint[] fp2,
            double base2Sec,
            int shift,
            int minSamples,
            int maxSamples,
            int maxBitDiff,
            int maxGapSamples)
        {
            var i0 = Math.Max(0, shift);
            var j0 = Math.Max(0, -shift);
            var len = Math.Min(fp1.Length - i0, fp2.Length - j0);
            if (len < minSamples)
            {
                return null;
            }

            int bestStart = -1, bestEnd = -1, bestMatched = 0;
            double bestAvgDiff = 32.0;

            var runStart = -1;
            var gap = 0;
            var matched = 0;
            long diffSum = 0;

            for (var k = 0; k < len; k++)
            {
                var diff = BitOperations.PopCount(fp1[i0 + k] ^ fp2[j0 + k]);
                if (diff <= maxBitDiff)
                {
                    if (runStart < 0)
                    {
                        runStart = k;
                        matched = 0;
                        diffSum = 0;
                    }

                    gap = 0;
                    matched++;
                    diffSum += diff;
                }
                else if (runStart >= 0)
                {
                    gap++;
                    if (gap > maxGapSamples)
                    {
                        var runEnd = k - gap + 1;
                        TryAcceptRun(runStart, runEnd, matched, diffSum, minSamples, maxSamples,
                            ref bestStart, ref bestEnd, ref bestMatched, ref bestAvgDiff);
                        runStart = -1;
                        gap = 0;
                    }
                }
            }

            if (runStart >= 0)
            {
                var runEnd = len - gap;
                TryAcceptRun(runStart, runEnd, matched, diffSum, minSamples, maxSamples,
                    ref bestStart, ref bestEnd, ref bestMatched, ref bestAvgDiff);
            }

            if (bestStart < 0)
            {
                return null;
            }

            var runLen = bestEnd - bestStart;
            var ratio = (double)bestMatched / Math.Max(runLen, 1);
            var confidence = Math.Clamp(ratio * (1.0 - bestAvgDiff / 32.0) * 1.25, 0.0, 1.0);

            return new SegmentMatch
            {
                Ep1StartSec = base1Sec + (i0 + bestStart) * Rate,
                Ep1EndSec = base1Sec + (i0 + bestEnd) * Rate,
                Ep2StartSec = base2Sec + (j0 + bestStart) * Rate,
                Ep2EndSec = base2Sec + (j0 + bestEnd) * Rate,
                Confidence = confidence,
                AvgBitDiff = bestAvgDiff
            };
        }

        private static void TryAcceptRun(
            int runStart,
            int runEnd,
            int matched,
            long diffSum,
            int minSamples,
            int maxSamples,
            ref int bestStart,
            ref int bestEnd,
            ref int bestMatched,
            ref double bestAvgDiff)
        {
            var runLen = runEnd - runStart;
            if (runLen < minSamples || runLen > maxSamples)
            {
                return;
            }

            var ratio = (double)matched / runLen;
            if (ratio < 0.65)
            {
                return;
            }

            var avgDiff = (double)diffSum / Math.Max(matched, 1);
            if (avgDiff > 10.5)
            {
                return;
            }

            if (bestStart < 0 || runLen > (bestEnd - bestStart) ||
                (runLen == (bestEnd - bestStart) && avgDiff < bestAvgDiff))
            {
                bestStart = runStart;
                bestEnd = runEnd;
                bestMatched = matched;
                bestAvgDiff = avgDiff;
            }
        }

        private static int CompareMatchScore(SegmentMatch a, SegmentMatch b)
        {
            var scoreA = a.DurationSec * (0.5 + a.Confidence);
            var scoreB = b.DurationSec * (0.5 + b.Confidence);
            return scoreA.CompareTo(scoreB);
        }
    }
}
