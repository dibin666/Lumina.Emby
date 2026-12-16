using System;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Elements;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Plugins.UI;
using MediaBrowser.Model.Plugins.UI.Views;
using MediaBrowser.Model.Plugins.UI.Views.Enums;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.IntroSkip;

namespace Lumina.Emby.UI
{
    /// <summary>
    /// Native Emby modal dialog for inspecting, manually editing, clearing, or re-detecting
    /// a single episode's intro and credits markers.
    /// </summary>
    public sealed class EpisodeIntroEditDialogView : PluginDialogViewBase
    {
        private readonly Plugin _plugin;
        private readonly long _episodeId;
        private readonly object _uiLock = new();

        private EpisodeMarkerSnapshot _snapshot = new();
        private string _introStartText = string.Empty;
        private string _introEndText = string.Empty;
        private string _outroStartText = string.Empty;
        private string _feedbackMessage = string.Empty;
        private ItemStatus _feedbackLevel = ItemStatus.None;

        public long EpisodeId => _episodeId;
        public bool HasMutated { get; private set; }
        public string LastFeedbackMessage { get; private set; } = string.Empty;
        public ItemStatus LastFeedbackLevel { get; private set; } = ItemStatus.None;

        public override string Caption => "Lumina";

        public override string SubCaption => NativeUiLocalization.T("markerDlg.title");

        public override PluginViewOptions ViewOptions
        {
            get
            {
                base.ViewOptions.OKButtonCaption = NativeUiLocalization.T("markerDlg.okCaption");
                return base.ViewOptions;
            }
        }

        public EpisodeIntroEditDialogView(Plugin plugin, long episodeId, UserDto user = null)
            : base((plugin ?? Plugin.Instance)?.Id.ToString("N") ?? Plugin.PluginGuid.ToString("N"))
        {
            _plugin = plugin ?? Plugin.Instance;
            _episodeId = episodeId;
            User = user;

            base.ViewOptions.DialogSize = DialogSize.Medium;
            base.ViewOptions.OKButtonCaption = NativeUiLocalization.T("markerDlg.okCaption");
            AllowOk = true;
            AllowCancel = true;

            var lang = LuminaLocalization.GetCurrentLanguage();
            LoadSnapshotIntoFields();

            var opts = new EpisodeIntroEditDialogOptions();
            PopulateOptions(opts, lang);
            ContentData = opts;
        }

        private void LoadSnapshotIntoFields()
        {
            _snapshot = _plugin?.IntroDetectionEngine?.GetEpisodeMarkerDetails(_episodeId)
                        ?? new EpisodeMarkerSnapshot { EpisodeId = _episodeId };
            _introStartText = MarkerTimeHelper.FormatSeconds(_snapshot.IntroStartSec);
            _introEndText = MarkerTimeHelper.FormatSeconds(_snapshot.IntroEndSec);
            _outroStartText = MarkerTimeHelper.FormatSeconds(_snapshot.CreditsStartSec);
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            var lang = LuminaLocalization.GetCurrentLanguage();
            if (string.IsNullOrWhiteSpace(commandId))
            {
                return Task.FromResult<IPluginUIView>(null);
            }

            if (commandId.StartsWith("OpenEpisodeMarkers", StringComparison.Ordinal))
            {
                return Task.FromResult<IPluginUIView>(this);
            }

            var posted = ContentData as EpisodeIntroEditDialogOptions;
            if (posted != null)
            {
                lock (_uiLock)
                {
                    _introStartText = (posted.IntroStartText ?? string.Empty).Trim();
                    _introEndText = (posted.IntroEndText ?? string.Empty).Trim();
                    _outroStartText = (posted.OutroStartText ?? string.Empty).Trim();
                }
            }

            var engine = _plugin?.IntroDetectionEngine;
            switch (commandId)
            {
                case "RedetectEpisodeMarkers":
                {
                    if (engine == null)
                    {
                        lock (_uiLock)
                        {
                            _feedbackMessage = LuminaLocalization.T("api.introNotReady", lang);
                            _feedbackLevel = ItemStatus.Failed;
                        }
                        break;
                    }

                    var (accepted, msg) = engine.StartRedetectEpisode(_episodeId);
                    lock (_uiLock)
                    {
                        if (accepted) HasMutated = true;
                        _feedbackMessage = LuminaLocalization.ToLocaleText(msg, lang);
                        _feedbackLevel = accepted ? ItemStatus.InProgress : ItemStatus.Warning;
                        LastFeedbackMessage = _feedbackMessage;
                        LastFeedbackLevel = _feedbackLevel;
                    }
                    break;
                }

                case "ClearEpisodeMarkers":
                {
                    if (engine == null)
                    {
                        lock (_uiLock)
                        {
                            _feedbackMessage = LuminaLocalization.T("api.introNotReady", lang);
                            _feedbackLevel = ItemStatus.Failed;
                        }
                        break;
                    }

                    var (ok, msg) = engine.ClearEpisodeMarkers(_episodeId);
                    lock (_uiLock)
                    {
                        if (ok)
                        {
                            HasMutated = true;
                            LoadSnapshotIntoFields();
                        }

                        _feedbackMessage = LuminaLocalization.ToLocaleText(msg, lang);
                        _feedbackLevel = ok ? ItemStatus.Succeeded : ItemStatus.Failed;
                        LastFeedbackMessage = _feedbackMessage;
                        LastFeedbackLevel = _feedbackLevel;
                    }
                    break;
                }

                default:
                    return Task.FromResult<IPluginUIView>(null);
            }

            var updated = posted ?? new EpisodeIntroEditDialogOptions();
            PopulateOptions(updated, lang);
            ContentData = updated;
            return Task.FromResult<IPluginUIView>(this);
        }

        public override Task OnOkCommand(string providerId, string commandId, string data)
        {
            var lang = LuminaLocalization.GetCurrentLanguage();
            var engine = _plugin?.IntroDetectionEngine;
            if (engine == null)
            {
                throw new EmbyUserException(LuminaLocalization.T("api.introNotReady", lang), null);
            }

            string introStartRaw;
            string introEndRaw;
            string outroStartRaw;
            lock (_uiLock)
            {
                if (ContentData is EpisodeIntroEditDialogOptions posted)
                {
                    _introStartText = (posted.IntroStartText ?? string.Empty).Trim();
                    _introEndText = (posted.IntroEndText ?? string.Empty).Trim();
                    _outroStartText = (posted.OutroStartText ?? string.Empty).Trim();
                }

                introStartRaw = _introStartText;
                introEndRaw = _introEndText;
                outroStartRaw = _outroStartText;
            }

            if (!MarkerTimeHelper.TryParseTimeInput(introStartRaw, out var introStart))
            {
                throw new EmbyUserException(NativeUiLocalization.T("markerDlg.err.invalidIntroStart", lang), null);
            }

            if (!MarkerTimeHelper.TryParseTimeInput(introEndRaw, out var introEnd))
            {
                throw new EmbyUserException(NativeUiLocalization.T("markerDlg.err.invalidIntroEnd", lang), null);
            }

            if (!MarkerTimeHelper.TryParseTimeInput(outroStartRaw, out var outroStart))
            {
                throw new EmbyUserException(NativeUiLocalization.T("markerDlg.err.invalidOutroStart", lang), null);
            }

            var (ok, msg, updatedSnap) = engine.SaveManualMarkers(_episodeId, introStart, introEnd, outroStart);
            if (!ok)
            {
                throw new EmbyUserException(LuminaLocalization.ToLocaleText(msg, lang), null);
            }

            _snapshot = updatedSnap ?? _snapshot;
            HasMutated = true;
            var epLabel = !string.IsNullOrWhiteSpace(_snapshot.EpisodeLabel) ? _snapshot.EpisodeLabel : $"#{_episodeId}";
            LastFeedbackMessage = NativeUiLocalization.Format(lang, "markerDlg.saved", epLabel, LuminaLocalization.ToLocaleText(msg, lang));
            LastFeedbackLevel = ItemStatus.Succeeded;
            return Task.CompletedTask;
        }

        private void PopulateOptions(EpisodeIntroEditDialogOptions opts, LuminaLanguage lang)
        {
            lock (_uiLock)
            {
                var label = !string.IsNullOrWhiteSpace(_snapshot.EpisodeLabel)
                    ? _snapshot.EpisodeLabel
                    : $"#{_episodeId}";
                opts.DynamicTitle = !string.IsNullOrWhiteSpace(_snapshot.SeriesName)
                    ? $"{_snapshot.SeriesName} · {label}"
                    : label;

                var durText = _snapshot.DurationSeconds > 0
                    ? MarkerTimeHelper.FormatSeconds(_snapshot.DurationSeconds)
                    : "-";
                var srcText = string.IsNullOrWhiteSpace(_snapshot.Source)
                    ? NativeUiLocalization.T("markerDlg.sourceNone", lang)
                    : (string.Equals(_snapshot.Source, "Manual", StringComparison.OrdinalIgnoreCase)
                        ? NativeUiLocalization.T("markerDlg.sourceManual", lang)
                        : _snapshot.Source);

                var hasMarkers = (_snapshot.IntroStartSec.HasValue && _snapshot.IntroEndSec.HasValue) ||
                                 _snapshot.CreditsStartSec.HasValue;

                opts.SummaryStatus = new StatusItem(
                    NativeUiLocalization.T("markerDlg.summaryLabel", lang),
                    NativeUiLocalization.Format(lang, "markerDlg.summaryDuration", durText, srcText),
                    hasMarkers ? ItemStatus.Succeeded : ItemStatus.None);

                opts.HasFeedback = !string.IsNullOrWhiteSpace(_feedbackMessage);
                opts.FeedbackStatus = new StatusItem(
                    NativeUiLocalization.T("markerDlg.feedbackLabel", lang),
                    NativeUiLocalization.ToLocaleText(_feedbackMessage, lang),
                    _feedbackLevel);

                opts.IntroStartText = _introStartText;
                opts.IntroEndText = _introEndText;
                opts.OutroStartText = _outroStartText;

                opts.RedetectButton.Caption = NativeUiLocalization.T("markerDlg.btn.redetect", lang);
                opts.RedetectButton.IsEnabled = _plugin?.IntroDetectionEngine != null && _snapshot.ItemFound;
                opts.ClearMarkersButton.Caption = NativeUiLocalization.T("markerDlg.btn.clear", lang);
                opts.ClearMarkersButton.ConfirmationPrompt = NativeUiLocalization.T("markerDlg.btn.clearConfirm", lang);
                opts.ClearMarkersButton.IsEnabled = _plugin?.IntroDetectionEngine != null && _snapshot.ItemFound;
            }
        }
    }
}
