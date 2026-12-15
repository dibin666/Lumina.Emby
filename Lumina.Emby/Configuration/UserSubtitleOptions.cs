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
    /// <summary>
    /// Editable options model for the non-admin user-menu AI subtitle translation assistant page.
    /// Deliberately avoids all admin-page CommandIds and field names watched by lumina-client.js.
    /// </summary>
    public sealed class UserSubtitleOptions : EditableOptionsBase
    {
        public UserSubtitleOptions()
        {
        }

        public override string EditorTitle => NativeUiLocalization.T("userSub.subCaption");

        public override string EditorDescription => NativeUiLocalization.T("userSub.desc");

        [Browsable(false)]
        public bool HasFeedback { get; set; }

        [Browsable(false)]
        public bool HasActiveJobs { get; set; }

        [DisplayNameL(nameof(NativeUiStrings.UserSubStatusLabel), typeof(NativeUiStrings))]
        public StatusItem StatusCard { get; set; } = new(
            NativeUiLocalization.T("userSub.statusLabel"),
            NativeUiLocalization.T("userSub.statusReady"),
            ItemStatus.None);

        [DisplayNameL(nameof(NativeUiStrings.UserSubFeedbackLabel), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(HasFeedback), SimpleCondition.IsTrue)]
        public StatusItem FeedbackStatus { get; set; } = new(
            NativeUiLocalization.T("userSub.feedbackLabel"),
            string.Empty,
            ItemStatus.None);

        [VisibleCondition(nameof(HasActiveJobs), SimpleCondition.IsTrue)]
        public CaptionItem ActiveJobsCaption { get; set; } = new(NativeUiLocalization.T("userSub.activeCaption"))
        {
            Icon = IconNames.translate,
            IsVisible = false
        };

        [DisplayNameL(nameof(NativeUiStrings.UserSubActiveListLabel), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(HasActiveJobs), SimpleCondition.IsTrue)]
        public GenericItemList ActiveJobsList { get; set; } = new();

        public SpacerItem SpacerSearch { get; set; } = new(SpacerSize.Small);

        public CaptionItem SearchCaption { get; set; } = new(NativeUiLocalization.T("userSub.searchCaption"))
        {
            Icon = IconNames.search
        };

        [DisplayNameL(nameof(NativeUiStrings.UserSubSearchKeyword), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.UserSubSearchKeywordDesc), typeof(NativeUiStrings))]
        public string SearchKeyword { get; set; } = string.Empty;

        public ButtonItem SearchButton { get; set; } = new(NativeUiLocalization.T("userSub.btn.search"))
        {
            Icon = IconNames.search,
            CommandId = "UserSubSearch",
            IsEnabled = true
        };

        public ButtonItem ClearButton { get; set; } = new(NativeUiLocalization.T("userSub.btn.clear"))
        {
            Icon = IconNames.clear,
            CommandId = "UserSubClear",
            IsEnabled = true
        };

        public ButtonItem RefreshButton { get; set; } = new(NativeUiLocalization.T("userSub.btn.refresh"))
        {
            Icon = IconNames.refresh,
            CommandId = "UserSubRefresh",
            IsEnabled = true
        };

        public SpacerItem SpacerResults { get; set; } = new(SpacerSize.Small);

        public CaptionItem ResultsCaption { get; set; } = new(NativeUiLocalization.T("userSub.resultsListLabel"))
        {
            Icon = IconNames.subtitles
        };

        [DisplayNameL(nameof(NativeUiStrings.UserSubResultsListLabel), typeof(NativeUiStrings))]
        public GenericItemList MediaResultsList { get; set; } = new();
    }
}
