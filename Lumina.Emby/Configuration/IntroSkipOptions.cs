using System;
using System.Collections.Generic;
using System.ComponentModel;
using Emby.Web.GenericEdit;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using MediaBrowser.Model.Attributes;

namespace Lumina.Emby.Configuration
{
    public sealed class IntroSkipOptions : EditableOptionsBase
    {
        public override string EditorTitle => "片头片尾探测增强";

        public override string EditorDescription =>
            "开启后全权接管 Emby 内置片头片尾探测任务，采用「内嵌章节零解码 → Chromaprint 音频指纹并行比对（倒排投票 + PopCount 加速）→ 静音/黑帧边界精修」混合引擎，兼顾最高准确率与最低资源消耗。";

        [DisplayName("开启片头片尾探测接管")]
        [Description("开启后完全接管 Emby 自带的片头（Intro）与片尾（Credits）探测计划任务及扫描期探测。")]
        public bool EnableIntroOutroTakeover { get; set; } = true;

        [DisplayName("并发解析线程数")]
        [Description("同时运行音频指纹提取与分析的工作线程数。建议设为 CPU 核心数的一半以兼顾速度与低占用。")]
        [MinValue(1)]
        [MaxValue(16)]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public int MaxConcurrency { get; set; } = Math.Clamp(Environment.ProcessorCount / 2, 2, 6);

        [DisplayName("探测策略")]
        [Description("推荐使用「智能混合」，按 章节 → Chromaprint 指纹 → 静音/黑帧精修 自动级联。")]
        [SelectItemsSource(nameof(StrategyList))]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public string DetectionStrategy { get; set; } = Configuration.DetectionStrategy.HybridSmart.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> StrategyList { get; } = new()
        {
            new EditorSelectOption
            {
                Value = Configuration.DetectionStrategy.HybridSmart.ToString(),
                Name = "智能混合（章节优先 + Chromaprint 指纹 + 静音/黑帧精修）[推荐]",
                IsEnabled = true
            },
            new EditorSelectOption
            {
                Value = Configuration.DetectionStrategy.ChromaprintOnly.ToString(),
                Name = "仅 Chromaprint 音频指纹比对",
                IsEnabled = true
            },
            new EditorSelectOption
            {
                Value = Configuration.DetectionStrategy.ChapterAndBlackFrame.ToString(),
                Name = "仅章节标记与黑帧探测（超低资源）",
                IsEnabled = true
            }
        };

        [DisplayName("探测片头 (Intro)")]
        [Description("识别并写入 IntroStart / IntroEnd 标记，支持播放器原生「跳过片头」。")]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool DetectIntro { get; set; } = true;

        [DisplayName("探测片尾 (Credits/Outro)")]
        [Description("识别并写入 CreditsStart 标记，支持播放器原生「跳过片尾 / 下一集」。")]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool DetectOutro { get; set; } = true;

        [DisplayName("片头扫描窗口（分钟）")]
        [Description("仅解码每集开头前 N 分钟音频用于指纹比对，避免全片解码，大幅节省 CPU 与 IO。")]
        [MinValue(2)]
        [MaxValue(15)]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public int IntroSearchMinutes { get; set; } = 6;

        [DisplayName("片尾扫描窗口（分钟）")]
        [Description("仅解码每集末尾最后 N 分钟音频用于片尾指纹比对或黑帧回退。")]
        [MinValue(2)]
        [MaxValue(15)]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public int OutroSearchMinutes { get; set; } = 6;

        [DisplayName("静音边界精修")]
        [Description("在音频指纹命中的边界附近执行轻量级静音检测，将跳转点精准对齐到自然停顿处。")]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool EnableBoundaryRefinement { get; set; } = true;

        [DisplayName("单集片尾黑帧回退")]
        [Description("当季度仅有一集或片尾音乐不重复时，使用黑帧检测自动定位片尾字幕起点。")]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool EnableBlackFrameFallback { get; set; } = true;

        [DisplayName("新剧集入库自动探测")]
        [Description("检测到新单集添加后自动排队执行片头片尾探测（防抖合并同季剧集）。")]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool AutoDetectOnNewEpisode { get; set; } = true;

        [DisplayName("覆盖已有片头片尾标记")]
        [Description("开启后会重新分析并覆盖已存在 Intro/Credits 标记的单集；关闭则跳过已标记单集。")]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool OverwriteExistingMarkers { get; set; } = false;

        [DisplayName("限定媒体库（留空表示全部剧集库）")]
        [Description("选择需要启用探测的媒体库；不选则自动覆盖所有剧集/混合媒体库。")]
        [EditMultilSelect]
        [SelectItemsSource(nameof(LibrarySelectList))]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public string IncludedLibraries { get; set; } = string.Empty;

        [Browsable(false)]
        public List<EditorSelectOption> LibrarySelectList { get; set; } = new();

        public ButtonItem StartDetectionButton { get; set; } = new("立即执行全库片头片尾探测")
        {
            Icon = IconNames.play_arrow,
            CommandId = "StartIntroDetection"
        };

        public ButtonItem ClearCacheButton { get; set; } = new("清空指纹缓存")
        {
            Icon = IconNames.delete,
            CommandId = "ClearIntroCache",
            ConfirmationPrompt = "确认清空已缓存的音频指纹数据？下次探测时将重新提取指纹。"
        };
    }
}
