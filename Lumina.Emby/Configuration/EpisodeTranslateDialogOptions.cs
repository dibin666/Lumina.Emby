using System.Collections.Generic;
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
    public sealed class EpisodeTranslateDialogOptions : EditableOptionsBase
    {
        public EpisodeTranslateDialogOptions()
        {
        }

        [Browsable(false)]
        public string DynamicTitle { get; set; } = string.Empty;

        public override string EditorTitle => !string.IsNullOrWhiteSpace(DynamicTitle)
            ? DynamicTitle
            : NativeUiLocalization.T("epDlg.title");

        public override string EditorDescription => NativeUiLocalization.T("epDlg.desc");

        [Browsable(false)]
        public bool HasActiveJob { get; set; }

        [Browsable(false)]
        public bool HasTranslatedTracks { get; set; }

        [Browsable(false)]
        public bool HasTranslatableTracks { get; set; }

        [Browsable(false)]
        public bool HasPreviewResult { get; set; }

        [Browsable(false)]
        public bool HasPreviewLines { get; set; }

        [DisplayNameL(nameof(NativeUiStrings.EpItemSummaryLabel), typeof(NativeUiStrings))]
        public StatusItem ItemSummaryStatus { get; set; } = new(
            NativeUiLocalization.T("epDlg.itemSummaryLabel"),
            string.Empty,
            ItemStatus.None);

        [DisplayNameL(nameof(NativeUiStrings.EpActiveJobLabel), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(HasActiveJob), SimpleCondition.IsTrue)]
        public StatusItem ActiveJobStatus { get; set; } = new(
            NativeUiLocalization.T("epDlg.activeJobLabel"),
            string.Empty,
            ItemStatus.InProgress);

        [DisplayNameL(nameof(NativeUiStrings.EpTranslatedLabel), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(HasTranslatedTracks), SimpleCondition.IsTrue)]
        public StatusItem TranslatedTracksStatus { get; set; } = new(
            NativeUiLocalization.T("epDlg.translatedLabel"),
            string.Empty,
            ItemStatus.Succeeded);

        [DisplayNameL(nameof(NativeUiStrings.EpSourceLang), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.EpSourceLangDesc), typeof(NativeUiStrings))]
        [SelectItemsSource(nameof(SourceLanguageList))]
        [AutoPostBack("FilterEpisodeSubLang", nameof(SelectedSourceLanguage))]
        [EnabledCondition(nameof(HasTranslatableTracks), SimpleCondition.IsTrue)]
        public string SelectedSourceLanguage { get; set; } = "ALL";

        [Browsable(false)]
        public List<EditorSelectOption> SourceLanguageList { get; set; } = new();

        [DisplayNameL(nameof(NativeUiStrings.EpSourceTrack), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.EpSourceTrackDesc), typeof(NativeUiStrings))]
        [SelectItemsSource(nameof(SourceTrackList))]
        [EnabledCondition(nameof(HasTranslatableTracks), SimpleCondition.IsTrue)]
        public string SelectedTrackKey { get; set; } = string.Empty;

        [Browsable(false)]
        public List<EditorSelectOption> SourceTrackList { get; set; } = new();

        [DisplayNameL(nameof(NativeUiStrings.EpTargetLang), typeof(NativeUiStrings))]
        [SelectItemsSource(nameof(TargetLanguageList))]
        [EnabledCondition(nameof(HasTranslatableTracks), SimpleCondition.IsTrue)]
        public string TargetLanguage { get; set; } = "zh-CN";

        [Browsable(false)]
        public List<EditorSelectOption> TargetLanguageList { get; set; } = BuildTargetLanguageOptions();

        [DisplayNameL(nameof(NativeUiStrings.EpOutputMode), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.EpOutputModeDesc), typeof(NativeUiStrings))]
        [SelectItemsSource(nameof(OutputModeList))]
        [EnabledCondition(nameof(HasTranslatableTracks), SimpleCondition.IsTrue)]
        public string OutputMode { get; set; } = SubtitleOutputMode.BilingualTranslatedTop.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> OutputModeList { get; set; } = BuildOutputModeOptions();

        [DisplayNameL(nameof(NativeUiStrings.EpUseExa), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.EpUseExaDesc), typeof(NativeUiStrings))]
        [EnabledCondition(nameof(HasTranslatableTracks), SimpleCondition.IsTrue)]
        public bool UseExaSearch { get; set; }

        [DisplayNameL(nameof(NativeUiStrings.EpOverwrite), typeof(NativeUiStrings))]
        [DescriptionL(nameof(NativeUiStrings.EpOverwriteDesc), typeof(NativeUiStrings))]
        [EnabledCondition(nameof(HasTranslatableTracks), SimpleCondition.IsTrue)]
        public bool OverwriteExisting { get; set; }

        [EnabledCondition(nameof(HasTranslatableTracks), SimpleCondition.IsTrue)]
        public ButtonItem PreviewTranslateButton { get; set; } = new(NativeUiLocalization.T("epDlg.btn.preview"))
        {
            Icon = IconNames.visibility,
            CommandId = "PreviewEpisodeSubtitle",
            IsEnabled = true
        };

        [DisplayNameL(nameof(NativeUiStrings.EpPreviewSummaryLabel), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(HasPreviewResult), SimpleCondition.IsTrue)]
        public StatusItem PreviewSummaryStatus { get; set; } = new(
            NativeUiLocalization.T("epDlg.previewSummaryLabel"),
            string.Empty,
            ItemStatus.None);

        [DisplayNameL(nameof(NativeUiStrings.EpPreviewListLabel), typeof(NativeUiStrings))]
        [VisibleCondition(nameof(HasPreviewLines), SimpleCondition.IsTrue)]
        public GenericItemList PreviewLinesList { get; set; } = new();

        public static List<EditorSelectOption> BuildTargetLanguageOptions(string extraCurrentValue = null)
        {
            var list = new List<EditorSelectOption>
            {
                new() { Value = "zh-CN", Name = "简体中文 (zh-CN)", IsEnabled = true },
                new() { Value = "zh-TW", Name = "繁體中文 (zh-TW)", IsEnabled = true },
                new() { Value = "en", Name = "English (en)", IsEnabled = true },
                new() { Value = "ja", Name = "日本語 (ja)", IsEnabled = true },
                new() { Value = "ko", Name = "한국어 (ko)", IsEnabled = true },
                new() { Value = "fr", Name = "Français (fr)", IsEnabled = true },
                new() { Value = "de", Name = "Deutsch (de)", IsEnabled = true },
                new() { Value = "es", Name = "Español (es)", IsEnabled = true }
            };

            if (!string.IsNullOrWhiteSpace(extraCurrentValue))
            {
                var trimmed = extraCurrentValue.Trim();
                var exists = false;
                foreach (var opt in list)
                {
                    if (string.Equals(opt.Value, trimmed, System.StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    list.Add(new EditorSelectOption { Value = trimmed, Name = trimmed, IsEnabled = true });
                }
            }

            return list;
        }

        public static List<EditorSelectOption> BuildOutputModeOptions(LuminaLanguage? lang = null)
        {
            var resolved = lang ?? LuminaLocalization.GetCurrentLanguage();
            return new List<EditorSelectOption>
            {
                new()
                {
                    Value = SubtitleOutputMode.BilingualTranslatedTop.ToString(),
                    Name = LuminaLocalization.T("sub.outputMode.biTop", resolved),
                    IsEnabled = true
                },
                new()
                {
                    Value = SubtitleOutputMode.BilingualOriginalTop.ToString(),
                    Name = LuminaLocalization.T("sub.outputMode.biBottom", resolved),
                    IsEnabled = true
                },
                new()
                {
                    Value = SubtitleOutputMode.TranslatedOnly.ToString(),
                    Name = LuminaLocalization.T("sub.outputMode.only", resolved),
                    IsEnabled = true
                }
            };
        }
    }
}
