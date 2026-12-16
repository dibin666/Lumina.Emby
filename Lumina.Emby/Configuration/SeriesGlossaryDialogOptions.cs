using System.ComponentModel;
using Emby.Web.GenericEdit;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using MediaBrowser.Model.Attributes;
using MediaBrowser.Model.LocalizationAttributes;
using Lumina.Emby.Common;

namespace Lumina.Emby.Configuration
{
    public sealed class SeriesGlossaryDialogOptions : EditableOptionsBase
    {
        [Browsable(false)]
        public string DynamicTitle { get; set; } = string.Empty;

        public override string EditorTitle => !string.IsNullOrWhiteSpace(DynamicTitle)
            ? DynamicTitle
            : NativeUiLocalization.T("glossaryDlg.title");

        public override string EditorDescription => NativeUiLocalization.T("glossaryDlg.desc");

        [Browsable(false)]
        public bool HasFeedback { get; set; }

        [DisplayNameL(nameof(NativeUiStrings.GlossarySummaryLabel), typeof(NativeUiStrings))]
        public StatusItem SummaryStatus { get; set; } = new(
            NativeUiLocalization.T("glossaryDlg.summaryLabel"),
            string.Empty,
            ItemStatus.None);

        [DisplayNameL(nameof(NativeUiStrings.GlossaryFeedbackLabel), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(HasFeedback), SimpleCondition.IsTrue)]
        public StatusItem FeedbackStatus { get; set; } = new(
            NativeUiLocalization.T("glossaryDlg.feedbackLabel"),
            string.Empty,
            ItemStatus.None);

        public ButtonItem ExtractGlossaryButton { get; set; } = new(NativeUiLocalization.T("glossaryDlg.btn.extract"))
        {
            Icon = IconNames.auto_awesome,
            CommandId = "AutoExtractGlossary",
            IsEnabled = true
        };

        public ButtonItem ClearGlossaryButton { get; set; } = new(NativeUiLocalization.T("glossaryDlg.btn.clear"))
        {
            Icon = IconNames.delete,
            CommandId = "ClearSeriesGlossary",
            ConfirmationPrompt = NativeUiLocalization.T("glossaryDlg.btn.clearConfirm"),
            IsEnabled = true
        };

        [DisplayNameL(nameof(NativeUiStrings.GlossaryTextLabel), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.GlossaryTextDesc), typeof(NativeUiStrings))]
        [EditMultiline(12)]
        public string GlossaryText { get; set; } = string.Empty;
    }
}
