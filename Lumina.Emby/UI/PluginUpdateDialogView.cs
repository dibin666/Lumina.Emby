using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Plugins.UI;
using MediaBrowser.Model.Plugins.UI.Views;
using MediaBrowser.Model.Plugins.UI.Views.Enums;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.UI
{
    /// <summary>
    /// Native Emby modal dialog for inspecting GitHub Releases updates, triggering checks/installs/restarts,
    /// and configuring auto-update & GitHub proxy preferences.
    /// </summary>
    public sealed class PluginUpdateDialogView : PluginDialogViewBase
    {
        private const int MaxReleaseNotesLines = 8;
        private const int MaxReleaseNotesChars = 500;

        private readonly Plugin _plugin;
        private readonly PluginUpdateDialogOptions _options = new();
        private readonly object _uiLock = new();

        private bool _enableAutoUpdateCheck;
        private bool _autoInstallUpdates;
        private string _gitHubProxyUrl = string.Empty;
        private string _feedbackMessage = string.Empty;
        private ItemStatus _feedbackLevel = ItemStatus.None;
        private bool _feedbackIsUpdateProgress;
        private int _disposed;

        public bool HasMutated { get; private set; }
        public string LastFeedbackMessage { get; private set; } = string.Empty;
        public ItemStatus LastFeedbackLevel { get; private set; } = ItemStatus.None;

        public override string Caption => "Lumina";

        public override string SubCaption => NativeUiLocalization.T("updDlg.title");

        public override PluginViewOptions ViewOptions
        {
            get
            {
                base.ViewOptions.OKButtonCaption = NativeUiLocalization.T("updDlg.okCaption");
                return base.ViewOptions;
            }
        }

        public PluginUpdateDialogView(Plugin plugin, UserDto user = null)
            : base((plugin ?? Plugin.Instance)?.Id.ToString("N") ?? Plugin.PluginGuid.ToString("N"))
        {
            _plugin = plugin ?? Plugin.Instance;
            User = user;

            base.ViewOptions.DialogSize = DialogSize.MediumTall;
            base.ViewOptions.OKButtonCaption = NativeUiLocalization.T("updDlg.okCaption");
            AllowOk = true;
            AllowCancel = true;

            var cfg = _plugin?.ConfigStore?.Current ?? new PluginConfiguration();
            _enableAutoUpdateCheck = cfg.EnableAutoUpdateCheck;
            _autoInstallUpdates = cfg.AutoInstallUpdates;
            _gitHubProxyUrl = cfg.GitHubProxyUrl ?? string.Empty;

            ContentData = _options;

            if (_plugin?.UpdateService != null)
            {
                _plugin.UpdateService.StatusChanged += OnUpdateStatusChanged;
            }

            RefreshOptionsInPlace();
        }

        private void OnUpdateStatusChanged(object sender, PluginUpdateSnapshot snapshot)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            if (snapshot != null && !snapshot.IsBusy)
            {
                var lang = LuminaLocalization.GetCurrentLanguage();
                lock (_uiLock)
                {
                    if (Volatile.Read(ref _disposed) != 0)
                    {
                        return;
                    }

                    if (snapshot.State == PluginUpdateState.PendingRestart)
                    {
                        var targetVer = !string.IsNullOrWhiteSpace(snapshot.InstalledVersion)
                            ? snapshot.InstalledVersion
                            : snapshot.LatestVersion;
                        HasMutated = true;
                        SetFeedbackLocked(
                            LuminaLocalization.Format(lang, "dash.fb.updatePendingRestart", targetVer),
                            ItemStatus.Succeeded,
                            isUpdateProgress: false,
                            recordLastFeedback: true);
                    }
                    else if (_feedbackIsUpdateProgress && _feedbackLevel == ItemStatus.InProgress)
                    {
                        switch (snapshot.State)
                        {
                            case PluginUpdateState.UpToDate:
                                SetFeedbackLocked(
                                    LuminaLocalization.T("dash.fb.updateUpToDate", lang),
                                    ItemStatus.Succeeded,
                                    isUpdateProgress: false,
                                    recordLastFeedback: LastFeedbackLevel == ItemStatus.InProgress);
                                break;
                            case PluginUpdateState.UpdateAvailable:
                            case PluginUpdateState.Failed:
                            case PluginUpdateState.Idle:
                                ClearFeedbackLocked(clearInProgressLastFeedback: true);
                                break;
                        }
                    }
                }
            }

            RefreshOptionsInPlace();
            if (Volatile.Read(ref _disposed) == 0)
            {
                RaiseUIViewInfoChanged();
            }
        }

        private void SetFeedbackLocked(string message, ItemStatus level, bool isUpdateProgress = false, bool recordLastFeedback = false)
        {
            _feedbackMessage = message ?? string.Empty;
            _feedbackLevel = level;
            _feedbackIsUpdateProgress = isUpdateProgress;
            if (recordLastFeedback)
            {
                LastFeedbackMessage = _feedbackMessage;
                LastFeedbackLevel = _feedbackLevel;
            }
        }

        private void ClearFeedbackLocked(bool clearInProgressLastFeedback = false)
        {
            _feedbackMessage = string.Empty;
            _feedbackLevel = ItemStatus.None;
            _feedbackIsUpdateProgress = false;
            if (clearInProgressLastFeedback && LastFeedbackLevel == ItemStatus.InProgress)
            {
                LastFeedbackMessage = string.Empty;
                LastFeedbackLevel = ItemStatus.None;
            }
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            if (string.IsNullOrWhiteSpace(commandId))
            {
                return Task.FromResult<IPluginUIView>(null);
            }

            var lang = LuminaLocalization.GetCurrentLanguage();
            var svc = _plugin?.UpdateService;

            lock (_uiLock)
            {
                if (ContentData is PluginUpdateDialogOptions posted)
                {
                    CaptureEditableFieldsUnlocked(posted);
                }

                switch (commandId)
                {
                    case "OpenUpdateDialog":
                    case "OpenUpdateSettings":
                        // Idempotent guard for rapid double-clicks while this dialog is already active.
                        return Task.FromResult<IPluginUIView>(this);

                    case "CheckUpdateInDialog":
                        if (svc == null)
                        {
                            SetFeedbackLocked(LuminaLocalization.T("dash.fb.updateNotReady", lang), ItemStatus.Failed);
                        }
                        else if (svc.GetSnapshot().IsBusy)
                        {
                            SetFeedbackLocked(LuminaLocalization.T("dash.fb.updateBusy", lang), ItemStatus.InProgress, isUpdateProgress: true);
                        }
                        else
                        {
                            SetFeedbackLocked(LuminaLocalization.T("dash.fb.updateCheckStarted", lang), ItemStatus.InProgress, isUpdateProgress: true);
                            svc.StartBackgroundCheck(manual: true);
                        }
                        break;

                    case "InstallUpdateInDialog":
                        if (svc == null)
                        {
                            SetFeedbackLocked(LuminaLocalization.T("dash.fb.updateNotReady", lang), ItemStatus.Failed, recordLastFeedback: true);
                        }
                        else
                        {
                            var snap = svc.GetSnapshot();
                            if (snap.IsBusy)
                            {
                                SetFeedbackLocked(LuminaLocalization.T("dash.fb.updateBusy", lang), ItemStatus.InProgress, isUpdateProgress: true);
                            }
                            else if (snap.PendingRestart && !snap.HasUpdate)
                            {
                                var targetVer = !string.IsNullOrWhiteSpace(snap.InstalledVersion)
                                    ? snap.InstalledVersion
                                    : snap.LatestVersion;
                                SetFeedbackLocked(LuminaLocalization.Format(lang, "dash.fb.updatePendingRestart", targetVer), ItemStatus.Succeeded);
                            }
                            else if (!snap.HasUpdate)
                            {
                                SetFeedbackLocked(LuminaLocalization.T("dash.fb.updateUpToDate", lang), ItemStatus.None);
                            }
                            else
                            {
                                HasMutated = true;
                                SetFeedbackLocked(
                                    LuminaLocalization.Format(lang, "dash.fb.updateInstallStarted", snap.LatestVersion),
                                    ItemStatus.InProgress,
                                    isUpdateProgress: true,
                                    recordLastFeedback: true);
                                svc.StartBackgroundInstall();
                            }
                        }
                        break;

                    case "RestartServerInDialog":
                        if (svc == null)
                        {
                            SetFeedbackLocked(LuminaLocalization.T("dash.fb.updateNotReady", lang), ItemStatus.Failed, recordLastFeedback: true);
                        }
                        else if (svc.RequestServerRestart())
                        {
                            HasMutated = true;
                            SetFeedbackLocked(LuminaLocalization.T("dash.fb.restartRequested", lang), ItemStatus.Succeeded, recordLastFeedback: true);
                        }
                        else
                        {
                            SetFeedbackLocked(LuminaLocalization.T("dash.fb.restartUnsupported", lang), ItemStatus.Warning, recordLastFeedback: true);
                        }
                        break;

                    default:
                        return Task.FromResult<IPluginUIView>(null);
                }
            }

            RefreshOptionsInPlace();
            return Task.FromResult<IPluginUIView>(this);
        }

        public override Task OnOkCommand(string providerId, string commandId, string data)
        {
            var lang = LuminaLocalization.GetCurrentLanguage();
            bool enableAutoCheck;
            bool autoInstall;
            string rawProxy;

            lock (_uiLock)
            {
                if (ContentData is PluginUpdateDialogOptions posted)
                {
                    CaptureEditableFieldsUnlocked(posted);
                }

                enableAutoCheck = _enableAutoUpdateCheck;
                autoInstall = _autoInstallUpdates;
                rawProxy = (_gitHubProxyUrl ?? string.Empty).Trim();
            }

            var normalizedProxy = string.Empty;
            if (!string.IsNullOrEmpty(rawProxy))
            {
                normalizedProxy = PluginConfiguration.NormalizeGitHubProxyUrl(rawProxy);
                if (string.IsNullOrEmpty(normalizedProxy))
                {
                    RefreshOptionsInPlace();
                    throw new EmbyUserException(NativeUiLocalization.T("updDlg.err.invalidProxy", lang), null);
                }
            }

            if (_plugin?.ConfigStore != null)
            {
                _plugin.ConfigStore.Update(cfg =>
                {
                    cfg.EnableAutoUpdateCheck = enableAutoCheck;
                    cfg.AutoInstallUpdates = autoInstall;
                    cfg.GitHubProxyUrl = normalizedProxy;
                });
            }

            lock (_uiLock)
            {
                _gitHubProxyUrl = normalizedProxy;
                HasMutated = true;
                SetFeedbackLocked(NativeUiLocalization.T("updDlg.saved", lang), ItemStatus.Succeeded, recordLastFeedback: true);
            }

            Dispose();
            return Task.CompletedTask;
        }

        public override Task OnCancelCommand()
        {
            Dispose();
            return base.OnCancelCommand();
        }

        public override Task Cancel()
        {
            Dispose();
            return base.Cancel();
        }

        private void CaptureEditableFieldsUnlocked(PluginUpdateDialogOptions posted)
        {
            _enableAutoUpdateCheck = posted.EnableAutoUpdateCheck;
            _autoInstallUpdates = posted.AutoInstallUpdates;
            _gitHubProxyUrl = posted.GitHubProxyUrl ?? string.Empty;
        }

        private void RefreshOptionsInPlace()
        {
            lock (_uiLock)
            {
                if (Volatile.Read(ref _disposed) != 0)
                {
                    return;
                }

                var lang = LuminaLocalization.GetCurrentLanguage();
                var opts = ContentData as PluginUpdateDialogOptions ?? _options;
                ContentData = opts;

                EnsureOptionElements(opts, lang);

                var svc = _plugin?.UpdateService;
                var snap = svc?.GetSnapshot() ?? CreateFallbackSnapshot();

                // 1. Update status summary
                var (statusText, statusLevel) = BuildUpdateStatus(snap, lang);
                opts.UpdateStatus = new StatusItem(
                    NativeUiLocalization.T("updDlg.statusLabel", lang),
                    statusText,
                    statusLevel);

                // 2. Download / install progress bar
                opts.ShowDownloadProgress = snap.State == PluginUpdateState.Downloading ||
                                            snap.State == PluginUpdateState.Installing;
                if (opts.ShowDownloadProgress)
                {
                    var pct = snap.State == PluginUpdateState.Installing
                        ? 100
                        : Math.Clamp(snap.DownloadPercent, 0, 100);
                    var ver = !string.IsNullOrWhiteSpace(snap.LatestVersion) ? snap.LatestVersion : snap.CurrentVersion;
                    var progText = snap.State == PluginUpdateState.Installing
                        ? NativeUiLocalization.Format(lang, "updDlg.progressInstalling", ver)
                        : NativeUiLocalization.Format(lang, "updDlg.progressDownloading", ver, pct);
                    opts.DownloadProgress = new ProgressItem(pct, 100, progText);
                }
                else
                {
                    opts.DownloadProgress = new ProgressItem(0, 100, string.Empty);
                }

                // 3. Operation feedback
                opts.HasFeedback = !string.IsNullOrWhiteSpace(_feedbackMessage);
                opts.FeedbackStatus = new StatusItem(
                    NativeUiLocalization.T("updDlg.feedbackLabel", lang),
                    opts.HasFeedback ? NativeUiLocalization.ToLocaleText(_feedbackMessage, lang) : string.Empty,
                    _feedbackLevel);

                // 4. GitHub repository / release link
                var releaseUrl = !string.IsNullOrWhiteSpace(snap.ReleaseUrl)
                    ? snap.ReleaseUrl
                    : PluginUpdateService.RepoHtmlUrl;
                opts.GitHubRepoLink.HyperLink = releaseUrl;
                opts.GitHubRepoLink.Text = NativeUiLocalization.T("updDlg.repoLink", lang);
                opts.GitHubRepoLink.Icon = IconNames.open_in_new;
                opts.GitHubRepoLink.IsVisible = true;

                // 5. Release notes preview
                var releaseNotes = FormatReleaseNotes(snap.ReleaseNotes, snap.ReleaseName, snap.LatestVersion, lang);
                opts.HasReleaseNotes = !string.IsNullOrWhiteSpace(releaseNotes);
                opts.ReleaseNotesLabel.Text = releaseNotes;
                opts.ReleaseNotesLabel.IsVisible = opts.HasReleaseNotes;

                // 6. Action buttons
                var hasService = svc != null;
                opts.CheckUpdateInDialogButton.Caption = NativeUiLocalization.T("updDlg.btn.check", lang);
                opts.CheckUpdateInDialogButton.IsEnabled = hasService && !snap.IsBusy;

                opts.InstallUpdateInDialogButton.Caption = NativeUiLocalization.T("updDlg.btn.install", lang);
                opts.InstallUpdateInDialogButton.IsEnabled = hasService && snap.HasUpdate && !snap.IsBusy;
                opts.InstallUpdateInDialogButton.ConfirmationPrompt = snap.HasUpdate && !string.IsNullOrWhiteSpace(snap.LatestVersion)
                    ? LuminaLocalization.Format(lang, "dash.btn.installUpdateConfirmVer", snap.LatestVersion)
                    : LuminaLocalization.T("dash.btn.installUpdateConfirm", lang);

                var canRestart = hasService && snap.PendingRestart && snap.CanRestartServer;
                opts.CanRestartServer = canRestart;
                opts.RestartServerInDialogButton.Caption = NativeUiLocalization.T("updDlg.btn.restart", lang);
                opts.RestartServerInDialogButton.ConfirmationPrompt = LuminaLocalization.T("dash.btn.restartEmbyConfirm", lang);
                opts.RestartServerInDialogButton.IsVisible = canRestart;
                opts.RestartServerInDialogButton.IsEnabled = canRestart;

                // 7. Settings values
                opts.SettingsCaption.Caption = NativeUiLocalization.T("updDlg.settingsCaption", lang);
                opts.EnableAutoUpdateCheck = _enableAutoUpdateCheck;
                opts.AutoInstallUpdates = _autoInstallUpdates;
                opts.GitHubProxyUrl = _gitHubProxyUrl;
            }
        }

        private PluginUpdateSnapshot CreateFallbackSnapshot()
        {
            var ver = _plugin?.Version ?? typeof(Plugin).Assembly.GetName().Version;
            return new PluginUpdateSnapshot
            {
                State = PluginUpdateState.Idle,
                CurrentVersion = PluginUpdateService.FormatVersion(ver),
                ReleaseUrl = PluginUpdateService.RepoHtmlUrl
            };
        }

        private static (string Text, ItemStatus Level) BuildUpdateStatus(PluginUpdateSnapshot snap, LuminaLanguage lang)
        {
            var currentVer = !string.IsNullOrWhiteSpace(snap.CurrentVersion) ? snap.CurrentVersion : "0.0.0";
            var latestVer = !string.IsNullOrWhiteSpace(snap.LatestVersion) ? snap.LatestVersion : currentVer;
            var installedVer = !string.IsNullOrWhiteSpace(snap.InstalledVersion) ? snap.InstalledVersion : latestVer;

            var parts = new List<string>
            {
                NativeUiLocalization.Format(lang, "updDlg.statusCurrent", currentVer)
            };

            if (!string.IsNullOrWhiteSpace(snap.LatestVersion) &&
                (snap.HasUpdate || snap.State == PluginUpdateState.UpdateAvailable ||
                 snap.State == PluginUpdateState.Downloading || snap.State == PluginUpdateState.Installing ||
                 snap.State == PluginUpdateState.PendingRestart))
            {
                parts.Add(NativeUiLocalization.Format(lang, "updDlg.statusLatest", latestVer));
            }

            ItemStatus level;
            switch (snap.State)
            {
                case PluginUpdateState.Checking:
                    parts.Add(LuminaLocalization.T("dash.update.stateChecking", lang));
                    level = ItemStatus.InProgress;
                    break;

                case PluginUpdateState.UpdateAvailable:
                    parts.Add(LuminaLocalization.Format(lang, "dash.update.stateAvailable", latestVer));
                    level = ItemStatus.Warning;
                    break;

                case PluginUpdateState.Downloading:
                    parts.Add(LuminaLocalization.Format(lang, "dash.update.stateDownloading", latestVer, Math.Clamp(snap.DownloadPercent, 0, 100)));
                    level = ItemStatus.InProgress;
                    break;

                case PluginUpdateState.Installing:
                    parts.Add(LuminaLocalization.Format(lang, "dash.update.stateInstalling", latestVer));
                    level = ItemStatus.InProgress;
                    break;

                case PluginUpdateState.PendingRestart:
                    parts.Add(LuminaLocalization.Format(lang, "dash.update.statePendingRestart", installedVer));
                    level = ItemStatus.Succeeded;
                    break;

                case PluginUpdateState.UpToDate:
                    parts.Add(LuminaLocalization.T("dash.update.stateUpToDate", lang));
                    level = ItemStatus.Succeeded;
                    break;

                case PluginUpdateState.Failed:
                    var err = !string.IsNullOrWhiteSpace(snap.ErrorMessage)
                        ? LuminaLocalization.ToLocaleText(snap.ErrorMessage.Trim(), lang)
                        : LuminaLocalization.ToLocaleText(snap.StatusMessage ?? string.Empty, lang);
                    parts.Add(LuminaLocalization.Format(lang, "dash.update.stateFailed", err));
                    level = ItemStatus.Failed;
                    break;

                default:
                    parts.Add(LuminaLocalization.T("dash.update.stateIdle", lang));
                    level = ItemStatus.None;
                    break;
            }

            if (snap.CheckedAt.HasValue && snap.State != PluginUpdateState.Checking)
            {
                var checkedTime = snap.CheckedAt.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                parts.Add(LuminaLocalization.Format(lang, "dash.update.checkedAt", checkedTime));
            }

            return (string.Join(" · ", parts), level);
        }

        private static string FormatReleaseNotes(string rawNotes, string releaseName, string latestVersion, LuminaLanguage lang)
        {
            if (string.IsNullOrWhiteSpace(rawNotes))
            {
                return string.Empty;
            }

            var normalized = rawNotes.Replace("\r\n", "\n").Replace('\r', '\n');
            var rawLines = normalized.Split('\n');
            var cleanedLines = new List<string>(MaxReleaseNotesLines);
            var truncated = false;

            foreach (var rawLine in rawLines)
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line))
                {
                    continue;
                }

                // Strip markdown heading hashes (e.g. "## What's Changed") while keeping readable text
                while (line.StartsWith("#", StringComparison.Ordinal))
                {
                    line = line.Substring(1).TrimStart();
                }

                line = line.Replace("**", string.Empty).Replace("__", string.Empty).Trim();
                if (string.IsNullOrEmpty(line))
                {
                    continue;
                }

                if (cleanedLines.Count >= MaxReleaseNotesLines)
                {
                    truncated = true;
                    break;
                }

                cleanedLines.Add(line);
            }

            if (cleanedLines.Count == 0)
            {
                return string.Empty;
            }

            var label = !string.IsNullOrWhiteSpace(releaseName)
                ? releaseName.Trim()
                : (!string.IsNullOrWhiteSpace(latestVersion) ? $"v{latestVersion}" : "Latest");
            var header = NativeUiLocalization.Format(lang, "updDlg.releaseNotesHeader", label);

            var sb = new StringBuilder(header);
            sb.Append('\n');
            for (var i = 0; i < cleanedLines.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append('\n');
                }

                sb.Append(cleanedLines[i]);
            }

            var result = sb.ToString();
            if (result.Length > MaxReleaseNotesChars)
            {
                result = result.Substring(0, MaxReleaseNotesChars).TrimEnd() + "…";
            }
            else if (truncated)
            {
                result += "\n…";
            }

            return result;
        }

        private static void EnsureOptionElements(PluginUpdateDialogOptions opts, LuminaLanguage lang)
        {
            opts.GitHubRepoLink ??= new LabelItem(NativeUiLocalization.T("updDlg.repoLink", lang))
            {
                HyperLink = PluginUpdateService.RepoHtmlUrl,
                Icon = IconNames.open_in_new,
                IsVisible = true
            };
            opts.ReleaseNotesLabel ??= new LabelItem(string.Empty)
            {
                Icon = IconNames.new_releases,
                IsVisible = false
            };
            opts.CheckUpdateInDialogButton ??= new ButtonItem(NativeUiLocalization.T("updDlg.btn.check", lang))
            {
                Icon = IconNames.update,
                CommandId = "CheckUpdateInDialog"
            };
            opts.InstallUpdateInDialogButton ??= new ButtonItem(NativeUiLocalization.T("updDlg.btn.install", lang))
            {
                Icon = IconNames.cloud_download,
                CommandId = "InstallUpdateInDialog"
            };
            opts.RestartServerInDialogButton ??= new ButtonItem(NativeUiLocalization.T("updDlg.btn.restart", lang))
            {
                Icon = IconNames.restart_alt,
                CommandId = "RestartServerInDialog"
            };
            opts.SpacerSettings ??= new SpacerItem(SpacerSize.Small);
            opts.SettingsCaption ??= new CaptionItem(NativeUiLocalization.T("updDlg.settingsCaption", lang))
            {
                Icon = IconNames.settings
            };
        }

        public override void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            if (_plugin?.UpdateService != null)
            {
                _plugin.UpdateService.StatusChanged -= OnUpdateStatusChanged;
            }

            lock (_uiLock)
            {
            }

            base.Dispose();
        }
    }
}
