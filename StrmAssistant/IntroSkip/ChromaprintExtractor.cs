using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Logging;

namespace StrmAssistant.IntroSkip
{
    /// <summary>
    /// Extracts raw 32-bit Chromaprint audio fingerprints using Emby's bundled ffmpeg.
    /// Audio-only decoding (-vn -sn -dn -ac 1 -ar 11025) with fast input seeking (-ss before -i)
    /// keeps CPU/RAM/IO minimal (~0.6-0.9s per 6-minute window).
    /// </summary>
    public sealed class ChromaprintExtractor
    {
        public const double SecondsPerSample = 0.1238;

        private readonly string _ffmpegPath;
        private readonly ILogger _logger;

        public ChromaprintExtractor(string ffmpegPath, ILogger logger)
        {
            _ffmpegPath = string.IsNullOrWhiteSpace(ffmpegPath) ? "ffmpeg" : ffmpegPath;
            _logger = logger;
        }

        public async Task<uint[]> ExtractAsync(
            string mediaPath,
            double startSeconds,
            double durationSeconds,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(mediaPath) || durationSeconds <= 5)
            {
                return Array.Empty<uint>();
            }

            var psi = new ProcessStartInfo
            {
                FileName = _ffmpegPath,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            psi.ArgumentList.Add("-hide_banner");
            psi.ArgumentList.Add("-loglevel");
            psi.ArgumentList.Add("error");
            psi.ArgumentList.Add("-nostdin");
            psi.ArgumentList.Add("-threads");
            psi.ArgumentList.Add("1");

            if (startSeconds > 0.1)
            {
                psi.ArgumentList.Add("-ss");
                psi.ArgumentList.Add(startSeconds.ToString("F3", CultureInfo.InvariantCulture));
            }

            psi.ArgumentList.Add("-t");
            psi.ArgumentList.Add(durationSeconds.ToString("F3", CultureInfo.InvariantCulture));
            psi.ArgumentList.Add("-i");
            psi.ArgumentList.Add(mediaPath);
            psi.ArgumentList.Add("-vn");
            psi.ArgumentList.Add("-sn");
            psi.ArgumentList.Add("-dn");
            psi.ArgumentList.Add("-ac");
            psi.ArgumentList.Add("1");
            psi.ArgumentList.Add("-ar");
            psi.ArgumentList.Add("11025");
            psi.ArgumentList.Add("-f");
            psi.ArgumentList.Add("chromaprint");
            psi.ArgumentList.Add("-fp_format");
            psi.ArgumentList.Add("raw");
            psi.ArgumentList.Add("-");

            using var proc = new Process { StartInfo = psi };
            try
            {
                if (!proc.Start())
                {
                    return Array.Empty<uint>();
                }
            }
            catch (Exception ex)
            {
                _logger?.ErrorException($"[StrmAssistant] Failed to launch ffmpeg ({_ffmpegPath}) for Chromaprint.", ex);
                return Array.Empty<uint>();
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
                    // ignore process kill races
                }
            });

            using var ms = new MemoryStream(16384);
            var stdoutTask = proc.StandardOutput.BaseStream.CopyToAsync(ms, cancellationToken);
            var stderrTask = proc.StandardError.ReadToEndAsync(cancellationToken);

            await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
            await proc.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

            if (proc.ExitCode != 0 && ms.Length < 64)
            {
                var err = stderrTask.Result;
                if (!string.IsNullOrWhiteSpace(err))
                {
                    _logger?.Warn($"[StrmAssistant] Chromaprint ffmpeg exit {proc.ExitCode} for '{mediaPath}': {err.Trim()}");
                }

                return Array.Empty<uint>();
            }

            var rawBytes = ms.ToArray();
            var sampleCount = rawBytes.Length / 4;
            if (sampleCount < 40)
            {
                return Array.Empty<uint>();
            }

            var samples = new uint[sampleCount];
            Buffer.BlockCopy(rawBytes, 0, samples, 0, sampleCount * 4);
            return samples;
        }
    }
}
