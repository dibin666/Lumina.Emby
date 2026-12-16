using System.Collections.Generic;
using System.ComponentModel;
using Emby.Web.GenericEdit;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Model.Attributes;
using MediaBrowser.Model.LocalizationAttributes;
using Lumina.Emby.Common;

namespace Lumina.Emby.Configuration
{
    public sealed class DashboardOptions : EditableOptionsBase
    {
        public override string EditorTitle => LuminaLocalization.T("dash.title");

        public override string EditorDescription => LuminaLocalization.T("dash.desc");

        [Browsable(false)]
        public bool ShowOverallProgress { get; set; }

        [Browsable(false)]
        public bool HasActiveTasks { get; set; }

        [Browsable(false)]
        public bool HasOperationFeedback { get; set; }

        [Browsable(false)]
        public bool HasUpdateNotice { get; set; }

        [Browsable(false)]
        public bool CanRestartForUpdate { get; set; }

        [DisplayNameL(nameof(LuminaStrings.DashIntroStatus), typeof(LuminaStrings))]
        public StatusItem DetectionStatus { get; set; } = new(LuminaLocalization.T("dash.introStatus"), LuminaLocalization.T("dash.idle"), ItemStatus.None);

        [DisplayNameL(nameof(LuminaStrings.DashSubtitleStatus), typeof(LuminaStrings))]
        public StatusItem SubtitleStatus { get; set; } = new(LuminaLocalization.T("dash.subtitleStatus"), LuminaLocalization.T("dash.idle"), ItemStatus.None);

        [DisplayNameL(nameof(LuminaStrings.DashSearchStatus), typeof(LuminaStrings))]
        public StatusItem SearchIndexStatus { get; set; } = new(LuminaLocalization.T("dash.searchStatus"), LuminaLocalization.T("dash.ready"), ItemStatus.Succeeded);

        [DisplayNameL(nameof(LuminaStrings.DashUpdateNotice), typeof(LuminaStrings))]
        [VisibleCondition(nameof(HasUpdateNotice), SimpleCondition.IsTrue)]
        public StatusItem UpdateNoticeStatus { get; set; } = new(LuminaLocalization.T("dash.updateNotice"), string.Empty, ItemStatus.None);

        [DisplayNameL(nameof(LuminaStrings.DashOverallProgress), typeof(LuminaStrings))]
        [VisibleCondition(nameof(ShowOverallProgress), SimpleCondition.IsTrue)]
        public ProgressItem OverallProgress { get; set; } = new(100, 100, LuminaLocalization.T("dash.idle"));

        [VisibleCondition(nameof(HasActiveTasks), SimpleCondition.IsTrue)]
        public CaptionItem ActiveCaption { get; set; } = new(LuminaLocalization.T("dash.activeCaption"))
        {
            Icon = IconNames.speed,
            IsVisible = false
        };

        [DisplayNameL(nameof(LuminaStrings.DashActiveList), typeof(LuminaStrings))]
        [VisibleCondition(nameof(HasActiveTasks), SimpleCondition.IsTrue)]
        public GenericItemList ActiveTasksList { get; set; } = new();

        public ButtonItem StartDetectionButton { get; set; } = new(LuminaLocalization.T("dash.btn.startIntro"))
        {
            Icon = IconNames.play_arrow,
            CommandId = "StartIntroDetection",
            IsEnabled = true
        };

        // Web-UI compatibility guard: MUST remain visible and DOM-present (never IsVisible=false or VisibleCondition).
        public ButtonItem StopDetectionButton { get; set; } = new(LuminaLocalization.T("dash.btn.stopIntro"))
        {
            Icon = IconNames.stop,
            CommandId = "StopIntroDetection",
            IsEnabled = false
        };

        public ButtonItem RunAutoSubtitleButton { get; set; } = new(LuminaLocalization.T("dash.btn.autoSub"))
        {
            Icon = IconNames.translate,
            CommandId = "StartAutoSubtitle",
            IsEnabled = true
        };

        public ButtonItem RebuildSearchButton { get; set; } = new(LuminaLocalization.T("dash.btn.rebuildSearch"))
        {
            Icon = IconNames.manage_search,
            CommandId = "RebuildSearchIndex",
            IsEnabled = true
        };

        public ButtonItem RefreshDashboardButton { get; set; } = new(LuminaLocalization.T("dash.btn.refresh"))
        {
            Icon = IconNames.refresh,
            CommandId = "RefreshDashboard",
            IsEnabled = true
        };

        public ButtonItem OpenUpdateDialogButton { get; set; } = new(LuminaLocalization.T("dash.btn.update"))
        {
            Icon = IconNames.system_update,
            CommandId = "OpenUpdateDialog",
            IsEnabled = true
        };

        [DisplayNameL(nameof(LuminaStrings.DashOpFeedback), typeof(LuminaStrings))]
        [VisibleCondition(nameof(HasOperationFeedback), SimpleCondition.IsTrue)]
        public StatusItem OperationFeedbackStatus { get; set; } = new(LuminaLocalization.T("dash.opFeedback"), string.Empty, ItemStatus.None);

        public SpacerItem Spacer1 { get; set; } = new(SpacerSize.Small);

        public CaptionItem LibraryCaption { get; set; } = new(LuminaLocalization.T("dash.libCaption"))
        {
            Icon = IconNames.folder_special
        };

        [DisplayNameL(nameof(LuminaStrings.DashLibList), typeof(LuminaStrings))]
        public GenericItemList LibraryProgressList { get; set; } = new();

        public SpacerItem Spacer2 { get; set; } = new(SpacerSize.Small);

        public CaptionItem SeriesCaption { get; set; } = new(LuminaLocalization.T("dash.seriesCaption"))
        {
            Icon = IconNames.tv
        };

        [DisplayNameL(nameof(LuminaStrings.DashFilterLib), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(LibraryFilterList))]
        [AutoPostBack("FilterLibrary", nameof(SelectedLibraryFilter))]
        public string SelectedLibraryFilter { get; set; } = "ALL";

        [Browsable(false)]
        public List<EditorSelectOption> LibraryFilterList { get; set; } = new()
        {
            new EditorSelectOption { Value = "ALL", Name = LuminaLocalization.T("dash.allLibs"), IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.DashSeriesSearch), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.DashSeriesSearchDesc), typeof(LuminaStrings))]
        public string SeriesSearchKeyword { get; set; } = string.Empty;

        [DisplayNameL(nameof(LuminaStrings.DashPageSize), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(SeriesPageSizeList))]
        [AutoPostBack("ChangeDashboardPageSize", nameof(SelectedSeriesPageSize))]
        public string SelectedSeriesPageSize { get; set; } = "6";

        [Browsable(false)]
        public List<EditorSelectOption> SeriesPageSizeList { get; set; } = BuildSeriesPageSizeOptions();

        public ButtonItem SearchSeriesButton { get; set; } = new(LuminaLocalization.T("dash.btn.searchSeries"))
        {
            Icon = IconNames.search,
            CommandId = "SearchSeries",
            IsEnabled = true
        };

        public ButtonItem ClearSeriesSearchButton { get; set; } = new(LuminaLocalization.T("dash.btn.clearSearch"))
        {
            Icon = IconNames.filter_alt_off,
            CommandId = "ClearSeriesSearch",
            IsEnabled = true
        };

        public ButtonItem PrevSeriesPageButton { get; set; } = new(LuminaLocalization.T("dash.prevPage"))
        {
            Icon = IconNames.navigate_before,
            CommandId = "DashboardPrevPage",
            IsEnabled = false
        };

        // Web-UI compatibility guard: MUST remain visible and DOM-present (never IsVisible=false or VisibleCondition).
        public ButtonItem NextSeriesPageButton { get; set; } = new(LuminaLocalization.T("dash.nextPage"))
        {
            Icon = IconNames.navigate_next,
            CommandId = "DashboardNextPage",
            IsEnabled = false
        };

        [DisplayNameL(nameof(LuminaStrings.DashSeriesList), typeof(LuminaStrings))]
        public GenericItemList SeriesProgressList { get; set; } = new();

        public SpacerItem SpacerUsage { get; set; } = new(SpacerSize.Small);

        public CaptionItem ApiUsageCaption { get; set; } = new(LuminaLocalization.T("dash.usageCaption"))
        {
            Icon = IconNames.analytics
        };

        [DisplayNameL(nameof(LuminaStrings.DashUsageRecent), typeof(LuminaStrings))]
        public StatusItem ApiUsageRecentStatus { get; set; } = new(LuminaLocalization.T("dash.usageRecentLabel"), LuminaLocalization.T("dash.usageEmpty"), ItemStatus.None);

        [DisplayNameL(nameof(LuminaStrings.DashUsageTotal), typeof(LuminaStrings))]
        public StatusItem ApiUsageTotalStatus { get; set; } = new(LuminaLocalization.T("dash.usageTotalLabel"), LuminaLocalization.T("dash.usageEmpty"), ItemStatus.None);

        public ButtonItem ResetApiUsageButton { get; set; } = new(LuminaLocalization.T("dash.btn.resetUsage"))
        {
            Icon = IconNames.delete,
            CommandId = "ResetApiUsage",
            ConfirmationPrompt = LuminaLocalization.T("dash.btn.resetUsageConfirm"),
            IsEnabled = false
        };

        public SpacerItem Spacer3 { get; set; } = new(SpacerSize.Small);

        public CaptionItem UpdateCaption { get; set; } = new(LuminaLocalization.T("dash.updateCaption"))
        {
            Icon = IconNames.system_update
        };

        [DisplayNameL(nameof(LuminaStrings.DashPluginVersion), typeof(LuminaStrings))]
        public StatusItem PluginVersionStatus { get; set; } = new(LuminaLocalization.T("dash.pluginVersion"), string.Empty, ItemStatus.None);

        public ButtonItem CheckUpdateButton { get; set; } = new(LuminaLocalization.T("dash.btn.checkUpdate"))
        {
            Icon = IconNames.update,
            CommandId = "CheckPluginUpdate",
            IsEnabled = true
        };

        public ButtonItem InstallUpdateButton { get; set; } = new(LuminaLocalization.T("dash.btn.installUpdate"))
        {
            Icon = IconNames.cloud_download,
            CommandId = "InstallPluginUpdate",
            ConfirmationPrompt = LuminaLocalization.T("dash.btn.installUpdateConfirm"),
            IsEnabled = false
        };

        public ButtonItem OpenUpdateSettingsButton { get; set; } = new(LuminaLocalization.T("dash.btn.updateSettings"))
        {
            Icon = IconNames.settings,
            CommandId = "OpenUpdateSettings",
            IsEnabled = true
        };

        [VisibleCondition(nameof(CanRestartForUpdate), SimpleCondition.IsTrue)]
        public ButtonItem RestartEmbyButton { get; set; } = new(LuminaLocalization.T("dash.btn.restartEmby"))
        {
            Icon = IconNames.restart_alt,
            CommandId = "RestartEmbyServer",
            ConfirmationPrompt = LuminaLocalization.T("dash.btn.restartEmbyConfirm"),
            IsEnabled = false,
            IsVisible = false
        };

        public static List<EditorSelectOption> BuildSeriesPageSizeOptions(LuminaLanguage? language = null)
        {
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            return new List<EditorSelectOption>
            {
                new() { Value = "6", Name = LuminaLocalization.Format(lang, "dash.perPage", 6), IsEnabled = true },
                new() { Value = "12", Name = LuminaLocalization.Format(lang, "dash.perPage", 12), IsEnabled = true },
                new() { Value = "20", Name = LuminaLocalization.Format(lang, "dash.perPage", 20), IsEnabled = true },
                new() { Value = "30", Name = LuminaLocalization.Format(lang, "dash.perPage", 30), IsEnabled = true }
            };
        }
    }
}
