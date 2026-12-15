using System;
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
    public sealed class IntroSkipOptions : EditableOptionsBase
    {
        public override string EditorTitle => LuminaLocalization.T("intro.title");

        public override string EditorDescription => LuminaLocalization.T("intro.desc");

        [DisplayNameL(nameof(LuminaStrings.IntroEnable), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.IntroEnableDesc), typeof(LuminaStrings))]
        public bool EnableIntroOutroTakeover { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.IntroConcurrency), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.IntroConcurrencyDesc), typeof(LuminaStrings))]
        [MinValue(1)]
        [MaxValue(16)]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public int MaxConcurrency { get; set; } = Math.Clamp(Environment.ProcessorCount / 2, 2, 6);

        [DisplayNameL(nameof(LuminaStrings.IntroStrategy), typeof(LuminaStrings))]
        [SelectItemsSource(nameof(StrategyList))]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public string DetectionStrategy { get; set; } = Configuration.DetectionStrategy.HybridSmart.ToString();

        [Browsable(false)]
        public List<EditorSelectOption> StrategyList { get; } = new()
        {
            new EditorSelectOption
            {
                Value = Configuration.DetectionStrategy.HybridSmart.ToString(),
                Name = LuminaLocalization.T("intro.strategy.hybrid"),
                IsEnabled = true
            },
            new EditorSelectOption
            {
                Value = Configuration.DetectionStrategy.ChromaprintOnly.ToString(),
                Name = LuminaLocalization.T("intro.strategy.fp"),
                IsEnabled = true
            },
            new EditorSelectOption
            {
                Value = Configuration.DetectionStrategy.ChapterAndBlackFrame.ToString(),
                Name = LuminaLocalization.T("intro.strategy.chapter"),
                IsEnabled = true
            }
        };

        [DisplayNameL(nameof(LuminaStrings.IntroDetectIntro), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool DetectIntro { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.IntroDetectOutro), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool DetectOutro { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.IntroIntroMin), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.IntroIntroMinDesc), typeof(LuminaStrings))]
        [MinValue(2)]
        [MaxValue(15)]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public int IntroSearchMinutes { get; set; } = 6;

        [DisplayNameL(nameof(LuminaStrings.IntroOutroMin), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.IntroOutroMinDesc), typeof(LuminaStrings))]
        [MinValue(2)]
        [MaxValue(15)]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public int OutroSearchMinutes { get; set; } = 6;

        [DisplayNameL(nameof(LuminaStrings.IntroRefine), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.IntroRefineDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool EnableBoundaryRefinement { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.IntroBlackframe), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.IntroBlackframeDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool EnableBlackFrameFallback { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.IntroAutoDetect), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.IntroAutoDetectDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool AutoDetectOnNewEpisode { get; set; } = true;

        [DisplayNameL(nameof(LuminaStrings.IntroOverwrite), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.IntroOverwriteDesc), typeof(LuminaStrings))]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public bool OverwriteExistingMarkers { get; set; } = false;

        [DisplayNameL(nameof(LuminaStrings.IntroLibs), typeof(LuminaStrings))]
        [DescriptionL(nameof(LuminaStrings.IntroLibsDesc), typeof(LuminaStrings))]
        [EditMultilSelect]
        [SelectItemsSource(nameof(LibrarySelectList))]
        [EnabledCondition(nameof(EnableIntroOutroTakeover), SimpleCondition.IsTrue)]
        public string IncludedLibraries { get; set; } = string.Empty;

        [Browsable(false)]
        public List<EditorSelectOption> LibrarySelectList { get; set; } = new();

        public ButtonItem StartDetectionButton { get; set; } = new(LuminaLocalization.T("intro.btn.start"))
        {
            Icon = IconNames.play_arrow,
            CommandId = "StartIntroDetection"
        };

        public ButtonItem ClearCacheButton { get; set; } = new(LuminaLocalization.T("intro.btn.clearCache"))
        {
            Icon = IconNames.delete,
            CommandId = "ClearIntroCache",
            ConfirmationPrompt = LuminaLocalization.T("intro.btn.clearConfirm")
        };
    }
}
