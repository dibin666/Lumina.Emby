using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Drawing;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Plugins.UI;
using StrmAssistant.Configuration;
using StrmAssistant.IntroSkip;
using StrmAssistant.Search;
using StrmAssistant.UI;

namespace StrmAssistant
{
    public sealed class Plugin : BasePlugin, IHasUIPages, IHasThumbImage
    {
        public static readonly Guid PluginGuid = new("b4d6f8a2-4c2e-4f1d-9a7b-8e5c3d2a1f09");

        public static Plugin Instance { get; private set; }

        private readonly List<IPluginUIPageController> _uiPages;

        public ConfigurationStore ConfigStore { get; internal set; }
        public SearchIndexService SearchIndexService { get; internal set; }
        public IntroDetectionEngine IntroDetectionEngine { get; internal set; }
        public ILibraryManager LibraryManager { get; internal set; }
        public IItemRepository ItemRepository { get; internal set; }
        public ILogger Logger { get; internal set; }

        public Plugin()
        {
            Instance = this;
            _uiPages = new List<IPluginUIPageController>
            {
                new MainPageController(this)
            };
        }

        public override Guid Id => PluginGuid;

        public override string Name => "StrmAssistant";

        public override string Description => "中文增强搜索（简繁/单集名/拼音/粤拼/双拼）与多线程片头片尾探测接管插件。";

        public IReadOnlyCollection<IPluginUIPageController> UIPageControllers => _uiPages.AsReadOnly();

        public ImageFormat ThumbImageFormat => ImageFormat.Png;

        public Stream GetThumbImage()
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream("StrmAssistant.Resources.thumb.png");
        }
    }
}
