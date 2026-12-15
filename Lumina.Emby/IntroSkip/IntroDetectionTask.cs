using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;
using Lumina.Emby.Common;

namespace Lumina.Emby.IntroSkip
{
    public sealed class IntroDetectionTask : IScheduledTask
    {
        public string Name => LuminaLocalization.T("task.intro.name");

        public string Key => "LuminaEmbyIntroOutroDetection";

        public string Description => LuminaLocalization.T("task.intro.desc");

        public string Category => "Lumina.Emby";

        public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
        {
            var engine = Plugin.Instance?.IntroDetectionEngine;
            if (engine == null)
            {
                progress?.Report(100);
                return;
            }

            await engine.RunAllAsync(progress, cancellationToken).ConfigureAwait(false);
        }

        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
            return Array.Empty<TaskTriggerInfo>();
        }
    }
}
