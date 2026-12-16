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
    public sealed class SeriesEpisodesDialogOptions : EditableOptionsBase
    {
        public SeriesEpisodesDialogOptions()
        {
        }

        [Browsable(false)]
        public string DynamicTitle { get; set; } = string.Empty;

        public override string EditorTitle => !string.IsNullOrWhiteSpace(DynamicTitle)
            ? DynamicTitle
            : NativeUiLocalization.T("seriesDlg.title");

        public override string EditorDescription => NativeUiLocalization.T("seriesDlg.desc");

        [Browsable(false)]
        public bool HasFeedback { get; set; }

        [Browsable(false)]
        public bool ShowAdminActions { get; set; } = true;

        [Browsable(false)]
        public bool HasMultiplePages { get; set; }

        [DisplayNameL(nameof(NativeUiStrings.SeriesSummaryLabel), typeof(NativeUiStrings))]
        public StatusItem SeriesSummaryStatus { get; set; } = new(
            NativeUiLocalization.T("seriesDlg.summaryLabel"),
            string.Empty,
            ItemStatus.None);

        [DisplayNameL(nameof(NativeUiStrings.SeriesFeedbackLabel), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(HasFeedback), SimpleCondition.IsTrue)]
        public StatusItem FeedbackStatus { get; set; } = new(
            NativeUiLocalization.T("seriesDlg.feedbackLabel"),
            string.Empty,
            ItemStatus.None);

        public ButtonItem TranslateSeriesButton { get; set; } = new(NativeUiLocalization.T("seriesDlg.btn.translateSeries"))
        {
            Icon = IconNames.translate,
            CommandId = "TranslateSeriesFromDialog",
            IsEnabled = false
        };

        [VisibleCondition(nameof(ShowAdminActions), SimpleCondition.IsTrue)]
        public ButtonItem ToggleAutoButton { get; set; } = new(NativeUiLocalization.T("seriesDlg.btn.enableAuto"))
        {
            Icon = IconNames.auto_awesome,
            CommandId = "ToggleSeriesAutoFromDialog",
            IsEnabled = true,
            IsVisible = true
        };

        [VisibleCondition(nameof(ShowAdminActions), SimpleCondition.IsTrue)]
        public ButtonItem GlossaryButton { get; set; } = new(NativeUiLocalization.T("seriesDlg.btn.glossary"))
        {
            Icon = IconNames.menu_book,
            CommandId = "OpenSeriesGlossary",
            IsEnabled = true,
            IsVisible = true
        };

        public ButtonItem RefreshButton { get; set; } = new(NativeUiLocalization.T("seriesDlg.btn.refresh"))
        {
            Icon = IconNames.refresh,
            CommandId = "RefreshSeriesDialog",
            IsEnabled = true
        };

        public SpacerItem SpacerEpisodes { get; set; } = new(SpacerSize.Small);

        public CaptionItem EpisodesCaption { get; set; } = new(NativeUiLocalization.T("seriesDlg.episodesListLabel"))
        {
            Icon = IconNames.list
        };

        [VisibleCondition(nameof(HasMultiplePages), SimpleCondition.IsTrue)]
        public ButtonItem PrevPageButton { get; set; } = new(NativeUiLocalization.T("seriesDlg.btn.prevPage"))
        {
            Icon = IconNames.navigate_before,
            CommandId = "SeriesDialogPrevPage",
            IsEnabled = false,
            IsVisible = false
        };

        [VisibleCondition(nameof(HasMultiplePages), SimpleCondition.IsTrue)]
        public ButtonItem NextPageButton { get; set; } = new(NativeUiLocalization.T("seriesDlg.btn.nextPage"))
        {
            Icon = IconNames.navigate_next,
            CommandId = "SeriesDialogNextPage",
            IsEnabled = false,
            IsVisible = false
        };

        [DisplayNameL(nameof(NativeUiStrings.SeriesEpisodesListLabel), typeof(NativeUiStrings))]
        public GenericItemList EpisodesList { get; set; } = new();
    }
}
