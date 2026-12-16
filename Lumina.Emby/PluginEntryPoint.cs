using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Net;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Api;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.IntroSkip;
using Lumina.Emby.Search;
using Lumina.Emby.Subtitle;
using Lumina.Emby.UI;
using Lumina.Emby.Web;

namespace Lumina.Emby
{
    public sealed class PluginEntryPoint : IServerEntryPoint
    {
        private readonly IApplicationPaths _appPaths;
        private readonly IServerApplicationHost _appHost;
        private readonly IServerConfigurationManager _serverConfigManager;
        private readonly ILibraryManager _libraryManager;
        private readonly IUserManager _userManager;
        private readonly IItemRepository _itemRepository;
        private readonly IProviderManager _providerManager;
        private readonly IMediaSourceManager _mediaSourceManager;
        private readonly IHttpResultFactory _httpResultFactory;
        private readonly ISessionManager _sessionManager;
        private readonly IAuthorizationContext _authorizationContext;
        private readonly IFfmpegManager _ffmpegManager;
        private readonly IMediaEncoder _mediaEncoder;
        private readonly ILogger _logger;

        private ProcessingLogRepository _logRepo;
        private SeriesGlossaryRepository _glossaryRepo;
        private SearchIndexRepository _searchRepo;
        private SearchIndexService _searchService;
        private SearchHarmonyPatcher _searchPatcher;
        private IntroCacheRepository _introCacheRepo;
        private IntroDetectionEngine _introEngine;
        private IntroTakeoverPatcher _introTakeoverPatcher;
        private SubtitleTranslationService _subtitleService;
        private SubtitleNamePatcher _subtitleNamePatcher;
        private WebClientInjectionPatcher _webInjectionPatcher;
        private GenericUiSessionPatcher _genericUiSessionPatcher;
        private PluginUpdateService _updateService;
        private CancellationTokenSource _startupCts;

        public PluginEntryPoint(
            IApplicationPaths appPaths,
            IServerApplicationHost appHost,
            IServerConfigurationManager serverConfigManager,
            ILibraryManager libraryManager,
            IUserManager userManager,
            IItemRepository itemRepository,
            IProviderManager providerManager,
            IMediaSourceManager mediaSourceManager,
            IHttpResultFactory httpResultFactory,
            ISessionManager sessionManager,
            IAuthorizationContext authorizationContext,
            IFfmpegManager ffmpegManager,
            IMediaEncoder mediaEncoder,
            ILogManager logManager)
        {
            _appPaths = appPaths;
            _appHost = appHost;
            _serverConfigManager = serverConfigManager;
            _libraryManager = libraryManager;
            _userManager = userManager;
            _itemRepository = itemRepository;
            _providerManager = providerManager;
            _mediaSourceManager = mediaSourceManager;
            _httpResultFactory = httpResultFactory;
            _sessionManager = sessionManager;
            _authorizationContext = authorizationContext;
            _ffmpegManager = ffmpegManager;
            _mediaEncoder = mediaEncoder;
            _logger = logManager.GetLogger("Lumina");
        }

        public void Run()
        {
            try
            {
                var plugin = Plugin.Instance;
                var dataFolder = !string.IsNullOrWhiteSpace(plugin?.DataFolderPath)
                    ? plugin.DataFolderPath
                    : Path.Combine(_appPaths.PluginConfigurationsPath, "Lumina");

                MigrateLegacyDataFolderIfNeeded(dataFolder, _appPaths?.PluginConfigurationsPath, _logger);
                Directory.CreateDirectory(dataFolder);

                var assemblyDllPath = !string.IsNullOrWhiteSpace(plugin?.AssemblyFilePath)
                    ? plugin.AssemblyFilePath
                    : (!string.IsNullOrWhiteSpace(_appPaths?.PluginsPath)
                        ? Path.Combine(_appPaths.PluginsPath, "Lumina.Emby.dll")
                        : typeof(Plugin).Assembly.Location);
                PluginUpdateService.CleanupStaleUpdateFiles(assemblyDllPath, _logger);

                var configStore = new Lumina.Emby.Configuration.ConfigurationStore(dataFolder, _logger);
                _logRepo = new ProcessingLogRepository(dataFolder, _logger);
                _glossaryRepo = new SeriesGlossaryRepository(dataFolder, _logger);
                _updateService = new PluginUpdateService(configStore, _appPaths, _appHost, _logRepo, _logger);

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
                    ffmpegPath,
                    _glossaryRepo);
                _subtitleNamePatcher = new SubtitleNamePatcher(_mediaSourceManager, _logger);
                _webInjectionPatcher = new WebClientInjectionPatcher(_httpResultFactory, _logger);
                _genericUiSessionPatcher = new GenericUiSessionPatcher(_sessionManager, _authorizationContext, _logger);

                if (plugin != null)
                {
                    plugin.ConfigStore = configStore;
                    plugin.LogRepository = _logRepo;
                    plugin.GlossaryRepository = _glossaryRepo;
                    plugin.SearchIndexService = _searchService;
                    plugin.IntroDetectionEngine = _introEngine;
                    plugin.SubtitleTranslationService = _subtitleService;
                    plugin.LibraryManager = _libraryManager;
                    plugin.UserManager = _userManager;
                    plugin.ItemRepository = _itemRepository;
                    plugin.ServerConfigurationManager = _serverConfigManager;
                    plugin.ApplicationHost = _appHost;
                    plugin.UpdateService = _updateService;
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
                _introEngine.MarkersUpdated += (_, _) =>
                {
                    LuminaEmbyApiService.InvalidateDashboardCache();
                    LuminaEmbyApiService.WarmDashboardCacheInBackground();
                };
                _subtitleService.SubtitleCompleted += (_, _) =>
                {
                    LuminaEmbyApiService.InvalidateDashboardCache();
                    LuminaEmbyApiService.WarmDashboardCacheInBackground();
                };

                _startupCts = new CancellationTokenSource();
                var startupToken = _startupCts.Token;

                _searchService.EnsureInitialIndexInBackground();
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(3000, startupToken).ConfigureAwait(false);
                        if (!startupToken.IsCancellationRequested)
                        {
                            LuminaEmbyApiService.WarmDashboardCacheInBackground();
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        // shutting down
                    }
                });

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(15), startupToken).ConfigureAwait(false);
                        if (!startupToken.IsCancellationRequested && configStore.Current.EnableAutoUpdateCheck)
                        {
                            await _updateService.CheckForUpdatesAsync(manual: false, cancellationToken: startupToken).ConfigureAwait(false);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        // shutting down
                    }
                    catch (Exception ex)
                    {
                        _logger.ErrorException("[Lumina] Startup update check failed.", ex);
                    }
                });

                _logger.Info($"[Lumina] Plugin initialized successfully. DataFolder={dataFolder}, Ffmpeg={ffmpegPath}");
            }
            catch (Exception ex)
            {
                _logger.ErrorException("[Lumina.Emby] Failed to initialize PluginEntryPoint.", ex);
            }
        }

        public static bool MigrateLegacyDataFolderIfNeeded(
            string targetDataFolder,
            string pluginConfigurationsPath = null,
            ILogger logger = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(targetDataFolder))
                {
                    return false;
                }

                var targetFull = Path.GetFullPath(targetDataFolder)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                CleanupStaleMigrationTempFiles(targetFull, logger);

                var targetConfigPath = Path.Combine(targetFull, "config.json");
                if (File.Exists(targetConfigPath))
                {
                    return false;
                }

                var comparison = OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal;

                var candidates = new List<string>(2);
                var parentDir = Path.GetDirectoryName(targetFull);
                if (!string.IsNullOrWhiteSpace(parentDir))
                {
                    candidates.Add(Path.Combine(parentDir, "Lumina.Emby"));
                }

                if (!string.IsNullOrWhiteSpace(pluginConfigurationsPath))
                {
                    candidates.Add(Path.Combine(pluginConfigurationsPath, "Lumina.Emby"));
                }

                string legacyFull = null;
                foreach (var candidate in candidates)
                {
                    if (string.IsNullOrWhiteSpace(candidate) || !Directory.Exists(candidate))
                    {
                        continue;
                    }

                    var full = Path.GetFullPath(candidate)
                        .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (string.Equals(full, targetFull, comparison))
                    {
                        continue;
                    }

                    if (targetFull.StartsWith(full + Path.DirectorySeparatorChar, comparison) ||
                        full.StartsWith(targetFull + Path.DirectorySeparatorChar, comparison))
                    {
                        continue;
                    }

                    legacyFull = full;
                    break;
                }

                if (string.IsNullOrEmpty(legacyFull))
                {
                    return false;
                }

                Directory.CreateDirectory(targetFull);
                var targetPrefix = targetFull + Path.DirectorySeparatorChar;
                var enumOptions = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint
                };

                var nonConfigFiles = new List<(string Source, string Dest)>();
                (string Source, string Dest)? rootConfigFile = null;

                foreach (var sourceFile in Directory.EnumerateFiles(legacyFull, "*", enumOptions))
                {
                    if (sourceFile.EndsWith(".migrate.tmp", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (IsSymlinkOrReparsePoint(sourceFile))
                    {
                        logger?.Warn($"[Lumina] Skipping symlinked legacy data file '{sourceFile}'.");
                        continue;
                    }

                    var relativePath = Path.GetRelativePath(legacyFull, sourceFile);
                    if (string.IsNullOrWhiteSpace(relativePath) ||
                        relativePath == "." ||
                        Path.IsPathRooted(relativePath))
                    {
                        continue;
                    }

                    var destFile = Path.GetFullPath(Path.Combine(targetFull, relativePath));
                    if (!destFile.StartsWith(targetPrefix, comparison))
                    {
                        logger?.Warn($"[Lumina] Skipping legacy data file resolving outside target folder: '{sourceFile}' -> '{destFile}'.");
                        continue;
                    }

                    if (string.Equals(relativePath, "config.json", StringComparison.OrdinalIgnoreCase))
                    {
                        rootConfigFile = (sourceFile, destFile);
                    }
                    else
                    {
                        nonConfigFiles.Add((sourceFile, destFile));
                    }
                }

                var copiedCount = 0;

                // Copy all non-config files first (SQLite DBs, WAL/SHM, caches), then copy config.json last
                // so an interrupted migration never leaves config.json present while skipping remaining data files.
                foreach (var (sourceFile, destFile) in nonConfigFiles)
                {
                    if (CopyLegacyFileAtomically(sourceFile, destFile, logger))
                    {
                        copiedCount++;
                    }
                }

                if (rootConfigFile.HasValue &&
                    CopyLegacyFileAtomically(rootConfigFile.Value.Source, rootConfigFile.Value.Dest, logger))
                {
                    copiedCount++;
                }

                if (copiedCount > 0)
                {
                    logger?.Info($"[Lumina] Migrated {copiedCount} legacy data file(s) from '{legacyFull}' to '{targetFull}' (legacy folder preserved).");
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                logger?.ErrorException("[Lumina] Failed during legacy data folder migration.", ex);
                return false;
            }
        }

        private static bool CopyLegacyFileAtomically(string sourceFile, string destFile, ILogger logger)
        {
            if (File.Exists(destFile))
            {
                return false;
            }

            var tempFile = destFile + ".migrate.tmp";
            try
            {
                var destDir = Path.GetDirectoryName(destFile);
                if (!string.IsNullOrWhiteSpace(destDir))
                {
                    Directory.CreateDirectory(destDir);
                }

                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }

                File.Copy(sourceFile, tempFile, overwrite: true);
                File.Move(tempFile, destFile, overwrite: false);
                return true;
            }
            catch (Exception ex)
            {
                try
                {
                    if (File.Exists(tempFile))
                    {
                        File.Delete(tempFile);
                    }
                }
                catch
                {
                    // ignore cleanup failure
                }

                logger?.Warn($"[Lumina] Failed to migrate legacy data file '{sourceFile}' to '{destFile}': {ex.Message}");
                return false;
            }
        }

        private static bool IsSymlinkOrReparsePoint(string path)
        {
            try
            {
                var info = new FileInfo(path);
                if (info.LinkTarget != null)
                {
                    return true;
                }

                return (info.Attributes & FileAttributes.ReparsePoint) != 0;
            }
            catch
            {
                return true;
            }
        }

        private static void CleanupStaleMigrationTempFiles(string targetFull, ILogger logger)
        {
            if (string.IsNullOrWhiteSpace(targetFull) || !Directory.Exists(targetFull))
            {
                return;
            }

            try
            {
                var cleanupOptions = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint
                };

                foreach (var tmpFile in Directory.EnumerateFiles(targetFull, "*.migrate.tmp", cleanupOptions))
                {
                    try
                    {
                        if (IsSymlinkOrReparsePoint(tmpFile))
                        {
                            continue;
                        }

                        File.Delete(tmpFile);
                    }
                    catch (Exception ex)
                    {
                        logger?.Warn($"[Lumina] Unable to delete stale migration temp file '{tmpFile}': {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.Warn($"[Lumina] Failed while cleaning up stale migration temp files: {ex.Message}");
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
            try
            {
                _startupCts?.Cancel();
            }
            catch
            {
                // ignore
            }

            _startupCts?.Dispose();
            _updateService?.Dispose();
            _genericUiSessionPatcher?.Dispose();
            _webInjectionPatcher?.Dispose();
            _subtitleNamePatcher?.Dispose();
            _subtitleService?.Dispose();
            _introTakeoverPatcher?.Dispose();
            _introEngine?.Dispose();
            _introCacheRepo?.Dispose();
            _searchPatcher?.Dispose();
            _searchService?.Dispose();
            _searchRepo?.Dispose();
            _glossaryRepo?.Dispose();
            _logRepo?.Dispose();
        }
    }
}
