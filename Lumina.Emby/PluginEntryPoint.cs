using System;
using System.IO;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Net;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Api;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.IntroSkip;
using Lumina.Emby.Search;
using Lumina.Emby.Subtitle;
using Lumina.Emby.Web;

namespace Lumina.Emby
{
    public sealed class PluginEntryPoint : IServerEntryPoint
    {
        private readonly IApplicationPaths _appPaths;
        private readonly IServerConfigurationManager _serverConfigManager;
        private readonly ILibraryManager _libraryManager;
        private readonly IUserManager _userManager;
        private readonly IItemRepository _itemRepository;
        private readonly IProviderManager _providerManager;
        private readonly IMediaSourceManager _mediaSourceManager;
        private readonly IHttpResultFactory _httpResultFactory;
        private readonly IFfmpegManager _ffmpegManager;
        private readonly IMediaEncoder _mediaEncoder;
        private readonly ILogger _logger;

        private ProcessingLogRepository _logRepo;
        private SearchIndexRepository _searchRepo;
        private SearchIndexService _searchService;
        private SearchHarmonyPatcher _searchPatcher;
        private IntroCacheRepository _introCacheRepo;
        private IntroDetectionEngine _introEngine;
        private IntroTakeoverPatcher _introTakeoverPatcher;
        private SubtitleTranslationService _subtitleService;
        private SubtitleNamePatcher _subtitleNamePatcher;
        private WebClientInjectionPatcher _webInjectionPatcher;

        public PluginEntryPoint(
            IApplicationPaths appPaths,
            IServerConfigurationManager serverConfigManager,
            ILibraryManager libraryManager,
            IUserManager userManager,
            IItemRepository itemRepository,
            IProviderManager providerManager,
            IMediaSourceManager mediaSourceManager,
            IHttpResultFactory httpResultFactory,
            IFfmpegManager ffmpegManager,
            IMediaEncoder mediaEncoder,
            ILogManager logManager)
        {
            _appPaths = appPaths;
            _serverConfigManager = serverConfigManager;
            _libraryManager = libraryManager;
            _userManager = userManager;
            _itemRepository = itemRepository;
            _providerManager = providerManager;
            _mediaSourceManager = mediaSourceManager;
            _httpResultFactory = httpResultFactory;
            _ffmpegManager = ffmpegManager;
            _mediaEncoder = mediaEncoder;
            _logger = logManager.GetLogger("Lumina.Emby");
        }

        public void Run()
        {
            try
            {
                var plugin = Plugin.Instance;
                var dataFolder = !string.IsNullOrWhiteSpace(plugin?.DataFolderPath)
                    ? plugin.DataFolderPath
                    : Path.Combine(_appPaths.PluginConfigurationsPath, "Lumina.Emby");

                Directory.CreateDirectory(dataFolder);

                var configStore = new Lumina.Emby.Configuration.ConfigurationStore(dataFolder, _logger);
                _logRepo = new ProcessingLogRepository(dataFolder, _logger);

                _searchRepo = new SearchIndexRepository(dataFolder, _logger);
                _searchService = new SearchIndexService(_libraryManager, _providerManager, configStore, _searchRepo, _logger, _logRepo);
                _searchPatcher = new SearchHarmonyPatcher(_itemRepository, configStore, _searchRepo, _logger);

                var ffmpegPath = ResolveFfmpegPath();
                _introCacheRepo = new IntroCacheRepository(dataFolder, _logger);
                _introEngine = new IntroDetectionEngine(_libraryManager, _itemRepository, ffmpegPath, configStore, _introCacheRepo, _logger, _logRepo);
                _introTakeoverPatcher = new IntroTakeoverPatcher(configStore, _introEngine, _logger);

                _subtitleService = new SubtitleTranslationService(
                    _libraryManager,
                    _providerManager,
                    _mediaSourceManager,
                    configStore,
                    _logRepo,
                    dataFolder,
                    _logger,
                    ffmpegPath);
                _subtitleNamePatcher = new SubtitleNamePatcher(_mediaSourceManager, _logger);
                _webInjectionPatcher = new WebClientInjectionPatcher(_httpResultFactory, _logger);

                if (plugin != null)
                {
                    plugin.ConfigStore = configStore;
                    plugin.LogRepository = _logRepo;
                    plugin.SearchIndexService = _searchService;
                    plugin.IntroDetectionEngine = _introEngine;
                    plugin.SubtitleTranslationService = _subtitleService;
                    plugin.LibraryManager = _libraryManager;
                    plugin.UserManager = _userManager;
                    plugin.ItemRepository = _itemRepository;
                    plugin.ServerConfigurationManager = _serverConfigManager;
                    plugin.Logger = _logger;
                }

                _introEngine.ProgressTracker.ProgressUpdated += (_, snap) =>
                {
                    if (!snap.IsRunning && snap.State == DetectionState.Completed)
                    {
                        LuminaEmbyApiService.InvalidateDashboardCache();
                        LuminaEmbyApiService.WarmDashboardCacheInBackground();
                    }
                };
                _subtitleService.SubtitleCompleted += (_, _) =>
                {
                    LuminaEmbyApiService.InvalidateDashboardCache();
                    LuminaEmbyApiService.WarmDashboardCacheInBackground();
                };

                _searchService.EnsureInitialIndexInBackground();
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    await System.Threading.Tasks.Task.Delay(3000).ConfigureAwait(false);
                    LuminaEmbyApiService.WarmDashboardCacheInBackground();
                });
                _logger.Info($"[Lumina.Emby] Plugin initialized successfully. DataFolder={dataFolder}, Ffmpeg={ffmpegPath}");
            }
            catch (Exception ex)
            {
                _logger.ErrorException("[Lumina.Emby] Failed to initialize PluginEntryPoint.", ex);
            }
        }

        private string ResolveFfmpegPath()
        {
            try
            {
                var p = _ffmpegManager?.FfmpegConfiguration?.EncoderPath;
                if (!string.IsNullOrWhiteSpace(p))
                {
                    return p;
                }
            }
            catch
            {
                // fallback below
            }

            try
            {
#pragma warning disable CS0618
                var p = _mediaEncoder?.EncoderPath;
#pragma warning restore CS0618
                if (!string.IsNullOrWhiteSpace(p))
                {
                    return p;
                }
            }
            catch
            {
                // fallback below
            }

            return File.Exists("/bin/ffmpeg") ? "/bin/ffmpeg" : "ffmpeg";
        }

        public void Dispose()
        {
            _webInjectionPatcher?.Dispose();
            _subtitleNamePatcher?.Dispose();
            _subtitleService?.Dispose();
            _introTakeoverPatcher?.Dispose();
            _introEngine?.Dispose();
            _introCacheRepo?.Dispose();
            _searchPatcher?.Dispose();
            _searchService?.Dispose();
            _searchRepo?.Dispose();
            _logRepo?.Dispose();
        }
    }
}
