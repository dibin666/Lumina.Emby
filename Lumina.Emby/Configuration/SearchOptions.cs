using System.Collections.Generic;
using System.ComponentModel;
using Emby.Web.GenericEdit;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using MediaBrowser.Model.Attributes;

namespace Lumina.Emby.Configuration
{
    public sealed class SearchOptions : EditableOptionsBase
    {
        public override string EditorTitle => "中文搜索增强";

        public override string EditorDescription =>
            "独立 SQLite FTS5 全文索引（基于 Jieba 词图分词 + CJK Bigram-Edge 混合分词器），不改动 Emby 原生数据库，支持简繁互搜、单集名、全拼/首字母/模糊音、粤拼及主流双拼方案。";

        [DisplayName("启用中文搜索增强")]
        [Description("开启后拦截 Emby 搜索请求并使用增强中文分词与音译索引返回精准结果。")]
        public bool EnableChineseSearch { get; set; } = true;

        [DisplayName("简繁互搜")]
        [Description("自动归一化简体与繁体中文，输入简体可搜繁体，输入繁体也可搜简体。")]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public bool EnableTraditionalSimplified { get; set; } = true;

        [DisplayName("支持单集名搜索")]
        [Description("将剧集单集（Episode）名称及所属剧集信息纳入搜索索引，支持直接搜索单集标题。")]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public bool EnableEpisodeNameSearch { get; set; } = true;

        [DisplayName("拼音搜索（全拼 + 首字母）")]
        [Description("支持汉字全拼与声母首字母检索（如 xueshenghui / xsh）。")]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public bool EnablePinyin { get; set; } = true;

        [DisplayName("模糊拼音容错")]
        [Description("支持平翘舌（zh/z、ch/c、sh/s）及前后鼻音（an/ang、en/eng、in/ing）模糊匹配。")]
        [EnabledCondition(nameof(EnablePinyin), SimpleCondition.IsTrue)]
        public bool EnableFuzzyPinyin { get; set; } = true;

        [DisplayName("粤拼搜索（Jyutping）")]
        [Description("内置 Rime 粤拼词典，支持粤语全拼与粤拼首字母检索（如 hoksaangwui / hsw）。")]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public bool EnableJyutping { get; set; } = true;

        [DisplayName("双拼搜索")]
        [Description("支持主流双拼编码直接搜索中文标题（如小鹤双拼 xtug 匹配「学生」）。")]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public bool EnableShuangpin { get; set; } = true;

        [DisplayName("双拼方案")]
        [Description("选择您常用的双拼键位方案，或选择「全部主流方案」同时兼容小鹤、自然码、微软、搜狗。")]
        [SelectItemsSource(nameof(ShuangpinSchemeList))]
        [EnabledCondition(nameof(EnableShuangpin), SimpleCondition.IsTrue)]
        public string ShuangpinScheme { get; set; } = Configuration.ShuangpinScheme.Xiaohe.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> ShuangpinSchemeList { get; } = new()
        {
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.Xiaohe.ToString(), Name = "小鹤双拼", IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.Ziranma.ToString(), Name = "自然码", IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.Microsoft.ToString(), Name = "微软双拼", IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.Sogou.ToString(), Name = "搜狗双拼", IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.SmartABC.ToString(), Name = "智能ABC", IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.Ziguang.ToString(), Name = "紫光双拼", IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.PinyinPP.ToString(), Name = "拼音加加", IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.AllCommon.ToString(), Name = "全部主流方案（小鹤/自然码/微软/搜狗）", IsEnabled = true }
        };

        [DisplayName("搜索索引触发规则")]
        [Description("控制何时自动增量更新搜索索引。默认为有新剧集刷新或单集名元数据刷新时自动索引一次。")]
        [SelectItemsSource(nameof(TriggerModeList))]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public string IndexTriggerMode { get; set; } = Configuration.SearchIndexTriggerMode.NewEpisodeOrMetadataRefresh.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> TriggerModeList { get; } = new()
        {
            new EditorSelectOption
            {
                Value = Configuration.SearchIndexTriggerMode.NewEpisodeOrMetadataRefresh.ToString(),
                Name = "新剧集/单集元数据刷新时自动索引（默认）",
                IsEnabled = true
            },
            new EditorSelectOption
            {
                Value = Configuration.SearchIndexTriggerMode.AllLibraryChanges.ToString(),
                Name = "所有媒体库项目新增/更新时实时索引",
                IsEnabled = true
            },
            new EditorSelectOption
            {
                Value = Configuration.SearchIndexTriggerMode.ScheduledOrManualOnly.ToString(),
                Name = "仅手动触发或计划任务重建索引",
                IsEnabled = true
            }
        };

        [DisplayName("索引合并防抖（秒）")]
        [Description("批量入库或刮削元数据时的合并等待时间，避免高频重复写入索引。")]
        [MinValue(1)]
        [MaxValue(60)]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public int IndexDebounceSeconds { get; set; } = 3;

        [DisplayName("索引媒体类型")]
        [Description("选择纳入增强搜索索引的媒体类型（多项勾选）。")]
        [EditMultilSelect]
        [SelectItemsSource(nameof(MediaTypeList))]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public string SearchScopeTypes { get; set; } = "Movie,Series,Episode,BoxSet";

        [Browsable(false)]
        public List<EditorSelectOption> MediaTypeList { get; } = new()
        {
            new EditorSelectOption { Value = "Movie", Name = "电影 (Movie)", IsEnabled = true },
            new EditorSelectOption { Value = "Series", Name = "剧集 (Series)", IsEnabled = true },
            new EditorSelectOption { Value = "Episode", Name = "单集 (Episode)", IsEnabled = true },
            new EditorSelectOption { Value = "BoxSet", Name = "合集 (BoxSet)", IsEnabled = true },
            new EditorSelectOption { Value = "Video", Name = "视频 (Video)", IsEnabled = true },
            new EditorSelectOption { Value = "Person", Name = "演职人员 (Person)", IsEnabled = true },
            new EditorSelectOption { Value = "MusicAlbum", Name = "音乐专辑 (MusicAlbum)", IsEnabled = true },
            new EditorSelectOption { Value = "MusicArtist", Name = "音乐人 (MusicArtist)", IsEnabled = true }
        };

        [DisplayName("当前索引状态")]
        public StatusItem IndexStatus { get; set; } = new("搜索索引", "初始化中...", ItemStatus.None);

        public ButtonItem RebuildIndexButton { get; set; } = new("立即重建搜索索引")
        {
            Icon = IconNames.refresh,
            CommandId = "RebuildSearchIndex",
            CreateInBottomPanel = false
        };
    }
}
