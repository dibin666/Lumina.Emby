using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Logging;

namespace StrmAssistant.IntroSkip
{
    public sealed class DetectedMarkers
    {
        public double? IntroStartSec { get; set; }
        public double? IntroEndSec { get; set; }
        public double? CreditsStartSec { get; set; }
        public double? CreditsEndSec { get; set; }
        public string Source { get; set; } = string.Empty;
    }

    /// <summary>
    /// Tier-1 chapter zero-decode detection, Tier-2 silence boundary snapping,
    /// and Tier-3 keyframe-only black-frame credits fallback.
    /// </summary>
    public sealed class BoundaryRefiner
    {
        private static readonly Regex IntroChapterRegex = new(
            @"(^|\b)(op|opening|intro|title\s*sequence|theme\s*song|片头|片頭|主題曲|主题曲)(\b|$|\s|\d)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex CreditsChapterRegex = new(
            @"(^|\b)(ed|ending|credits|outro|end\s*credits|片尾|片尾曲|演职员|演職員)(\b|$|\s|\d)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex SilenceStartRegex = new(@"silence_start:\s*([0-9\.]+)", RegexOptions.Compiled);
        private static readonly Regex SilenceEndRegex = new(@"silence_end:\s*([0-9\.]+)", RegexOptions.Compiled);
        private static readonly Regex BlackStartRegex = new(@"black_start:([0-9\.]+)\s+black_end:([0-9\.]+)", RegexOptions.Compiled);

        private readonly string _ffmpegPath;
        private readonly ILogger _logger;

        public BoundaryRefiner(string ffmpegPath, ILogger logger)
        {
            _ffmpegPath = string.IsNullOrWhiteSpace(ffmpegPath) ? "ffmpeg" : ffmpegPath;
            _logger = logger;
        }

        /// <summary>
        /// Zero-decode Tier-1 check: extracts Intro/Credits directly from named embedded chapters.
        /// </summary>
        public static DetectedMarkers TryDetectFromNamedChapters(
            IReadOnlyList<ChapterInfo> chapters,
            double totalDurationSec,
            int minSegmentSec,
            int maxIntroSec,
            int maxOutroSec)
        {
            var result = new DetectedMarkers();
            if (chapters == null || chapters.Count == 0 || totalDurationSec <= 60)
            {
                return result;
            }

            var normalChapters = chapters
                .Where(c => c.MarkerType == MarkerType.Chapter && !string.IsNullOrWhiteSpace(c.Name))
                .OrderBy(c => c.StartPositionTicks)
                .ToList();

            for (var i = 0; i < normalChapters.Count; i++)
            {
                var ch = normalChapters[i];
                var startSec = TimeSpan.FromTicks(ch.StartPositionTicks).TotalSeconds;
                var endSec = i + 1 < normalChapters.Count
                    ? TimeSpan.FromTicks(normalChapters[i + 1].StartPositionTicks).TotalSeconds
                    : totalDurationSec;
                var dur = endSec - startSec;

                if (!result.IntroStartSec.HasValue &&
                    startSec < totalDurationSec * 0.4 &&
                    dur >= minSegmentSec && dur <= maxIntroSec &&
                    IntroChapterRegex.IsMatch(ch.Name))
                {
                    result.IntroStartSec = startSec;
                    result.IntroEndSec = endSec;
                    result.Source = "Chapter";
                }
                else if (!result.CreditsStartSec.HasValue &&
                         startSec > totalDurationSec * 0.55 &&
                         dur >= minSegmentSec && dur <= maxOutroSec &&
                         CreditsChapterRegex.IsMatch(ch.Name))
                {
                    result.CreditsStartSec = startSec;
                    result.CreditsEndSec = endSec;
                    result.Source = string.IsNullOrEmpty(result.Source) ? "Chapter" : result.Source + "+Chapter";
                }
            }

            return result;
        }

        /// <summary>
        /// Snaps a detected boundary timestamp to the nearest quiet transition within +-2.5 seconds.
        /// Audio-only decoding of a 6-second slice takes ~60ms.
        /// </summary>
        public async Task<double> SnapToSilenceAsync(
            string mediaPath,
            double targetSec,
            double totalDurationSec,
            bool preferSilenceEnd,
            CancellationToken cancellationToken)
        {
            var winStart = Math.Max(0, targetSec - 3.0);
            var winDur = Math.Min(6.0, Math.Max(1.0, totalDurationSec - winStart));
            if (winDur < 2.0)
            {
                return targetSec;
            }

            try
            {
                var stderr = await RunFfmpegStderrAsync(
                    new[]
                    {
                        "-hide_banner", "-nostdin", "-threads", "1",
                        "-ss", winStart.ToString("F3", CultureInfo.InvariantCulture),
                        "-t", winDur.ToString("F3", CultureInfo.InvariantCulture),
                        "-i", mediaPath,
                        "-vn", "-sn", "-dn",
                        "-af", "silencedetect=noise=-45dB:duration=0.18",
                        "-f", "null", "-"
                    },
                    cancellationToken).ConfigureAwait(false);

                var regex = preferSilenceEnd ? SilenceEndRegex : SilenceStartRegex;
                var bestSec = targetSec;
                var bestDelta = 2.5;

                foreach (Match m in regex.Matches(stderr))
                {
                    if (double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var rel))
                    {
                        var abs = winStart + rel;
                        var delta = Math.Abs(abs - targetSec);
                        if (delta < bestDelta)
                        {
                            bestDelta = delta;
                            bestSec = abs;
                        }
                    }
                }

                return bestSec;
            }
            catch
            {
                return targetSec;
            }
        }

        /// <summary>
        /// Fast keyframe-only black-frame scan for single-episode or non-repeating credits fallback.
        /// </summary>
        public async Task<double?> DetectCreditsByBlackFrameAsync(
            string mediaPath,
            double totalDurationSec,
            int outroSearchMinutes,
            int minSegmentSec,
            CancellationToken cancellationToken)
        {
            if (totalDurationSec < 120)
            {
                return null;
            }

            var scanWindow = Math.Min(outroSearchMinutes * 60.0, totalDurationSec * 0.35);
            var scanStart = Math.Max(0, totalDurationSec - scanWindow);

            try
            {
                var stderr = await RunFfmpegStderrAsync(
                    new[]
                    {
                        "-hide_banner", "-nostdin", "-threads", "1",
                        "-skip_frame", "nokey",
                        "-ss", scanStart.ToString("F3", CultureInfo.InvariantCulture),
                        "-t", scanWindow.ToString("F3", CultureInfo.InvariantCulture),
                        "-i", mediaPath,
                        "-an", "-sn", "-dn",
                        "-vf", "blackdetect=d=0.35:pix_th=0.10",
                        "-f", "null", "-"
                    },
                    cancellationToken).ConfigureAwait(false);

                foreach (Match m in BlackStartRegex.Matches(stderr))
                {
                    if (double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var relStart))
                    {
                        var absStart = scanStart + relStart;
                        var remaining = totalDurationSec - absStart;
                        if (remaining >= minSegmentSec && remaining <= scanWindow - 5.0)
                        {
                            return absStart;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.Debug($"[StrmAssistant] Blackframe fallback failed for '{mediaPath}': {ex.Message}");
            }

            return null;
        }

        private async Task<string> RunFfmpegStderrAsync(string[] args, CancellationToken cancellationToken)
        {
            var psi = new ProcessStartInfo
            {
                FileName = _ffmpegPath,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            foreach (var a in args)
            {
                psi.ArgumentList.Add(a);
            }

            using var proc = new Process { StartInfo = psi };
            if (!proc.Start())
            {
                return string.Empty;
            }

            using var reg = cancellationToken.Register(() =>
            {
                try
                {
                    if (!proc.HasExited)
                    {
                        proc.Kill(entireProcessTree: true);
                    }
                }
                catch
                {
                    // ignore
                }
            });

            var stderrTask = proc.StandardError.ReadToEndAsync(cancellationToken);
            var stdoutTask = proc.StandardOutput.ReadToEndAsync(cancellationToken);
            await Task.WhenAll(stderrTask, stdoutTask).ConfigureAwait(false);
            await proc.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return stderrTask.Result;
        }
    }
}
