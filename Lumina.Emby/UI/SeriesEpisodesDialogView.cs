using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Plugins.UI;
using MediaBrowser.Model.Plugins.UI.Views;
using MediaBrowser.Model.Plugins.UI.Views.Enums;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.Subtitle;

namespace Lumina.Emby.UI
{
    /// <summary>
    /// Native Emby modal dialog displaying per-episode intro/outro markers, subtitle tracks,
    /// live translation progress, and actions to translate the whole series or open a single-episode dialog.
    /// </summary>
    public sealed class SeriesEpisodesDialogView : PluginDialogViewBase
    {
        private const int PageSize = 20;

        private readonly Plugin _plugin;
        private readonly long _seriesId;
        private readonly bool _allowAdminActions;
        private readonly SeriesEpisodesDialogOptions _options = new();
        private readonly object _uiLock = new();
        private readonly HashSet<long> _knownEpisodeIds = new();

        private string _seriesName = string.Empty;
        private string _boundUserId = string.Empty;
        private int _currentPage = 1;
        private string _feedbackMessage = string.Empty;
        private ItemStatus _feedbackLevel = ItemStatus.None;
        private bool _hadActiveJobInSeries;
        private int _awaitingChildDialog;
        private int _disposed;

        public long SeriesId => _seriesId;
        public bool HasMutated { get; private set; }
        public string LastFeedbackMessage { get; private set; } = string.Empty;
        public ItemStatus LastFeedbackLevel { get; private set; } = ItemStatus.None;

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

        public override string Caption => "Lumina";

        public override string SubCaption => NativeUiLocalization.T("seriesDlg.title");

        public SeriesEpisodesDialogView(
            Plugin plugin,
            long seriesId,
            bool allowAdminActions = true,
            UserDto user = null)
            : base((plugin ?? Plugin.Instance)?.Id.ToString("N") ?? Plugin.PluginGuid.ToString("N"))
        {
            _plugin = plugin ?? Plugin.Instance;
            _seriesId = seriesId;
            _allowAdminActions = allowAdminActions;

            ViewOptions.DialogSize = DialogSize.MediumTall;
            AllowOk = false;
            AllowCancel = true;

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

        private void OnSubtitleProgressUpdated(object sender, SubtitleOverallSnapshot snapshot)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            var relevant = false;
            lock (_uiLock)
            {
                var hasActiveForSeries = snapshot?.ActiveJobs != null && snapshot.ActiveJobs.Any(j =>
                    j.SeriesId == _seriesId || (j.EpisodeId > 0 && _knownEpisodeIds.Contains(j.EpisodeId)));
                if (hasActiveForSeries || _hadActiveJobInSeries)
                {
                    relevant = true;
                }
                else if (snapshot?.RecentJobs != null && snapshot.RecentJobs.Any(j =>
                             (j.SeriesId == _seriesId || (j.EpisodeId > 0 && _knownEpisodeIds.Contains(j.EpisodeId))) &&
                             j.FinishedAt.HasValue &&
                             (DateTimeOffset.UtcNow - j.FinishedAt.Value).TotalSeconds <= 5))
                {
                    relevant = true;
                }
            }

            if (!relevant)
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
            if (string.IsNullOrWhiteSpace(commandId))
            {
                return Task.FromResult<IPluginUIView>(null);
            }

            if (commandId.StartsWith("OpenSeriesDetails", StringComparison.Ordinal) ||
                commandId.StartsWith("ToggleSeriesExpand", StringComparison.Ordinal) ||
                commandId.StartsWith("UserSubOpenSeries", StringComparison.Ordinal))
            {
                var requestedSid = ParseTrailingId(commandId, data, itemId);
                if (requestedSid == _seriesId)
                {
                    // Idempotent guard for rapid double-clicks while this series dialog is already active.
                    return Task.FromResult<IPluginUIView>(this);
                }

                return Task.FromResult<IPluginUIView>(null);
            }

            if (commandId.StartsWith("OpenEpisodeTranslate", StringComparison.Ordinal))
            {
                EnsureSubtitlePermission(lang);
                var epId = ParseTrailingId(commandId, data, itemId);
                if (epId <= 0)
                {
                    return Task.FromResult<IPluginUIView>(null);
                }

                if (!CanAccessItem(epId))
                {
                    throw new EmbyUserException(NativeUiLocalization.T("seriesDlg.folderDenied", lang), null);
                }

                var childDialog = new EpisodeTranslateDialogView(_plugin, epId, User);
                Interlocked.Exchange(ref _awaitingChildDialog, 1);
                return Task.FromResult<IPluginUIView>(childDialog);
            }

            if (commandId.StartsWith("OpenEpisodeMarkers", StringComparison.Ordinal))
            {
                if (!CanRunAdminAction())
                {
                    throw new EmbyUserException(NativeUiLocalization.T("seriesDlg.adminOnly", lang), null);
                }

                var epId = ParseTrailingId(commandId, data, itemId);
                if (epId <= 0)
                {
                    return Task.FromResult<IPluginUIView>(null);
                }

                if (!CanAccessItem(epId))
                {
                    throw new EmbyUserException(NativeUiLocalization.T("seriesDlg.folderDenied", lang), null);
                }

                var markerDialog = new EpisodeIntroEditDialogView(_plugin, epId, User);
                Interlocked.Exchange(ref _awaitingChildDialog, 1);
                return Task.FromResult<IPluginUIView>(markerDialog);
            }

            if (commandId.StartsWith("OpenSeriesGlossary", StringComparison.Ordinal))
            {
                if (!CanRunAdminAction())
                {
                    throw new EmbyUserException(NativeUiLocalization.T("seriesDlg.adminOnly", lang), null);
                }

                if (!CanAccessCurrentSeries())
                {
                    throw new EmbyUserException(NativeUiLocalization.T("seriesDlg.folderDenied", lang), null);
                }

                var glossaryDialog = new SeriesGlossaryDialogView(_plugin, _seriesId, _seriesName, User);
                Interlocked.Exchange(ref _awaitingChildDialog, 1);
                return Task.FromResult<IPluginUIView>(glossaryDialog);
            }

            switch (commandId)
            {
                case "TranslateSeriesFromDialog":
                    EnsureSubtitlePermission(lang);
                    if (!CanAccessCurrentSeries())
                    {
                        lock (_uiLock)
                        {
                            _feedbackMessage = NativeUiLocalization.T("seriesDlg.folderDenied", lang);
                            _feedbackLevel = ItemStatus.Failed;
                            LastFeedbackMessage = _feedbackMessage;
                            LastFeedbackLevel = _feedbackLevel;
                        }
                        break;
                    }

                    var result = DashboardDataService.StartTranslateSeries(
                        seriesId: _seriesId,
                        language: lang,
                        plugin: _plugin,
                        user: ResolveDomainUser());
                    lock (_uiLock)
                    {
                        if (result.Accepted)
                        {
                            HasMutated = true;
                        }

                        _feedbackMessage = result.Message ?? string.Empty;
                        _feedbackLevel = result.Accepted
                            ? ItemStatus.Succeeded
                            : (_plugin?.SubtitleTranslationService == null ? ItemStatus.Failed : ItemStatus.Warning);
                        LastFeedbackMessage = _feedbackMessage;
                        LastFeedbackLevel = _feedbackLevel;
                    }
                    break;

                case "ToggleSeriesAutoFromDialog":
                    if (!CanRunAdminAction())
                    {
                        lock (_uiLock)
                        {
                            _feedbackMessage = NativeUiLocalization.T("seriesDlg.adminOnly", lang);
                            _feedbackLevel = ItemStatus.Failed;
                            LastFeedbackMessage = _feedbackMessage;
                            LastFeedbackLevel = _feedbackLevel;
                        }
                        break;
                    }

                    var newState = DashboardDataService.ToggleAutoSubtitleSeries(_seriesId, enabled: null, plugin: _plugin);
                    lock (_uiLock)
                    {
                        HasMutated = true;
                        var displaySeries = string.IsNullOrWhiteSpace(_seriesName)
                            ? LuminaLocalization.T("dash.unknownSeries", lang)
                            : _seriesName;
                        _feedbackMessage = NativeUiLocalization.Format(
                            lang,
                            newState ? "seriesDlg.autoToggledOn" : "seriesDlg.autoToggledOff",
                            displaySeries);
                        _feedbackLevel = ItemStatus.Succeeded;
                        LastFeedbackMessage = _feedbackMessage;
                        LastFeedbackLevel = _feedbackLevel;
                    }
                    break;

                case "RefreshSeriesDialog":
                    lock (_uiLock)
                    {
                        _feedbackMessage = NativeUiLocalization.T("seriesDlg.refreshed", lang);
                        _feedbackLevel = ItemStatus.None;
                        // Keep benign refresh feedback inside the dialog only so closing does not leak it to the parent page.
                    }
                    break;

                case "SeriesDialogPrevPage":
                    lock (_uiLock)
                    {
                        _currentPage = Math.Max(1, _currentPage - 1);
                    }
                    break;

                case "SeriesDialogNextPage":
                    lock (_uiLock)
                    {
                        _currentPage++;
                    }
                    break;

                default:
                    return Task.FromResult<IPluginUIView>(null);
            }

            RefreshOptionsInPlace();
            return Task.FromResult<IPluginUIView>(this);
        }

        public override void OnDialogResult(IPluginUIView dialogView, bool completedOk, object data)
        {
            Interlocked.Exchange(ref _awaitingChildDialog, 0);
            try
            {
                if (Volatile.Read(ref _disposed) != 0)
                {
                    return;
                }

                var shouldRefresh = false;
                if (dialogView is EpisodeTranslateDialogView epDlg)
                {
                    if (completedOk || epDlg.SubmittedFailed)
                    {
                        var lang = LuminaLocalization.GetCurrentLanguage();
                        lock (_uiLock)
                        {
                            if (epDlg.SubmittedJob != null || !string.IsNullOrWhiteSpace(epDlg.ResultMessage))
                            {
                                if (!epDlg.SubmittedFailed)
                                {
                                    HasMutated = true;
                                }

                                _feedbackMessage = !string.IsNullOrWhiteSpace(epDlg.ResultMessage)
                                    ? epDlg.ResultMessage
                                    : NativeUiLocalization.Format(lang, "epDlg.submitted", epDlg.SubmittedJob?.EpisodeLabel ?? string.Empty);
                                _feedbackLevel = epDlg.SubmittedFailed ? ItemStatus.Failed : ItemStatus.Succeeded;
                                LastFeedbackMessage = _feedbackMessage;
                                LastFeedbackLevel = _feedbackLevel;
                                shouldRefresh = true;
                            }
                        }
                    }
                }
                else if (dialogView is SeriesGlossaryDialogView glossaryDlg)
                {
                    if (completedOk || glossaryDlg.HasMutated)
                    {
                        lock (_uiLock)
                        {
                            if (glossaryDlg.HasMutated)
                            {
                                HasMutated = true;
                            }

                            if (!string.IsNullOrWhiteSpace(glossaryDlg.LastFeedbackMessage))
                            {
                                _feedbackMessage = glossaryDlg.LastFeedbackMessage;
                                _feedbackLevel = glossaryDlg.LastFeedbackLevel != ItemStatus.None
                                    ? glossaryDlg.LastFeedbackLevel
                                    : ItemStatus.Succeeded;
                                LastFeedbackMessage = _feedbackMessage;
                                LastFeedbackLevel = _feedbackLevel;
                            }

                            shouldRefresh = true;
                        }
                    }
                }
                else if (dialogView is EpisodeIntroEditDialogView markerDlg)
                {
                    if (completedOk || markerDlg.HasMutated)
                    {
                        lock (_uiLock)
                        {
                            if (markerDlg.HasMutated)
                            {
                                HasMutated = true;
                            }

                            if (!string.IsNullOrWhiteSpace(markerDlg.LastFeedbackMessage))
                            {
                                _feedbackMessage = markerDlg.LastFeedbackMessage;
                                _feedbackLevel = markerDlg.LastFeedbackLevel != ItemStatus.None
                                    ? markerDlg.LastFeedbackLevel
                                    : ItemStatus.Succeeded;
                                LastFeedbackMessage = _feedbackMessage;
                                LastFeedbackLevel = _feedbackLevel;
                            }

                            shouldRefresh = true;
                        }
                    }
                }
                else if (completedOk && data is string msg && !string.IsNullOrWhiteSpace(msg))
                {
                    lock (_uiLock)
                    {
                        HasMutated = true;
                        _feedbackMessage = msg;
                        _feedbackLevel = ItemStatus.Succeeded;
                        LastFeedbackMessage = _feedbackMessage;
                        LastFeedbackLevel = _feedbackLevel;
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

        public override Task OnCancelCommand()
        {
            Interlocked.Exchange(ref _awaitingChildDialog, 0);
            Dispose();
            return base.OnCancelCommand();
        }

        public override Task Cancel()
        {
            // Emby calls Cancel() on the active dialog right before pushing a nested child dialog
            // (e.g. SeriesEpisodesDialogView -> EpisodeTranslateDialogView). Do not dispose during
            // that transition so OnDialogResult and live progress updates remain active when returning.
            if (Volatile.Read(ref _awaitingChildDialog) != 0)
            {
                return base.Cancel();
            }

            Dispose();
            return base.Cancel();
        }

        private MediaBrowser.Controller.Entities.User ResolveDomainUser()
        {
            return DashboardDataService.ResolveUserFromDto(User, _plugin);
        }

        private bool CanAccessCurrentSeries()
        {
            if (User == null)
            {
                return _allowAdminActions;
            }

            var domainUser = ResolveDomainUser();
            if (domainUser == null)
            {
                return false;
            }

            return DashboardDataService.CanUserAccessSeries(domainUser, _seriesId, _plugin);
        }

        private bool CanAccessItem(long itemId)
        {
            if (itemId <= 0)
            {
                return false;
            }

            if (User == null)
            {
                return _allowAdminActions;
            }

            var domainUser = ResolveDomainUser();
            if (domainUser == null)
            {
                return false;
            }

            return DashboardDataService.CanUserAccessItemId(domainUser, itemId, _plugin);
        }

        private void EnsureSubtitlePermission(LuminaLanguage lang)
        {
            if (User != null)
            {
                if (!DashboardDataService.CanUserDtoTranslateSubtitles(User, _plugin))
                {
                    throw new EmbyUserException(LuminaLocalization.T("api.subPermDenied", lang), null);
                }

                return;
            }

            if (!_allowAdminActions)
            {
                throw new EmbyUserException(LuminaLocalization.T("api.subPermDenied", lang), null);
            }
        }

        private bool CanRunAdminAction()
        {
            if (!_allowAdminActions)
            {
                return false;
            }

            if (User == null)
            {
                return true;
            }

            var domainUser = DashboardDataService.ResolveUserFromDto(User, _plugin);
            if (domainUser == null)
            {
                return false;
            }

            return SubtitlePermissionHelper.IsAdministrator(domainUser, _plugin?.UserManager);
        }

        private void RefreshOptionsInPlace()
        {
            lock (_uiLock)
            {
                var lang = LuminaLocalization.GetCurrentLanguage();
                var opts = _options;
                ContentData = opts;

                var domainUser = DashboardDataService.ResolveUserFromDto(User, _plugin);
                var details = DashboardDataService.GetSeriesDetails(_seriesId, lang, _plugin, domainUser);
                _seriesName = details.SeriesName ?? LuminaLocalization.T("dash.unknownSeries", lang);

                _knownEpisodeIds.Clear();
                foreach (var ep in details.Episodes)
                {
                    _knownEpisodeIds.Add(ep.EpisodeId);
                }

                var hasAnyActive = details.Episodes.Any(e => e.HasActiveSubtitleJob);
                _hadActiveJobInSeries = hasAnyActive;

                opts.DynamicTitle = string.IsNullOrWhiteSpace(details.LibraryName)
                    ? _seriesName
                    : $"{_seriesName} · {details.LibraryName}";
                opts.ShowAdminActions = _allowAdminActions;

                var autoText = details.SubtitleAutoEnabled
                    ? NativeUiLocalization.T("seriesDlg.autoOn", lang)
                    : NativeUiLocalization.T("seriesDlg.autoOff", lang);
                var summaryText = NativeUiLocalization.Format(
                    lang,
                    "seriesDlg.summaryText",
                    details.TotalEpisodes,
                    details.AnalyzedEpisodes,
                    details.IntroCount,
                    details.OutroCount,
                    details.ExternalSubtitleCount,
                    details.EmbeddedSubtitleCount,
                    details.TranslatedSubtitleCount,
                    autoText);

                var summaryLevel = hasAnyActive
                    ? ItemStatus.InProgress
                    : (details.TotalEpisodes > 0 && details.AnalyzedEpisodes >= details.TotalEpisodes
                        ? ItemStatus.Succeeded
                        : ItemStatus.None);

                opts.SeriesSummaryStatus = new StatusItem(
                    NativeUiLocalization.T("seriesDlg.summaryLabel", lang),
                    summaryText,
                    summaryLevel);

                opts.HasFeedback = !string.IsNullOrWhiteSpace(_feedbackMessage);
                opts.FeedbackStatus = new StatusItem(
                    NativeUiLocalization.T("seriesDlg.feedbackLabel", lang),
                    NativeUiLocalization.ToLocaleText(_feedbackMessage, lang),
                    _feedbackLevel);

                opts.TranslateSeriesButton.Caption = NativeUiLocalization.T("seriesDlg.btn.translateSeries", lang);
                opts.TranslateSeriesButton.ConfirmationPrompt = NativeUiLocalization.Format(
                    lang,
                    "seriesDlg.btn.translateSeriesConfirm",
                    _seriesName);
                opts.TranslateSeriesButton.IsEnabled = details.TranslatableEpisodesCount > 0;

                opts.ToggleAutoButton.Caption = details.SubtitleAutoEnabled
                    ? NativeUiLocalization.T("seriesDlg.btn.disableAuto", lang)
                    : NativeUiLocalization.T("seriesDlg.btn.enableAuto", lang);
                opts.ToggleAutoButton.IsVisible = _allowAdminActions;
                opts.ToggleAutoButton.IsEnabled = _allowAdminActions && _plugin?.SubtitleTranslationService != null;

                opts.GlossaryButton.Caption = details.GlossaryCount > 0
                    ? NativeUiLocalization.Format(lang, "seriesDlg.btn.glossaryCount", details.GlossaryCount)
                    : NativeUiLocalization.T("seriesDlg.btn.glossary", lang);
                opts.GlossaryButton.IsVisible = _allowAdminActions;
                opts.GlossaryButton.IsEnabled = _allowAdminActions && _plugin?.GlossaryRepository != null;

                opts.RefreshButton.Caption = NativeUiLocalization.T("seriesDlg.btn.refresh", lang);

                var totalEpisodes = details.Episodes.Count;
                var totalPages = Math.Max(1, (int)Math.Ceiling(totalEpisodes / (double)PageSize));
                _currentPage = Math.Clamp(_currentPage, 1, totalPages);
                var hasMultiplePages = totalPages > 1;

                opts.HasMultiplePages = hasMultiplePages;
                opts.EpisodesCaption.Caption = hasMultiplePages
                    ? NativeUiLocalization.Format(lang, "seriesDlg.episodesCaption", _currentPage, totalPages, totalEpisodes)
                    : NativeUiLocalization.Format(lang, "seriesDlg.episodesCaptionSingle", totalEpisodes);
                opts.PrevPageButton.Caption = NativeUiLocalization.T("seriesDlg.btn.prevPage", lang);
                opts.NextPageButton.Caption = NativeUiLocalization.T("seriesDlg.btn.nextPage", lang);
                opts.PrevPageButton.IsVisible = hasMultiplePages;
                opts.NextPageButton.IsVisible = hasMultiplePages;
                opts.PrevPageButton.IsEnabled = hasMultiplePages && _currentPage > 1;
                opts.NextPageButton.IsEnabled = hasMultiplePages && _currentPage < totalPages;

                opts.EpisodesList.Clear();
                if (totalEpisodes == 0)
                {
                    opts.EpisodesList.Add(new GenericListItem(
                        IconNames.info,
                        NativeUiLocalization.T("seriesDlg.emptyTitle", lang),
                        NativeUiLocalization.T("seriesDlg.emptyDesc", lang))
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = ItemStatus.None
                    });
                    return;
                }

                var translateBtnCaption = NativeUiLocalization.T("seriesDlg.btn.translateEpisode", lang);
                var editMarkersBtnCaption = NativeUiLocalization.T("seriesDlg.btn.editMarkers", lang);
                var pageEpisodes = details.Episodes.Skip((_currentPage - 1) * PageSize).Take(PageSize);
                foreach (var ep in pageEpisodes)
                {
                    var subSummary = ep.HasTranslatableSubtitles || ep.TranslatedCount > 0
                        ? NativeUiLocalization.Format(
                            lang,
                            "seriesDlg.epSubStats",
                            ep.ExternalSubtitleCount,
                            ep.EmbeddedSubtitleCount,
                            ep.TranslatedCount)
                        : NativeUiLocalization.T("seriesDlg.epNoSubs", lang);

                    var secondaryParts = new List<string>();
                    if (!string.IsNullOrWhiteSpace(ep.MarkerText))
                    {
                        secondaryParts.Add(ep.MarkerText);
                    }

                    if (ep.HasActiveSubtitleJob)
                    {
                        var stage = string.IsNullOrWhiteSpace(ep.ActiveSubtitleStage)
                            ? NativeUiLocalization.T("userSub.itemActiveTag", lang)
                            : ep.ActiveSubtitleStage;
                        secondaryParts.Add(NativeUiLocalization.Format(lang, "seriesDlg.epTranslating", ep.ActiveSubtitlePercent, stage));
                    }

                    secondaryParts.Add(subSummary);

                    TagItem tag;
                    ItemStatus itemStatus;
                    if (ep.HasActiveSubtitleJob)
                    {
                        tag = new TagItem(
                            NativeUiLocalization.Format(lang, "seriesDlg.tag.translating", ep.ActiveSubtitlePercent),
                            TagTypes.Light,
                            null);
                        itemStatus = ItemStatus.InProgress;
                    }
                    else if (ep.TranslatedCount > 0)
                    {
                        tag = new TagItem(
                            NativeUiLocalization.Format(lang, "seriesDlg.tag.translated", ep.TranslatedCount),
                            TagTypes.Light,
                            "#52B54B");
                        itemStatus = ItemStatus.Succeeded;
                    }
                    else if (ep.HasTranslatableSubtitles)
                    {
                        tag = new TagItem(
                            NativeUiLocalization.Format(lang, "seriesDlg.tag.subs", ep.TranslatableSubtitleCount),
                            TagTypes.Light,
                            null);
                        itemStatus = ItemStatus.None;
                    }
                    else
                    {
                        tag = new TagItem(
                            NativeUiLocalization.T("seriesDlg.tag.noSub", lang),
                            TagTypes.Light,
                            null);
                        itemStatus = ItemStatus.None;
                    }

                    var row = new GenericListItem(
                        ep.HasActiveSubtitleJob ? IconNames.translate : IconNames.play_arrow,
                        ep.Label,
                        string.Join(" · ", secondaryParts))
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = itemStatus,
                        Tag = tag,
                        HasPercentage = ep.HasActiveSubtitleJob,
                        PercentComplete = ep.HasActiveSubtitleJob ? Math.Clamp(ep.ActiveSubtitlePercent, 0, 100) : 0,
                        Button1 = new ButtonItem(translateBtnCaption)
                        {
                            CommandId = $"OpenEpisodeTranslate:{ep.EpisodeId}",
                            ItemData = ep.EpisodeId.ToString(),
                            Icon = IconNames.translate,
                            IsEnabled = ep.HasTranslatableSubtitles
                        },
                        Button2 = _allowAdminActions
                            ? new ButtonItem(editMarkersBtnCaption)
                            {
                                CommandId = $"OpenEpisodeMarkers:{ep.EpisodeId}",
                                ItemData = ep.EpisodeId.ToString(),
                                Icon = IconNames.schedule,
                                IsEnabled = _plugin?.IntroDetectionEngine != null
                            }
                            : null
                    };

                    opts.EpisodesList.Add(row);
                }
            }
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
