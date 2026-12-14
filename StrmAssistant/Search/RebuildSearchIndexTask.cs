using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;

namespace StrmAssistant.Search
{
    public sealed class RebuildSearchIndexTask : IScheduledTask
    {
        public string Name => "重建中文增强搜索索引";

        public string Key => "StrmAssistantRebuildSearchIndex";

        public string Description => "全量扫描并重建 StrmAssistant 的中文分词（Jieba + Bigram）、简繁、单集名、拼音、粤拼与双拼全文搜索索引。";

        public string Category => "StrmAssistant";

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
