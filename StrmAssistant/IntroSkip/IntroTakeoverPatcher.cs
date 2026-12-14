using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using MediaBrowser.Model.Logging;
using StrmAssistant.Configuration;

namespace StrmAssistant.IntroSkip
{
    /// <summary>
    /// Full takeover patcher for Emby's built-in intro/credits detection across Emby 4.10 and 4.11+:
    /// - Redirects MarkerScheduledTask.Execute & CreditsScheduledTask.Execute to our multi-threaded engine
    /// - Suppresses Emby's built-in MarkerDetector scan-time extraction when takeover is enabled
    /// </summary>
    public sealed class IntroTakeoverPatcher : IDisposable
    {
        private const string HarmonyId = "com.strmassistant.introtakeover";

        private static ConfigurationStore _configStore;
        private static IntroDetectionEngine _engine;
        private static ILogger _logger;

        private Harmony _harmony;

        public IntroTakeoverPatcher(
            ConfigurationStore configStore,
            IntroDetectionEngine engine,
            ILogger logger)
        {
            _configStore = configStore;
            _engine = engine;
            _logger = logger;

            InstallPatches();
        }

        private void InstallPatches()
        {
            try
            {
                _harmony = new Harmony(HarmonyId);
                var providersAsm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, "Emby.Providers", StringComparison.OrdinalIgnoreCase));

                if (providersAsm == null)
                {
                    _logger.Warn("[StrmAssistant] Emby.Providers assembly not found; IntroTakeoverPatcher skipped.");
                    return;
                }

                var patched = 0;

                // 1. Take over Emby built-in Intro Detection Scheduled Task (4.10 & 4.11)
                var markerTaskType = providersAsm.GetType("Emby.Providers.Markers.MarkerScheduledTask");
                var markerExec = markerTaskType?.GetMethod(
                    "Execute",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(CancellationToken), typeof(IProgress<double>) },
                    null);

                if (markerExec != null)
                {
                    _harmony.Patch(
                        markerExec,
                        prefix: new HarmonyMethod(typeof(IntroTakeoverPatcher).GetMethod(
                            nameof(ScheduledTaskExecutePrefix), BindingFlags.Static | BindingFlags.NonPublic)));
                    patched++;
                }

                // 2. Take over Emby built-in Credits Detection Scheduled Task (4.11+)
                var creditsTaskType = providersAsm.GetType("Emby.Providers.Markers.CreditsScheduledTask");
                var creditsExec = creditsTaskType?.GetMethod(
                    "Execute",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(CancellationToken), typeof(IProgress<double>) },
                    null);

                if (creditsExec != null)
                {
                    _harmony.Patch(
                        creditsExec,
                        prefix: new HarmonyMethod(typeof(IntroTakeoverPatcher).GetMethod(
                            nameof(ScheduledTaskExecutePrefix), BindingFlags.Static | BindingFlags.NonPublic)));
                    patched++;
                }

                // 3. Suppress built-in scan-time MarkerDetector calls when takeover is active
                var detectorType = providersAsm.GetType("Emby.Providers.Markers.MarkerDetector");
                if (detectorType != null)
                {
                    var boolPrefix = new HarmonyMethod(typeof(IntroTakeoverPatcher).GetMethod(
                        nameof(ReturnFalseWhenTakeoverPrefix), BindingFlags.Static | BindingFlags.NonPublic));
                    var taskPrefix = new HarmonyMethod(typeof(IntroTakeoverPatcher).GetMethod(
                        nameof(ReturnCompletedTaskWhenTakeoverPrefix), BindingFlags.Static | BindingFlags.NonPublic));

                    foreach (var methodName in new[]
                             {
                                 "IsIntroDetectionEnabled",
                                 "IsMarkerDetectionSupported",
                                 "IsCreditsDetectionEnabled"
                             })
                    {
                        var m = detectorType.GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
                        if (m != null && m.ReturnType == typeof(bool))
                        {
                            _harmony.Patch(m, prefix: boolPrefix);
                            patched++;
                        }
                    }

                    var updateCredits = detectorType.GetMethod("UpdateCreditsForVideo", BindingFlags.Public | BindingFlags.Instance);
                    if (updateCredits != null && updateCredits.ReturnType == typeof(Task))
                    {
                        _harmony.Patch(updateCredits, prefix: taskPrefix);
                        patched++;
                    }
                }

                // 4. Also suppress AudioFingerprintManager.IsIntroDetectionSupported in 4.10
                var afmType = providersAsm.GetType("Emby.Providers.Markers.AudioFingerprintManager");
                var afmSupported = afmType?.GetMethod("IsIntroDetectionSupported", BindingFlags.Public | BindingFlags.Instance);
                if (afmSupported != null && afmSupported.ReturnType == typeof(bool))
                {
                    _harmony.Patch(
                        afmSupported,
                        prefix: new HarmonyMethod(typeof(IntroTakeoverPatcher).GetMethod(
                            nameof(ReturnFalseWhenTakeoverPrefix), BindingFlags.Static | BindingFlags.NonPublic)));
                    patched++;
                }

                _logger.Info($"[StrmAssistant] IntroTakeoverPatcher installed on {patched} built-in Emby marker methods.");
            }
            catch (Exception ex)
            {
                _logger.ErrorException("[StrmAssistant] Failed to install IntroTakeoverPatcher.", ex);
            }
        }

        private static bool ScheduledTaskExecutePrefix(CancellationToken cancellationToken, IProgress<double> progress, ref Task __result)
        {
            var cfg = _configStore?.Current;
            var engine = _engine;
            if (cfg == null || !cfg.EnableIntroOutroTakeover || engine == null)
            {
                return true; // Run Emby's original task
            }

            _logger?.Info("[StrmAssistant] Intercepted Emby built-in intro/credits scheduled task -> redirecting to StrmAssistant multi-threaded engine.");
            __result = engine.RunAllAsync(progress, cancellationToken);
            return false; // Skip Emby's built-in task
        }

        private static bool ReturnFalseWhenTakeoverPrefix(ref bool __result)
        {
            var cfg = _configStore?.Current;
            if (cfg != null && cfg.EnableIntroOutroTakeover)
            {
                __result = false;
                return false;
            }

            return true;
        }

        private static bool ReturnCompletedTaskWhenTakeoverPrefix(ref Task __result)
        {
            var cfg = _configStore?.Current;
            if (cfg != null && cfg.EnableIntroOutroTakeover)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }

        public void Dispose()
        {
            try
            {
                _harmony?.UnpatchAll(HarmonyId);
            }
            catch
            {
                // ignore
            }
        }
    }
}
