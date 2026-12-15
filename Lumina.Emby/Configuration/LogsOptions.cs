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

        // Web-UI compatibility guard: keep SelectedCategory, SelectedResult, SearchKeyword,
        // FilterLogs, LogsNextPage, ClearLogs visible and DOM-present.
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
        [DescriptionL(nameof(LuminaStrings.LogsKeywordDesc), typeof(LuminaStrings))]
        public string SearchKeyword { get; set; } = string.Empty;

        [DisplayNameL(nameof(LuminaStrings.LogsPageSize), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(PageSizeList))]
        [AutoPostBack("ChangeLogsPageSize", nameof(SelectedPageSize))]
        public string SelectedPageSize { get; set; } = "15";

        [Browsable(false)]
        public List<EditorSelectOption> PageSizeList { get; set; } = BuildPageSizeOptions();

        public ButtonItem SearchLogsButton { get; set; } = new(LuminaLocalization.T("logs.btn.search"))
        {
            Icon = IconNames.search,
            CommandId = "FilterLogs"
        };

        public ButtonItem ResetFilterButton { get; set; } = new(LuminaLocalization.T("logs.btn.resetFilter"))
        {
            Icon = IconNames.filter_alt_off,
            CommandId = "ResetLogsFilter"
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

        public static List<EditorSelectOption> BuildCategoryOptions(LuminaLanguage? language = null)
        {
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            return new List<EditorSelectOption>
            {
                new() { Value = "ALL", Name = LuminaLocalization.T("logs.catAll", lang), IsEnabled = true },
                new() { Value = "IntroSkip", Name = LuminaLocalization.T("logs.catIntro", lang), IsEnabled = true },
                new() { Value = "Subtitle", Name = LuminaLocalization.T("logs.catSubtitle", lang), IsEnabled = true },
                new() { Value = "Search", Name = LuminaLocalization.T("logs.catSearch", lang), IsEnabled = true }
            };
        }

        public static List<EditorSelectOption> BuildResultOptions(LuminaLanguage? language = null)
        {
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            return new List<EditorSelectOption>
            {
                new() { Value = "ALL", Name = LuminaLocalization.T("logs.resAll", lang), IsEnabled = true },
                new() { Value = "Success", Name = LuminaLocalization.T("logs.resSuccess", lang), IsEnabled = true },
                new() { Value = "Failed", Name = LuminaLocalization.T("logs.resFailed", lang), IsEnabled = true },
                new() { Value = "Skipped", Name = LuminaLocalization.T("logs.resSkipped", lang), IsEnabled = true },
                new() { Value = "Cancelled", Name = LuminaLocalization.T("logs.resCancelled", lang), IsEnabled = true }
            };
        }

        public static List<EditorSelectOption> BuildPageSizeOptions(LuminaLanguage? language = null)
        {
            var lang = language ?? LuminaLocalization.GetCurrentLanguage();
            return new List<EditorSelectOption>
            {
                new() { Value = "15", Name = LuminaLocalization.Format(lang, "logs.perPage", 15), IsEnabled = true },
                new() { Value = "30", Name = LuminaLocalization.Format(lang, "logs.perPage", 30), IsEnabled = true },
                new() { Value = "50", Name = LuminaLocalization.Format(lang, "logs.perPage", 50), IsEnabled = true }
            };
        }
    }
}
