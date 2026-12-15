using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;
using Lumina.Emby.Common;

namespace Lumina.Emby.Search
{
    public sealed class RebuildSearchIndexTask : IScheduledTask
    {
        public string Name => LuminaLocalization.T("task.search.name");

        public string Key => "LuminaEmbyRebuildSearchIndex";

        public string Description => LuminaLocalization.T("task.search.desc");

        public string Category => "Lumina.Emby";

        public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
        {
            var svc = Plugin.Instance?.SearchIndexService;
            if (svc == null)
            {
                progress?.Report(100);
                return;
            }

            await svc.RebuildFullIndexAsync(progress, cancellationToken).ConfigureAwait(false);
        }

        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
            return Array.Empty<TaskTriggerInfo>();
        }
    }
}
