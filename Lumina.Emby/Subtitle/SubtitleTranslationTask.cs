using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;
using Lumina.Emby.Common;

namespace Lumina.Emby.Subtitle
{
    public sealed class SubtitleTranslationTask : IScheduledTask
    {
        public string Name => LuminaLocalization.T("task.subtitle.name");

        public string Key => "LuminaEmbyAutoSubtitleTranslate";

        public string Description => LuminaLocalization.T("task.subtitle.desc");

        public string Category => "Lumina.Emby";

        public Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
        {
            var svc = Plugin.Instance?.SubtitleTranslationService;
            if (svc == null)
            {
                progress?.Report(100);
                return Task.CompletedTask;
            }

            return svc.RunAutoScanAsync(progress, cancellationToken);
        }

        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
            return Array.Empty<TaskTriggerInfo>();
        }
    }
}
