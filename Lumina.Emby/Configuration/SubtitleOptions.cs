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
    public sealed class SubtitleOptions : EditableOptionsBase
    {
        public override string EditorTitle => LuminaLocalization.T("sub.title");

        public override string EditorDescription => LuminaLocalization.T("sub.desc");

        [DisplayNameL(nameof(LuminaStrings.SubEnable), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubEnableDesc), typeof(LuminaStrings))]
        public bool EnableSubtitleTranslation { get; set; } = true;

        public CaptionItem ApiSectionCaption { get; set; } = new(LuminaLocalization.T("sub.sec.api"))
        {
            Icon = IconNames.api
        };

        [DisplayNameL(nameof(LuminaStrings.SubProvider), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(ApiProviderList))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleApiProvider { get; set; } = Configuration.SubtitleApiProvider.OpenAIChatCompletions.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> ApiProviderList { get; } = new()
        {
            new EditorSelectOption { Value = Configuration.SubtitleApiProvider.OpenAIChatCompletions.ToString(), Name = LuminaLocalization.T("sub.provider.openaiChat"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleApiProvider.OpenAIResponses.ToString(), Name = LuminaLocalization.T("sub.provider.openaiResp"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleApiProvider.Anthropic.ToString(), Name = LuminaLocalization.T("sub.provider.anthropic"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleApiProvider.Gemini.ToString(), Name = LuminaLocalization.T("sub.provider.gemini"), IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.SubBaseUrl), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubBaseUrlDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleApiBaseUrl { get; set; } = "https://api.openai.com/v1";

        [DisplayNameL(nameof(LuminaStrings.SubApiKey), typeof(LuminaStrings))]
        [IsPassword]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleApiKey { get; set; } = string.Empty;

        [DisplayNameL(nameof(LuminaStrings.SubModel), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubModelDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleModelName { get; set; } = "gpt-4o-mini";

        [DisplayNameL(nameof(LuminaStrings.SubReasoning), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubReasoningDesc), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(ReasoningEffortList))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleReasoningEffort { get; set; } = ReasoningEffortLevel.Auto.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> ReasoningEffortList { get; } = new()
        {
            new EditorSelectOption { Value = ReasoningEffortLevel.Auto.ToString(), Name = LuminaLocalization.T("sub.reasoning.auto"), IsEnabled = true },
            new EditorSelectOption { Value = ReasoningEffortLevel.None.ToString(), Name = LuminaLocalization.T("sub.reasoning.none"), IsEnabled = true },
            new EditorSelectOption { Value = ReasoningEffortLevel.Minimal.ToString(), Name = LuminaLocalization.T("sub.reasoning.minimal"), IsEnabled = true },
            new EditorSelectOption { Value = ReasoningEffortLevel.Low.ToString(), Name = LuminaLocalization.T("sub.reasoning.low"), IsEnabled = true },
            new EditorSelectOption { Value = ReasoningEffortLevel.Medium.ToString(), Name = LuminaLocalization.T("sub.reasoning.medium"), IsEnabled = true },
            new EditorSelectOption { Value = ReasoningEffortLevel.High.ToString(), Name = LuminaLocalization.T("sub.reasoning.high"), IsEnabled = true },
            new EditorSelectOption { Value = ReasoningEffortLevel.XHigh.ToString(), Name = LuminaLocalization.T("sub.reasoning.xhigh"), IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.SubThinkingBudget), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubThinkingBudgetDesc), typeof(LuminaStrings))]
        [MinValue(0)]
        [MaxValue(65536)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public int SubtitleThinkingBudgetTokens { get; set; } = 0;

        [DisplayNameL(nameof(LuminaStrings.SubBatchSize), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubBatchSizeDesc), typeof(LuminaStrings))]
        [MinValue(5)]
        [MaxValue(100)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public int SubtitleBatchSize { get; set; } = 30;

        [DisplayNameL(nameof(LuminaStrings.SubTimeout), typeof(LuminaStrings))]
        [MinValue(15)]
        [MaxValue(600)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public int SubtitleTimeoutSeconds { get; set; } = 120;

        [DisplayNameL(nameof(LuminaStrings.SubConcurrency), typeof(LuminaStrings))]
        [MinValue(1)]
        [MaxValue(8)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public int SubtitleConcurrency { get; set; } = 2;

        [Browsable(false)]
        public bool ShowTestApiResult { get; set; }

        [Browsable(false)]
        public bool ShowTestExaResult { get; set; }

        public ButtonItem TestApiButton { get; set; } = new(LuminaLocalization.T("sub.btn.testApi"))
        {
            Icon = IconNames.check_circle,
            CommandId = "TestSubtitleApi"
        };

        [DisplayNameL(nameof(LuminaStrings.SubTestApiResult), typeof(LuminaStrings))]
        [VisibleCondition(nameof(ShowTestApiResult), SimpleCondition.IsTrue)]
        public StatusItem TestApiResultStatus { get; set; } = new(LuminaLocalization.T("sub.testApiResult"), string.Empty, ItemStatus.None);

        [DisplayNameL(nameof(LuminaStrings.SubUsageSummary), typeof(LuminaStrings))]
        public StatusItem ApiUsageSummaryStatus { get; set; } = new(LuminaLocalization.T("sub.usageSummary"), LuminaLocalization.T("dash.usageEmpty"), ItemStatus.None);

        public SpacerItem SpacerExa { get; set; } = new(SpacerSize.Small);

        public CaptionItem ExaSectionCaption { get; set; } = new(LuminaLocalization.T("sub.sec.exa"))
        {
            Icon = IconNames.travel_explore
        };

        [DisplayNameL(nameof(LuminaStrings.SubExaEnable), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubExaEnableDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public bool EnableExaSearch { get; set; } = false;

        [DisplayNameL(nameof(LuminaStrings.SubExaUrl), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubExaUrlDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableExaSearch), SimpleCondition.IsTrue)]
        public string ExaApiBaseUrl { get; set; } = "https://api.exa.ai";

        [DisplayNameL(nameof(LuminaStrings.SubExaKey), typeof(LuminaStrings))]
        [IsPassword]
        [EnabledCondition(nameof(EnableExaSearch), SimpleCondition.IsTrue)]
        public string ExaApiKey { get; set; } = string.Empty;

        [DisplayNameL(nameof(LuminaStrings.SubExaMax), typeof(LuminaStrings))]
        [MinValue(1)]
        [MaxValue(10)]
        [EnabledCondition(nameof(EnableExaSearch), SimpleCondition.IsTrue)]
        public int ExaMaxResults { get; set; } = 3;

        public ButtonItem TestExaButton { get; set; } = new(LuminaLocalization.T("sub.btn.testExa"))
        {
            Icon = IconNames.search,
            CommandId = "TestExaApi"
        };

        [DisplayNameL(nameof(LuminaStrings.SubTestExaResult), typeof(LuminaStrings))]
        [VisibleCondition(nameof(ShowTestExaResult), SimpleCondition.IsTrue)]
        public StatusItem TestExaResultStatus { get; set; } = new(LuminaLocalization.T("sub.testExaResult"), string.Empty, ItemStatus.None);

        public SpacerItem SpacerOutput { get; set; } = new(SpacerSize.Small);

        public CaptionItem OutputSectionCaption { get; set; } = new(LuminaLocalization.T("sub.sec.output"))
        {
            Icon = IconNames.subtitles
        };

        [DisplayNameL(nameof(LuminaStrings.SubTargetLang), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(TargetLanguageList))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleTargetLanguage { get; set; } = "zh-CN";

        [Browsable(false)]
        public List<EditorSelectOption> TargetLanguageList { get; } = new()
        {
            new EditorSelectOption { Value = "zh-CN", Name = "简体中文 (zh-CN)", IsEnabled = true },
            new EditorSelectOption { Value = "zh-TW", Name = "繁體中文 (zh-TW)", IsEnabled = true },
            new EditorSelectOption { Value = "en", Name = "English (en)", IsEnabled = true },
            new EditorSelectOption { Value = "ja", Name = "日本語 (ja)", IsEnabled = true },
            new EditorSelectOption { Value = "ko", Name = "한국어 (ko)", IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.SubOutputMode), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubOutputModeDesc), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(OutputModeList))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleOutputMode { get; set; } = Configuration.SubtitleOutputMode.BilingualTranslatedTop.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> OutputModeList { get; } = new()
        {
            new EditorSelectOption { Value = Configuration.SubtitleOutputMode.BilingualTranslatedTop.ToString(), Name = LuminaLocalization.T("sub.outputMode.biTop"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleOutputMode.BilingualOriginalTop.ToString(), Name = LuminaLocalization.T("sub.outputMode.biBottom"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleOutputMode.TranslatedOnly.ToString(), Name = LuminaLocalization.T("sub.outputMode.only"), IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.SubSourcePref), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubSourcePrefDesc), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(SourcePreferenceList))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleSourcePreference { get; set; } = Configuration.SubtitleSourcePreference.ExternalThenEmbedded.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> SourcePreferenceList { get; } = new()
        {
            new EditorSelectOption { Value = Configuration.SubtitleSourcePreference.ExternalThenEmbedded.ToString(), Name = LuminaLocalization.T("sub.sourcePref.extFirst"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleSourcePreference.EmbeddedThenExternal.ToString(), Name = LuminaLocalization.T("sub.sourcePref.embFirst"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleSourcePreference.ExternalOnly.ToString(), Name = LuminaLocalization.T("sub.sourcePref.extOnly"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleSourcePreference.EmbeddedOnly.ToString(), Name = LuminaLocalization.T("sub.sourcePref.embOnly"), IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.SubPrefLangs), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubPrefLangsDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string PreferredSourceLanguages { get; set; } = "ja,jpn,en,eng,ko,kor,und";

        [DisplayNameL(nameof(LuminaStrings.SubOverwrite), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubOverwriteDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public bool OverwriteExistingTranslatedSubtitles { get; set; } = false;

        [DisplayNameL(nameof(LuminaStrings.SubAutoGlossary), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubAutoGlossaryDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public bool EnableAutoGlossaryExtraction { get; set; } = true;

        [Browsable(false)]
        public bool IsStyledAssPreset { get; set; }

        [Browsable(false)]
        public bool IsCustomAssStyle { get; set; }

        [DisplayNameL(nameof(LuminaStrings.SubAssStylePreset), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubAssStylePresetDesc), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(AssStylePresetList))]
        [AutoPostBack("ChangeAssStylePreset", nameof(SubtitleAssStylePreset))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleAssStylePreset { get; set; } = Configuration.SubtitleAssStylePreset.KeepOriginal.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> AssStylePresetList { get; } = new()
        {
            new EditorSelectOption { Value = Configuration.SubtitleAssStylePreset.KeepOriginal.ToString(), Name = LuminaLocalization.T("sub.assPreset.keep"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleAssStylePreset.CinemaYellowWhite.ToString(), Name = LuminaLocalization.T("sub.assPreset.cinema"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleAssStylePreset.AmberGoldSub.ToString(), Name = LuminaLocalization.T("sub.assPreset.amber"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleAssStylePreset.NetflixClean.ToString(), Name = LuminaLocalization.T("sub.assPreset.netflix"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.SubtitleAssStylePreset.Custom.ToString(), Name = LuminaLocalization.T("sub.assPreset.custom"), IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.SubAssConvertSrt), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubAssConvertSrtDesc), typeof(LuminaStrings))]
        [VisibleCondition(nameof(IsStyledAssPreset), SimpleCondition.IsTrue)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public bool SubtitleConvertSrtToAssForStyle { get; set; } = false;

        [DisplayNameL(nameof(LuminaStrings.SubAssFont), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubAssFontDesc), typeof(LuminaStrings))]
        [VisibleCondition(nameof(IsCustomAssStyle), SimpleCondition.IsTrue)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleAssPrimaryFont { get; set; } = string.Empty;

        [DisplayNameL(nameof(LuminaStrings.SubAssFontSize), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubAssFontSizeDesc), typeof(LuminaStrings))]
        [MinValue(0)]
        [MaxValue(120)]
        [VisibleCondition(nameof(IsCustomAssStyle), SimpleCondition.IsTrue)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public int SubtitleAssPrimaryFontSize { get; set; } = 0;

        [DisplayNameL(nameof(LuminaStrings.SubAssPrimaryColor), typeof(LuminaStrings))]
        [VisibleCondition(nameof(IsCustomAssStyle), SimpleCondition.IsTrue)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleAssPrimaryColor { get; set; } = "#FFFFFF";

        [DisplayNameL(nameof(LuminaStrings.SubAssSecondaryColor), typeof(LuminaStrings))]
        [VisibleCondition(nameof(IsCustomAssStyle), SimpleCondition.IsTrue)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleAssSecondaryColor { get; set; } = "#D0D0D0";

        [DisplayNameL(nameof(LuminaStrings.SubAssOutlineColor), typeof(LuminaStrings))]
        [VisibleCondition(nameof(IsCustomAssStyle), SimpleCondition.IsTrue)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleAssOutlineColor { get; set; } = "#000000";

        [DisplayNameL(nameof(LuminaStrings.SubAssSecondaryScale), typeof(LuminaStrings))]
        [MinValue(50)]
        [MaxValue(100)]
        [VisibleCondition(nameof(IsCustomAssStyle), SimpleCondition.IsTrue)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public int SubtitleAssSecondaryScalePercent { get; set; } = 78;

        [DisplayNameL(nameof(LuminaStrings.SubAssOutlineWidth), typeof(LuminaStrings))]
        [MinValue(0)]
        [MaxValue(6)]
        [VisibleCondition(nameof(IsCustomAssStyle), SimpleCondition.IsTrue)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public double SubtitleAssOutlineWidth { get; set; } = 2.0;

        [DisplayNameL(nameof(LuminaStrings.SubPrompt), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubPromptDesc), typeof(LuminaStrings))]
        [EditMultiline(5)]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public string SubtitleCustomPrompt { get; set; } = PluginConfiguration.DefaultSubtitlePrompt;

        public SpacerItem SpacerAuto { get; set; } = new(SpacerSize.Small);

        public CaptionItem AutoSectionCaption { get; set; } = new(LuminaLocalization.T("sub.sec.auto"))
        {
            Icon = IconNames.auto_awesome
        };

        [DisplayNameL(nameof(LuminaStrings.SubAutoEnable), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubAutoEnableDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableSubtitleTranslation), SimpleCondition.IsTrue)]
        public bool EnableAutoSubtitleTranslate { get; set; } = false;

        [DisplayNameL(nameof(LuminaStrings.SubAutoScope), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(AutoScopeList))]
        [EnabledCondition(nameof(EnableAutoSubtitleTranslate), SimpleCondition.IsTrue)]
        public string AutoSubtitleScope { get; set; } = Configuration.AutoSubtitleScope.SelectedSeriesOnly.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> AutoScopeList { get; } = new()
        {
            new EditorSelectOption { Value = Configuration.AutoSubtitleScope.SelectedSeriesOnly.ToString(), Name = LuminaLocalization.T("sub.autoScope.series"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.AutoSubtitleScope.SelectedLibraries.ToString(), Name = LuminaLocalization.T("sub.autoScope.libs"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.AutoSubtitleScope.AllSeries.ToString(), Name = LuminaLocalization.T("sub.autoScope.all"), IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.SubAutoSeries), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubAutoSeriesDesc), typeof(LuminaStrings))]
        [EditMultilSelect]
        [SelectItemsSource(nameof(SeriesSelectList))]
        [EnabledCondition(nameof(EnableAutoSubtitleTranslate), SimpleCondition.IsTrue)]
        public string AutoSubtitleSeriesIds { get; set; } = string.Empty;

        [Browsable(false)]
        public List<EditorSelectOption> SeriesSelectList { get; set; } = new();

        [DisplayNameL(nameof(LuminaStrings.SubAutoLibs), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubAutoLibsDesc), typeof(LuminaStrings))]
        [EditMultilSelect]
        [SelectItemsSource(nameof(LibrarySelectList))]
        [EnabledCondition(nameof(EnableAutoSubtitleTranslate), SimpleCondition.IsTrue)]
        public string AutoSubtitleLibraryIds { get; set; } = string.Empty;

        [Browsable(false)]
        public List<EditorSelectOption> LibrarySelectList { get; set; } = new();

        public ButtonItem RunAutoTranslateNowButton { get; set; } = new(LuminaLocalization.T("sub.btn.runAuto"))
        {
            Icon = IconNames.play_arrow,
            CommandId = "RunAutoSubtitleScan"
        };

        public SpacerItem SpacerPermission { get; set; } = new(SpacerSize.Small);

        public CaptionItem PermissionSectionCaption { get; set; } = new(LuminaLocalization.T("sub.sec.perm"))
        {
            Icon = IconNames.admin_panel_settings
        };

        [DisplayNameL(nameof(LuminaStrings.SubAllowedUsers), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubAllowedUsersDesc), typeof(LuminaStrings))]
        [EditMultilSelect]
        [SelectItemsSource(nameof(UserSelectList))]
        public string SubtitleAuthorizedUserIds { get; set; } = string.Empty;

        [Browsable(false)]
        public List<EditorSelectOption> UserSelectList { get; set; } = new();

        public SpacerItem SpacerManual { get; set; } = new(SpacerSize.Small);

        public CaptionItem ManualSectionCaption { get; set; } = new(LuminaLocalization.T("sub.sec.manual"))
        {
            Icon = IconNames.translate
        };

        [DisplayNameL(nameof(LuminaStrings.SubManualSeries), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(ManualSeriesList))]
        [AutoPostBack("SelectManualSeries", nameof(ManualSeriesId))]
        public string ManualSeriesId { get; set; } = string.Empty;

        [Browsable(false)]
        public List<EditorSelectOption> ManualSeriesList { get; set; } = new();

        [DisplayNameL(nameof(LuminaStrings.SubManualEpisode), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SubManualEpisodeDesc), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(ManualEpisodeList))]
        [AutoPostBack("SelectManualEpisode", nameof(ManualEpisodeId))]
        public string ManualEpisodeId { get; set; } = string.Empty;

        [Browsable(false)]
        public List<EditorSelectOption> ManualEpisodeList { get; set; } = new();

        [DisplayNameL(nameof(LuminaStrings.SubManualSrcLang), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(ManualSourceLanguageList))]
        public string ManualSourceLanguage { get; set; } = "AUTO";

        [Browsable(false)]
        public List<EditorSelectOption> ManualSourceLanguageList { get; } = new()
        {
            new EditorSelectOption { Value = "AUTO", Name = LuminaLocalization.T("sub.manualSrcLang.auto"), IsEnabled = true },
            new EditorSelectOption { Value = "ja,jpn", Name = LuminaLocalization.T("lang.ja"), IsEnabled = true },
            new EditorSelectOption { Value = "en,eng", Name = LuminaLocalization.T("lang.en"), IsEnabled = true },
            new EditorSelectOption { Value = "ko,kor", Name = LuminaLocalization.T("lang.ko"), IsEnabled = true },
            new EditorSelectOption { Value = "zh-tw,cht,zh-hant", Name = LuminaLocalization.T("lang.zhTw"), IsEnabled = true },
            new EditorSelectOption { Value = "zh-cn,chs,zh-hans", Name = LuminaLocalization.T("lang.zhCn"), IsEnabled = true },
            new EditorSelectOption { Value = "fr,fra,fre", Name = LuminaLocalization.T("lang.fr"), IsEnabled = true },
            new EditorSelectOption { Value = "de,deu,ger", Name = LuminaLocalization.T("lang.de"), IsEnabled = true },
            new EditorSelectOption { Value = "es,spa", Name = LuminaLocalization.T("lang.es"), IsEnabled = true },
            new EditorSelectOption { Value = "ru,rus", Name = LuminaLocalization.T("lang.ru"), IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.SubManualTrack), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(ManualSubtitleTrackList))]
        public string ManualSubtitlePath { get; set; } = string.Empty;

        [Browsable(false)]
        public List<EditorSelectOption> ManualSubtitleTrackList { get; set; } = new();

        [Browsable(false)]
        public bool HasManualPreview { get; set; }

        [Browsable(false)]
        public bool HasManualPreviewLines { get; set; }

        public ButtonItem PreviewManualButton { get; set; } = new(LuminaLocalization.T("sub.btn.previewManual"))
        {
            Icon = IconNames.visibility,
            CommandId = "PreviewManualSubtitle"
        };

        public ButtonItem TranslateSelectedButton { get; set; } = new(LuminaLocalization.T("sub.btn.manualStart"))
        {
            Icon = IconNames.translate,
            CommandId = "ManualTranslateSubtitle"
        };

        [DisplayNameL(nameof(LuminaStrings.SubPreviewSummary), typeof(LuminaStrings))]
        [VisibleCondition(nameof(HasManualPreview), SimpleCondition.IsTrue)]
        public StatusItem ManualPreviewStatus { get; set; } = new(LuminaLocalization.T("sub.previewSummary"), string.Empty, ItemStatus.None);

        [DisplayNameL(nameof(LuminaStrings.SubPreviewList), typeof(LuminaStrings))]
        [VisibleCondition(nameof(HasManualPreviewLines), SimpleCondition.IsTrue)]
        public GenericItemList ManualPreviewList { get; set; } = new();

        [DisplayNameL(nameof(LuminaStrings.SubStatus), typeof(LuminaStrings))]
        public StatusItem SubtitleStatus { get; set; } = new(LuminaLocalization.T("dash.subtitleStatus"), LuminaLocalization.T("dash.ready"), ItemStatus.None);
    }
}
