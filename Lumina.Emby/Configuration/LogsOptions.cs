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
    public sealed class LogsOptions : EditableOptionsBase
    {
        public override string EditorTitle => LuminaLocalization.T("logs.title");

        public override string EditorDescription => LuminaLocalization.T("logs.desc");

        [DisplayNameL(nameof(LuminaStrings.LogsSummary), typeof(LuminaStrings))]
        public StatusItem LogSummaryStatus { get; set; } = new(LuminaLocalization.T("logs.title"), LuminaLocalization.T("logs.empty"), ItemStatus.None);

        [DisplayNameL(nameof(LuminaStrings.LogsFilterCat), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(CategoryFilterList))]
        [AutoPostBack("FilterLogs", nameof(SelectedCategory))]
        public string SelectedCategory { get; set; } = "ALL";

        [Browsable(false)]
        public List<EditorSelectOption> CategoryFilterList { get; set; } = BuildCategoryOptions();

        [DisplayNameL(nameof(LuminaStrings.LogsFilterRes), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(ResultFilterList))]
        [AutoPostBack("FilterLogs", nameof(SelectedResult))]
        public string SelectedResult { get; set; } = "ALL";

        [Browsable(false)]
        public List<EditorSelectOption> ResultFilterList { get; set; } = BuildResultOptions();

        [DisplayNameL(nameof(LuminaStrings.LogsKeyword), typeof(LuminaStrings))]
        public string SearchKeyword { get; set; } = string.Empty;

        public ButtonItem SearchLogsButton { get; set; } = new(LuminaLocalization.T("logs.btn.search"))
        {
            Icon = IconNames.search,
            CommandId = "FilterLogs"
        };

        public ButtonItem PrevPageButton { get; set; } = new(LuminaLocalization.T("dash.prevPage"))
        {
            Icon = IconNames.navigate_before,
            CommandId = "LogsPrevPage",
            IsEnabled = false
        };

        public ButtonItem NextPageButton { get; set; } = new(LuminaLocalization.T("dash.nextPage"))
        {
            Icon = IconNames.navigate_next,
            CommandId = "LogsNextPage",
            IsEnabled = false
        };

        public ButtonItem RefreshLogsButton { get; set; } = new(LuminaLocalization.T("logs.btn.refresh"))
        {
            Icon = IconNames.refresh,
            CommandId = "RefreshLogs"
        };

        public ButtonItem ClearLogsButton { get; set; } = new(LuminaLocalization.T("logs.btn.clear"))
        {
            Icon = IconNames.delete,
            CommandId = "ClearLogs",
            ConfirmationPrompt = LuminaLocalization.T("logs.btn.clearConfirm")
        };

        [DisplayNameL(nameof(LuminaStrings.LogsList), typeof(LuminaStrings))]
        public GenericItemList LogItemsList { get; set; } = new();

        public static List<EditorSelectOption> BuildCategoryOptions() => new()
        {
            new EditorSelectOption { Value = "ALL", Name = LuminaLocalization.T("logs.catAll"), IsEnabled = true },
            new EditorSelectOption { Value = "IntroSkip", Name = LuminaLocalization.T("logs.catIntro"), IsEnabled = true },
            new EditorSelectOption { Value = "Subtitle", Name = LuminaLocalization.T("logs.catSubtitle"), IsEnabled = true },
            new EditorSelectOption { Value = "Search", Name = LuminaLocalization.T("logs.catSearch"), IsEnabled = true }
        };

        public static List<EditorSelectOption> BuildResultOptions() => new()
        {
            new EditorSelectOption { Value = "ALL", Name = LuminaLocalization.T("logs.resAll"), IsEnabled = true },
            new EditorSelectOption { Value = "Success", Name = LuminaLocalization.T("logs.resSuccess"), IsEnabled = true },
            new EditorSelectOption { Value = "Failed", Name = LuminaLocalization.T("logs.resFailed"), IsEnabled = true },
            new EditorSelectOption { Value = "Skipped", Name = LuminaLocalization.T("logs.resSkipped"), IsEnabled = true },
            new EditorSelectOption { Value = "Cancelled", Name = LuminaLocalization.T("logs.resCancelled"), IsEnabled = true }
        };
    }
}
