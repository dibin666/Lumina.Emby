using System.ComponentModel;
using Emby.Web.GenericEdit;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using MediaBrowser.Model.Attributes;
using MediaBrowser.Model.LocalizationAttributes;
using Lumina.Emby.Common;

namespace Lumina.Emby.Configuration
{
    public sealed class PluginUpdateDialogOptions : EditableOptionsBase
    {
        public PluginUpdateDialogOptions()
        {
        }

        public override string EditorTitle => NativeUiLocalization.T("updDlg.title");

        public override string EditorDescription => NativeUiLocalization.T("updDlg.desc");

        [Browsable(false)]
        public bool ShowDownloadProgress { get; set; }

        [Browsable(false)]
        public bool HasFeedback { get; set; }

        [Browsable(false)]
        public bool HasReleaseNotes { get; set; }

        [Browsable(false)]
        public bool CanRestartServer { get; set; }

        [DisplayNameL(nameof(NativeUiStrings.UpdStatusLabel), typeof(NativeUiStrings))]
        public StatusItem UpdateStatus { get; set; } = new(
            NativeUiLocalization.T("updDlg.statusLabel"),
            string.Empty,
            ItemStatus.None);

        [DisplayNameL(nameof(NativeUiStrings.UpdDownloadProgress), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(ShowDownloadProgress), SimpleCondition.IsTrue)]
        public ProgressItem DownloadProgress { get; set; } = new(0, 100, string.Empty);

        [DisplayNameL(nameof(NativeUiStrings.UpdFeedbackLabel), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(HasFeedback), SimpleCondition.IsTrue)]
        public StatusItem FeedbackStatus { get; set; } = new(
            NativeUiLocalization.T("updDlg.feedbackLabel"),
            string.Empty,
            ItemStatus.None);

        public LabelItem GitHubRepoLink { get; set; } = new(NativeUiLocalization.T("updDlg.repoLink"))
        {
            HyperLink = PluginUpdateService.RepoHtmlUrl,
            Icon = IconNames.open_in_new,
            IsVisible = true
        };

        [VisibleCondition(nameof(HasReleaseNotes), SimpleCondition.IsTrue)]
        public LabelItem ReleaseNotesLabel { get; set; } = new(string.Empty)
        {
            Icon = IconNames.new_releases,
            IsVisible = false
        };

        public ButtonItem CheckUpdateInDialogButton { get; set; } = new(NativeUiLocalization.T("updDlg.btn.check"))
        {
            Icon = IconNames.update,
            CommandId = "CheckUpdateInDialog",
            IsEnabled = true
        };

        public ButtonItem InstallUpdateInDialogButton { get; set; } = new(NativeUiLocalization.T("updDlg.btn.install"))
        {
            Icon = IconNames.cloud_download,
            CommandId = "InstallUpdateInDialog",
            ConfirmationPrompt = LuminaLocalization.T("dash.btn.installUpdateConfirm"),
            IsEnabled = false
        };

        [VisibleCondition(nameof(CanRestartServer), SimpleCondition.IsTrue)]
        public ButtonItem RestartServerInDialogButton { get; set; } = new(NativeUiLocalization.T("updDlg.btn.restart"))
        {
            Icon = IconNames.restart_alt,
            CommandId = "RestartServerInDialog",
            ConfirmationPrompt = LuminaLocalization.T("dash.btn.restartEmbyConfirm"),
            IsEnabled = false,
            IsVisible = false
        };

        public SpacerItem SpacerSettings { get; set; } = new(SpacerSize.Small);

        public CaptionItem SettingsCaption { get; set; } = new(NativeUiLocalization.T("updDlg.settingsCaption"))
        {
            Icon = IconNames.settings
        };

        [DisplayNameL(nameof(NativeUiStrings.UpdEnableAutoCheck), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.UpdEnableAutoCheckDesc), typeof(NativeUiStrings))]
        public bool EnableAutoUpdateCheck { get; set; } = true;

        [DisplayNameL(nameof(NativeUiStrings.UpdAutoInstall), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.UpdAutoInstallDesc), typeof(NativeUiStrings))]
        public bool AutoInstallUpdates { get; set; }

        [DisplayNameL(nameof(NativeUiStrings.UpdProxyUrl), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.UpdProxyUrlDesc), typeof(NativeUiStrings))]
        public string GitHubProxyUrl { get; set; } = string.Empty;
    }
}
