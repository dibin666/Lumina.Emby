using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Elements;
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
    /// Native Emby modal dialog for viewing, editing, clearing, and AI-extracting
    /// a per-series glossary (character names, places, signature terms).
    /// </summary>
    public sealed class SeriesGlossaryDialogView : PluginDialogViewBase
    {
        private readonly Plugin _plugin;
        private readonly long _seriesId;
        private readonly string _seriesName;
        private readonly object _uiLock = new();

        private string _glossaryText = string.Empty;
        private string _feedbackMessage = string.Empty;
        private ItemStatus _feedbackLevel = ItemStatus.None;
        private int _autoExtractedCount;

        public long SeriesId => _seriesId;
        public bool HasMutated { get; private set; }
        public string LastFeedbackMessage { get; private set; } = string.Empty;
        public ItemStatus LastFeedbackLevel { get; private set; } = ItemStatus.None;

        public override string Caption => "Lumina";

        public override string SubCaption => NativeUiLocalization.T("glossaryDlg.title");

        public override PluginViewOptions ViewOptions
        {
            get
            {
                base.ViewOptions.OKButtonCaption = NativeUiLocalization.T("glossaryDlg.okCaption");
                return base.ViewOptions;
            }
        }

        public SeriesGlossaryDialogView(Plugin plugin, long seriesId, string seriesName = null, UserDto user = null)
            : base((plugin ?? Plugin.Instance)?.Id.ToString("N") ?? Plugin.PluginGuid.ToString("N"))
        {
            _plugin = plugin ?? Plugin.Instance;
            _seriesId = seriesId;
            User = user;

            var lang = LuminaLocalization.GetCurrentLanguage();
            _seriesName = !string.IsNullOrWhiteSpace(seriesName)
                ? seriesName.Trim()
                : (_plugin?.LibraryManager?.GetItemById(seriesId)?.Name ?? LuminaLocalization.T("dash.unknownSeries", lang));

            base.ViewOptions.DialogSize = DialogSize.MediumTall;
            base.ViewOptions.OKButtonCaption = NativeUiLocalization.T("glossaryDlg.okCaption");
            AllowOk = true;
            AllowCancel = true;

            var entries = _plugin?.GlossaryRepository?.ListEntries(_seriesId);
            _glossaryText = SeriesGlossaryRepository.FormatGlossaryText(entries);
            _autoExtractedCount = entries?.Count(e => e.AutoExtracted) ?? 0;

            var opts = new SeriesGlossaryDialogOptions();
            PopulateOptions(opts, lang);
            ContentData = opts;
        }

        public override async Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            var lang = LuminaLocalization.GetCurrentLanguage();
            if (string.IsNullOrWhiteSpace(commandId))
            {
                return null;
            }

            if (commandId.StartsWith("OpenSeriesGlossary", StringComparison.Ordinal))
            {
                return this;
            }

            var posted = ContentData as SeriesGlossaryDialogOptions;
            if (posted != null)
            {
                lock (_uiLock)
                {
                    _glossaryText = posted.GlossaryText ?? string.Empty;
                }
            }

            switch (commandId)
            {
                case "AutoExtractGlossary":
                {
                    var svc = _plugin?.SubtitleTranslationService;
                    if (svc == null)
                    {
                        lock (_uiLock)
                        {
                            _feedbackMessage = LuminaLocalization.T("api.subNotReady", lang);
                            _feedbackLevel = ItemStatus.Failed;
                        }
                        break;
                    }

                    // Preserve current text edits before merging AI-extracted candidates
                    var currentEntries = SeriesGlossaryRepository.ParseGlossaryText(_glossaryText);
                    var res = await svc.ExtractSeriesGlossaryAsync(_seriesId, CancellationToken.None, saveToRepository: false)
                        .ConfigureAwait(false);

                    lock (_uiLock)
                    {
                        if (res.Ok)
                        {
                            var merged = MergeEntriesInMemory(currentEntries, res.ExtractedEntries, out var added);
                            _glossaryText = SeriesGlossaryRepository.FormatGlossaryText(merged);
                            _autoExtractedCount = merged.Count(e => e.AutoExtracted);
                            _feedbackMessage = res.ExtractedCount > 0
                                ? LuminaLocalization.ToLocaleText($"AI 提取完成：识别 {res.ExtractedCount} 条，新增 {added} 条（共 {merged.Count} 条，点击「保存术语表」生效）", lang)
                                : LuminaLocalization.ToLocaleText(res.Message, lang);
                            _feedbackLevel = res.ExtractedCount > 0 ? ItemStatus.Succeeded : ItemStatus.Warning;
                        }
                        else
                        {
                            _feedbackMessage = LuminaLocalization.ToLocaleText(res.Message, lang);
                            _feedbackLevel = ItemStatus.Failed;
                        }
                    }

                    break;
                }

                case "ClearSeriesGlossary":
                {
                    lock (_uiLock)
                    {
                        _glossaryText = string.Empty;
                        _autoExtractedCount = 0;
                        _feedbackMessage = NativeUiLocalization.T("glossaryDlg.cleared", lang);
                        _feedbackLevel = ItemStatus.Warning;
                    }

                    break;
                }

                default:
                    return null;
            }

            var updated = posted ?? new SeriesGlossaryDialogOptions();
            PopulateOptions(updated, lang);
            ContentData = updated;
            return this;
        }

        public override Task OnOkCommand(string providerId, string commandId, string data)
        {
            var lang = LuminaLocalization.GetCurrentLanguage();
            if (_plugin?.GlossaryRepository == null)
            {
                throw new EmbyUserException(LuminaLocalization.T("api.subNotReady", lang), null);
            }

            string rawText;
            lock (_uiLock)
            {
                if (ContentData is SeriesGlossaryDialogOptions posted)
                {
                    _glossaryText = posted.GlossaryText ?? string.Empty;
                }

                rawText = _glossaryText;
            }

            var parsed = SeriesGlossaryRepository.ParseGlossaryText(rawText);
            var savedCount = _plugin.GlossaryRepository.ReplaceSeriesGlossary(_seriesId, parsed);

            HasMutated = true;
            LastFeedbackMessage = NativeUiLocalization.Format(lang, "glossaryDlg.saved", _seriesName, savedCount);
            LastFeedbackLevel = ItemStatus.Succeeded;
            return Task.CompletedTask;
        }

        private void PopulateOptions(SeriesGlossaryDialogOptions opts, LuminaLanguage lang)
        {
            lock (_uiLock)
            {
                var parsed = SeriesGlossaryRepository.ParseGlossaryText(_glossaryText);
                opts.DynamicTitle = $"{_seriesName} · {NativeUiLocalization.T("glossaryDlg.title", lang)}";
                opts.SummaryStatus = new StatusItem(
                    NativeUiLocalization.T("glossaryDlg.summaryLabel", lang),
                    NativeUiLocalization.Format(lang, "glossaryDlg.summaryText", parsed.Count, Math.Min(_autoExtractedCount, parsed.Count)),
                    parsed.Count > 0 ? ItemStatus.Succeeded : ItemStatus.None);

                opts.HasFeedback = !string.IsNullOrWhiteSpace(_feedbackMessage);
                opts.FeedbackStatus = new StatusItem(
                    NativeUiLocalization.T("glossaryDlg.feedbackLabel", lang),
                    NativeUiLocalization.ToLocaleText(_feedbackMessage, lang),
                    _feedbackLevel);

                opts.ExtractGlossaryButton.Caption = NativeUiLocalization.T("glossaryDlg.btn.extract", lang);
                opts.ExtractGlossaryButton.IsEnabled = _plugin?.SubtitleTranslationService != null;
                opts.ClearGlossaryButton.Caption = NativeUiLocalization.T("glossaryDlg.btn.clear", lang);
                opts.ClearGlossaryButton.ConfirmationPrompt = NativeUiLocalization.T("glossaryDlg.btn.clearConfirm", lang);
                opts.ClearGlossaryButton.IsEnabled = parsed.Count > 0;
                opts.GlossaryText = _glossaryText;
            }
        }

        private static System.Collections.Generic.List<GlossaryEntry> MergeEntriesInMemory(
            System.Collections.Generic.List<GlossaryEntry> current,
            System.Collections.Generic.List<GlossaryEntry> extracted,
            out int addedCount)
        {
            var list = new System.Collections.Generic.List<GlossaryEntry>(current ?? new System.Collections.Generic.List<GlossaryEntry>());
            var existingKeys = new System.Collections.Generic.HashSet<string>(
                list.Select(e => e.SourceTerm.Trim()),
                StringComparer.OrdinalIgnoreCase);

            addedCount = 0;
            if (extracted == null)
            {
                return list;
            }

            foreach (var item in extracted)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.SourceTerm) || string.IsNullOrWhiteSpace(item.TargetTerm))
                {
                    continue;
                }

                if (existingKeys.Add(item.SourceTerm.Trim()))
                {
                    list.Add(new GlossaryEntry
                    {
                        SourceTerm = item.SourceTerm.Trim(),
                        TargetTerm = item.TargetTerm.Trim(),
                        Note = (item.Note ?? string.Empty).Trim(),
                        AutoExtracted = true
                    });
                    addedCount++;
                }
            }

            return list;
        }
    }
}
