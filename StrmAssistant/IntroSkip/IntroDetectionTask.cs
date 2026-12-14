using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;

namespace StrmAssistant.IntroSkip
{
    public sealed class IntroDetectionTask : IScheduledTask
    {
        public string Name => "片头片尾多线程增强探测";

        public string Key => "StrmAssistantIntroOutroDetection";

        public string Description => "使用 StrmAssistant 混合引擎（章节 + 多线程 Chromaprint 音频指纹 + 静音/黑帧精修）探测并写入片头与片尾标记。";

        public string Category => "StrmAssistant";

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
