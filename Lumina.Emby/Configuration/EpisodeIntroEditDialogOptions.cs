using System.ComponentModel;
using Emby.Web.GenericEdit;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using MediaBrowser.Model.Attributes;
using MediaBrowser.Model.LocalizationAttributes;
using Lumina.Emby.Common;

namespace Lumina.Emby.Configuration
{
    public sealed class EpisodeIntroEditDialogOptions : EditableOptionsBase
    {
        [Browsable(false)]
        public string DynamicTitle { get; set; } = string.Empty;

        public override string EditorTitle => !string.IsNullOrWhiteSpace(DynamicTitle)
            ? DynamicTitle
            : NativeUiLocalization.T("markerDlg.title");

        public override string EditorDescription => NativeUiLocalization.T("markerDlg.desc");

        [Browsable(false)]
        public bool HasFeedback { get; set; }

        [DisplayNameL(nameof(NativeUiStrings.MarkerSummaryLabel), typeof(NativeUiStrings))]
        public StatusItem SummaryStatus { get; set; } = new(
            NativeUiLocalization.T("markerDlg.summaryLabel"),
            string.Empty,
            ItemStatus.None);

        [DisplayNameL(nameof(NativeUiStrings.MarkerFeedbackLabel), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(HasFeedback), SimpleCondition.IsTrue)]
        public StatusItem FeedbackStatus { get; set; } = new(
            NativeUiLocalization.T("markerDlg.feedbackLabel"),
            string.Empty,
            ItemStatus.None);

        [DisplayNameL(nameof(NativeUiStrings.MarkerIntroStart), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.MarkerIntroStartDesc), typeof(NativeUiStrings))]
        public string IntroStartText { get; set; } = string.Empty;

        [DisplayNameL(nameof(NativeUiStrings.MarkerIntroEnd), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.MarkerIntroEndDesc), typeof(NativeUiStrings))]
        public string IntroEndText { get; set; } = string.Empty;

        [DisplayNameL(nameof(NativeUiStrings.MarkerOutroStart), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.MarkerOutroStartDesc), typeof(NativeUiStrings))]
        public string OutroStartText { get; set; } = string.Empty;

        public ButtonItem RedetectButton { get; set; } = new(NativeUiLocalization.T("markerDlg.btn.redetect"))
        {
            Icon = IconNames.refresh,
            CommandId = "RedetectEpisodeMarkers",
            IsEnabled = true
        };

        public ButtonItem ClearMarkersButton { get; set; } = new(NativeUiLocalization.T("markerDlg.btn.clear"))
        {
            Icon = IconNames.delete,
            CommandId = "ClearEpisodeMarkers",
            ConfirmationPrompt = NativeUiLocalization.T("markerDlg.btn.clearConfirm"),
            IsEnabled = true
        };
    }
}
