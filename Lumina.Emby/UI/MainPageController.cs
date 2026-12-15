using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Plugins.UI;
using MediaBrowser.Model.Plugins.UI.Views;
using Lumina.Emby.Common;

namespace Lumina.Emby.UI
{
    public sealed class TabPageController : IPluginUIPageController
    {
        private readonly Func<IPluginUIView> _viewFactory;
        private readonly string _displayNameKey;
        private readonly PluginPageInfo _pageInfo;

        public TabPageController(string name, string displayNameKey, Func<IPluginUIView> viewFactory)
        {
            _displayNameKey = displayNameKey;
            _viewFactory = viewFactory;
            _pageInfo = new PluginPageInfo
            {
                Name = name,
                DisplayName = LuminaLocalization.T(displayNameKey)
            };
        }

        public PluginPageInfo PageInfo
        {
            get
            {
                _pageInfo.DisplayName = LuminaLocalization.T(_displayNameKey);
                return _pageInfo;
            }
        }

        public Task Initialize(CancellationToken token) => Task.CompletedTask;

        public Task<IPluginUIView> CreateDefaultPageView()
        {
            return Task.FromResult(_viewFactory());
        }
    }

    public sealed class MainPageController : IPluginUIPageController, IHasTabbedUIPages
    {
        private readonly Plugin _plugin;
        private readonly List<IPluginUIPageController> _tabControllers;

        public MainPageController(Plugin plugin)
        {
            _plugin = plugin;
            PageInfo = new PluginPageInfo
            {
                Name = "LuminaEmby",
                DisplayName = "Lumina.Emby",
                EnableInMainMenu = true,
                MenuSection = "server",
                MenuIcon = "dashboard",
                IsMainConfigPage = true
            };

            _tabControllers = new List<IPluginUIPageController>
            {
                new TabPageController("LuminaEmbySubtitle", "tab.subtitle", () => new SubtitleSettingsPageView(_plugin)),
                new TabPageController("LuminaEmbyLogs", "tab.logs", () => new LogsPageView(_plugin)),
                new TabPageController("LuminaEmbySearch", "tab.search", () => new SearchSettingsPageView(_plugin)),
                new TabPageController("LuminaEmbyIntroSkip", "tab.intro", () => new IntroSkipSettingsPageView(_plugin))
            };
        }

        public PluginPageInfo PageInfo { get; }

        public IReadOnlyList<IPluginUIPageController> TabPageControllers => _tabControllers.AsReadOnly();

        public Task Initialize(CancellationToken token) => Task.CompletedTask;

        public Task<IPluginUIView> CreateDefaultPageView()
        {
            return Task.FromResult<IPluginUIView>(new DashboardPageView(_plugin));
        }
    }
}
