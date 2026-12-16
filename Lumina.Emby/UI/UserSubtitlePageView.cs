using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Plugins.UI;
using MediaBrowser.Model.Plugins.UI.Views;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.Subtitle;

namespace Lumina.Emby.UI
{
    /// <summary>
    /// Native Emby user-menu page allowing authorized non-admin (and admin) users to search
    /// their accessible media libraries and submit AI subtitle translation jobs via native modal dialogs.
    /// </summary>
    public sealed class UserSubtitlePageView : PluginPageViewBase, IPluginPageView
    {
        private const int SearchLimit = 30;

        private readonly Plugin _plugin;
        private readonly UserSubtitleOptions _options = new();
        private readonly object _uiLock = new();

        private string _searchKeyword = string.Empty;
        private string _feedbackMessage = string.Empty;
        private ItemStatus _feedbackLevel = ItemStatus.None;
        private string _boundUserId = string.Empty;
        private int _disposed;

        public override string Caption => "Lumina";

        // MUST NOT be "字幕翻译" / "字幕翻譯" to avoid Web-UI detectPages() collision with admin Subtitle Settings tab.
        public override string SubCaption => NativeUiLocalization.T("userSub.subCaption");

        public override UserDto User
        {
            get => base.User;
            set
            {
                base.User = value;
                var newKey = value?.Id ?? value?.Name ?? string.Empty;
                var shouldRefresh = false;
                lock (_uiLock)
                {
                    if (!string.Equals(_boundUserId, newKey, StringComparison.OrdinalIgnoreCase))
                    {
                        _boundUserId = newKey;
                        shouldRefresh = value != null;
                    }
                }

                if (shouldRefresh && Volatile.Read(ref _disposed) == 0)
                {
                    RefreshOptionsInPlace();
                }
            }
        }

        public UserSubtitlePageView(Plugin plugin, UserDto user = null)
            : base((plugin ?? Plugin.Instance)?.Id.ToString("N") ?? Plugin.PluginGuid.ToString("N"))
        {
            _plugin = plugin ?? Plugin.Instance;
            ShowSave = false;
            AllowSave = false;
            ShowBack = false;
            AllowBack = false;

            ContentData = _options;
            if (user != null)
            {
                User = user;
            }
            else
            {
                RefreshOptionsInPlace();
            }

            if (_plugin?.SubtitleTranslationService?.ProgressTracker != null)
            {
                _plugin.SubtitleTranslationService.ProgressTracker.ProgressUpdated += OnSubtitleProgressUpdated;
            }
        }

        internal void BindUserAndRefresh(UserDto user)
        {
            if (user == null || Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            base.User = user;
            lock (_uiLock)
            {
                _boundUserId = user.Id ?? user.Name ?? string.Empty;
            }

            RefreshOptionsInPlace();
        }

        private void OnSubtitleProgressUpdated(object sender, SubtitleOverallSnapshot snapshot)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            RefreshOptionsInPlace();
            if (Volatile.Read(ref _disposed) == 0)
            {
                RaiseUIViewInfoChanged();
            }
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            var lang = LuminaLocalization.GetCurrentLanguage();
            EnsureAuthorized(lang);

            if (string.IsNullOrWhiteSpace(commandId))
            {
                return Task.FromResult<IPluginUIView>(null);
            }

            lock (_uiLock)
            {
                if (ContentData is UserSubtitleOptions posted && posted.SearchKeyword != null)
                {
                    _searchKeyword = posted.SearchKeyword.Trim();
                }
            }

            if (commandId.StartsWith("UserSubOpenSeries", StringComparison.Ordinal))
            {
                var seriesId = ParseTrailingId(commandId, data, itemId);
                if (seriesId <= 0)
                {
                    return Task.FromResult<IPluginUIView>(null);
                }

                var domainUser = ResolveDomainUser();
                if (!DashboardDataService.CanUserAccessSeries(domainUser, seriesId, _plugin))
                {
                    throw new EmbyUserException(NativeUiLocalization.T("seriesDlg.folderDenied", lang), null);
                }

                return Task.FromResult<IPluginUIView>(
                    new SeriesEpisodesDialogView(_plugin, seriesId, allowAdminActions: false, user: User));
            }

            if (commandId.StartsWith("UserSubOpenEpisode", StringComparison.Ordinal))
            {
                var mediaItemId = ParseTrailingId(commandId, data, itemId);
                if (mediaItemId <= 0)
                {
                    return Task.FromResult<IPluginUIView>(null);
                }

                var domainUser = ResolveDomainUser();
                if (!DashboardDataService.CanUserAccessItemId(domainUser, mediaItemId, _plugin))
                {
                    throw new EmbyUserException(NativeUiLocalization.T("seriesDlg.folderDenied", lang), null);
                }

                return Task.FromResult<IPluginUIView>(
                    new EpisodeTranslateDialogView(_plugin, mediaItemId, User));
            }

            switch (commandId)
            {
                case "UserSubSearch":
                    break;

                case "UserSubClear":
                    lock (_uiLock)
                    {
                        _searchKeyword = string.Empty;
                    }
                    break;

                case "UserSubRefresh":
                    break;

                case "DialogCancel":
                    // Idempotent guard if a user double-clicks the close button while a child dialog is closing.
                    return Task.FromResult<IPluginUIView>(this);

                default:
                    return Task.FromResult<IPluginUIView>(null);
            }

            RefreshOptionsInPlace();
            return Task.FromResult<IPluginUIView>(this);
        }

        public override void OnDialogResult(IPluginUIView dialogView, bool completedOk, object data)
        {
            try
            {
                if (Volatile.Read(ref _disposed) != 0)
                {
                    return;
                }

                var shouldRefresh = false;
                var lang = LuminaLocalization.GetCurrentLanguage();

                if (dialogView is EpisodeTranslateDialogView epDlg)
                {
                    if (completedOk || epDlg.SubmittedFailed)
                    {
                        lock (_uiLock)
                        {
                            if (epDlg.SubmittedJob != null || !string.IsNullOrWhiteSpace(epDlg.ResultMessage))
                            {
                                _feedbackMessage = !string.IsNullOrWhiteSpace(epDlg.ResultMessage)
                                    ? epDlg.ResultMessage
                                    : NativeUiLocalization.Format(lang, "epDlg.submitted", epDlg.SubmittedJob?.EpisodeLabel ?? string.Empty);
                                _feedbackLevel = epDlg.SubmittedFailed ? ItemStatus.Failed : ItemStatus.Succeeded;
                                shouldRefresh = true;
                            }
                        }
                    }
                }
                else if (dialogView is SeriesEpisodesDialogView serDlg)
                {
                    if (serDlg.HasMutated || !string.IsNullOrWhiteSpace(serDlg.LastFeedbackMessage))
                    {
                        lock (_uiLock)
                        {
                            if (!string.IsNullOrWhiteSpace(serDlg.LastFeedbackMessage))
                            {
                                _feedbackMessage = serDlg.LastFeedbackMessage;
                                _feedbackLevel = serDlg.LastFeedbackLevel != ItemStatus.None
                                    ? serDlg.LastFeedbackLevel
                                    : (serDlg.HasMutated ? ItemStatus.Succeeded : ItemStatus.None);
                            }
                        }

                        shouldRefresh = true;
                    }
                }
                else if (completedOk && data is string msg && !string.IsNullOrWhiteSpace(msg))
                {
                    lock (_uiLock)
                    {
                        _feedbackMessage = msg;
                        _feedbackLevel = ItemStatus.Succeeded;
                        shouldRefresh = true;
                    }
                }

                if (shouldRefresh)
                {
                    RefreshOptionsInPlace();
                    RaiseUIViewInfoChanged();
                }
            }
            finally
            {
                if (!ReferenceEquals(dialogView, this))
                {
                    (dialogView as IDisposable)?.Dispose();
                }
            }
        }

        private User ResolveDomainUser()
        {
            return DashboardDataService.ResolveUserFromDto(User, _plugin);
        }

        private void EnsureAuthorized(LuminaLanguage lang)
        {
            if (!DashboardDataService.CanUserDtoTranslateSubtitles(User, _plugin))
            {
                var deniedMsg = LuminaLocalization.T("api.subPermDenied", lang);
                throw new SecurityException(deniedMsg, deniedMsg, SecurityExceptionType.UserRestrictedFromFeature);
            }
        }

        private void RefreshOptionsInPlace()
        {
            lock (_uiLock)
            {
                var lang = LuminaLocalization.GetCurrentLanguage();
                var opts = _options;
                ContentData = opts;

                var cfg = _plugin?.ConfigStore?.Current ?? new PluginConfiguration();
                var domainUser = ResolveDomainUser();
                var activeJobs = domainUser != null
                    ? DashboardDataService.GetActiveSubtitleJobs(language: lang, plugin: _plugin, user: domainUser)
                    : new List<SubtitleJobSnapshot>();

                // Status card (strictly scoped to jobs accessible to the current user)
                if (!cfg.EnableSubtitleTranslation)
                {
                    opts.StatusCard = new StatusItem(
                        NativeUiLocalization.T("userSub.statusLabel", lang),
                        NativeUiLocalization.T("userSub.statusDisabled", lang),
                        ItemStatus.Warning);
                }
                else if (activeJobs.Count > 0)
                {
                    var runningCount = activeJobs.Count(j => string.Equals(j.State, "Running", StringComparison.OrdinalIgnoreCase));
                    var queuedCount = Math.Max(0, activeJobs.Count - runningCount);
                    var avgPercent = (int)Math.Round(activeJobs.Average(j => Math.Clamp(j.Percent, 0, 100)));
                    opts.StatusCard = new StatusItem(
                        NativeUiLocalization.T("userSub.statusLabel", lang),
                        NativeUiLocalization.Format(
                            lang,
                            "userSub.statusRunning",
                            activeJobs.Count,
                            runningCount,
                            queuedCount,
                            avgPercent),
                        ItemStatus.InProgress);
                }
                else
                {
                    opts.StatusCard = new StatusItem(
                        NativeUiLocalization.T("userSub.statusLabel", lang),
                        NativeUiLocalization.T("userSub.statusReady", lang),
                        ItemStatus.Succeeded);
                }

                // Feedback card
                opts.HasFeedback = !string.IsNullOrWhiteSpace(_feedbackMessage);
                opts.FeedbackStatus = new StatusItem(
                    NativeUiLocalization.T("userSub.feedbackLabel", lang),
                    NativeUiLocalization.ToLocaleText(_feedbackMessage, lang),
                    _feedbackLevel);

                // Active jobs list
                opts.ActiveJobsCaption.Caption = NativeUiLocalization.T("userSub.activeCaption", lang);
                opts.ActiveJobsList.Clear();
                foreach (var job in activeJobs)
                {
                    var sec = Math.Max(0, (int)(DateTimeOffset.UtcNow - job.StartedAt).TotalSeconds);
                    var batchDetail = job.TotalBatches > 0
                        ? NativeUiLocalization.Format(lang, "userSub.batchDetail", job.CompletedBatches, job.TotalBatches, job.TranslatedLines, job.TotalLines)
                        : string.Empty;
                    var title = !string.IsNullOrWhiteSpace(job.EpisodeLabel) &&
                                !string.Equals(job.EpisodeLabel, job.SeriesName, StringComparison.OrdinalIgnoreCase)
                        ? $"{job.SeriesName} · {job.EpisodeLabel}"
                        : (!string.IsNullOrWhiteSpace(job.SeriesName) ? job.SeriesName : job.EpisodeLabel ?? string.Empty);
                    var stage = string.IsNullOrWhiteSpace(job.Stage)
                        ? NativeUiLocalization.T("userSub.itemActiveTag", lang)
                        : NativeUiLocalization.ToLocaleText(job.Stage, lang);

                    opts.ActiveJobsList.Add(new GenericListItem(
                        IconNames.translate,
                        title,
                        $"{stage}{batchDetail} ({job.Percent}% · {FormatElapsed(sec, lang)})")
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = ItemStatus.InProgress,
                        HasPercentage = true,
                        PercentComplete = Math.Clamp(job.Percent, 0, 100),
                        Tag = new TagItem($"{job.Percent}%", TagTypes.Light, null)
                    });
                }

                opts.HasActiveJobs = opts.ActiveJobsList.Count > 0;
                opts.ActiveJobsCaption.IsVisible = opts.HasActiveJobs;

                // Search controls
                opts.SearchCaption.Caption = NativeUiLocalization.T("userSub.searchCaption", lang);
                opts.SearchKeyword = _searchKeyword;
                opts.SearchButton.Caption = NativeUiLocalization.T("userSub.btn.search", lang);
                opts.ClearButton.Caption = NativeUiLocalization.T("userSub.btn.clear", lang);
                opts.ClearButton.IsEnabled = !string.IsNullOrWhiteSpace(_searchKeyword);
                opts.RefreshButton.Caption = NativeUiLocalization.T("userSub.btn.refresh", lang);

                // Media search results scoped strictly to the resolved domain user
                opts.MediaResultsList.Clear();
                if (domainUser == null)
                {
                    opts.ResultsCaption.Caption = NativeUiLocalization.Format(lang, "userSub.resultsCaptionRecent", 0);
                    opts.MediaResultsList.Add(new GenericListItem(
                        IconNames.info,
                        NativeUiLocalization.T("userSub.emptyRecentTitle", lang),
                        NativeUiLocalization.T("userSub.emptyRecentDesc", lang))
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = ItemStatus.None
                    });
                    return;
                }

                var items = DashboardDataService.SearchTranslatableMedia(
                    domainUser,
                    _searchKeyword,
                    SearchLimit,
                    lang,
                    _plugin);

                opts.ResultsCaption.Caption = string.IsNullOrWhiteSpace(_searchKeyword)
                    ? NativeUiLocalization.Format(lang, "userSub.resultsCaptionRecent", items.Count)
                    : NativeUiLocalization.Format(lang, "userSub.resultsCaptionSearch", _searchKeyword, items.Count);

                if (items.Count == 0)
                {
                    var isSearch = !string.IsNullOrWhiteSpace(_searchKeyword);
                    opts.MediaResultsList.Add(new GenericListItem(
                        IconNames.info,
                        NativeUiLocalization.T(isSearch ? "userSub.emptySearchTitle" : "userSub.emptyRecentTitle", lang),
                        NativeUiLocalization.T(isSearch ? "userSub.emptySearchDesc" : "userSub.emptyRecentDesc", lang))
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = ItemStatus.None
                    });
                    return;
                }

                var selectEpCaption = NativeUiLocalization.T("userSub.btn.selectEpisodes", lang);
                var translateSubCaption = NativeUiLocalization.T("userSub.btn.translateSubtitle", lang);

                foreach (var media in items)
                {
                    var icon = media.IsSeries
                        ? IconNames.tv
                        : (string.Equals(media.ItemType, "Movie", StringComparison.OrdinalIgnoreCase)
                            ? IconNames.movie
                            : IconNames.play_arrow);

                    var descParts = new List<string>();
                    if (!string.IsNullOrWhiteSpace(media.LibraryName))
                    {
                        descParts.Add(media.LibraryName);
                    }

                    if (media.IsSeries)
                    {
                        descParts.Add(media.SubtitleSourceCount > 0 || media.SubtitleTranslatedCount > 0
                            ? NativeUiLocalization.Format(lang, "userSub.itemSeriesStats", media.SubtitleSourceCount, media.SubtitleTranslatedCount)
                            : NativeUiLocalization.T("userSub.itemSeriesHint", lang));
                    }
                    else
                    {
                        descParts.Add(media.SubtitleSourceCount > 0 || media.SubtitleTranslatedCount > 0
                            ? NativeUiLocalization.Format(lang, "userSub.itemSubStats", media.SubtitleSourceCount, media.SubtitleTranslatedCount)
                            : NativeUiLocalization.T("seriesDlg.epNoSubs", lang));
                    }

                    var tag = media.HasActiveSubtitleJob
                        ? new TagItem(NativeUiLocalization.T("userSub.itemActiveTag", lang), TagTypes.Light, null)
                        : new TagItem(media.ItemTypeLabel, TagTypes.Light, media.SubtitleTranslatedCount > 0 ? "#52B54B" : null);

                    var status = media.HasActiveSubtitleJob
                        ? ItemStatus.InProgress
                        : (media.SubtitleTranslatedCount > 0 ? ItemStatus.Succeeded : ItemStatus.None);

                    ButtonItem actionButton;
                    if (media.IsSeries)
                    {
                        actionButton = new ButtonItem(selectEpCaption)
                        {
                            CommandId = $"UserSubOpenSeries:{media.ItemId}",
                            ItemData = media.ItemId.ToString(),
                            Icon = IconNames.list,
                            IsEnabled = true
                        };
                    }
                    else
                    {
                        actionButton = new ButtonItem(translateSubCaption)
                        {
                            CommandId = $"UserSubOpenEpisode:{media.ItemId}",
                            ItemData = media.ItemId.ToString(),
                            Icon = IconNames.translate,
                            IsEnabled = media.CanTranslateDirectly
                        };
                    }

                    opts.MediaResultsList.Add(new GenericListItem(
                        icon,
                        media.DisplayTitle,
                        string.Join(" · ", descParts))
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = status,
                        Tag = tag,
                        Button1 = actionButton
                    });
                }
            }
        }

        private static string FormatElapsed(int elapsedSeconds, LuminaLanguage lang)
        {
            var safe = Math.Max(0, elapsedSeconds);
            if (safe >= 60)
            {
                return LuminaLocalization.Format(lang, "dash.elapsedMin", safe / 60, safe % 60);
            }

            return LuminaLocalization.Format(lang, "dash.elapsed", safe);
        }

        private static long ParseTrailingId(string commandId, string data, string itemId)
        {
            if (!string.IsNullOrWhiteSpace(commandId))
            {
                var idx = commandId.IndexOf(':');
                if (idx >= 0 && idx < commandId.Length - 1)
                {
                    var raw = commandId.Substring(idx + 1).Trim().Trim('"');
                    if (long.TryParse(raw, out var parsed) && parsed > 0)
                    {
                        return parsed;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(data) && long.TryParse(data.Trim().Trim('"'), out var fromData) && fromData > 0)
            {
                return fromData;
            }

            if (!string.IsNullOrWhiteSpace(itemId) && long.TryParse(itemId.Trim().Trim('"'), out var fromItem) && fromItem > 0)
            {
                return fromItem;
            }

            return 0;
        }

        public override void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            if (_plugin?.SubtitleTranslationService?.ProgressTracker != null)
            {
                _plugin.SubtitleTranslationService.ProgressTracker.ProgressUpdated -= OnSubtitleProgressUpdated;
            }

            lock (_uiLock)
            {
            }

            base.Dispose();
        }
    }
}
