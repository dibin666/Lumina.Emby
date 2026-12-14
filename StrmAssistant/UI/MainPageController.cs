using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Plugins.UI;
using MediaBrowser.Model.Plugins.UI.Views;

namespace StrmAssistant.UI
{
    public sealed class TabPageController : IPluginUIPageController
    {
        private readonly Func<IPluginUIView> _viewFactory;

        public TabPageController(string name, string displayName, Func<IPluginUIView> viewFactory)
        {
            _viewFactory = viewFactory;
            PageInfo = new PluginPageInfo
            {
                Name = name,
                DisplayName = displayName
            };
        }

        public PluginPageInfo PageInfo { get; }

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
                Name = "StrmAssistant",
                DisplayName = "StrmAssistant",
                EnableInMainMenu = true,
                MenuSection = "server",
                MenuIcon = "dashboard",
                IsMainConfigPage = true
            };

            _tabControllers = new List<IPluginUIPageController>
            {
                new TabPageController("StrmAssistantSearch", "中文搜索增强", () => new SearchSettingsPageView(_plugin)),
                new TabPageController("StrmAssistantIntroSkip", "片头片尾探测", () => new IntroSkipSettingsPageView(_plugin))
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
