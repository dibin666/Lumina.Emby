using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Services;

namespace Lumina.Emby.Web
{
    /// <summary>
    /// Runtime Harmony patcher for Emby's <see cref="IHttpResultFactory"/> that injects
    /// the Lumina.Emby web client script into <c>index.html</c> responses without modifying
    /// any Emby server files on disk. Compatible with Emby 4.10.3.0 and 4.11.0.24+.
    /// </summary>
    public sealed class WebClientInjectionPatcher : IDisposable
    {
        private const string HarmonyId = "Lumina.Emby.WebClientInjection";
        private const string ClientScriptPath = "/LuminaEmby/Web/client.js";
        private const string InjectScriptTag = "<script src=\"/LuminaEmby/Web/client.js?v=1.6.0\" defer></script>";

        private static readonly Guid CacheKeySalt = new Guid("7E4F3A91-C82D-4B65-A120-9F5E3B8C1400");
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        private static ILogger _logger;
        private Harmony _harmony;

        public WebClientInjectionPatcher(IHttpResultFactory httpResultFactory, ILogger logger)
        {
            _logger = logger;

            if (httpResultFactory == null)
            {
                _logger?.Warn("[Lumina.Emby] IHttpResultFactory is null; WebClientInjectionPatcher skipped.");
                return;
            }

            InstallPatches(httpResultFactory);
        }

        private void InstallPatches(IHttpResultFactory httpResultFactory)
        {
            try
            {
                _harmony = new Harmony(HarmonyId);
                var factoryType = httpResultFactory.GetType();
                var candidates = new Dictionary<MethodInfo, string>();

                // 1. Collect via InterfaceMapping (reliable even when methods are obfuscated or explicitly implemented)
                if (typeof(IHttpResultFactory).IsAssignableFrom(factoryType))
                {
                    var map = factoryType.GetInterfaceMap(typeof(IHttpResultFactory));
                    for (var i = 0; i < map.InterfaceMethods.Length; i++)
                    {
                        var ifaceName = map.InterfaceMethods[i].Name;
                        if (string.Equals(ifaceName, nameof(IHttpResultFactory.GetStaticResult), StringComparison.Ordinal) ||
                            string.Equals(ifaceName, nameof(IHttpResultFactory.GetStaticFileResult), StringComparison.Ordinal))
                        {
                            var target = map.TargetMethods[i];
                            if (target != null && !target.IsAbstract && !target.IsGenericMethodDefinition)
                            {
                                candidates[target] = ifaceName;
                            }
                        }
                    }
                }

                // 2. Also collect any direct overloads declared on the concrete type
                var methods = factoryType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (var m in methods)
                {
                    if (m.IsAbstract || m.IsGenericMethodDefinition)
                    {
                        continue;
                    }

                    if (string.Equals(m.Name, nameof(IHttpResultFactory.GetStaticResult), StringComparison.Ordinal) ||
                        string.Equals(m.Name, nameof(IHttpResultFactory.GetStaticFileResult), StringComparison.Ordinal))
                    {
                        if (!candidates.ContainsKey(m))
                        {
                            candidates[m] = m.Name;
                        }
                    }
                }

                var staticResultOptionsPrefix = new HarmonyMethod(typeof(WebClientInjectionPatcher).GetMethod(
                    nameof(GetStaticResultOptionsPrefix), BindingFlags.Static | BindingFlags.NonPublic));
                var staticResultFullPrefix = new HarmonyMethod(typeof(WebClientInjectionPatcher).GetMethod(
                    nameof(GetStaticResultFullPrefix), BindingFlags.Static | BindingFlags.NonPublic));
                var staticFilePathPrefix = new HarmonyMethod(typeof(WebClientInjectionPatcher).GetMethod(
                    nameof(GetStaticFileResultPathPrefix), BindingFlags.Static | BindingFlags.NonPublic));
                var staticFileOptionsPrefix = new HarmonyMethod(typeof(WebClientInjectionPatcher).GetMethod(
                    nameof(GetStaticFileResultOptionsPrefix), BindingFlags.Static | BindingFlags.NonPublic));
                var genericFallbackPrefix = new HarmonyMethod(typeof(WebClientInjectionPatcher).GetMethod(
                    nameof(GenericStaticResultFallbackPrefix), BindingFlags.Static | BindingFlags.NonPublic));

                var patchedCount = 0;

                foreach (var kv in candidates)
                {
                    var target = kv.Key;
                    var logicalName = kv.Value;
                    var ps = target.GetParameters();

                    try
                    {
                        if (ps.Length == 2 &&
                            typeof(IRequest).IsAssignableFrom(ps[0].ParameterType) &&
                            ps[1].ParameterType == typeof(StaticFileResultOptions))
                        {
                            _harmony.Patch(target, prefix: staticFileOptionsPrefix);
                            patchedCount++;
                        }
                        else if (ps.Length == 2 &&
                                 typeof(IRequest).IsAssignableFrom(ps[0].ParameterType) &&
                                 typeof(StaticResultOptions).IsAssignableFrom(ps[1].ParameterType))
                        {
                            _harmony.Patch(target, prefix: staticResultOptionsPrefix);
                            patchedCount++;
                        }
                        else if (ps.Length == 8 &&
                                 typeof(IRequest).IsAssignableFrom(ps[0].ParameterType) &&
                                 ps[1].ParameterType == typeof(Guid) &&
                                 ps[5].ParameterType == typeof(Func<long, long, CancellationToken, Task<StreamHandler>>))
                        {
                            _harmony.Patch(target, prefix: staticResultFullPrefix);
                            patchedCount++;
                        }
                        else if (ps.Length == 3 &&
                                 typeof(IRequest).IsAssignableFrom(ps[0].ParameterType) &&
                                 ps[1].ParameterType == typeof(string) &&
                                 ps[2].ParameterType == typeof(FileShareMode))
                        {
                            _harmony.Patch(target, prefix: staticFilePathPrefix);
                            patchedCount++;
                        }
                        else if (HasPatchableFallbackSignature(ps))
                        {
                            _harmony.Patch(target, prefix: genericFallbackPrefix);
                            patchedCount++;
                        }
                        else
                        {
                            _logger?.Debug($"[Lumina.Emby] Skipping unrecognized {logicalName} overload on {factoryType.Name} with {ps.Length} params.");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.Warn($"[Lumina.Emby] Failed to patch {logicalName} ({target}): {ex.Message}");
                    }
                }

                _logger?.Info($"[Lumina.Emby] WebClientInjectionPatcher installed on {patchedCount} IHttpResultFactory method(s) (impl={factoryType.Name}).");
            }
            catch (Exception ex)
            {
                _logger?.ErrorException("[Lumina.Emby] Failed to install WebClientInjectionPatcher.", ex);
            }
        }

        private static bool HasPatchableFallbackSignature(ParameterInfo[] ps)
        {
            var hasReq = false;
            var hasTarget = false;
            foreach (var p in ps)
            {
                if (typeof(IRequest).IsAssignableFrom(p.ParameterType))
                {
                    hasReq = true;
                }
                else if (typeof(StaticResultOptions).IsAssignableFrom(p.ParameterType) ||
                         p.ParameterType == typeof(Func<long, long, CancellationToken, Task<StreamHandler>>))
                {
                    hasTarget = true;
                }
            }

            return hasReq && hasTarget;
        }

        private static void GetStaticResultOptionsPrefix(
            [HarmonyArgument(0)] IRequest requestContext,
            [HarmonyArgument(1)] StaticResultOptions options)
        {
            try
            {
                if (options == null || !IsIndexHtmlRequest(requestContext))
                {
                    return;
                }

                WrapStaticResultOptions(options);
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] WebClientInjectionPatcher.GetStaticResultOptionsPrefix error: {ex.Message}");
            }
        }

        private static void GetStaticResultFullPrefix(
            [HarmonyArgument(0)] IRequest requestContext,
            [HarmonyArgument(1)] ref Guid cacheKey,
            [HarmonyArgument(5)] ref Func<long, long, CancellationToken, Task<StreamHandler>> contentFactory)
        {
            try
            {
                if (contentFactory == null || !IsIndexHtmlRequest(requestContext))
                {
                    return;
                }

                if (contentFactory.Target is WrappedContentFactory)
                {
                    return;
                }

                contentFactory = new WrappedContentFactory(contentFactory).Invoke;
                cacheKey = SaltGuid(cacheKey);
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] WebClientInjectionPatcher.GetStaticResultFullPrefix error: {ex.Message}");
            }
        }

        private static bool GetStaticFileResultPathPrefix(
            object __instance,
            [HarmonyArgument(0)] IRequest requestContext,
            [HarmonyArgument(1)] string path,
            [HarmonyArgument(2)] FileShareMode fileShare,
            ref Task<object> __result)
        {
            try
            {
                if (!IsIndexHtmlRequest(requestContext) ||
                    string.IsNullOrWhiteSpace(path) ||
                    !File.Exists(path) ||
                    __instance is not IHttpResultFactory factory)
                {
                    return true;
                }

                var lastWriteUtc = File.GetLastWriteTimeUtc(path);
                var resultOptions = new StaticResultOptions
                {
                    ContentType = "text/html; charset=utf-8",
                    DateLastModified = new DateTimeOffset(DateTime.SpecifyKind(lastWriteUtc, DateTimeKind.Utc)),
                    CacheKey = SaltGuid(ComputeDeterministicGuid(path, lastWriteUtc.Ticks)),
                    ContentLength = null,
                    SupportsRangeRequests = false,
                    ContentFactory = new WrappedContentFactory((_, _, ct) => ReadFileAsStreamHandlerAsync(path, fileShare, ct)).Invoke
                };

                __result = factory.GetStaticResult(requestContext, resultOptions);
                return false;
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] WebClientInjectionPatcher.GetStaticFileResultPathPrefix error: {ex.Message}");
                return true;
            }
        }

        private static bool GetStaticFileResultOptionsPrefix(
            object __instance,
            [HarmonyArgument(0)] IRequest requestContext,
            [HarmonyArgument(1)] StaticFileResultOptions options,
            ref Task<object> __result)
        {
            try
            {
                if (options == null || !IsIndexHtmlRequest(requestContext))
                {
                    return true;
                }

                if (options.ContentFactory != null)
                {
                    WrapStaticResultOptions(options);
                    return true;
                }

                if (!string.IsNullOrWhiteSpace(options.Path) &&
                    File.Exists(options.Path) &&
                    __instance is IHttpResultFactory factory)
                {
                    var filePath = options.Path;
                    var fileShare = options.FileShare;
                    var lastWriteUtc = File.GetLastWriteTimeUtc(filePath);
                    var baseKey = options.CacheKey != Guid.Empty
                        ? options.CacheKey
                        : ComputeDeterministicGuid(filePath, lastWriteUtc.Ticks);

                    var resultOptions = new StaticResultOptions
                    {
                        ContentType = string.IsNullOrWhiteSpace(options.ContentType) ? "text/html; charset=utf-8" : options.ContentType,
                        CacheDuration = options.CacheDuration,
                        DateLastModified = options.DateLastModified ?? new DateTimeOffset(DateTime.SpecifyKind(lastWriteUtc, DateTimeKind.Utc)),
                        CacheKey = SaltGuid(baseKey),
                        IsHeadRequest = options.IsHeadRequest,
                        SupportsRangeRequests = false,
                        ResponseHeaders = options.ResponseHeaders ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                        OnComplete = options.OnComplete,
                        OnError = options.OnError,
                        ContentLength = null,
                        AllowCacheTransform = options.AllowCacheTransform,
                        AllowPublicCache = options.AllowPublicCache,
                        ContentFactory = new WrappedContentFactory((_, _, ct) => ReadFileAsStreamHandlerAsync(filePath, fileShare, ct)).Invoke
                    };

                    __result = factory.GetStaticResult(requestContext, resultOptions);
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] WebClientInjectionPatcher.GetStaticFileResultOptionsPrefix error: {ex.Message}");
                return true;
            }
        }

        private static void GenericStaticResultFallbackPrefix(object[] __args)
        {
            try
            {
                if (__args == null || __args.Length == 0)
                {
                    return;
                }

                IRequest req = null;
                var guidIndex = -1;
                var factoryIndex = -1;
                StaticResultOptions options = null;

                for (var i = 0; i < __args.Length; i++)
                {
                    var arg = __args[i];
                    if (req == null && arg is IRequest r)
                    {
                        req = r;
                    }
                    else if (options == null && arg is StaticResultOptions o)
                    {
                        options = o;
                    }
                    else if (guidIndex < 0 && arg is Guid)
                    {
                        guidIndex = i;
                    }
                    else if (factoryIndex < 0 && arg is Func<long, long, CancellationToken, Task<StreamHandler>>)
                    {
                        factoryIndex = i;
                    }
                }

                if (!IsIndexHtmlRequest(req))
                {
                    return;
                }

                if (options != null)
                {
                    WrapStaticResultOptions(options);
                }
                else if (factoryIndex >= 0)
                {
                    var fn = (Func<long, long, CancellationToken, Task<StreamHandler>>)__args[factoryIndex];
                    if (fn != null && fn.Target is not WrappedContentFactory)
                    {
                        __args[factoryIndex] = (Func<long, long, CancellationToken, Task<StreamHandler>>)new WrappedContentFactory(fn).Invoke;
                        if (guidIndex >= 0 && __args[guidIndex] is Guid g)
                        {
                            __args[guidIndex] = SaltGuid(g);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[Lumina.Emby] WebClientInjectionPatcher.GenericStaticResultFallbackPrefix error: {ex.Message}");
            }
        }

        private static void WrapStaticResultOptions(StaticResultOptions options)
        {
            if (options.ContentFactory != null)
            {
                if (options.ContentFactory.Target is WrappedContentFactory)
                {
                    return;
                }

                options.ContentFactory = new WrappedContentFactory(options.ContentFactory).Invoke;
                options.ContentLength = null;
                options.SupportsRangeRequests = false;
                options.CacheKey = SaltGuid(options.CacheKey);
                return;
            }

            if (!string.IsNullOrWhiteSpace(options.Path) && File.Exists(options.Path))
            {
                var filePath = options.Path;
                var fileShare = options.FileShare;
                var lastWriteTicks = File.GetLastWriteTimeUtc(filePath).Ticks;
                var baseKey = options.CacheKey != Guid.Empty
                    ? options.CacheKey
                    : ComputeDeterministicGuid(filePath, lastWriteTicks);

                options.ContentFactory = new WrappedContentFactory((_, _, ct) => ReadFileAsStreamHandlerAsync(filePath, fileShare, ct)).Invoke;
                options.Path = null;
                options.ContentLength = null;
                options.SupportsRangeRequests = false;
                options.CacheKey = SaltGuid(baseKey);
            }
        }

        private static bool IsIndexHtmlRequest(IRequest requestContext)
        {
            if (requestContext == null)
            {
                return false;
            }

            var path = requestContext.PathInfo;
            if (string.IsNullOrEmpty(path))
            {
                path = requestContext.RawUrl;
                if (!string.IsNullOrEmpty(path))
                {
                    var q = path.IndexOf('?');
                    if (q >= 0)
                    {
                        path = path.Substring(0, q);
                    }
                }
            }

            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            return path.Equals("index.html", StringComparison.OrdinalIgnoreCase)
                   || path.EndsWith("/index.html", StringComparison.OrdinalIgnoreCase)
                   || path.EndsWith("\\index.html", StringComparison.OrdinalIgnoreCase);
        }

        private static async Task<StreamHandler> ReadFileAsStreamHandlerAsync(string path, FileShareMode shareMode, CancellationToken cancellationToken)
        {
            var share = shareMode switch
            {
                FileShareMode.None => FileShare.Read,
                FileShareMode.Write => FileShare.ReadWrite,
                FileShareMode.ReadWrite => FileShare.ReadWrite,
                _ => FileShare.ReadWrite
            };

            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, share | FileShare.Delete, 4096, useAsync: true);
            using var ms = new MemoryStream((int)Math.Min(fs.Length, int.MaxValue));
            await fs.CopyToAsync(ms, 81920, cancellationToken).ConfigureAwait(false);
            var buffer = ms.ToArray();
            var resultStream = new MemoryStream(buffer, writable: false);
            return new StreamHandler
            {
                Stream = resultStream,
                Length = buffer.Length,
                TotalLength = buffer.Length
            };
        }

        private static string InjectScript(string html)
        {
            if (string.IsNullOrEmpty(html))
            {
                return html;
            }

            if (html.IndexOf(ClientScriptPath, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return html;
            }

            var bodyIdx = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
            if (bodyIdx >= 0)
            {
                return html.Insert(bodyIdx, InjectScriptTag);
            }

            var htmlIdx = html.LastIndexOf("</html>", StringComparison.OrdinalIgnoreCase);
            if (htmlIdx >= 0)
            {
                return html.Insert(htmlIdx, InjectScriptTag);
            }

            return html + InjectScriptTag;
        }

        private static Guid SaltGuid(Guid original)
        {
            var a = original.ToByteArray();
            var b = CacheKeySalt.ToByteArray();
            for (var i = 0; i < 16; i++)
            {
                a[i] ^= b[i];
            }

            return new Guid(a);
        }

        private static Guid ComputeDeterministicGuid(string path, long ticks)
        {
            var input = Utf8NoBom.GetBytes($"{path}|{ticks}");
            using var md5 = MD5.Create();
            return new Guid(md5.ComputeHash(input));
        }

        private sealed class WrappedContentFactory
        {
            private readonly Func<long, long, CancellationToken, Task<StreamHandler>> _inner;

            public WrappedContentFactory(Func<long, long, CancellationToken, Task<StreamHandler>> inner)
            {
                _inner = inner;
            }

            public async Task<StreamHandler> Invoke(long offset, long length, CancellationToken cancellationToken)
            {
                StreamHandler originalHandler = null;
                byte[] originalBytes = null;

                try
                {
                    // Always request full document from offset 0 so injection sees complete HTML
                    originalHandler = await _inner(0, offset == 0 ? length : 0, cancellationToken).ConfigureAwait(false);
                    if (originalHandler?.Stream == null)
                    {
                        return originalHandler;
                    }

                    using (var copy = new MemoryStream())
                    {
                        await originalHandler.Stream.CopyToAsync(copy, 81920, cancellationToken).ConfigureAwait(false);
                        originalBytes = copy.ToArray();
                    }

                    originalHandler.Dispose();
                    originalHandler = null;

                    string html;
                    using (var rawMs = new MemoryStream(originalBytes, writable: false))
                    using (var reader = new StreamReader(rawMs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
                    {
                        html = reader.ReadToEnd();
                    }

                    var modifiedHtml = InjectScript(html);
                    var outBytes = Utf8NoBom.GetBytes(modifiedHtml);

                    return CreateStreamHandler(outBytes, offset, length);
                }
                catch (Exception ex)
                {
                    _logger?.Warn($"[Lumina.Emby] Failed to inject web client script into index.html; serving original content. Error: {ex.Message}");

                    if (originalBytes != null)
                    {
                        return CreateStreamHandler(originalBytes, offset, length);
                    }

                    if (originalHandler != null)
                    {
                        return originalHandler;
                    }

                    throw;
                }
            }

            private static StreamHandler CreateStreamHandler(byte[] bytes, long offset, long length)
            {
                if (offset > 0 && offset < bytes.Length)
                {
                    var start = (int)offset;
                    var count = length > 0 && start + length <= bytes.Length
                        ? (int)length
                        : bytes.Length - start;
                    var sliceStream = new MemoryStream(bytes, start, count, writable: false);
                    return new StreamHandler
                    {
                        Stream = sliceStream,
                        Length = count,
                        TotalLength = bytes.Length
                    };
                }

                var ms = new MemoryStream(bytes, writable: false);
                return new StreamHandler
                {
                    Stream = ms,
                    Length = bytes.Length,
                    TotalLength = bytes.Length
                };
            }
        }

        public void Dispose()
        {
            try
            {
                _harmony?.UnpatchAll(HarmonyId);
            }
            catch
            {
                // ignore unpatch errors
            }
        }
    }
}
