using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Plugins.UI;
using MediaBrowser.Model.Plugins.UI.Views;
using Lumina.Emby.Common;

namespace Lumina.Emby.UI
{
    /// <summary>
    /// PluginUI page controller exposing the non-admin AI subtitle translation assistant in Emby's user menu.
    /// Enforces per-user authorization via <see cref="IPluginPageSecurity"/>.
    /// </summary>
    public sealed class UserSubtitlePageController : IPluginUIPageController, IPluginPageSecurity
    {
        private readonly Plugin _plugin;
        private readonly PluginPageInfo _pageInfo;

        public UserSubtitlePageController(Plugin plugin)
        {
            _plugin = plugin;
            _pageInfo = new PluginPageInfo
            {
                Name = "LuminaEmbyUserSubtitle",
                DisplayName = NativeUiLocalization.T("userSub.menuTitle"),
                EnableInUserMenu = true,
                EnableInMainMenu = false,
                IsMainConfigPage = false,
                MenuSection = "user",
                MenuIcon = "translate"
            };
        }

        public PluginPageInfo PageInfo
        {
            get
            {
                _pageInfo.DisplayName = NativeUiLocalization.T("userSub.menuTitle");
                return _pageInfo;
            }
        }

        public Task Initialize(CancellationToken token) => Task.CompletedTask;

        public Task<IPluginUIView> CreateDefaultPageView()
        {
            return Task.FromResult<IPluginUIView>(new UserSubtitlePageView(_plugin));
        }

        public Task CheckIsUserAuthorised(UserDto user, IPluginUIView requestedView)
        {
            var lang = LuminaLocalization.GetCurrentLanguage();
            if (!DashboardDataService.CanUserDtoTranslateSubtitles(user, _plugin))
            {
                var deniedMsg = LuminaLocalization.T("api.subPermDenied", lang);
                throw new SecurityException(deniedMsg, deniedMsg, SecurityExceptionType.UserRestrictedFromFeature);
            }

            if (requestedView is UserSubtitlePageView userView)
            {
                userView.BindUserAndRefresh(user);
            }

            return Task.CompletedTask;
        }
    }
}
