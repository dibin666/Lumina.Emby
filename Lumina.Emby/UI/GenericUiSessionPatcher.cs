using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller.Net;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Events;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Plugins.UI;
using MediaBrowser.Model.Plugins.UI.Views;
using MediaBrowser.Model.Services;
using MediaBrowser.Model.System;

namespace Lumina.Emby.UI
{
    /// <summary>
    /// Tracks the active client device identity across GenericUI requests and view notifications
    /// so each client's views bind to its own device for targeted live updates.
    /// </summary>
    internal static class GenericUiSessionContext
    {
        private static readonly AsyncLocal<string> RequestDeviceId = new();
        private static readonly AsyncLocal<string> BroadcastDeviceId = new();

        public static string CurrentRequestDeviceId => RequestDeviceId.Value;

        public static string CurrentBroadcastDeviceId => BroadcastDeviceId.Value;

        public static IDisposable PushRequestDevice(string deviceId)
        {
            var previous = RequestDeviceId.Value;
            RequestDeviceId.Value = string.IsNullOrWhiteSpace(deviceId) ? null : deviceId.Trim();
            return new Scope(() => RequestDeviceId.Value = previous);
        }

        public static IDisposable PushBroadcastDevice(string deviceId)
        {
            var previous = BroadcastDeviceId.Value;
            BroadcastDeviceId.Value = string.IsNullOrWhiteSpace(deviceId) ? null : deviceId.Trim();
            return new Scope(() => BroadcastDeviceId.Value = previous);
        }

        private sealed class Scope : IDisposable
        {
            private readonly Action _restore;
            private int _disposed;

            public Scope(Action restore)
            {
                _restore = restore;
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                {
                    _restore?.Invoke();
                }
            }
        }
    }

    /// <summary>
    /// Runtime Harmony patcher scoped strictly to Lumina's GenericUI pages that fixes two Emby core issues:
    /// <list type="number">
    ///   <item>
    ///     Emby's <c>PageControllerHostBase.NotifyPageChangeDelayed</c> broadcasts
    ///     <c>UIPageInfoChanged (IsPageChangeInfo = true)</c> to ALL admin WebSocket sessions 500ms after
    ///     every view/dialog transition. Because Emby clients cache previously visited views in the DOM
    ///     without unsubscribing paused <c>GenericUITab</c> listeners, this causes BOTH duplicate stacked
    ///     modals on the same client AND unsolicited modals popping up on other connected clients.
    ///     Suppressing <c>NotifyPageChangeDelayed</c> for Lumina's <c>PageId</c>s eliminates both bugs across
    ///     Emby Beta Desktop, Emby Web, and mobile/TV clients without affecting other plugins.
    ///   </item>
    ///   <item>
    ///     Emby's <c>UIPagesManager</c> shares a single <c>PageControllerHostBase</c> per <c>PageId</c>
    ///     across all connected clients, causing cross-client state collisions and stuck dialogs on refresh.
    ///     Isolating Lumina's <c>PageControllerHostBase</c> per <c>(PageId, User, Device)</c> with per-session
    ///     command serialization and targeted live-progress delivery eliminates cross-client conflicts and
    ///     disposes replaced views cleanly.
    ///   </item>
    /// </list>
    /// Compatible with unobfuscated Emby 4.10.x and obfuscated Emby 4.11.x.
    /// </summary>
    public sealed class GenericUiSessionPatcher : IDisposable
    {
        private const string HarmonyId = "Lumina.Emby.GenericUiSession";
        private const int MaxSessionHosts = 48;
        private static readonly TimeSpan SessionIdleTtl = TimeSpan.FromMinutes(30);
        private static readonly TimeSpan CleanupInterval = TimeSpan.FromMinutes(5);

        private static readonly AsyncLocal<ClientRequestContext> CurrentApiRequest = new();
        private static readonly ConcurrentDictionary<string, SessionHostEntry> SessionHosts = new(StringComparer.Ordinal);
        private static readonly object CleanupLock = new();

        private static ILogger _logger;
        private static ISessionManager _sessionManager;
        private static IAuthorizationContext _authContext;
        private static string _luminaPagePrefix;
        private static Dictionary<string, IPluginUIPageController> _pageControllers;

        // Cached reflection handles for Emby.Web.GenericUI & ISessionManager (version-agnostic across 4.10 & 4.11)
        private static Type _uiViewInfoType;
        private static ConstructorInfo _uiViewInfoCtor;
        private static PropertyInfo _hostPageIdProp;
        private static PropertyInfo _eventArgsArgumentProp;
        private static MethodInfo _sendToDeviceInterfaceClosedMethod;

        private static PropertyInfo _apiServiceRequestProp;
        private static PropertyInfo _getViewPageIdProp;
        private static PropertyInfo _runCmdPageIdProp;
        private static PropertyInfo _pagesManagerServiceRootProp;
        private static ConstructorInfo _pluginPageControllerHostCtor;
        private static PropertyInfo _hostCurrentUiViewProp;
        private static MethodInfo _hostGetUiViewMethod;
        private static int _hostGetUiViewParamCount;
        private static MethodInfo _hostRunCommandMethod;
        private static PropertyInfo _uiViewPluginViewProp;
        private static PropertyInfo _uiViewOriginalViewProp;
        private static MethodInfo _uiViewCancelMethod;
        private static Func<Func<Task<object>>, object> _wrapTypedTask;

        private static long _lastCleanupUtcTicks;
        private static volatile bool _sessionIsolationReady;

        private Harmony _harmony;
        private int _disposed;

        private sealed class ClientRequestContext
        {
            public string PageId { get; }
            public string ClientKey { get; }
            public string DeviceId { get; }
            public IRequest Request { get; }

            public ClientRequestContext(string pageId, string clientKey, string deviceId, IRequest request)
            {
                PageId = pageId;
                ClientKey = clientKey;
                DeviceId = deviceId;
                Request = request;
            }
        }

        private sealed class SessionHostEntry : IDisposable
        {
            public object Host { get; }
            public SemaphoreSlim Gate { get; } = new(1, 1);
            private long _lastAccessUtcTicks = DateTime.UtcNow.Ticks;
            private int _disposed;

            public SessionHostEntry(object host)
            {
                Host = host;
            }

            public long LastAccessUtcTicks => Volatile.Read(ref _lastAccessUtcTicks);

            public void Touch()
            {
                Volatile.Write(ref _lastAccessUtcTicks, DateTime.UtcNow.Ticks);
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                {
                    return;
                }

                DisposeHostAndViews(Host);
            }
        }

        public GenericUiSessionPatcher(
            ISessionManager sessionManager,
            IAuthorizationContext authContext,
            ILogger logger)
        {
            _sessionManager = sessionManager;
            _authContext = authContext;
            _logger = logger;

            var plugin = Plugin.Instance;
            var pluginGuid = plugin?.Id ?? Plugin.PluginGuid;
            _luminaPagePrefix = pluginGuid.ToString("N").Substring(0, 6) + ":";
            _pageControllers = BuildControllerMap(plugin, _luminaPagePrefix);

            InstallPatches();
        }

        private static Dictionary<string, IPluginUIPageController> BuildControllerMap(Plugin plugin, string prefix)
        {
            var map = new Dictionary<string, IPluginUIPageController>(StringComparer.OrdinalIgnoreCase);
            if (plugin?.UIPageControllers == null)
            {
                return map;
            }

            foreach (var controller in plugin.UIPageControllers)
            {
                if (controller?.PageInfo?.Name != null)
                {
                    map[prefix + controller.PageInfo.Name] = controller;
                }

                if (controller is IHasTabbedUIPages tabbed && tabbed.TabPageControllers != null)
                {
                    foreach (var tab in tabbed.TabPageControllers)
                    {
                        if (tab?.PageInfo?.Name != null)
                        {
                            map[prefix + tab.PageInfo.Name] = tab;
                        }
                    }
                }
            }

            return map;
        }

        private void InstallPatches()
        {
            try
            {
                _harmony = new Harmony(HarmonyId);

                var genericUiAsm = FindGenericUiAssembly();
                if (genericUiAsm == null)
                {
                    _logger?.Warn("[Lumina] Emby.Web.GenericUI assembly not loaded; GenericUiSessionPatcher skipped.");
                    return;
                }

                _uiViewInfoType = genericUiAsm.GetType("Emby.Web.GenericUI.Model.UIViewInfo", throwOnError: false);
                var hostBaseType = genericUiAsm.GetType("Emby.Web.GenericUI.Control.PageHosts.PageControllerHostBase", throwOnError: false);
                var uiViewIface = genericUiAsm.GetType("Emby.Web.GenericUI.Model.Interfaces.IUIView", throwOnError: false);

                if (_uiViewInfoType == null || hostBaseType == null || uiViewIface == null)
                {
                    _logger?.Warn("[Lumina] Core Emby.Web.GenericUI types not found; GenericUiSessionPatcher skipped.");
                    return;
                }

                _hostPageIdProp = hostBaseType.GetProperty("PageId", BindingFlags.Public | BindingFlags.Instance);
                _hostCurrentUiViewProp = hostBaseType.GetProperty("CurrentUIView", BindingFlags.Public | BindingFlags.Instance);
                _uiViewInfoCtor = _uiViewInfoType.GetConstructor(new[] { uiViewIface });

                var broadcastPatched = InstallBroadcastFilterPatches(hostBaseType, uiViewIface);
                var sessionPatched = InstallSessionIsolationPatches(genericUiAsm, hostBaseType, uiViewIface);

                _logger?.Info($"[Lumina] GenericUiSessionPatcher installed (broadcastFilter={broadcastPatched}, sessionIsolation={sessionPatched}, prefix={_luminaPagePrefix}).");
            }
            catch (Exception ex)
            {
                _logger?.ErrorException("[Lumina] Failed to install GenericUiSessionPatcher.", ex);
            }
        }

        private bool InstallBroadcastFilterPatches(Type hostBaseType, Type uiViewIface)
        {
            if (_hostPageIdProp == null)
            {
                return false;
            }

            try
            {
                var declaredMethods = hostBaseType.GetMethods(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);

                // 1. Locate NotifyPageChangeDelayed(IUIView): the ONLY non-special void(IUIView) method on PageControllerHostBase
                //    in both unobfuscated 4.10.x and obfuscated 4.11.x.
                var notifyPageChangeMethod = declaredMethods.FirstOrDefault(m =>
                {
                    if (m.IsSpecialName || m.IsGenericMethod || m.ReturnType != typeof(void))
                    {
                        return false;
                    }

                    var ps = m.GetParameters();
                    return ps.Length == 1 && ps[0].ParameterType == uiViewIface;
                });

                if (notifyPageChangeMethod == null)
                {
                    _logger?.Warn("[Lumina] PageControllerHostBase.NotifyPageChangeDelayed(IUIView) not found.");
                    return false;
                }

                var notifyPrefix = new HarmonyMethod(typeof(GenericUiSessionPatcher).GetMethod(
                    nameof(NotifyPageChangeDelayedPrefix),
                    BindingFlags.Static | BindingFlags.NonPublic));
                _harmony.Patch(notifyPageChangeMethod, prefix: notifyPrefix);

                // 2. Locate CurrentUIViewOnUIViewInfoChanged(object, GenericEventArgs<IUIView>) for targeted live-progress delivery
                //    (so Client A's RaiseUIViewInfoChanged updates never overwrite Client B, and non-admin UserSubtitlePageView receives live updates).
                var genericEventArgsType = typeof(GenericEventArgs<>).MakeGenericType(uiViewIface);
                _eventArgsArgumentProp = genericEventArgsType.GetProperty("Argument", BindingFlags.Public | BindingFlags.Instance);

                var infoChangedMethod = declaredMethods.FirstOrDefault(m =>
                {
                    if (m.IsSpecialName || m.IsGenericMethod || m.ReturnType != typeof(void))
                    {
                        return false;
                    }

                    var ps = m.GetParameters();
                    return ps.Length == 2 &&
                           ps[0].ParameterType == typeof(object) &&
                           ps[1].ParameterType == genericEventArgsType;
                });

                var sendToDeviceDef = typeof(ISessionManager)
                    .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m =>
                        m.IsGenericMethodDefinition &&
                        string.Equals(m.Name, nameof(ISessionManager.SendMessageToUserDeviceSessions), StringComparison.Ordinal) &&
                        m.GetParameters().Length == 4 &&
                        m.GetParameters()[0].ParameterType == typeof(string) &&
                        m.GetParameters()[1].ParameterType == typeof(string) &&
                        m.GetParameters()[3].ParameterType == typeof(CancellationToken));

                if (sendToDeviceDef != null && _uiViewInfoType != null)
                {
                    _sendToDeviceInterfaceClosedMethod = sendToDeviceDef.MakeGenericMethod(_uiViewInfoType);
                }

                if (infoChangedMethod != null && _uiViewInfoCtor != null && _eventArgsArgumentProp != null && _sendToDeviceInterfaceClosedMethod != null)
                {
                    var infoChangedPrefix = new HarmonyMethod(typeof(GenericUiSessionPatcher).GetMethod(
                        nameof(CurrentUiViewInfoChangedPrefix),
                        BindingFlags.Static | BindingFlags.NonPublic));
                    _harmony.Patch(infoChangedMethod, prefix: infoChangedPrefix);
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger?.ErrorException("[Lumina] Failed to patch PageControllerHostBase notification methods.", ex);
                return false;
            }
        }

        private bool InstallSessionIsolationPatches(Assembly genericUiAsm, Type hostBaseType, Type uiViewIface)
        {
            _sessionIsolationReady = false;

            try
            {
                var apiServiceType = genericUiAsm.GetType("Emby.Web.GenericUI.Api.GenericUIApiService", throwOnError: false);
                var pagesManagerType = genericUiAsm.GetType("Emby.Web.GenericUI.Control.UIPagesManager", throwOnError: false);
                var dialogViewBaseType = genericUiAsm.GetType("Emby.Web.GenericUI.Model.Views.DialogViewBase", throwOnError: false);

                if (apiServiceType == null || pagesManagerType == null)
                {
                    return false;
                }

                _apiServiceRequestProp = apiServiceType.GetProperty("Request", BindingFlags.Public | BindingFlags.Instance);
                var apiGetMethod = apiServiceType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(m => string.Equals(m.Name, "Get", StringComparison.Ordinal) && m.GetParameters().Length == 1);
                var apiPostMethod = apiServiceType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(m => string.Equals(m.Name, "Post", StringComparison.Ordinal) && m.GetParameters().Length == 1);

                if (_apiServiceRequestProp == null || apiGetMethod == null || apiPostMethod == null)
                {
                    return false;
                }

                _getViewPageIdProp = apiGetMethod.GetParameters()[0].ParameterType.GetProperty("PageId", BindingFlags.Public | BindingFlags.Instance);
                _runCmdPageIdProp = apiPostMethod.GetParameters()[0].ParameterType.GetProperty("PageId", BindingFlags.Public | BindingFlags.Instance);

                _pagesManagerServiceRootProp = pagesManagerType
                    .GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .FirstOrDefault(p => typeof(IServiceRoot).IsAssignableFrom(p.PropertyType));

                var getUiPageMethod = pagesManagerType
                    .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(m => string.Equals(m.Name, "GetUIPage", StringComparison.Ordinal));
                var runUiCmdMethod = pagesManagerType
                    .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(m => string.Equals(m.Name, "RunUICommand", StringComparison.Ordinal) && m.GetParameters().Length == 5);

                _hostGetUiViewMethod = hostBaseType
                    .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(m => string.Equals(m.Name, "GetUIView", StringComparison.Ordinal));
                _hostRunCommandMethod = hostBaseType
                    .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(m => string.Equals(m.Name, "RunCommand", StringComparison.Ordinal) && m.GetParameters().Length == 4);

                _uiViewPluginViewProp = uiViewIface.GetProperty("PluginUIView", BindingFlags.Public | BindingFlags.Instance);
                _uiViewCancelMethod = uiViewIface.GetMethod("Cancel", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                _uiViewOriginalViewProp = dialogViewBaseType?.GetProperty("OriginalUIView", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

                // Discover PluginPageControllerHost by base type + constructor signature (IServiceRoot, IPlugin, IPluginUIPageController)
                // so it works identically on both unobfuscated 4.10.x and obfuscated 4.11.x.
                _pluginPageControllerHostCtor = FindPluginPageControllerHostCtor(genericUiAsm, hostBaseType);

                if (_getViewPageIdProp == null ||
                    _runCmdPageIdProp == null ||
                    _pagesManagerServiceRootProp == null ||
                    getUiPageMethod == null ||
                    runUiCmdMethod == null ||
                    _hostCurrentUiViewProp == null ||
                    _hostGetUiViewMethod == null ||
                    _hostRunCommandMethod == null ||
                    _pluginPageControllerHostCtor == null)
                {
                    _logger?.Warn("[Lumina] Required GenericUI session isolation members not found; falling back to broadcast filter only.");
                    return false;
                }

                _hostGetUiViewParamCount = _hostGetUiViewMethod.GetParameters().Length;

                var wrapMethod = typeof(GenericUiSessionPatcher)
                    .GetMethod(nameof(WrapTypedTask), BindingFlags.Static | BindingFlags.NonPublic)
                    ?.MakeGenericMethod(_uiViewInfoType);
                if (wrapMethod == null)
                {
                    return false;
                }

                _wrapTypedTask = (Func<Func<Task<object>>, object>)Delegate.CreateDelegate(
                    typeof(Func<Func<Task<object>>, object>),
                    wrapMethod);

                // Patch GenericUIApiService.Get & Post to capture per-request client identity
                var apiGetPrefix = new HarmonyMethod(typeof(GenericUiSessionPatcher).GetMethod(
                    nameof(ApiServiceGetPrefix), BindingFlags.Static | BindingFlags.NonPublic));
                var apiPostPrefix = new HarmonyMethod(typeof(GenericUiSessionPatcher).GetMethod(
                    nameof(ApiServicePostPrefix), BindingFlags.Static | BindingFlags.NonPublic));
                var apiPostfix = new HarmonyMethod(typeof(GenericUiSessionPatcher).GetMethod(
                    nameof(ApiServiceRequestPostfix), BindingFlags.Static | BindingFlags.NonPublic));

                _harmony.Patch(apiGetMethod, prefix: apiGetPrefix, postfix: apiPostfix);
                _harmony.Patch(apiPostMethod, prefix: apiPostPrefix, postfix: apiPostfix);

                // Patch UIPagesManager.GetUIPage (2-param 4.10 or 3-param 4.11) & RunUICommand (5-param)
                var getUiPageParams = getUiPageMethod.GetParameters();
                if (getUiPageParams.Length == 2 &&
                    getUiPageParams[0].ParameterType == typeof(string) &&
                    getUiPageParams[1].ParameterType == typeof(UserDto))
                {
                    var getPrefix2 = new HarmonyMethod(typeof(GenericUiSessionPatcher).GetMethod(
                        nameof(GetUiPage2Prefix), BindingFlags.Static | BindingFlags.NonPublic));
                    _harmony.Patch(getUiPageMethod, prefix: getPrefix2);
                }
                else if (getUiPageParams.Length == 3 &&
                         typeof(IRequest).IsAssignableFrom(getUiPageParams[0].ParameterType) &&
                         getUiPageParams[1].ParameterType == typeof(string) &&
                         getUiPageParams[2].ParameterType == typeof(UserDto))
                {
                    var getPrefix3 = new HarmonyMethod(typeof(GenericUiSessionPatcher).GetMethod(
                        nameof(GetUiPage3Prefix), BindingFlags.Static | BindingFlags.NonPublic));
                    _harmony.Patch(getUiPageMethod, prefix: getPrefix3);
                }
                else
                {
                    _logger?.Warn($"[Lumina] Unexpected UIPagesManager.GetUIPage signature ({getUiPageParams.Length} params); skipping session isolation.");
                    return false;
                }

                var runCmdPrefix = new HarmonyMethod(typeof(GenericUiSessionPatcher).GetMethod(
                    nameof(RunUiCommandPrefix), BindingFlags.Static | BindingFlags.NonPublic));
                _harmony.Patch(runUiCmdMethod, prefix: runCmdPrefix);

                _sessionIsolationReady = true;
                return true;
            }
            catch (Exception ex)
            {
                _sessionIsolationReady = false;
                _logger?.ErrorException("[Lumina] Failed to install GenericUI session isolation patches.", ex);
                return false;
            }
        }

        private static Assembly FindGenericUiAssembly()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var name = asm.GetName().Name;
                if (string.Equals(name, "Emby.Web.GenericUI", StringComparison.OrdinalIgnoreCase))
                {
                    return asm;
                }
            }

            return null;
        }

        private static ConstructorInfo FindPluginPageControllerHostCtor(Assembly asm, Type hostBaseType)
        {
            foreach (var type in SafeGetTypes(asm))
            {
                if (type == null || type.IsAbstract || !hostBaseType.IsAssignableFrom(type) || type == hostBaseType)
                {
                    continue;
                }

                foreach (var ctor in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    var ps = ctor.GetParameters();
                    if (ps.Length == 3 &&
                        typeof(IServiceRoot).IsAssignableFrom(ps[0].ParameterType) &&
                        typeof(IPlugin).IsAssignableFrom(ps[1].ParameterType) &&
                        typeof(IPluginUIPageController).IsAssignableFrom(ps[2].ParameterType))
                    {
                        return ctor;
                    }
                }
            }

            return null;
        }

        private static IEnumerable<Type> SafeGetTypes(Assembly asm)
        {
            try
            {
                return asm.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(t => t != null);
            }
            catch
            {
                return Array.Empty<Type>();
            }
        }

        public static bool IsLuminaPageId(string pageId)
        {
            if (string.IsNullOrWhiteSpace(pageId))
            {
                return false;
            }

            var prefix = _luminaPagePrefix;
            if (!string.IsNullOrEmpty(prefix) &&
                pageId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return pageId.Contains(":LuminaEmby", StringComparison.OrdinalIgnoreCase);
        }

        // ==================== Patch 1: Suppress Delayed Cross-Client Page-Change Broadcasts ====================

        private static bool NotifyPageChangeDelayedPrefix(object __instance)
        {
            try
            {
                var pageId = _hostPageIdProp?.GetValue(__instance) as string;
                if (IsLuminaPageId(pageId))
                {
                    // Suppress Emby's 500ms NotifyPageChangeDelayed WebSocket broadcast for Lumina pages:
                    // the requesting client already received the new UIViewInfo synchronously in the
                    // POST /UI/Command HTTP response. Broadcasting IsPageChangeInfo=true to all admin sessions
                    // causes BOTH duplicate stacked modals on cached tabs AND cross-client ghost popups.
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger?.Debug($"[Lumina] NotifyPageChangeDelayedPrefix error: {ex.Message}");
            }

            return true;
        }

        private static bool CurrentUiViewInfoChangedPrefix(
            object __instance,
            [HarmonyArgument(0)] object sender,
            [HarmonyArgument(1)] object eventArgs)
        {
            try
            {
                var pageId = _hostPageIdProp?.GetValue(__instance) as string;
                if (!IsLuminaPageId(pageId))
                {
                    return true;
                }

                var targetDeviceId = GenericUiSessionContext.CurrentBroadcastDeviceId;
                if (string.IsNullOrWhiteSpace(targetDeviceId) ||
                    _sessionManager == null ||
                    _uiViewInfoCtor == null ||
                    _eventArgsArgumentProp == null ||
                    _sendToDeviceInterfaceClosedMethod == null ||
                    eventArgs == null)
                {
                    return true;
                }

                var currentView = _hostCurrentUiViewProp?.GetValue(__instance);
                var argView = _eventArgsArgumentProp.GetValue(eventArgs);
                if (argView == null || !ReferenceEquals(sender, currentView) || !ReferenceEquals(sender, argView))
                {
                    return true;
                }

                // Route live in-place updates (IsPageChangeInfo == false) strictly to the owning device so:
                // 1) Client A's live progress never overwrites Client B's view/dialog;
                // 2) Authorized non-admin UserSubtitlePageView sessions also receive live updates.
                var viewInfo = _uiViewInfoCtor.Invoke(new[] { argView });
                if (_sendToDeviceInterfaceClosedMethod.Invoke(
                        _sessionManager,
                        new object[] { targetDeviceId, "UIPageInfoChanged", viewInfo, CancellationToken.None }) is Task sendTask)
                {
                    _ = sendTask.ContinueWith(
                        t => _ = t.Exception,
                        TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
                }

                return false;
            }
            catch (Exception ex)
            {
                _logger?.Debug($"[Lumina] CurrentUiViewInfoChangedPrefix error: {ex.Message}");
                return true;
            }
        }

        // ==================== Patch 2: Per-Client Session Isolation ====================

        private static void ApiServiceGetPrefix(object __instance, [HarmonyArgument(0)] object request, out ClientRequestContext __state)
        {
            __state = CaptureApiRequestContext(__instance, request, _getViewPageIdProp);
        }

        private static void ApiServicePostPrefix(object __instance, [HarmonyArgument(0)] object request, out ClientRequestContext __state)
        {
            __state = CaptureApiRequestContext(__instance, request, _runCmdPageIdProp);
        }

        private static void ApiServiceRequestPostfix(ClientRequestContext __state)
        {
            CurrentApiRequest.Value = __state;
        }

        private static ClientRequestContext CaptureApiRequestContext(object apiService, object requestDto, PropertyInfo pageIdProp)
        {
            var previous = CurrentApiRequest.Value;
            try
            {
                if (!_sessionIsolationReady || apiService == null || requestDto == null || pageIdProp == null)
                {
                    return previous;
                }

                var pageId = pageIdProp.GetValue(requestDto) as string;
                if (!IsLuminaPageId(pageId))
                {
                    return previous;
                }

                var httpReq = _apiServiceRequestProp?.GetValue(apiService) as IRequest;
                var ctx = BuildClientRequestContext(pageId, httpReq, null);
                if (ctx != null)
                {
                    CurrentApiRequest.Value = ctx;
                }
            }
            catch
            {
                // ignore and keep previous context
            }

            return previous;
        }

        private static ClientRequestContext BuildClientRequestContext(string pageId, IRequest httpReq, UserDto fallbackUser)
        {
            string userId = fallbackUser?.Id;
            string deviceId = null;
            string token = null;

            if (httpReq != null)
            {
                try
                {
                    var auth = _authContext?.GetAuthorizationInfo(httpReq);
                    if (auth != null)
                    {
                        if (string.IsNullOrWhiteSpace(userId))
                        {
                            if (auth.User != null && auth.User.InternalId > 0)
                            {
                                userId = auth.User.InternalId.ToString(CultureInfo.InvariantCulture);
                            }
                            else if (auth.UserId > 0)
                            {
                                userId = auth.UserId.ToString(CultureInfo.InvariantCulture);
                            }
                        }

                        if (!string.IsNullOrWhiteSpace(auth.ReportedDeviceId))
                        {
                            deviceId = auth.ReportedDeviceId.Trim();
                        }

                        if (!string.IsNullOrWhiteSpace(auth.Token))
                        {
                            token = auth.Token.Trim();
                        }
                    }
                }
                catch
                {
                    // fallback to headers/query below
                }

                if (string.IsNullOrWhiteSpace(deviceId))
                {
                    deviceId = TryExtractHeaderOrQuery(httpReq, "X-Emby-Device-Id")
                        ?? TryParseAuthParam(httpReq, "DeviceId");
                }

                if (string.IsNullOrWhiteSpace(token))
                {
                    token = TryExtractHeaderOrQuery(httpReq, "X-Emby-Token")
                        ?? TryExtractHeaderOrQuery(httpReq, "api_key")
                        ?? TryParseAuthParam(httpReq, "Token");
                }
            }

            var remoteIpStr = httpReq?.RemoteIp?.ToString();
            var identityPart = !string.IsNullOrWhiteSpace(deviceId)
                ? "dev:" + deviceId
                : (!string.IsNullOrWhiteSpace(token)
                    ? "tok:" + token
                    : (!string.IsNullOrWhiteSpace(remoteIpStr) ? "ip:" + remoteIpStr : null));

            if (string.IsNullOrWhiteSpace(identityPart))
            {
                return null;
            }

            var userPart = string.IsNullOrWhiteSpace(userId) ? "anon" : userId.Trim();
            var clientKey = $"{pageId}|{userPart}|{identityPart}";
            return new ClientRequestContext(pageId, clientKey, deviceId, httpReq);
        }

        private static string TryExtractHeaderOrQuery(IRequest req, string key)
        {
            try
            {
                var q = req.QueryString?[key];
                if (!string.IsNullOrWhiteSpace(q))
                {
                    return q.Trim();
                }

                var h = req.Headers?[key];
                if (!string.IsNullOrWhiteSpace(h))
                {
                    return h.Trim();
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static string TryParseAuthParam(IRequest req, string paramName)
        {
            try
            {
                var header = req.Headers?["X-Emby-Authorization"] ?? req.Headers?["Authorization"];
                if (string.IsNullOrWhiteSpace(header))
                {
                    return null;
                }

                var marker = paramName + "=\"";
                var idx = header.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx < 0)
                {
                    return null;
                }

                var start = idx + marker.Length;
                var end = header.IndexOf('"', start);
                if (end > start)
                {
                    return header.Substring(start, end - start).Trim();
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static bool GetUiPage2Prefix(
            object __instance,
            [HarmonyArgument(0)] string pageId,
            [HarmonyArgument(1)] UserDto userDto,
            ref object __result)
        {
            return TryHandleGetUiPage(__instance, null, pageId, userDto, ref __result);
        }

        private static bool GetUiPage3Prefix(
            object __instance,
            [HarmonyArgument(0)] IRequest request,
            [HarmonyArgument(1)] string pageId,
            [HarmonyArgument(2)] UserDto userDto,
            ref object __result)
        {
            return TryHandleGetUiPage(__instance, request, pageId, userDto, ref __result);
        }

        private static bool TryHandleGetUiPage(
            object pagesManager,
            IRequest request,
            string pageId,
            UserDto userDto,
            ref object result)
        {
            if (!_sessionIsolationReady || _wrapTypedTask == null || !IsLuminaPageId(pageId))
            {
                return true;
            }

            if (_pageControllers == null || !_pageControllers.TryGetValue(pageId, out var controller))
            {
                return true;
            }

            var ctx = CurrentApiRequest.Value;
            if (ctx == null || !string.Equals(ctx.PageId, pageId, StringComparison.OrdinalIgnoreCase))
            {
                ctx = BuildClientRequestContext(pageId, request, userDto);
            }

            if (ctx == null || string.IsNullOrWhiteSpace(ctx.ClientKey))
            {
                return true;
            }

            var effectiveRequest = request ?? ctx.Request;
            result = _wrapTypedTask(() => HandleSessionGetUiPageAsync(pagesManager, controller, effectiveRequest, userDto, ctx));
            return false;
        }

        private static bool RunUiCommandPrefix(
            object __instance,
            [HarmonyArgument(0)] string pageId,
            [HarmonyArgument(1)] string requestItemId,
            [HarmonyArgument(2)] string requestCommandId,
            [HarmonyArgument(3)] string requestData,
            [HarmonyArgument(4)] UserDto authUser,
            ref object __result)
        {
            if (!_sessionIsolationReady || _wrapTypedTask == null || !IsLuminaPageId(pageId))
            {
                return true;
            }

            if (_pageControllers == null || !_pageControllers.TryGetValue(pageId, out var controller))
            {
                return true;
            }

            var ctx = CurrentApiRequest.Value;
            if (ctx == null || !string.Equals(ctx.PageId, pageId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            __result = _wrapTypedTask(() => HandleSessionRunCommandAsync(
                __instance,
                controller,
                requestItemId,
                requestCommandId,
                requestData,
                authUser,
                ctx));
            return false;
        }

        private static async Task<object> HandleSessionGetUiPageAsync(
            object pagesManager,
            IPluginUIPageController controller,
            IRequest request,
            UserDto userDto,
            ClientRequestContext ctx)
        {
            MaybeCleanupIdleSessions();

            var newHost = CreateSessionHost(pagesManager, controller);
            var newEntry = new SessionHostEntry(newHost);

            SessionHostEntry oldEntry = null;
            SessionHosts.AddOrUpdate(
                ctx.ClientKey,
                newEntry,
                (_, existing) =>
                {
                    oldEntry = existing;
                    return newEntry;
                });

            if (oldEntry != null && !ReferenceEquals(oldEntry, newEntry))
            {
                // Wait briefly for any in-flight command on the replaced entry before disposing its views.
                _ = DisposeReplacedEntryAsync(oldEntry);
            }

            await newEntry.Gate.WaitAsync().ConfigureAwait(false);
            try
            {
                newEntry.Touch();
                using (GenericUiSessionContext.PushRequestDevice(ctx.DeviceId))
                {
                    return await InvokeHostGetUiViewAsync(newEntry.Host, request, userDto).ConfigureAwait(false);
                }
            }
            finally
            {
                newEntry.Gate.Release();
            }
        }

        private static async Task<object> HandleSessionRunCommandAsync(
            object pagesManager,
            IPluginUIPageController controller,
            string itemId,
            string commandId,
            string data,
            UserDto authUser,
            ClientRequestContext ctx)
        {
            MaybeCleanupIdleSessions();

            var entry = SessionHosts.GetOrAdd(ctx.ClientKey, _ => new SessionHostEntry(CreateSessionHost(pagesManager, controller)));

            await entry.Gate.WaitAsync().ConfigureAwait(false);
            try
            {
                entry.Touch();
                using (GenericUiSessionContext.PushRequestDevice(ctx.DeviceId))
                {
                    var currentView = _hostCurrentUiViewProp?.GetValue(entry.Host);
                    if (currentView == null)
                    {
                        // Recover gracefully if server restarted or idle session was evicted while client tab stayed open.
                        await InvokeHostGetUiViewAsync(entry.Host, ctx.Request, authUser).ConfigureAwait(false);
                    }

                    return await InvokeHostRunCommandAsync(entry.Host, itemId, commandId, data, authUser).ConfigureAwait(false);
                }
            }
            finally
            {
                entry.Gate.Release();
            }
        }

        private static object CreateSessionHost(object pagesManager, IPluginUIPageController controller)
        {
            var serviceRoot = _pagesManagerServiceRootProp.GetValue(pagesManager);
            var plugin = Plugin.Instance;
            return _pluginPageControllerHostCtor.Invoke(new object[] { serviceRoot, plugin, controller });
        }

        private static async Task<object> InvokeHostGetUiViewAsync(object host, IRequest request, UserDto userDto)
        {
            var args = _hostGetUiViewParamCount == 2
                ? new object[] { request, userDto }
                : new object[] { userDto };
            var task = (Task)_hostGetUiViewMethod.Invoke(host, args);
            await task.ConfigureAwait(false);
            return GetTaskResult(task);
        }

        private static async Task<object> InvokeHostRunCommandAsync(
            object host,
            string itemId,
            string commandId,
            string data,
            UserDto userDto)
        {
            var task = (Task)_hostRunCommandMethod.Invoke(host, new object[] { itemId, commandId, data, userDto });
            await task.ConfigureAwait(false);
            return GetTaskResult(task);
        }

        private static object GetTaskResult(Task task)
        {
            return task.GetType().GetProperty("Result", BindingFlags.Public | BindingFlags.Instance)?.GetValue(task);
        }

        private static object WrapTypedTask<TViewInfo>(Func<Task<object>> work)
        {
            return ExecuteTypedAsync<TViewInfo>(work);
        }

        private static async Task<TViewInfo> ExecuteTypedAsync<TViewInfo>(Func<Task<object>> work)
        {
            var result = await work().ConfigureAwait(false);
            return (TViewInfo)result;
        }

        private static async Task DisposeReplacedEntryAsync(SessionHostEntry oldEntry)
        {
            if (oldEntry == null)
            {
                return;
            }

            var acquired = false;
            try
            {
                acquired = await oldEntry.Gate.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }
            catch
            {
                // already disposed
            }
            finally
            {
                if (acquired)
                {
                    try
                    {
                        oldEntry.Gate.Release();
                    }
                    catch
                    {
                        // ignore
                    }
                }

                oldEntry.Dispose();
            }
        }

        private static void DisposeHostAndViews(object host)
        {
            if (host == null)
            {
                return;
            }

            try
            {
                var visited = new HashSet<object>();
                var current = _hostCurrentUiViewProp?.GetValue(host);
                while (current != null && visited.Add(current))
                {
                    var next = _uiViewOriginalViewProp != null && _uiViewOriginalViewProp.DeclaringType.IsInstanceOfType(current)
                        ? _uiViewOriginalViewProp.GetValue(current)
                        : null;

                    try
                    {
                        if (_uiViewCancelMethod != null && _uiViewCancelMethod.Invoke(current, null) is Task cancelTask)
                        {
                            _ = cancelTask.ContinueWith(
                                t => _ = t.Exception,
                                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
                        }
                    }
                    catch
                    {
                        // ignore cancel failure
                    }

                    try
                    {
                        var pluginView = _uiViewPluginViewProp?.GetValue(current);
                        if (pluginView is IDisposable disposableView)
                        {
                            disposableView.Dispose();
                        }
                    }
                    catch
                    {
                        // ignore dispose failure
                    }

                    current = next;
                }
            }
            catch
            {
                // ignore
            }

            try
            {
                if (host is IDisposable disposableHost)
                {
                    disposableHost.Dispose();
                }
            }
            catch
            {
                // ignore
            }
        }

        private static void MaybeCleanupIdleSessions()
        {
            var nowTicks = DateTime.UtcNow.Ticks;
            var lastTicks = Volatile.Read(ref _lastCleanupUtcTicks);
            if (SessionHosts.Count <= MaxSessionHosts && nowTicks - lastTicks < CleanupInterval.Ticks)
            {
                return;
            }

            if (!Monitor.TryEnter(CleanupLock))
            {
                return;
            }

            try
            {
                Volatile.Write(ref _lastCleanupUtcTicks, nowTicks);
                var cutoffTicks = nowTicks - SessionIdleTtl.Ticks;

                foreach (var kv in SessionHosts.ToArray())
                {
                    if (kv.Value.LastAccessUtcTicks < cutoffTicks &&
                        SessionHosts.TryRemove(kv.Key, out var evicted))
                    {
                        _ = DisposeReplacedEntryAsync(evicted);
                    }
                }

                if (SessionHosts.Count > MaxSessionHosts)
                {
                    var excess = SessionHosts
                        .ToArray()
                        .OrderBy(kv => kv.Value.LastAccessUtcTicks)
                        .Take(SessionHosts.Count - MaxSessionHosts);
                    foreach (var kv in excess)
                    {
                        if (SessionHosts.TryRemove(kv.Key, out var evicted))
                        {
                            _ = DisposeReplacedEntryAsync(evicted);
                        }
                    }
                }
            }
            finally
            {
                Monitor.Exit(CleanupLock);
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            _sessionIsolationReady = false;

            try
            {
                _harmony?.UnpatchAll(HarmonyId);
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina] Failed to unpatch GenericUiSessionPatcher: {ex.Message}");
            }

            foreach (var kv in SessionHosts.ToArray())
            {
                if (SessionHosts.TryRemove(kv.Key, out var entry))
                {
                    entry.Dispose();
                }
            }
        }
    }
}
