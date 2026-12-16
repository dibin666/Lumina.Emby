using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Common;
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
    /// Native Emby modal dialog for selecting an external or embedded text subtitle track
    /// and submitting a single Episode or Movie for AI subtitle translation.
    /// </summary>
    public sealed class EpisodeTranslateDialogView : PluginDialogViewBase
    {
        private readonly Plugin _plugin;
        private readonly long _episodeId;
        private readonly object _uiLock = new();

        private EpisodeSubtitlesSnapshot _snapshot = new();
        private string _selectedSourceLanguage = "ALL";
        private string _selectedTrackKey = string.Empty;
        private string _targetLanguage = "zh-CN";
        private string _outputMode = SubtitleOutputMode.BilingualTranslatedTop.ToString();
        private bool _useExaSearch;
        private bool _overwriteExisting;
        private SubtitlePreviewResult _lastPreview;

        public long EpisodeId => _episodeId;
        public SubtitleJobSnapshot SubmittedJob { get; private set; }
        public string ResultMessage { get; private set; } = string.Empty;
        public bool SubmittedFailed { get; private set; }

        public override string Caption => "Lumina";

        public override string SubCaption => NativeUiLocalization.T("epDlg.title");

        public override PluginViewOptions ViewOptions
        {
            get
            {
                base.ViewOptions.OKButtonCaption = NativeUiLocalization.T("epDlg.okCaption");
                return base.ViewOptions;
            }
        }

        public EpisodeTranslateDialogView(Plugin plugin, long episodeId, UserDto user = null)
            : base((plugin ?? Plugin.Instance)?.Id.ToString("N") ?? Plugin.PluginGuid.ToString("N"))
        {
            _plugin = plugin ?? Plugin.Instance;
            _episodeId = episodeId;
            User = user;

            base.ViewOptions.DialogSize = DialogSize.Medium;
            base.ViewOptions.OKButtonCaption = NativeUiLocalization.T("epDlg.okCaption");
            AllowOk = true;
            AllowCancel = true;

            var lang = LuminaLocalization.GetCurrentLanguage();
            _snapshot = DashboardDataService.GetEpisodeSubtitles(_episodeId, lang, _plugin);
            _targetLanguage = string.IsNullOrWhiteSpace(_snapshot.DefaultTargetLanguage)
                ? "zh-CN"
                : _snapshot.DefaultTargetLanguage.Trim();
            _outputMode = _snapshot.DefaultOutputMode.ToString();
            _useExaSearch = _snapshot.DefaultUseExa;
            _overwriteExisting = _snapshot.DefaultOverwrite;

            var opts = new EpisodeTranslateDialogOptions
            {
                SelectedSourceLanguage = _selectedSourceLanguage,
                TargetLanguage = _targetLanguage,
                OutputMode = _outputMode,
                UseExaSearch = _useExaSearch,
                OverwriteExisting = _overwriteExisting
            };

            PopulateOptions(opts, _snapshot, lang, autoSelectDefaultTrack: true);
            ContentData = opts;
        }

        public override async Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            if (!string.IsNullOrWhiteSpace(commandId) &&
                (commandId.StartsWith("OpenEpisodeTranslate", StringComparison.Ordinal) ||
                 commandId.StartsWith("UserSubOpenEpisode", StringComparison.Ordinal)))
            {
                if (TryParseMatchingEpisodeId(commandId, data, itemId, out var requestedId) && requestedId == _episodeId)
                {
                    // Idempotent guard for rapid double-clicks while this episode dialog is already active.
                    return this;
                }

                return null;
            }

            if (string.Equals(commandId, "PreviewEpisodeSubtitle", StringComparison.Ordinal))
            {
                var lang = LuminaLocalization.GetCurrentLanguage();
                if (!DashboardDataService.CanUserDtoTranslateSubtitles(User, _plugin))
                {
                    throw new EmbyUserException(LuminaLocalization.T("api.subPermDenied", lang), null);
                }

                EpisodeTranslateDialogOptions posted;
                string sourceLang;
                string trackKey;
                string targetLang;
                string outputModeRaw;
                bool useExa;

                lock (_uiLock)
                {
                    posted = ContentData as EpisodeTranslateDialogOptions;
                    if (posted != null)
                    {
                        _selectedSourceLanguage = string.IsNullOrWhiteSpace(posted.SelectedSourceLanguage)
                            ? "ALL"
                            : posted.SelectedSourceLanguage.Trim();
                        CaptureEditableFieldsUnlocked(posted);
                    }

                    sourceLang = _selectedSourceLanguage;
                    trackKey = _selectedTrackKey;
                    targetLang = _targetLanguage;
                    outputModeRaw = _outputMode;
                    useExa = _useExaSearch;
                }

                var domainUser = DashboardDataService.ResolveUserFromDto(User, _plugin);
                var parsedMode = DashboardDataService.ParseOutputMode(outputModeRaw);
                string subtitlePath = null;
                int? streamIndex = null;
                if (!string.IsNullOrWhiteSpace(trackKey))
                {
                    if (trackKey.StartsWith("embedded:", StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(trackKey.Substring("embedded:".Length), out var sIdx))
                    {
                        streamIndex = sIdx;
                    }
                    else
                    {
                        subtitlePath = trackKey;
                    }
                }

                var previewRes = await DashboardDataService.PreviewEpisodeSubtitleAsync(
                    episodeId: _episodeId,
                    subtitlePath: subtitlePath,
                    streamIndex: streamIndex,
                    sourceLang: string.Equals(sourceLang, "ALL", StringComparison.OrdinalIgnoreCase) ? null : sourceLang,
                    targetLang: string.IsNullOrWhiteSpace(targetLang) ? null : targetLang,
                    outputMode: parsedMode,
                    useExa: useExa,
                    previewLines: 15,
                    currentUser: domainUser,
                    language: lang,
                    plugin: _plugin,
                    ct: CancellationToken.None).ConfigureAwait(false);

                lock (_uiLock)
                {
                    _lastPreview = previewRes;
                    _snapshot = DashboardDataService.GetEpisodeSubtitles(_episodeId, lang, _plugin);
                    var targetOpts = posted ?? ContentData as EpisodeTranslateDialogOptions ?? new EpisodeTranslateDialogOptions();
                    PopulateOptions(targetOpts, _snapshot, lang, autoSelectDefaultTrack: false);
                    ContentData = targetOpts;
                }

                return this;
            }

            if (!string.Equals(commandId, "FilterEpisodeSubLang", StringComparison.Ordinal))
            {
                return null;
            }

            lock (_uiLock)
            {
                if (ContentData is not EpisodeTranslateDialogOptions posted)
                {
                    return null;
                }

                var postedLang = string.IsNullOrWhiteSpace(posted.SelectedSourceLanguage)
                    ? "ALL"
                    : posted.SelectedSourceLanguage.Trim();

                if (string.Equals(postedLang, _selectedSourceLanguage, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                _selectedSourceLanguage = postedLang;
                CaptureEditableFieldsUnlocked(posted);

                var lang = LuminaLocalization.GetCurrentLanguage();
                _snapshot = DashboardDataService.GetEpisodeSubtitles(_episodeId, lang, _plugin);

                // Repopulate all [Browsable(false)] select lists and status fields on the posted options
                // in-place without firing a duplicate UIViewInfoChanged event.
                PopulateOptions(posted, _snapshot, lang, autoSelectDefaultTrack: false);
                return this;
            }
        }

        private static bool TryParseMatchingEpisodeId(string commandId, string data, string itemId, out long episodeId)
        {
            episodeId = 0;
            if (!string.IsNullOrWhiteSpace(commandId))
            {
                var sep = commandId.IndexOf(':');
                if (sep >= 0 && sep + 1 < commandId.Length &&
                    long.TryParse(commandId.Substring(sep + 1).Trim(), out var fromCmd) && fromCmd > 0)
                {
                    episodeId = fromCmd;
                    return true;
                }
            }

            if (!string.IsNullOrWhiteSpace(data) && long.TryParse(data.Trim().Trim('"'), out var fromData) && fromData > 0)
            {
                episodeId = fromData;
                return true;
            }

            if (!string.IsNullOrWhiteSpace(itemId) && long.TryParse(itemId.Trim().Trim('"'), out var fromItem) && fromItem > 0)
            {
                episodeId = fromItem;
                return true;
            }

            return false;
        }

        public override Task OnOkCommand(string providerId, string commandId, string data)
        {
            var lang = LuminaLocalization.GetCurrentLanguage();

            if (!DashboardDataService.CanUserDtoTranslateSubtitles(User, _plugin))
            {
                throw new EmbyUserException(LuminaLocalization.T("api.subPermDenied", lang), null);
            }

            EpisodeSubtitlesSnapshot snap;
            string selectedSourceLang;
            string selectedTrackKey;
            string targetLang;
            string outputModeRaw;
            bool useExa;
            bool overwrite;

            lock (_uiLock)
            {
                if (ContentData is EpisodeTranslateDialogOptions posted)
                {
                    _selectedSourceLanguage = string.IsNullOrWhiteSpace(posted.SelectedSourceLanguage)
                        ? "ALL"
                        : posted.SelectedSourceLanguage.Trim();
                    CaptureEditableFieldsUnlocked(posted);
                }

                snap = DashboardDataService.GetEpisodeSubtitles(_episodeId, lang, _plugin);
                _snapshot = snap;

                selectedSourceLang = _selectedSourceLanguage;
                selectedTrackKey = _selectedTrackKey;
                targetLang = _targetLanguage;
                outputModeRaw = _outputMode;
                useExa = _useExaSearch;
                overwrite = _overwriteExisting;

                if (ContentData is EpisodeTranslateDialogOptions currentOpts)
                {
                    // Repopulate [Browsable(false)] select lists in case validation throws and the dialog stays open.
                    PopulateOptions(currentOpts, snap, lang, autoSelectDefaultTrack: false);
                }
            }

            if (!snap.ItemFound)
            {
                throw new EmbyUserException(NativeUiLocalization.Format(lang, "epDlg.itemNotFound", _episodeId), null);
            }

            if (!snap.HasTranslatableTracks)
            {
                throw new EmbyUserException(NativeUiLocalization.T("epDlg.err.noTrack", lang), null);
            }

            EpisodeSubtitleTrackDetail chosenTrack;
            if (!string.IsNullOrWhiteSpace(selectedTrackKey))
            {
                chosenTrack = snap.TranslatableTracks.FirstOrDefault(tr =>
                    string.Equals(GetTrackKey(tr), selectedTrackKey, StringComparison.OrdinalIgnoreCase));
                if (chosenTrack == null)
                {
                    throw new EmbyUserException(NativeUiLocalization.T("epDlg.err.invalidTrack", lang), null);
                }
            }
            else
            {
                var filtered = FilterTracksByLanguage(snap.TranslatableTracks, selectedSourceLang);
                chosenTrack = filtered.FirstOrDefault();
                if (chosenTrack == null)
                {
                    throw new EmbyUserException(NativeUiLocalization.T("epDlg.err.noTrack", lang), null);
                }
            }

            string subtitlePath = null;
            int? streamIndex = null;
            if (chosenTrack.IsExternal)
            {
                subtitlePath = chosenTrack.Path;
            }
            else if (chosenTrack.StreamIndex >= 0)
            {
                streamIndex = chosenTrack.StreamIndex;
            }
            else
            {
                subtitlePath = chosenTrack.Path;
            }

            var domainUser = DashboardDataService.ResolveUserFromDto(User, _plugin);
            var parsedMode = DashboardDataService.ParseOutputMode(outputModeRaw);
            var sourceLangArg = string.Equals(selectedSourceLang, "ALL", StringComparison.OrdinalIgnoreCase)
                ? null
                : selectedSourceLang;

            var job = DashboardDataService.StartTranslateEpisode(
                episodeId: _episodeId,
                subtitlePath: subtitlePath,
                streamIndex: streamIndex,
                sourceLang: sourceLangArg,
                targetLang: string.IsNullOrWhiteSpace(targetLang) ? null : targetLang,
                outputMode: parsedMode,
                useExa: useExa,
                overwrite: overwrite,
                triggeredBy: "Manual-NativeDialog",
                currentUser: domainUser,
                language: lang,
                plugin: _plugin);

            if (job == null || string.Equals(job.State, "Failed", StringComparison.OrdinalIgnoreCase))
            {
                var errDetail = !string.IsNullOrWhiteSpace(job?.ErrorMessage)
                    ? job.ErrorMessage
                    : (!string.IsNullOrWhiteSpace(job?.Stage) ? job.Stage : LuminaLocalization.T("api.subNotReady", lang));
                var errMsg = NativeUiLocalization.Format(lang, "epDlg.err.submitFailed", NativeUiLocalization.ToLocaleText(errDetail, lang));
                SubmittedJob = job;
                SubmittedFailed = true;
                ResultMessage = errMsg;
                throw new EmbyUserException(errMsg, null);
            }

            var displayLabel = !string.IsNullOrWhiteSpace(job.EpisodeLabel) ? job.EpisodeLabel : snap.EpisodeLabel;
            SubmittedJob = job;
            SubmittedFailed = false;
            ResultMessage = NativeUiLocalization.Format(lang, "epDlg.submitted", displayLabel);
            return Task.CompletedTask;
        }

        private void CaptureEditableFieldsUnlocked(EpisodeTranslateDialogOptions posted)
        {
            _selectedTrackKey = (posted.SelectedTrackKey ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(posted.TargetLanguage))
            {
                _targetLanguage = posted.TargetLanguage.Trim();
            }

            if (!string.IsNullOrWhiteSpace(posted.OutputMode))
            {
                _outputMode = posted.OutputMode.Trim();
            }

            _useExaSearch = posted.UseExaSearch;
            _overwriteExisting = posted.OverwriteExisting;
        }

        private void PopulateOptions(
            EpisodeTranslateDialogOptions opts,
            EpisodeSubtitlesSnapshot snap,
            LuminaLanguage lang,
            bool autoSelectDefaultTrack)
        {
            var titleTarget = !string.IsNullOrWhiteSpace(snap.EpisodeLabel)
                ? snap.EpisodeLabel
                : (!string.IsNullOrWhiteSpace(snap.Title) ? snap.Title : $"#{_episodeId}");
            opts.DynamicTitle = BuildItemHeader(snap, titleTarget);

            var extCount = snap.TranslatableTracks.Count(t => t.IsExternal);
            var embCount = snap.TranslatableTracks.Count - extCount;
            if (!snap.ItemFound)
            {
                opts.ItemSummaryStatus = new StatusItem(
                    NativeUiLocalization.T("epDlg.itemSummaryLabel", lang),
                    NativeUiLocalization.Format(lang, "epDlg.itemNotFound", _episodeId),
                    ItemStatus.Failed);
            }
            else if (snap.HasTranslatableTracks)
            {
                var summaryText = !string.IsNullOrWhiteSpace(snap.LibraryName)
                    ? NativeUiLocalization.Format(lang, "epDlg.itemSummaryWithLib", snap.LibraryName, extCount, embCount, snap.TranslatedTracks.Count)
                    : NativeUiLocalization.Format(lang, "epDlg.itemSummaryText", extCount, embCount, snap.TranslatedTracks.Count);
                opts.ItemSummaryStatus = new StatusItem(
                    NativeUiLocalization.T("epDlg.itemSummaryLabel", lang),
                    summaryText,
                    ItemStatus.None);
            }
            else
            {
                var noTrackText = !string.IsNullOrWhiteSpace(snap.LibraryName)
                    ? NativeUiLocalization.Format(lang, "epDlg.itemSummaryNoTracksWithLib", snap.LibraryName)
                    : NativeUiLocalization.T("epDlg.itemSummaryNoTracks", lang);
                opts.ItemSummaryStatus = new StatusItem(
                    NativeUiLocalization.T("epDlg.itemSummaryLabel", lang),
                    noTrackText,
                    ItemStatus.Warning);
            }

            opts.HasActiveJob = snap.HasActiveJob;
            if (snap.HasActiveJob)
            {
                var firstJob = snap.ActiveJobs[0];
                var stage = string.IsNullOrWhiteSpace(firstJob.Stage)
                    ? NativeUiLocalization.T("userSub.itemActiveTag", lang)
                    : NativeUiLocalization.ToLocaleText(firstJob.Stage, lang);
                var sourceName = string.IsNullOrWhiteSpace(firstJob.SourceFile) ? firstJob.State : firstJob.SourceFile;
                opts.ActiveJobStatus = new StatusItem(
                    NativeUiLocalization.T("epDlg.activeJobLabel", lang),
                    NativeUiLocalization.Format(lang, "epDlg.activeJobText", stage, firstJob.Percent, sourceName),
                    ItemStatus.InProgress);
            }
            else
            {
                opts.ActiveJobStatus = new StatusItem(
                    NativeUiLocalization.T("epDlg.activeJobLabel", lang),
                    string.Empty,
                    ItemStatus.None);
            }

            opts.HasTranslatedTracks = snap.TranslatedTracks.Count > 0;
            if (opts.HasTranslatedTracks)
            {
                var previewNames = snap.TranslatedTracks
                    .Take(4)
                    .Select(t => !string.IsNullOrWhiteSpace(t.DisplayName) ? t.DisplayName : t.FileName)
                    .ToList();
                var joined = string.Join(" / ", previewNames);
                if (snap.TranslatedTracks.Count > 4)
                {
                    joined += " ...";
                }

                opts.TranslatedTracksStatus = new StatusItem(
                    NativeUiLocalization.T("epDlg.translatedLabel", lang),
                    NativeUiLocalization.Format(lang, "epDlg.translatedSummary", snap.TranslatedTracks.Count, joined),
                    ItemStatus.Succeeded);
            }
            else
            {
                opts.TranslatedTracksStatus = new StatusItem(
                    NativeUiLocalization.T("epDlg.translatedLabel", lang),
                    string.Empty,
                    ItemStatus.None);
            }

            opts.HasTranslatableTracks = snap.HasTranslatableTracks;

            // Source language filter choices
            var langChoices = new List<EditorSelectOption>
            {
                new()
                {
                    Value = "ALL",
                    Name = NativeUiLocalization.Format(lang, "epDlg.sourceLang.all", snap.TranslatableTracks.Count),
                    IsEnabled = true
                }
            };

            var groupedLangs = snap.TranslatableTracks
                .GroupBy(t => string.IsNullOrWhiteSpace(t.Language) ? "und" : t.Language.Trim().ToLowerInvariant(), StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase);

            foreach (var grp in groupedLangs)
            {
                var sample = grp.First();
                var friendly = !string.IsNullOrWhiteSpace(sample.LanguageDisplayName)
                    ? NativeUiLocalization.ToLocaleText(sample.LanguageDisplayName, lang)
                    : grp.Key;
                var displayLang = string.Equals(friendly, grp.Key, StringComparison.OrdinalIgnoreCase)
                    ? grp.Key
                    : $"{friendly} ({grp.Key})";
                langChoices.Add(new EditorSelectOption
                {
                    Value = grp.Key,
                    Name = NativeUiLocalization.Format(lang, "epDlg.sourceLang.item", displayLang, grp.Count()),
                    IsEnabled = true
                });
            }

            opts.SourceLanguageList = langChoices;
            if (langChoices.All(x => !string.Equals(x.Value, _selectedSourceLanguage, StringComparison.OrdinalIgnoreCase)))
            {
                _selectedSourceLanguage = "ALL";
            }

            opts.SelectedSourceLanguage = _selectedSourceLanguage;

            // Filtered source tracks
            var filteredTracks = FilterTracksByLanguage(snap.TranslatableTracks, _selectedSourceLanguage);
            var trackChoices = new List<EditorSelectOption>();
            if (filteredTracks.Count == 0)
            {
                trackChoices.Add(new EditorSelectOption
                {
                    Value = string.Empty,
                    Name = NativeUiLocalization.T("epDlg.sourceTrack.none", lang),
                    IsEnabled = false
                });
                _selectedTrackKey = string.Empty;
            }
            else
            {
                foreach (var tr in filteredTracks)
                {
                    var key = GetTrackKey(tr);
                    trackChoices.Add(new EditorSelectOption
                    {
                        Value = key,
                        Name = FormatTrackOptionLabel(tr, lang),
                        IsEnabled = true
                    });
                }

                if (autoSelectDefaultTrack ||
                    string.IsNullOrWhiteSpace(_selectedTrackKey) ||
                    trackChoices.All(x => !string.Equals(x.Value, _selectedTrackKey, StringComparison.OrdinalIgnoreCase)))
                {
                    var preferred = PickDefaultTrack(filteredTracks, _plugin?.ConfigStore?.Current);
                    _selectedTrackKey = preferred != null ? GetTrackKey(preferred) : trackChoices[0].Value;
                }
            }

            opts.SourceTrackList = trackChoices;
            opts.SelectedTrackKey = _selectedTrackKey;

            opts.TargetLanguageList = EpisodeTranslateDialogOptions.BuildTargetLanguageOptions(_targetLanguage);
            opts.TargetLanguage = _targetLanguage;

            opts.OutputModeList = EpisodeTranslateDialogOptions.BuildOutputModeOptions(lang);
            opts.OutputMode = _outputMode;

            opts.UseExaSearch = _useExaSearch;
            opts.OverwriteExisting = _overwriteExisting;

            opts.PreviewTranslateButton ??= new ButtonItem(NativeUiLocalization.T("epDlg.btn.preview", lang))
            {
                Icon = IconNames.visibility,
                CommandId = "PreviewEpisodeSubtitle"
            };
            opts.PreviewTranslateButton.Caption = NativeUiLocalization.T("epDlg.btn.preview", lang);
            opts.PreviewTranslateButton.IsEnabled = snap.HasTranslatableTracks;

            opts.PreviewLinesList ??= new GenericItemList();
            opts.PreviewLinesList.Clear();

            if (_lastPreview != null)
            {
                opts.HasPreviewResult = true;
                if (_lastPreview.Ok)
                {
                    var tokensStr = DashboardDataService.FormatTokenCount(_lastPreview.TotalTokens, _lastPreview.UsageEstimated);
                    var meta = NativeUiLocalization.Format(
                        lang,
                        "epDlg.previewMeta",
                        _lastPreview.ModelName,
                        _lastPreview.PreviewedLines,
                        _lastPreview.TotalSourceLines,
                        _lastPreview.OutputFormat,
                        _lastPreview.GlossaryCount,
                        tokensStr,
                        _lastPreview.ElapsedMs / 1000.0);
                    opts.PreviewSummaryStatus = new StatusItem(
                        NativeUiLocalization.T("epDlg.previewSummaryLabel", lang),
                        meta,
                        ItemStatus.Succeeded);

                    foreach (var line in _lastPreview.Lines)
                    {
                        opts.PreviewLinesList.Add(new GenericListItem(
                            IconNames.subtitles,
                            $"#{line.Index}  {line.Translated}",
                            line.Original)
                        {
                            IconMode = ItemListIconMode.SmallRegular,
                            Status = ItemStatus.None
                        });
                    }

                    opts.HasPreviewLines = opts.PreviewLinesList.Count > 0;
                }
                else
                {
                    opts.PreviewSummaryStatus = new StatusItem(
                        NativeUiLocalization.T("epDlg.previewSummaryLabel", lang),
                        NativeUiLocalization.ToLocaleText(_lastPreview.Message, lang),
                        ItemStatus.Failed);
                    opts.HasPreviewLines = false;
                }
            }
            else
            {
                opts.HasPreviewResult = false;
                opts.HasPreviewLines = false;
                opts.PreviewSummaryStatus = new StatusItem(
                    NativeUiLocalization.T("epDlg.previewSummaryLabel", lang),
                    string.Empty,
                    ItemStatus.None);
            }
        }

        private static string BuildItemHeader(EpisodeSubtitlesSnapshot snap, string fallbackTitle)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(snap.SeriesName) &&
                !string.Equals(snap.SeriesName, fallbackTitle, StringComparison.OrdinalIgnoreCase))
            {
                parts.Add(snap.SeriesName);
            }

            parts.Add(fallbackTitle);
            return string.Join(" · ", parts);
        }

        private static string FormatTrackOptionLabel(EpisodeSubtitleTrackDetail tr, LuminaLanguage lang)
        {
            if (tr == null)
            {
                return string.Empty;
            }

            var originBadge = tr.IsExternal
                ? $"[{LuminaLocalization.T("sub.origin.external", lang)}]"
                : $"[{LuminaLocalization.T("sub.origin.embedded", lang)} #{tr.StreamIndex}]";

            var rawLang = string.IsNullOrWhiteSpace(tr.Language) ? "und" : tr.Language.Trim();
            var friendlyLang = !string.IsNullOrWhiteSpace(tr.LanguageDisplayName)
                ? NativeUiLocalization.ToLocaleText(tr.LanguageDisplayName, lang)
                : rawLang;
            var langSegment = !string.Equals(friendlyLang, rawLang, StringComparison.OrdinalIgnoreCase)
                ? $"{friendlyLang} ({rawLang})"
                : rawLang;

            var format = !string.IsNullOrWhiteSpace(tr.Format)
                ? tr.Format.Trim().ToUpperInvariant()
                : (!string.IsNullOrWhiteSpace(tr.Codec) ? tr.Codec.Trim().ToUpperInvariant() : string.Empty);

            var segments = new List<string> { $"{originBadge} {langSegment}" };
            if (!string.IsNullOrWhiteSpace(format))
            {
                segments.Add(format);
            }

            if (tr.IsExternal)
            {
                if (!string.IsNullOrWhiteSpace(tr.FileName))
                {
                    segments.Add(tr.FileName);
                }

                if (!string.IsNullOrWhiteSpace(tr.Title) &&
                    (string.IsNullOrWhiteSpace(tr.FileName) ||
                     tr.FileName.IndexOf(tr.Title, StringComparison.OrdinalIgnoreCase) < 0))
                {
                    segments.Add(tr.Title);
                }
            }
            else if (!string.IsNullOrWhiteSpace(tr.Title))
            {
                segments.Add(tr.Title);
            }
            else if (!string.IsNullOrWhiteSpace(tr.FileName) &&
                     !tr.FileName.StartsWith("Track #", StringComparison.OrdinalIgnoreCase))
            {
                segments.Add(tr.FileName);
            }

            return string.Join(" · ", segments);
        }

        private static List<EpisodeSubtitleTrackDetail> FilterTracksByLanguage(
            List<EpisodeSubtitleTrackDetail> tracks,
            string selectedLanguage)
        {
            if (tracks == null || tracks.Count == 0)
            {
                return new List<EpisodeSubtitleTrackDetail>();
            }

            if (string.IsNullOrWhiteSpace(selectedLanguage) ||
                string.Equals(selectedLanguage, "ALL", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(selectedLanguage, "AUTO", StringComparison.OrdinalIgnoreCase))
            {
                return tracks;
            }

            return tracks
                .Where(t => string.Equals(t.Language, selectedLanguage, StringComparison.OrdinalIgnoreCase) ||
                            SubtitleFormatHelper.MatchesLanguageCode(t.Language, selectedLanguage))
                .ToList();
        }

        private static EpisodeSubtitleTrackDetail PickDefaultTrack(
            List<EpisodeSubtitleTrackDetail> candidates,
            PluginConfiguration cfg)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return null;
            }

            var prefLangs = (cfg?.PreferredSourceLanguages ?? string.Empty)
                .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim().ToLowerInvariant())
                .ToList();
            var srcPref = cfg?.SubtitleSourcePreference ?? SubtitleSourcePreference.ExternalThenEmbedded;

            int SourceOrder(EpisodeSubtitleTrackDetail t) => srcPref == SubtitleSourcePreference.EmbeddedThenExternal
                ? (t.IsExternal ? 1 : 0)
                : (t.IsExternal ? 0 : 1);

            int FormatScore(string fmt) => (fmt ?? string.Empty).ToUpperInvariant() switch
            {
                "ASS" => 0,
                "SRT" => 1,
                "VTT" => 2,
                _ => 3
            };

            return candidates
                .OrderBy(t =>
                {
                    for (var i = 0; i < prefLangs.Count; i++)
                    {
                        if (SubtitleFormatHelper.MatchesLanguageCode(t.Language, prefLangs[i]))
                        {
                            return i;
                        }
                    }

                    return prefLangs.Count + 10;
                })
                .ThenBy(SourceOrder)
                .ThenBy(t => FormatScore(t.Format))
                .ThenBy(t => t.StreamIndex)
                .FirstOrDefault();
        }

        private static string GetTrackKey(EpisodeSubtitleTrackDetail track)
        {
            if (track == null)
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(track.Path))
            {
                return track.Path;
            }

            return !track.IsExternal && track.StreamIndex >= 0
                ? $"embedded:{track.StreamIndex}"
                : string.Empty;
        }
    }
}
