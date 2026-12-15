using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;

namespace Lumina.Emby.Common
{
    public sealed class PluginUpdateCheckTask : IScheduledTask
    {
        public string Name => LuminaLocalization.IsTraditional()
            ? "檢查外掛更新"
            : "检查插件更新";

        public string Key => "LuminaPluginUpdateCheck";

        public string Description => LuminaLocalization.IsTraditional()
            ? "檢查 GitHub Releases 是否有新版本的 Lumina 外掛，並依設定自動下載更新。"
            : "检查 GitHub Releases 是否有新版本的 Lumina 插件，并按配置自动下载更新。";

        public string Category => "Lumina";

        public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
        {
            var svc = Plugin.Instance?.UpdateService;
            if (svc == null)
            {
                progress?.Report(100);
                return;
            }

            var cfg = Plugin.Instance?.ConfigStore?.Current;
            if (cfg != null && !cfg.EnableAutoUpdateCheck)
            {
                Plugin.Instance?.Logger?.Info("[Lumina] Skipping scheduled update check because EnableAutoUpdateCheck is disabled.");
                progress?.Report(100);
                return;
            }

            progress?.Report(10);

            EventHandler<PluginUpdateSnapshot> onStatusChanged = null;
            if (progress != null)
            {
                onStatusChanged = (_, snap) =>
                {
                    if (snap == null)
                    {
                        return;
                    }

                    if (snap.State == PluginUpdateState.Downloading)
                    {
                        progress.Report(20 + Math.Clamp(snap.DownloadPercent, 0, 100) * 0.7);
                    }
                    else if (snap.State == PluginUpdateState.Installing)
                    {
                        progress.Report(95);
                    }
                };
                svc.StatusChanged += onStatusChanged;
            }

            try
            {
                var allowAutoInstall = cfg?.AutoInstallUpdates ?? false;
                await svc.CheckForUpdatesAsync(
                    manual: false,
                    allowAutoInstall: allowAutoInstall,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                if (onStatusChanged != null)
                {
                    svc.StatusChanged -= onStatusChanged;
                }

                progress?.Report(100);
            }
        }

        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
            return new[]
            {
                new TaskTriggerInfo
                {
                    Type = TaskTriggerInfo.TriggerInterval,
                    IntervalTicks = TimeSpan.FromHours(12).Ticks
                }
            };
        }
    }
}
