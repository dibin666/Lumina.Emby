using System.Collections.Generic;
using System.ComponentModel;
using Emby.Web.GenericEdit;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using MediaBrowser.Model.Attributes;
using MediaBrowser.Model.LocalizationAttributes;
using Lumina.Emby.Common;

namespace Lumina.Emby.Configuration
{
    public sealed class SearchOptions : EditableOptionsBase
    {
        public override string EditorTitle => LuminaLocalization.T("search.title");

        public override string EditorDescription => LuminaLocalization.T("search.desc");

        [DisplayNameL(nameof(LuminaStrings.SearchEnable), typeof(LuminaStrings))]
        public bool EnableChineseSearch { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.SearchTs), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SearchTsDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public bool EnableTraditionalSimplified { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.SearchEpisode), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SearchEpisodeDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public bool EnableEpisodeNameSearch { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.SearchPinyin), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SearchPinyinDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public bool EnablePinyin { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.SearchFuzzy), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SearchFuzzyDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnablePinyin), SimpleCondition.IsTrue)]
        public bool EnableFuzzyPinyin { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.SearchJyutping), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SearchJyutpingDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public bool EnableJyutping { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.SearchShuangpin), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public bool EnableShuangpin { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.SearchScheme), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(ShuangpinSchemeList))]
        [EnabledCondition(nameof(EnableShuangpin), SimpleCondition.IsTrue)]
        public string ShuangpinScheme { get; set; } = Configuration.ShuangpinScheme.Xiaohe.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> ShuangpinSchemeList { get; } = new()
        {
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.Xiaohe.ToString(), Name = LuminaLocalization.T("search.scheme.xiaohe"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.Ziranma.ToString(), Name = LuminaLocalization.T("search.scheme.ziranma"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.Microsoft.ToString(), Name = LuminaLocalization.T("search.scheme.ms"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.Sogou.ToString(), Name = LuminaLocalization.T("search.scheme.sogou"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.SmartABC.ToString(), Name = LuminaLocalization.T("search.scheme.abc"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.Ziguang.ToString(), Name = LuminaLocalization.T("search.scheme.ziguang"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.PinyinPP.ToString(), Name = LuminaLocalization.T("search.scheme.pp"), IsEnabled = true },
            new EditorSelectOption { Value = Configuration.ShuangpinScheme.AllCommon.ToString(), Name = LuminaLocalization.T("search.scheme.all"), IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.SearchTrigger), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(TriggerModeList))]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public string IndexTriggerMode { get; set; } = Configuration.SearchIndexTriggerMode.NewEpisodeOrMetadataRefresh.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> TriggerModeList { get; } = new()
        {
            new EditorSelectOption
            {
                Value = Configuration.SearchIndexTriggerMode.NewEpisodeOrMetadataRefresh.ToString(),
                Name = LuminaLocalization.T("search.trigger.newEp"),
                IsEnabled = true
            },
            new EditorSelectOption
            {
                Value = Configuration.SearchIndexTriggerMode.AllLibraryChanges.ToString(),
                Name = LuminaLocalization.T("search.trigger.all"),
                IsEnabled = true
            },
            new EditorSelectOption
            {
                Value = Configuration.SearchIndexTriggerMode.ScheduledOrManualOnly.ToString(),
                Name = LuminaLocalization.T("search.trigger.manual"),
                IsEnabled = true
            }
        };

        [DisplayNameL(nameof(LuminaStrings.SearchDebounce), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.SearchDebounceDesc), typeof(LuminaStrings))]
        [MinValue(1)]
        [MaxValue(60)]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public int IndexDebounceSeconds { get; set; } = 3;

        [DisplayNameL(nameof(LuminaStrings.SearchScope), typeof(LuminaStrings))]
        [EditMultilSelect]
        [SelectItemsSource(nameof(MediaTypeList))]
        [EnabledCondition(nameof(EnableChineseSearch), SimpleCondition.IsTrue)]
        public string SearchScopeTypes { get; set; } = "Movie,Series,Episode,BoxSet";

        [Browsable(false)]
        public List<EditorSelectOption> MediaTypeList { get; } = new()
        {
            new EditorSelectOption { Value = "Movie", Name = LuminaLocalization.T("search.type.movie"), IsEnabled = true },
            new EditorSelectOption { Value = "Series", Name = LuminaLocalization.T("search.type.series"), IsEnabled = true },
            new EditorSelectOption { Value = "Episode", Name = LuminaLocalization.T("search.type.episode"), IsEnabled = true },
            new EditorSelectOption { Value = "BoxSet", Name = LuminaLocalization.T("search.type.boxset"), IsEnabled = true },
            new EditorSelectOption { Value = "Video", Name = LuminaLocalization.T("search.type.video"), IsEnabled = true },
            new EditorSelectOption { Value = "Person", Name = LuminaLocalization.T("search.type.person"), IsEnabled = true },
            new EditorSelectOption { Value = "MusicAlbum", Name = LuminaLocalization.T("search.type.album"), IsEnabled = true },
            new EditorSelectOption { Value = "MusicArtist", Name = LuminaLocalization.T("search.type.artist"), IsEnabled = true }
        };

        [DisplayNameL(nameof(LuminaStrings.SearchStatus), typeof(LuminaStrings))]
        public StatusItem IndexStatus { get; set; } = new(LuminaLocalization.T("search.status"), LuminaLocalization.T("dash.ready"), ItemStatus.None);

        public ButtonItem RebuildIndexButton { get; set; } = new(LuminaLocalization.T("search.btn.rebuild"))
        {
            Icon = IconNames.refresh,
            CommandId = "RebuildSearchIndex",
            CreateInBottomPanel = false
        };
    }
}
