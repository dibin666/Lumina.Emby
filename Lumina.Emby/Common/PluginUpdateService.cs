using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Model.Logging;
using Lumina.Emby.Configuration;
using ConfigurationStore = Lumina.Emby.Configuration.ConfigurationStore;

namespace Lumina.Emby.Common
{
    public enum PluginUpdateState
    {
        Idle = 0,
        Checking = 1,
        UpToDate = 2,
        UpdateAvailable = 3,
        Downloading = 4,
        Installing = 5,
        PendingRestart = 6,
        Failed = 7
    }

    public readonly struct ParsedReleaseVersion : IComparable<ParsedReleaseVersion>, IEquatable<ParsedReleaseVersion>
    {
        public Version NumericVersion { get; }
        public string PreRelease { get; }
        public bool IsPreRelease => !string.IsNullOrEmpty(PreRelease);

        public string NormalizedString
        {
            get
            {
                if (NumericVersion == null)
                {
                    return string.Empty;
                }

                var core = NumericVersion.Revision > 0
                    ? $"{NumericVersion.Major}.{NumericVersion.Minor}.{NumericVersion.Build}.{NumericVersion.Revision}"
                    : $"{NumericVersion.Major}.{NumericVersion.Minor}.{NumericVersion.Build}";

                return IsPreRelease ? $"{core}-{PreRelease}" : core;
            }
        }

        public ParsedReleaseVersion(Version numericVersion, string preRelease = "")
        {
            if (numericVersion == null)
            {
                throw new ArgumentNullException(nameof(numericVersion));
            }

            NumericVersion = new Version(
                Math.Max(0, numericVersion.Major),
                Math.Max(0, numericVersion.Minor),
                Math.Max(0, numericVersion.Build),
                Math.Max(0, numericVersion.Revision));
            PreRelease = (preRelease ?? string.Empty).Trim();
        }

        public static ParsedReleaseVersion FromVersion(Version version)
        {
            return new ParsedReleaseVersion(version ?? new Version(0, 0, 0, 0));
        }

        public int CompareTo(ParsedReleaseVersion other)
        {
            var left = NumericVersion ?? new Version(0, 0, 0, 0);
            var right = other.NumericVersion ?? new Version(0, 0, 0, 0);

            var cmp = left.Major.CompareTo(right.Major);
            if (cmp != 0) return cmp;

            cmp = left.Minor.CompareTo(right.Minor);
            if (cmp != 0) return cmp;

            cmp = left.Build.CompareTo(right.Build);
            if (cmp != 0) return cmp;

            cmp = left.Revision.CompareTo(right.Revision);
            if (cmp != 0) return cmp;

            if (!IsPreRelease && !other.IsPreRelease)
            {
                return 0;
            }

            // Pre-release sorts lower than the same numeric stable version.
            if (!IsPreRelease)
            {
                return 1;
            }

            if (!other.IsPreRelease)
            {
                return -1;
            }

            var leftIds = PreRelease.Split('.', StringSplitOptions.RemoveEmptyEntries);
            var rightIds = other.PreRelease.Split('.', StringSplitOptions.RemoveEmptyEntries);
            var minLen = Math.Min(leftIds.Length, rightIds.Length);

            for (var i = 0; i < minLen; i++)
            {
                var lIsNum = int.TryParse(leftIds[i], NumberStyles.None, CultureInfo.InvariantCulture, out var lNum);
                var rIsNum = int.TryParse(rightIds[i], NumberStyles.None, CultureInfo.InvariantCulture, out var rNum);

                if (lIsNum && rIsNum)
                {
                    cmp = lNum.CompareTo(rNum);
                    if (cmp != 0) return cmp;
                }
                else if (lIsNum != rIsNum)
                {
                    return lIsNum ? -1 : 1;
                }
                else
                {
                    cmp = string.Compare(leftIds[i], rightIds[i], StringComparison.OrdinalIgnoreCase);
                    if (cmp != 0) return cmp;
                }
            }

            return leftIds.Length.CompareTo(rightIds.Length);
        }

        public bool Equals(ParsedReleaseVersion other) => CompareTo(other) == 0;

        public override bool Equals(object obj) => obj is ParsedReleaseVersion other && Equals(other);

        public override int GetHashCode()
        {
            return HashCode.Combine(
                NumericVersion?.Major ?? 0,
                NumericVersion?.Minor ?? 0,
                NumericVersion?.Build ?? 0,
                NumericVersion?.Revision ?? 0,
                (PreRelease ?? string.Empty).ToLowerInvariant());
        }

        public override string ToString() => NormalizedString;
    }

    public sealed class PluginUpdateSnapshot
    {
        public PluginUpdateState State { get; set; } = PluginUpdateState.Idle;
        public string CurrentVersion { get; set; } = string.Empty;
        public string LatestVersion { get; set; } = string.Empty;
        public string LatestTagName { get; set; } = string.Empty;
        public string ReleaseName { get; set; } = string.Empty;
        public string ReleaseNotes { get; set; } = string.Empty;
        public string ReleaseUrl { get; set; } = string.Empty;
        public DateTimeOffset? PublishedAt { get; set; }
        public string AssetName { get; set; } = string.Empty;
        public string AssetDownloadUrl { get; set; } = string.Empty;
        public long AssetSizeBytes { get; set; }
        public string AssetSha256 { get; set; } = string.Empty;
        public bool HasUpdate { get; set; }
        public bool IsBusy { get; set; }
        public int DownloadPercent { get; set; }
        public DateTimeOffset? CheckedAt { get; set; }
        public string InstalledVersion { get; set; } = string.Empty;
        public bool PendingRestart { get; set; }
        public bool CanRestartServer { get; set; }
        public string StatusMessage { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;

        public PluginUpdateSnapshot Clone()
        {
            return new PluginUpdateSnapshot
            {
                State = State,
                CurrentVersion = CurrentVersion,
                LatestVersion = LatestVersion,
                LatestTagName = LatestTagName,
                ReleaseName = ReleaseName,
                ReleaseNotes = ReleaseNotes,
                ReleaseUrl = ReleaseUrl,
                PublishedAt = PublishedAt,
                AssetName = AssetName,
                AssetDownloadUrl = AssetDownloadUrl,
                AssetSizeBytes = AssetSizeBytes,
                AssetSha256 = AssetSha256,
                HasUpdate = HasUpdate,
                IsBusy = IsBusy,
                DownloadPercent = DownloadPercent,
                CheckedAt = CheckedAt,
                InstalledVersion = InstalledVersion,
                PendingRestart = PendingRestart,
                CanRestartServer = CanRestartServer,
                StatusMessage = StatusMessage,
                ErrorMessage = ErrorMessage
            };
        }
    }

    public sealed class PluginUpdateService : IDisposable
    {
        public const string GitHubOwner = "dibin666";
        public const string GitHubRepo = "Lumina.Emby";
        public const string RepoHtmlUrl = "https://github.com/dibin666/Lumina.Emby";
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/dibin666/Lumina.Emby/releases/latest";
        public const long MinValidDllSizeBytes = 32 * 1024;

        private static readonly TimeSpan MetadataRequestTimeout = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan DownloadRequestTimeout = TimeSpan.FromSeconds(180);

        private readonly ConfigurationStore _configStore;
        private readonly IApplicationPaths _appPaths;
        private readonly IServerApplicationHost _appHost;
        private readonly ProcessingLogRepository _logRepo;
        private readonly ILogger _logger;
        private readonly Func<string> _targetDllPathResolver;
        private readonly Func<Version> _currentVersionResolver;
        private readonly HttpClient _httpClient;
        private readonly SemaphoreSlim _operationLock = new(1, 1);
        private readonly object _stateLock = new();
        private readonly CancellationTokenSource _disposeCts = new();

        private PluginUpdateSnapshot _snapshot;
        private Task<PluginUpdateSnapshot> _activeCheckTask;
        private Task<PluginUpdateSnapshot> _activeInstallTask;
        private volatile bool _disposed;

        public event EventHandler<PluginUpdateSnapshot> StatusChanged;

        public PluginUpdateService(
            ConfigurationStore configStore,
            IApplicationPaths appPaths,
            IServerApplicationHost appHost,
            ProcessingLogRepository logRepo,
            ILogger logger,
            Func<string> targetDllPathResolver = null,
            Func<Version> currentVersionResolver = null,
            HttpMessageHandler httpHandler = null)
        {
            _configStore = configStore;
            _appPaths = appPaths;
            _appHost = appHost;
            _logRepo = logRepo;
            _logger = logger;
            _targetDllPathResolver = targetDllPathResolver;
            _currentVersionResolver = currentVersionResolver;

            _httpClient = httpHandler != null
                ? new HttpClient(httpHandler, disposeHandler: false)
                : new HttpClient(CreateDefaultHandler(), disposeHandler: true);
            _httpClient.Timeout = Timeout.InfiniteTimeSpan;

            _snapshot = new PluginUpdateSnapshot
            {
                State = PluginUpdateState.Idle,
                CurrentVersion = FormatVersion(GetCurrentVersion()),
                ReleaseUrl = RepoHtmlUrl,
                CanRestartServer = GetCanRestartServer(),
                StatusMessage = string.Empty
            };
        }

        private static HttpClientHandler CreateDefaultHandler()
        {
            return new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                AllowAutoRedirect = true
            };
        }

        public PluginUpdateSnapshot GetSnapshot()
        {
            lock (_stateLock)
            {
                _snapshot.CurrentVersion = FormatVersion(GetCurrentVersion());
                _snapshot.CanRestartServer = GetCanRestartServer();
                return _snapshot.Clone();
            }
        }

        public Task<PluginUpdateSnapshot> CheckForUpdatesAsync(
            bool manual = false,
            bool? allowAutoInstall = null,
            CancellationToken cancellationToken = default)
        {
            if (_disposed)
            {
                return Task.FromResult(GetSnapshot());
            }

            TaskCompletionSource<PluginUpdateSnapshot> ownerTcs = null;
            Task<PluginUpdateSnapshot> taskToAwait;
            lock (_stateLock)
            {
                if (_disposed)
                {
                    return Task.FromResult(CloneSnapshotLocked());
                }

                if (_activeInstallTask != null && !_activeInstallTask.IsCompleted)
                {
                    return Task.FromResult(CloneSnapshotLocked());
                }

                if (_activeCheckTask != null && !_activeCheckTask.IsCompleted)
                {
                    taskToAwait = _activeCheckTask;
                }
                else
                {
                    ownerTcs = new TaskCompletionSource<PluginUpdateSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _activeCheckTask = ownerTcs.Task;
                    taskToAwait = ownerTcs.Task;
                }
            }

            if (ownerTcs != null)
            {
                _ = ExecuteActiveCheckAsync(ownerTcs, manual, allowAutoInstall, cancellationToken);
            }

            return AwaitWithCancellationAsync(taskToAwait, cancellationToken);
        }

        public Task<PluginUpdateSnapshot> InstallLatestUpdateAsync(CancellationToken cancellationToken = default)
        {
            if (_disposed)
            {
                return Task.FromResult(GetSnapshot());
            }

            TaskCompletionSource<PluginUpdateSnapshot> ownerTcs = null;
            Task<PluginUpdateSnapshot> taskToAwait;
            lock (_stateLock)
            {
                if (_disposed)
                {
                    return Task.FromResult(CloneSnapshotLocked());
                }

                if (_activeInstallTask != null && !_activeInstallTask.IsCompleted)
                {
                    taskToAwait = _activeInstallTask;
                }
                else
                {
                    ownerTcs = new TaskCompletionSource<PluginUpdateSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _activeInstallTask = ownerTcs.Task;
                    taskToAwait = ownerTcs.Task;
                }
            }

            if (ownerTcs != null)
            {
                _ = ExecuteActiveInstallAsync(ownerTcs, cancellationToken);
            }

            return AwaitWithCancellationAsync(taskToAwait, cancellationToken);
        }

        private async Task ExecuteActiveCheckAsync(
            TaskCompletionSource<PluginUpdateSnapshot> ownerTcs,
            bool manual,
            bool? allowAutoInstall,
            CancellationToken cancellationToken)
        {
            try
            {
                var result = await RunCheckWithLockAsync(manual, allowAutoInstall, cancellationToken).ConfigureAwait(false);
                ClearActiveCheckTask(ownerTcs.Task);
                ownerTcs.TrySetResult(result);
            }
            catch (OperationCanceledException oce)
            {
                ClearActiveCheckTask(ownerTcs.Task);
                ownerTcs.TrySetCanceled(oce.CancellationToken);
            }
            catch (Exception ex)
            {
                ClearActiveCheckTask(ownerTcs.Task);
                ownerTcs.TrySetException(ex);
            }
        }

        private async Task ExecuteActiveInstallAsync(
            TaskCompletionSource<PluginUpdateSnapshot> ownerTcs,
            CancellationToken cancellationToken)
        {
            try
            {
                var result = await RunInstallWithLockAsync(cancellationToken).ConfigureAwait(false);
                ClearActiveInstallTask(ownerTcs.Task);
                ownerTcs.TrySetResult(result);
            }
            catch (OperationCanceledException oce)
            {
                ClearActiveInstallTask(ownerTcs.Task);
                ownerTcs.TrySetCanceled(oce.CancellationToken);
            }
            catch (Exception ex)
            {
                ClearActiveInstallTask(ownerTcs.Task);
                ownerTcs.TrySetException(ex);
            }
        }

        private void ClearActiveCheckTask(Task<PluginUpdateSnapshot> expectedTask)
        {
            lock (_stateLock)
            {
                if (ReferenceEquals(_activeCheckTask, expectedTask))
                {
                    _activeCheckTask = null;
                }
            }
        }

        private void ClearActiveInstallTask(Task<PluginUpdateSnapshot> expectedTask)
        {
            lock (_stateLock)
            {
                if (ReferenceEquals(_activeInstallTask, expectedTask))
                {
                    _activeInstallTask = null;
                }
            }
        }

        public bool RequestServerRestart()
        {
            try
            {
                if (_appHost == null || !_appHost.CanSelfRestart)
                {
                    return false;
                }

                _logger?.Info("[Lumina] Requesting Emby server restart to apply pending plugin update.");
                _appHost.Restart();
                return true;
            }
            catch (Exception ex)
            {
                _logger?.ErrorException("[Lumina] Failed to request Emby server restart.", ex);
                return false;
            }
        }

        public void StartBackgroundCheck(bool manual = false)
        {
            if (_disposed)
            {
                return;
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    var disposeToken = GetDisposeTokenSafe();
                    if (disposeToken.IsCancellationRequested)
                    {
                        return;
                    }

                    await CheckForUpdatesAsync(manual: manual, cancellationToken: disposeToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // shutting down
                }
                catch (Exception ex)
                {
                    _logger?.ErrorException("[Lumina] Background update check failed.", ex);
                }
            });
        }

        public void StartBackgroundInstall()
        {
            if (_disposed)
            {
                return;
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    var disposeToken = GetDisposeTokenSafe();
                    if (disposeToken.IsCancellationRequested)
                    {
                        return;
                    }

                    await InstallLatestUpdateAsync(disposeToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // shutting down
                }
                catch (Exception ex)
                {
                    _logger?.ErrorException("[Lumina] Background update install failed.", ex);
                }
            });
        }

        public static bool TryParseReleaseVersion(string tagOrVersion, out ParsedReleaseVersion parsed)
        {
            parsed = default;
            if (string.IsNullOrWhiteSpace(tagOrVersion))
            {
                return false;
            }

            var raw = tagOrVersion.Trim();
            if (raw.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                raw = raw.Substring(1).Trim();
            }

            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            // Strip optional SemVer build metadata (+...)
            var plusIdx = raw.IndexOf('+');
            if (plusIdx >= 0)
            {
                raw = raw.Substring(0, plusIdx);
            }

            string numericPart;
            string preRelease = string.Empty;
            var dashIdx = raw.IndexOf('-');
            if (dashIdx >= 0)
            {
                numericPart = raw.Substring(0, dashIdx);
                preRelease = raw.Substring(dashIdx + 1).Trim();
                if (string.IsNullOrEmpty(preRelease))
                {
                    return false;
                }
            }
            else
            {
                numericPart = raw;
            }

            if (string.IsNullOrEmpty(numericPart))
            {
                return false;
            }

            var segments = numericPart.Split('.');
            if (segments.Length < 1 || segments.Length > 4)
            {
                return false;
            }

            var nums = new int[4];
            for (var i = 0; i < segments.Length; i++)
            {
                var seg = segments[i];
                if (string.IsNullOrEmpty(seg) || seg.Any(c => !char.IsAsciiDigit(c)))
                {
                    return false;
                }

                if (!int.TryParse(seg, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value < 0)
                {
                    return false;
                }

                nums[i] = value;
            }

            parsed = new ParsedReleaseVersion(new Version(nums[0], nums[1], nums[2], nums[3]), preRelease);
            return true;
        }

        public static string FormatVersion(Version version)
        {
            if (version == null)
            {
                return "0.0.0";
            }

            var major = Math.Max(0, version.Major);
            var minor = Math.Max(0, version.Minor);
            var build = Math.Max(0, version.Build);
            var revision = Math.Max(0, version.Revision);

            return revision > 0
                ? $"{major}.{minor}.{build}.{revision}"
                : $"{major}.{minor}.{build}";
        }

        public static void CleanupStaleUpdateFiles(string targetDllPath, ILogger logger = null)
        {
            if (string.IsNullOrWhiteSpace(targetDllPath))
            {
                return;
            }

            try
            {
                var directory = Path.GetDirectoryName(targetDllPath);
                var fileName = Path.GetFileName(targetDllPath);
                if (string.IsNullOrWhiteSpace(directory) ||
                    string.IsNullOrWhiteSpace(fileName) ||
                    !Directory.Exists(directory))
                {
                    return;
                }

                var candidates = new HashSet<string>(
                    OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
                {
                    targetDllPath + ".old",
                    targetDllPath + ".download.tmp"
                };

                foreach (var pattern in new[] { fileName + ".*.old", fileName + ".*.download.tmp" })
                {
                    foreach (var match in Directory.EnumerateFiles(directory, pattern, SearchOption.TopDirectoryOnly))
                    {
                        candidates.Add(match);
                    }
                }

                foreach (var stalePath in candidates)
                {
                    if (!File.Exists(stalePath))
                    {
                        continue;
                    }

                    try
                    {
                        File.Delete(stalePath);
                        logger?.Info($"[Lumina] Cleaned up stale updater file: {stalePath}");
                    }
                    catch (Exception ex)
                    {
                        logger?.Warn($"[Lumina] Unable to delete stale updater file '{stalePath}': {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.Warn($"[Lumina] Failed while scanning for stale updater files: {ex.Message}");
            }
        }

        private async Task<PluginUpdateSnapshot> RunCheckWithLockAsync(
            bool manual,
            bool? allowAutoInstall,
            CancellationToken cancellationToken)
        {
            using var linkedCts = CreateOperationCts(cancellationToken);
            var token = linkedCts.Token;

            var lockAcquired = false;
            try
            {
                await _operationLock.WaitAsync(token).ConfigureAwait(false);
                lockAcquired = true;

                var snap = await CheckCoreAsync(token).ConfigureAwait(false);

                var cfg = _configStore?.Current ?? new PluginConfiguration();
                var autoInstallEnabled = allowAutoInstall ?? cfg.AutoInstallUpdates;
                if (!manual &&
                    autoInstallEnabled &&
                    snap.HasUpdate &&
                    !snap.PendingRestart &&
                    !string.IsNullOrWhiteSpace(snap.AssetDownloadUrl))
                {
                    snap = await InstallCoreAsync(token).ConfigureAwait(false);
                }

                return snap;
            }
            finally
            {
                if (lockAcquired)
                {
                    ReleaseOperationLockSafely();
                }
            }
        }

        private async Task<PluginUpdateSnapshot> RunInstallWithLockAsync(CancellationToken cancellationToken)
        {
            using var linkedCts = CreateOperationCts(cancellationToken);
            var token = linkedCts.Token;

            var lockAcquired = false;
            try
            {
                await _operationLock.WaitAsync(token).ConfigureAwait(false);
                lockAcquired = true;

                var current = GetSnapshot();
                if (!current.CheckedAt.HasValue ||
                    string.IsNullOrWhiteSpace(current.LatestVersion) ||
                    (!current.HasUpdate && !current.PendingRestart))
                {
                    current = await CheckCoreAsync(token).ConfigureAwait(false);
                    if (current.State == PluginUpdateState.Failed)
                    {
                        return current;
                    }
                }

                return await InstallCoreAsync(token).ConfigureAwait(false);
            }
            finally
            {
                if (lockAcquired)
                {
                    ReleaseOperationLockSafely();
                }
            }
        }

        private async Task<PluginUpdateSnapshot> CheckCoreAsync(CancellationToken cancellationToken)
        {
            var currentVersionObj = GetCurrentVersion();
            var currentParsed = ParsedReleaseVersion.FromVersion(currentVersionObj);
            var currentVersionText = currentParsed.NormalizedString;

            var previousState = PluginUpdateState.Idle;
            UpdateSnapshot(s =>
            {
                previousState = s.State;
                s.State = PluginUpdateState.Checking;
                s.CurrentVersion = currentVersionText;
                s.IsBusy = true;
                s.ErrorMessage = string.Empty;
                s.CanRestartServer = GetCanRestartServer();
                s.StatusMessage = "正在检查 GitHub Releases 更新...";
            });

            try
            {
                var cfg = _configStore?.Current ?? new PluginConfiguration();
                var proxyPrefix = PluginConfiguration.NormalizeGitHubProxyUrl(cfg.GitHubProxyUrl);
                var release = await FetchLatestReleaseAsync(currentVersionText, proxyPrefix, cancellationToken).ConfigureAwait(false);

                if (string.IsNullOrWhiteSpace(release.TagName) ||
                    !TryParseReleaseVersion(release.TagName, out var latestParsed))
                {
                    throw new InvalidDataException($"无法解析 GitHub Release 版本号：{release.TagName ?? "(empty)"}");
                }

                var isNewerThanRunning = latestParsed.CompareTo(currentParsed) > 0;
                var now = DateTimeOffset.UtcNow;

                var updated = UpdateSnapshot(s =>
                {
                    s.CurrentVersion = currentVersionText;
                    s.LatestVersion = latestParsed.NormalizedString;
                    s.LatestTagName = release.TagName;
                    s.ReleaseName = string.IsNullOrWhiteSpace(release.Name) ? release.TagName : release.Name;
                    s.ReleaseNotes = release.Body ?? string.Empty;
                    s.ReleaseUrl = string.IsNullOrWhiteSpace(release.HtmlUrl) ? RepoHtmlUrl : release.HtmlUrl;
                    s.PublishedAt = release.PublishedAt;
                    s.AssetName = release.AssetName ?? string.Empty;
                    s.AssetDownloadUrl = release.AssetDownloadUrl ?? string.Empty;
                    s.AssetSizeBytes = release.AssetSizeBytes;
                    s.AssetSha256 = release.AssetSha256 ?? string.Empty;
                    s.CheckedAt = now;
                    s.IsBusy = false;
                    s.DownloadPercent = s.PendingRestart ? 100 : 0;
                    s.ErrorMessage = string.Empty;
                    s.CanRestartServer = GetCanRestartServer();

                    var alreadyInstalledLatest =
                        s.PendingRestart &&
                        TryParseReleaseVersion(s.InstalledVersion, out var installedParsed) &&
                        latestParsed.CompareTo(installedParsed) <= 0;

                    if (alreadyInstalledLatest)
                    {
                        s.HasUpdate = false;
                        s.State = PluginUpdateState.PendingRestart;
                        s.StatusMessage = $"已安装 v{s.InstalledVersion}，重启 Emby 后生效";
                    }
                    else if (isNewerThanRunning)
                    {
                        s.HasUpdate = true;
                        s.State = PluginUpdateState.UpdateAvailable;
                        s.StatusMessage = $"发现新版本 v{latestParsed.NormalizedString}（当前 v{currentVersionText}）";
                    }
                    else
                    {
                        s.HasUpdate = false;
                        s.State = s.PendingRestart ? PluginUpdateState.PendingRestart : PluginUpdateState.UpToDate;
                        s.StatusMessage = s.PendingRestart
                            ? $"已安装 v{s.InstalledVersion}，重启 Emby 后生效"
                            : $"当前已是最新版本（v{currentVersionText}）";
                    }
                });

                _logger?.Info($"[Lumina] Update check finished: current=v{updated.CurrentVersion}, latest=v{updated.LatestVersion}, hasUpdate={updated.HasUpdate}, asset={updated.AssetName}");
                return updated;
            }
            catch (OperationCanceledException)
            {
                UpdateSnapshot(s =>
                {
                    s.IsBusy = false;
                    s.State = RestoreNonBusyState(s, previousState);
                    s.StatusMessage = s.PendingRestart
                        ? $"已安装 v{s.InstalledVersion}，重启 Emby 后生效"
                        : "已取消检查更新";
                });
                throw;
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina] Plugin update check failed: {ex.Message}");
                return UpdateSnapshot(s =>
                {
                    s.CurrentVersion = currentVersionText;
                    s.State = PluginUpdateState.Failed;
                    s.IsBusy = false;
                    s.CheckedAt = DateTimeOffset.UtcNow;
                    s.CanRestartServer = GetCanRestartServer();
                    s.ErrorMessage = ex.Message;
                    s.StatusMessage = $"检查更新失败：{ex.Message}";
                });
            }
        }

        private async Task<PluginUpdateSnapshot> InstallCoreAsync(CancellationToken cancellationToken)
        {
            var sw = Stopwatch.StartNew();
            var snap = GetSnapshot();

            if (snap.PendingRestart && !snap.HasUpdate)
            {
                return UpdateSnapshot(s =>
                {
                    s.State = PluginUpdateState.PendingRestart;
                    s.IsBusy = false;
                    s.ErrorMessage = string.Empty;
                    s.StatusMessage = $"已安装 v{s.InstalledVersion}，重启 Emby 后生效";
                });
            }

            if (!snap.HasUpdate)
            {
                return UpdateSnapshot(s =>
                {
                    s.State = s.PendingRestart ? PluginUpdateState.PendingRestart : PluginUpdateState.UpToDate;
                    s.IsBusy = false;
                    s.ErrorMessage = string.Empty;
                    s.StatusMessage = $"当前已是最新版本（v{s.CurrentVersion}），无需更新";
                });
            }

            if (string.IsNullOrWhiteSpace(snap.AssetDownloadUrl))
            {
                var err = $"版本 v{snap.LatestVersion} 未包含可用的插件 .dll 安装包";
                _logRepo?.AddLog(LogCategory.System, LogResult.Failed, "插件更新", err, libraryName: "Update", durationMs: sw.ElapsedMilliseconds);
                return UpdateSnapshot(s =>
                {
                    s.State = PluginUpdateState.Failed;
                    s.IsBusy = false;
                    s.ErrorMessage = err;
                    s.StatusMessage = $"安装更新失败：{err}";
                });
            }

            var targetDllPath = ResolveTargetDllPath();
            if (string.IsNullOrWhiteSpace(targetDllPath))
            {
                const string err = "无法定位当前插件 DLL 文件路径";
                _logRepo?.AddLog(LogCategory.System, LogResult.Failed, "插件更新", err, libraryName: "Update", durationMs: sw.ElapsedMilliseconds);
                return UpdateSnapshot(s =>
                {
                    s.State = PluginUpdateState.Failed;
                    s.IsBusy = false;
                    s.ErrorMessage = err;
                    s.StatusMessage = $"安装更新失败：{err}";
                });
            }

            var targetDir = Path.GetDirectoryName(targetDllPath);
            if (!string.IsNullOrWhiteSpace(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            var tempPath = targetDllPath + ".download.tmp";
            var backupPath = targetDllPath + ".bak";
            var previousState = snap.State;

            try
            {
                UpdateSnapshot(s =>
                {
                    s.State = PluginUpdateState.Downloading;
                    s.IsBusy = true;
                    s.DownloadPercent = 0;
                    s.ErrorMessage = string.Empty;
                    s.StatusMessage = $"正在下载 v{snap.LatestVersion}...";
                });

                var cfg = _configStore?.Current ?? new PluginConfiguration();
                var proxyPrefix = PluginConfiguration.NormalizeGitHubProxyUrl(cfg.GitHubProxyUrl);

                await DownloadAndValidateDllAsync(
                    snap.AssetDownloadUrl,
                    snap.AssetSizeBytes,
                    snap.AssetSha256,
                    snap.CurrentVersion,
                    snap.LatestVersion,
                    proxyPrefix,
                    tempPath,
                    cancellationToken).ConfigureAwait(false);

                UpdateSnapshot(s =>
                {
                    s.State = PluginUpdateState.Installing;
                    s.IsBusy = true;
                    s.DownloadPercent = 100;
                    s.StatusMessage = $"正在替换插件文件（v{snap.LatestVersion}）...";
                });

                ReplaceTargetDllSafely(tempPath, targetDllPath, backupPath);

                sw.Stop();
                NotifyPendingRestartSafely();

                var completed = UpdateSnapshot(s =>
                {
                    s.State = PluginUpdateState.PendingRestart;
                    s.InstalledVersion = snap.LatestVersion;
                    s.PendingRestart = true;
                    s.HasUpdate = false;
                    s.IsBusy = false;
                    s.DownloadPercent = 100;
                    s.CanRestartServer = GetCanRestartServer();
                    s.ErrorMessage = string.Empty;
                    s.StatusMessage = $"已安装 v{snap.LatestVersion}，重启 Emby 后生效";
                });

                _logger?.Info($"[Lumina] Successfully installed plugin update v{snap.LatestVersion} to '{targetDllPath}' in {sw.ElapsedMilliseconds}ms. Pending Emby restart.");
                _logRepo?.AddLog(
                    LogCategory.System,
                    LogResult.Success,
                    "插件更新",
                    $"已下载并安装 Lumina v{snap.LatestVersion}（当前运行 v{snap.CurrentVersion}），重启 Emby 后生效。",
                    libraryName: "Update",
                    durationMs: sw.ElapsedMilliseconds);

                return completed;
            }
            catch (OperationCanceledException)
            {
                TryDeleteFileQuietly(tempPath);
                UpdateSnapshot(s =>
                {
                    s.IsBusy = false;
                    s.DownloadPercent = 0;
                    s.State = RestoreNonBusyState(s, previousState);
                    s.StatusMessage = "已取消更新下载";
                });
                throw;
            }
            catch (Exception ex)
            {
                sw.Stop();
                TryDeleteFileQuietly(tempPath);
                _logger?.ErrorException($"[Lumina] Failed to install plugin update v{snap.LatestVersion}.", ex);
                _logRepo?.AddLog(
                    LogCategory.System,
                    LogResult.Failed,
                    "插件更新",
                    $"安装 Lumina v{snap.LatestVersion} 失败：{ex.Message}",
                    libraryName: "Update",
                    durationMs: sw.ElapsedMilliseconds);

                return UpdateSnapshot(s =>
                {
                    s.State = PluginUpdateState.Failed;
                    s.IsBusy = false;
                    s.DownloadPercent = 0;
                    s.CanRestartServer = GetCanRestartServer();
                    s.ErrorMessage = ex.Message;
                    s.StatusMessage = $"安装更新失败：{ex.Message}";
                });
            }
        }

        private async Task<GitHubReleaseMetadata> FetchLatestReleaseAsync(
            string currentVersion,
            string proxyPrefix,
            CancellationToken cancellationToken)
        {
            var candidates = BuildCandidateUrls(LatestReleaseApiUrl, proxyPrefix);
            Exception lastException = null;

            for (var i = 0; i < candidates.Count; i++)
            {
                var url = candidates[i];
                var isProxyAttempt = i == 0 && candidates.Count > 1;

                try
                {
                    using var reqCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    reqCts.CancelAfter(MetadataRequestTimeout);

                    using var request = new HttpRequestMessage(HttpMethod.Get, url);
                    request.Headers.TryAddWithoutValidation("User-Agent", $"Lumina-Emby/{currentVersion}");
                    request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
                    request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");

                    using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, reqCts.Token).ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        var statusCode = (int)response.StatusCode;
                        if (statusCode == 404)
                        {
                            throw new HttpRequestException("GitHub 仓库暂无已发布的 Release（HTTP 404）。");
                        }

                        if (statusCode == 403 || statusCode == 429)
                        {
                            throw new HttpRequestException($"GitHub API 访问受限（HTTP {statusCode}），可配置 GitHub 加速代理或稍后重试。");
                        }

                        throw new HttpRequestException($"请求 GitHub Release 接口失败（HTTP {statusCode} {response.ReasonPhrase}）。");
                    }

                    var json = await response.Content.ReadAsStringAsync(reqCts.Token).ConfigureAwait(false);
                    var parsed = ParseReleaseJson(json);
                    if (string.IsNullOrWhiteSpace(parsed.TagName))
                    {
                        throw new InvalidDataException("GitHub Release 响应缺少 tag_name 字段。");
                    }

                    return parsed;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    if (isProxyAttempt)
                    {
                        _logger?.Warn($"[Lumina] Proxy update check failed ({url}), falling back to direct GitHub API: {ex.Message}");
                        continue;
                    }
                }
            }

            throw lastException ?? new InvalidOperationException("检查更新失败：未能获取 Release 信息。");
        }

        private async Task DownloadAndValidateDllAsync(
            string assetDownloadUrl,
            long expectedSizeBytes,
            string expectedSha256,
            string currentVersion,
            string latestVersion,
            string proxyPrefix,
            string tempPath,
            CancellationToken cancellationToken)
        {
            var candidates = BuildCandidateUrls(assetDownloadUrl, proxyPrefix);
            Exception lastException = null;

            for (var i = 0; i < candidates.Count; i++)
            {
                var url = candidates[i];
                var isProxyAttempt = i == 0 && candidates.Count > 1;
                TryDeleteFileQuietly(tempPath);

                try
                {
                    using var reqCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    reqCts.CancelAfter(DownloadRequestTimeout);

                    using var request = new HttpRequestMessage(HttpMethod.Get, url);
                    request.Headers.TryAddWithoutValidation("User-Agent", $"Lumina-Emby/{currentVersion}");
                    request.Headers.TryAddWithoutValidation("Accept", "application/octet-stream");

                    using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, reqCts.Token).ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException($"下载更新包失败（HTTP {(int)response.StatusCode} {response.ReasonPhrase}）。");
                    }

                    var totalBytes = response.Content.Headers.ContentLength ?? (expectedSizeBytes > 0 ? expectedSizeBytes : 0L);
                    long downloadedBytes = 0;
                    var headerBytes = new byte[2];
                    var headerCount = 0;
                    var lastReportedPercent = -1;
                    var progressSw = Stopwatch.StartNew();

                    using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    using (var remoteStream = await response.Content.ReadAsStreamAsync(reqCts.Token).ConfigureAwait(false))
                    using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                    {
                        var buffer = new byte[81920];
                        int read;
                        while ((read = await remoteStream.ReadAsync(buffer, 0, buffer.Length, reqCts.Token).ConfigureAwait(false)) > 0)
                        {
                            if (headerCount < 2)
                            {
                                var take = Math.Min(2 - headerCount, read);
                                Array.Copy(buffer, 0, headerBytes, headerCount, take);
                                headerCount += take;
                            }

                            hasher.AppendData(buffer, 0, read);
                            await fileStream.WriteAsync(buffer, 0, read, reqCts.Token).ConfigureAwait(false);
                            downloadedBytes += read;

                            if (totalBytes > 0)
                            {
                                var pct = (int)Math.Clamp(downloadedBytes * 100L / totalBytes, 0, 100);
                                if (pct != lastReportedPercent && (pct - lastReportedPercent >= 5 || pct == 100 || progressSw.ElapsedMilliseconds >= 250))
                                {
                                    lastReportedPercent = pct;
                                    progressSw.Restart();
                                    UpdateSnapshot(s =>
                                    {
                                        s.DownloadPercent = pct;
                                        s.StatusMessage = $"正在下载 v{latestVersion} ({pct}%)...";
                                    });
                                }
                            }
                        }

                        await fileStream.FlushAsync(reqCts.Token).ConfigureAwait(false);
                    }

                    if (downloadedBytes < MinValidDllSizeBytes)
                    {
                        throw new InvalidDataException($"下载的文件大小异常（{downloadedBytes} 字节，小于 32 KB）。");
                    }

                    if (headerCount < 2 || headerBytes[0] != 0x4D || headerBytes[1] != 0x5A)
                    {
                        throw new InvalidDataException("下载的文件不是有效的 PE/DLL 程序集（缺少 MZ 文件头）。");
                    }

                    if (expectedSizeBytes > 0 && downloadedBytes != expectedSizeBytes)
                    {
                        throw new InvalidDataException($"下载的文件大小与发布信息不匹配（已下载 {downloadedBytes} 字节，期望 {expectedSizeBytes} 字节）。");
                    }

                    var actualSha256 = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
                    if (!string.IsNullOrWhiteSpace(expectedSha256) &&
                        !string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException($"下载文件 SHA-256 校验不匹配（期望 {expectedSha256}，实际 {actualSha256}）。");
                    }

                    UpdateSnapshot(s =>
                    {
                        s.DownloadPercent = 100;
                        s.StatusMessage = $"已下载 v{latestVersion}，校验通过";
                    });

                    return;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    TryDeleteFileQuietly(tempPath);
                    throw;
                }
                catch (Exception ex)
                {
                    TryDeleteFileQuietly(tempPath);
                    lastException = ex;
                    if (isProxyAttempt)
                    {
                        _logger?.Warn($"[Lumina] Proxy DLL download failed ({url}), falling back to direct download: {ex.Message}");
                        UpdateSnapshot(s =>
                        {
                            s.DownloadPercent = 0;
                            s.StatusMessage = $"代理下载失败，正切换直连下载 v{latestVersion}...";
                        });
                        continue;
                    }
                }
            }

            throw lastException ?? new InvalidOperationException("下载插件更新包失败。");
        }

        private void ReplaceTargetDllSafely(string tempPath, string targetDllPath, string backupPath)
        {
            var hadOriginal = File.Exists(targetDllPath);
            if (hadOriginal)
            {
                File.Copy(targetDllPath, backupPath, overwrite: true);
            }

            try
            {
                File.Move(tempPath, targetDllPath, overwrite: true);
                return;
            }
            catch (Exception ex) when (hadOriginal && (ex is IOException || ex is UnauthorizedAccessException))
            {
                _logger?.Info($"[Lumina] Direct overwrite of '{targetDllPath}' blocked ({ex.GetType().Name}); attempting rename-aside replacement.");
            }

            // Windows-safe replacement: move locked live DLL aside to .old, then move new DLL into place.
            var oldPath = targetDllPath + ".old";
            if (File.Exists(oldPath))
            {
                try
                {
                    File.Delete(oldPath);
                }
                catch
                {
                    oldPath = $"{targetDllPath}.{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}.old";
                }
            }

            File.Move(targetDllPath, oldPath);
            try
            {
                File.Move(tempPath, targetDllPath);
            }
            catch
            {
                try
                {
                    if (!File.Exists(targetDllPath) && File.Exists(oldPath))
                    {
                        File.Move(oldPath, targetDllPath);
                    }
                }
                catch (Exception rollbackEx)
                {
                    _logger?.ErrorException("[Lumina] Failed to roll back plugin DLL after replacement error.", rollbackEx);
                }

                throw;
            }
        }

        private static GitHubReleaseMetadata ParseReleaseJson(string json)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("GitHub Release API 返回的 JSON 格式无效。");
            }

            var meta = new GitHubReleaseMetadata
            {
                TagName = ReadJsonString(root, "tag_name"),
                Name = ReadJsonString(root, "name"),
                Body = ReadJsonString(root, "body"),
                HtmlUrl = ReadJsonString(root, "html_url")
            };

            var publishedRaw = ReadJsonString(root, "published_at");
            if (!string.IsNullOrWhiteSpace(publishedRaw) &&
                DateTimeOffset.TryParse(publishedRaw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var publishedAt))
            {
                meta.PublishedAt = publishedAt;
            }

            if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                var assets = new List<GitHubReleaseAsset>();
                foreach (var item in assetsEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var name = ReadJsonString(item, "name");
                    var downloadUrl = ReadJsonString(item, "browser_download_url");
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(downloadUrl))
                    {
                        continue;
                    }

                    long size = 0;
                    if (item.TryGetProperty("size", out var sizeEl) && sizeEl.ValueKind == JsonValueKind.Number)
                    {
                        sizeEl.TryGetInt64(out size);
                    }

                    var sha256 = ParseSha256Digest(ReadJsonString(item, "digest"));
                    assets.Add(new GitHubReleaseAsset
                    {
                        Name = name,
                        DownloadUrl = downloadUrl,
                        SizeBytes = Math.Max(0, size),
                        Sha256 = sha256
                    });
                }

                var selected = SelectDllAsset(assets);
                if (selected != null)
                {
                    meta.AssetName = selected.Name;
                    meta.AssetDownloadUrl = selected.DownloadUrl;
                    meta.AssetSizeBytes = selected.SizeBytes;
                    meta.AssetSha256 = selected.Sha256;
                }
            }

            return meta;
        }

        private static GitHubReleaseAsset SelectDllAsset(List<GitHubReleaseAsset> assets)
        {
            if (assets == null || assets.Count == 0)
            {
                return null;
            }

            var exactEmby = assets.FirstOrDefault(a => string.Equals(a.Name, "Lumina.Emby.dll", StringComparison.OrdinalIgnoreCase));
            if (exactEmby != null)
            {
                return exactEmby;
            }

            var exactLumina = assets.FirstOrDefault(a => string.Equals(a.Name, "Lumina.dll", StringComparison.OrdinalIgnoreCase));
            if (exactLumina != null)
            {
                return exactLumina;
            }

            var dllAssets = assets.Where(a => a.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToList();
            return dllAssets.Count == 1 ? dllAssets[0] : null;
        }

        private static string ParseSha256Digest(string rawDigest)
        {
            if (string.IsNullOrWhiteSpace(rawDigest))
            {
                return string.Empty;
            }

            var trimmed = rawDigest.Trim();
            if (trimmed.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring("sha256:".Length).Trim();
            }

            if (trimmed.Length != 64)
            {
                return string.Empty;
            }

            for (var i = 0; i < trimmed.Length; i++)
            {
                var c = trimmed[i];
                var isHex = (c >= '0' && c <= '9') ||
                            (c >= 'a' && c <= 'f') ||
                            (c >= 'A' && c <= 'F');
                if (!isHex)
                {
                    return string.Empty;
                }
            }

            return trimmed.ToLowerInvariant();
        }

        private static List<string> BuildCandidateUrls(string targetUrl, string normalizedProxyPrefix)
        {
            var urls = new List<string>(2);
            if (!string.IsNullOrWhiteSpace(normalizedProxyPrefix))
            {
                var proxied = normalizedProxyPrefix.Contains("{url}", StringComparison.OrdinalIgnoreCase)
                    ? normalizedProxyPrefix.Replace("{url}", Uri.EscapeDataString(targetUrl), StringComparison.OrdinalIgnoreCase)
                    : normalizedProxyPrefix + targetUrl;
                urls.Add(proxied);
            }

            urls.Add(targetUrl);
            return urls;
        }

        private static string ReadJsonString(JsonElement obj, string propertyName)
        {
            if (obj.TryGetProperty(propertyName, out var el) && el.ValueKind == JsonValueKind.String)
            {
                return el.GetString() ?? string.Empty;
            }

            return string.Empty;
        }

        private Version GetCurrentVersion()
        {
            try
            {
                var resolved = _currentVersionResolver?.Invoke();
                if (resolved != null)
                {
                    return resolved;
                }
            }
            catch
            {
                // fallback below
            }

            return Plugin.Instance?.Version
                   ?? typeof(Plugin).Assembly.GetName().Version
                   ?? new Version(1, 0, 0, 0);
        }

        private string ResolveTargetDllPath()
        {
            try
            {
                var custom = _targetDllPathResolver?.Invoke();
                if (!string.IsNullOrWhiteSpace(custom))
                {
                    return custom;
                }
            }
            catch
            {
                // fallback below
            }

            if (!string.IsNullOrWhiteSpace(Plugin.Instance?.AssemblyFilePath))
            {
                return Plugin.Instance.AssemblyFilePath;
            }

            var assemblyLocation = typeof(Plugin).Assembly.Location;
            if (!string.IsNullOrWhiteSpace(assemblyLocation))
            {
                return assemblyLocation;
            }

            if (!string.IsNullOrWhiteSpace(_appPaths?.PluginsPath))
            {
                return Path.Combine(_appPaths.PluginsPath, "Lumina.Emby.dll");
            }

            return string.Empty;
        }

        private bool GetCanRestartServer()
        {
            try
            {
                return _appHost?.CanSelfRestart == true;
            }
            catch
            {
                return false;
            }
        }

        private void NotifyPendingRestartSafely()
        {
            try
            {
                _appHost?.NotifyPendingRestart();
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina] NotifyPendingRestart failed: {ex.Message}");
            }
        }

        private static PluginUpdateState RestoreNonBusyState(PluginUpdateSnapshot snapshot, PluginUpdateState previousState)
        {
            if (snapshot.PendingRestart)
            {
                return PluginUpdateState.PendingRestart;
            }

            if (snapshot.HasUpdate)
            {
                return PluginUpdateState.UpdateAvailable;
            }

            if (snapshot.CheckedAt.HasValue)
            {
                return PluginUpdateState.UpToDate;
            }

            return previousState == PluginUpdateState.Checking ||
                   previousState == PluginUpdateState.Downloading ||
                   previousState == PluginUpdateState.Installing
                ? PluginUpdateState.Idle
                : previousState;
        }

        private PluginUpdateSnapshot CloneSnapshotLocked()
        {
            _snapshot.CurrentVersion = FormatVersion(GetCurrentVersion());
            _snapshot.CanRestartServer = GetCanRestartServer();
            return _snapshot.Clone();
        }

        private PluginUpdateSnapshot UpdateSnapshot(Action<PluginUpdateSnapshot> mutate)
        {
            PluginUpdateSnapshot copy;
            lock (_stateLock)
            {
                mutate(_snapshot);
                copy = _snapshot.Clone();
            }

            RaiseStatusChanged(copy);
            return copy;
        }

        private void RaiseStatusChanged(PluginUpdateSnapshot snapshot)
        {
            var handlers = StatusChanged;
            if (handlers == null)
            {
                return;
            }

            foreach (EventHandler<PluginUpdateSnapshot> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(this, snapshot.Clone());
                }
                catch
                {
                    // isolate UI listener exceptions
                }
            }
        }

        private static async Task<PluginUpdateSnapshot> AwaitWithCancellationAsync(
            Task<PluginUpdateSnapshot> task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                return await task.ConfigureAwait(false);
            }

            return await task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        private static void TryDeleteFileQuietly(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // ignore cleanup errors
            }
        }

        private void ReleaseOperationLockSafely()
        {
            try
            {
                _operationLock.Release();
            }
            catch (ObjectDisposedException)
            {
                // shutting down
            }
        }

        private CancellationToken GetDisposeTokenSafe()
        {
            lock (_stateLock)
            {
                if (_disposed)
                {
                    return new CancellationToken(canceled: true);
                }

                try
                {
                    return _disposeCts.Token;
                }
                catch (ObjectDisposedException)
                {
                    return new CancellationToken(canceled: true);
                }
            }
        }

        private CancellationTokenSource CreateOperationCts(CancellationToken cancellationToken)
        {
            lock (_stateLock)
            {
                if (_disposed)
                {
                    var cancelled = new CancellationTokenSource();
                    cancelled.Cancel();
                    return cancelled;
                }

                try
                {
                    return CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeCts.Token);
                }
                catch (ObjectDisposedException)
                {
                    var cancelled = new CancellationTokenSource();
                    cancelled.Cancel();
                    return cancelled;
                }
            }
        }

        public void Dispose()
        {
            lock (_stateLock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            try
            {
                _disposeCts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // ignore
            }
            catch
            {
                // ignore
            }

            _httpClient.Dispose();
        }

        private sealed class GitHubReleaseMetadata
        {
            public string TagName { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string Body { get; set; } = string.Empty;
            public string HtmlUrl { get; set; } = string.Empty;
            public DateTimeOffset? PublishedAt { get; set; }
            public string AssetName { get; set; } = string.Empty;
            public string AssetDownloadUrl { get; set; } = string.Empty;
            public long AssetSizeBytes { get; set; }
            public string AssetSha256 { get; set; } = string.Empty;
        }

        private sealed class GitHubReleaseAsset
        {
            public string Name { get; set; } = string.Empty;
            public string DownloadUrl { get; set; } = string.Empty;
            public long SizeBytes { get; set; }
            public string Sha256 { get; set; } = string.Empty;
        }
    }
}
