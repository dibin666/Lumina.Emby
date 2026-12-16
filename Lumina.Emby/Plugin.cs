using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Drawing;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Plugins.UI;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.IntroSkip;
using Lumina.Emby.Search;
using Lumina.Emby.Subtitle;
using Lumina.Emby.UI;

namespace Lumina.Emby
{
    public sealed class Plugin : BasePlugin, IHasUIPages, IHasThumbImage
    {
        public static readonly Guid PluginGuid = new("7e3c91a4-6b28-4d5f-a812-3f9e4c7b2d15");

        public static Plugin Instance { get; private set; }

        private readonly List<IPluginUIPageController> _uiPages;

        public ConfigurationStore ConfigStore { get; internal set; }
        public ProcessingLogRepository LogRepository { get; internal set; }
        public SeriesGlossaryRepository GlossaryRepository { get; internal set; }
        public SearchIndexService SearchIndexService { get; internal set; }
        public IntroDetectionEngine IntroDetectionEngine { get; internal set; }
        public SubtitleTranslationService SubtitleTranslationService { get; internal set; }
        public ILibraryManager LibraryManager { get; internal set; }
        public IUserManager UserManager { get; internal set; }
        public IItemRepository ItemRepository { get; internal set; }
        public IServerConfigurationManager ServerConfigurationManager { get; internal set; }
        public IServerApplicationHost ApplicationHost { get; internal set; }
        public PluginUpdateService UpdateService { get; internal set; }
        public ILogger Logger { get; internal set; }

        public Plugin()
        {
            Instance = this;
            _uiPages = new List<IPluginUIPageController>
            {
                new MainPageController(this),
                new UserSubtitlePageController(this)
            };
        }

        public override Guid Id => PluginGuid;

        public override string Name => "Lumina";

        public override string Description => LuminaLocalization.T("plugin.description");

        public IReadOnlyCollection<IPluginUIPageController> UIPageControllers => _uiPages.AsReadOnly();

        public ImageFormat ThumbImageFormat => ImageFormat.Png;

        public Stream GetThumbImage()
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream("Lumina.Emby.Resources.thumb.png");
        }
    }
}
