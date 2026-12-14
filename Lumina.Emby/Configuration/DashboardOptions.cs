using System.Collections.Generic;
using System.ComponentModel;
using Emby.Web.GenericEdit;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Model.Attributes;

namespace Lumina.Emby.Configuration
{
    public sealed class DashboardOptions : EditableOptionsBase
    {
        public override string EditorTitle => "Lumina.Emby 实时仪表盘";

        public override string EditorDescription =>
            "实时监控片头片尾多线程解析进度（支持正在解析剧集实时展示，按媒体库与剧集折叠分层查看）及中文增强搜索索引状态。";

        [Browsable(false)]
        public bool ShowOverallProgress { get; set; }

        [Browsable(false)]
        public bool IsDetectionRunning { get; set; }

        [DisplayName("片头片尾探测状态")]
        public StatusItem DetectionStatus { get; set; } = new("片头片尾探测引擎", "空闲待命", ItemStatus.None);

        [DisplayName("总体解析进度")]
        [VisibleCondition(nameof(ShowOverallProgress), SimpleCondition.IsTrue)]
        public ProgressItem OverallProgress { get; set; } = new(100, 100, "空闲待命");

        public CaptionItem ActiveCaption { get; set; } = new("正在解析的剧集与单集")
        {
            Icon = IconNames.speed,
            IsVisible = false
        };

        [DisplayName("实时解析任务")]
        [VisibleCondition(nameof(IsDetectionRunning), SimpleCondition.IsTrue)]
        public GenericItemList ActiveTasksList { get; set; } = new();

        [DisplayName("中文搜索索引状态")]
        public StatusItem SearchIndexStatus { get; set; } = new("中文增强搜索索引", "就绪", ItemStatus.Succeeded);

        public ButtonItem StartDetectionButton { get; set; } = new("开始片头片尾探测")
        {
            Icon = IconNames.play_arrow,
            CommandId = "StartIntroDetection",
            IsEnabled = true
        };

        public ButtonItem StopDetectionButton { get; set; } = new("停止探测")
        {
            Icon = IconNames.stop,
            CommandId = "StopIntroDetection",
            IsEnabled = false
        };

        public ButtonItem RebuildSearchButton { get; set; } = new("重建搜索索引")
        {
            Icon = IconNames.manage_search,
            CommandId = "RebuildSearchIndex",
            IsEnabled = true
        };

        public ButtonItem RefreshDashboardButton { get; set; } = new("刷新状态")
        {
            Icon = IconNames.refresh,
            CommandId = "RefreshDashboard",
            IsEnabled = true
        };

        public SpacerItem Spacer1 { get; set; } = new(SpacerSize.Small);

        public CaptionItem LibraryCaption { get; set; } = new("媒体库解析进度")
        {
            Icon = IconNames.folder_special
        };

        [DisplayName("按媒体库进度")]
        public GenericItemList LibraryProgressList { get; set; } = new();

        public SpacerItem Spacer2 { get; set; } = new(SpacerSize.Small);

        public CaptionItem SeriesCaption { get; set; } = new("剧集解析进度（默认折叠，点击展开查看单集标记）")
        {
            Icon = IconNames.tv
        };

        [DisplayName("筛选媒体库")]
        [SelectItemsSource(nameof(LibraryFilterList))]
        [AutoPostBack("FilterLibrary", nameof(SelectedLibraryFilter))]
        public string SelectedLibraryFilter { get; set; } = "ALL";

        [Browsable(false)]
        public List<EditorSelectOption> LibraryFilterList { get; set; } = new()
        {
            new EditorSelectOption { Value = "ALL", Name = "全部媒体库", IsEnabled = true }
        };

        [DisplayName("按剧集进度")]
        public GenericItemList SeriesProgressList { get; set; } = new();
    }
}
