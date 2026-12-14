using System;
using System.IO;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Logging;
using StrmAssistant.Configuration;
using StrmAssistant.IntroSkip;
using StrmAssistant.Search;

namespace StrmAssistant
{
    public sealed class PluginEntryPoint : IServerEntryPoint
    {
        private readonly IApplicationPaths _appPaths;
        private readonly ILibraryManager _libraryManager;
        private readonly IItemRepository _itemRepository;
        private readonly IProviderManager _providerManager;
        private readonly IFfmpegManager _ffmpegManager;
        private readonly IMediaEncoder _mediaEncoder;
        private readonly ILogger _logger;

        private SearchIndexRepository _searchRepo;
        private SearchIndexService _searchService;
        private SearchHarmonyPatcher _searchPatcher;
        private IntroCacheRepository _introCacheRepo;
        private IntroDetectionEngine _introEngine;
        private IntroTakeoverPatcher _introTakeoverPatcher;

        public PluginEntryPoint(
            IApplicationPaths appPaths,
            ILibraryManager libraryManager,
            IItemRepository itemRepository,
            IProviderManager providerManager,
            IFfmpegManager ffmpegManager,
            IMediaEncoder mediaEncoder,
            ILogManager logManager)
        {
            _appPaths = appPaths;
            _libraryManager = libraryManager;
            _itemRepository = itemRepository;
            _providerManager = providerManager;
            _ffmpegManager = ffmpegManager;
            _mediaEncoder = mediaEncoder;
            _logger = logManager.GetLogger("StrmAssistant");
        }

        public void Run()
        {
            try
            {
                var plugin = Plugin.Instance;
                var dataFolder = !string.IsNullOrWhiteSpace(plugin?.DataFolderPath)
                    ? plugin.DataFolderPath
                    : Path.Combine(_appPaths.PluginConfigurationsPath, "StrmAssistant");

                Directory.CreateDirectory(dataFolder);

                var configStore = new StrmAssistant.Configuration.ConfigurationStore(dataFolder, _logger);

                _searchRepo = new SearchIndexRepository(dataFolder, _logger);
                _searchService = new SearchIndexService(_libraryManager, _providerManager, configStore, _searchRepo, _logger);
                _searchPatcher = new SearchHarmonyPatcher(_itemRepository, configStore, _searchRepo, _logger);

                var ffmpegPath = ResolveFfmpegPath();
                _introCacheRepo = new IntroCacheRepository(dataFolder, _logger);
                _introEngine = new IntroDetectionEngine(_libraryManager, _itemRepository, ffmpegPath, configStore, _introCacheRepo, _logger);
                _introTakeoverPatcher = new IntroTakeoverPatcher(configStore, _introEngine, _logger);

                if (plugin != null)
                {
                    plugin.ConfigStore = configStore;
                    plugin.SearchIndexService = _searchService;
                    plugin.IntroDetectionEngine = _introEngine;
                    plugin.LibraryManager = _libraryManager;
                    plugin.ItemRepository = _itemRepository;
                    plugin.Logger = _logger;
                }

                _searchService.EnsureInitialIndexInBackground();
                _logger.Info($"[StrmAssistant] Plugin initialized successfully. DataFolder={dataFolder}, Ffmpeg={ffmpegPath}");
            }
            catch (Exception ex)
            {
                _logger.ErrorException("[StrmAssistant] Failed to initialize PluginEntryPoint.", ex);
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
            _introTakeoverPatcher?.Dispose();
            _introEngine?.Dispose();
            _introCacheRepo?.Dispose();
            _searchPatcher?.Dispose();
            _searchService?.Dispose();
            _searchRepo?.Dispose();
        }
    }
}
