using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Querying;
using StrmAssistant.Configuration;

namespace StrmAssistant.Search
{
    /// <summary>
    /// Non-destructive runtime Harmony patcher for Emby's IItemRepository search queries.
    /// Resolves target methods via InterfaceMapping so it works reliably on both unobfuscated Emby 4.10
    /// and obfuscated Emby 4.11+ without modifying any server DLLs or library.db.
    /// </summary>
    public sealed class SearchHarmonyPatcher : IDisposable
    {
        private const string HarmonyId = "com.strmassistant.search";

        private static ConfigurationStore _configStore;
        private static SearchIndexRepository _repository;
        private static ILogger _logger;

        [ThreadStatic]
        private static bool _inHook;

        private Harmony _harmony;

        private sealed class QueryRestoreState
        {
            public string OriginalSearchTerm { get; set; }
            public long[] OriginalItemIds { get; set; }
            public long[] RankedIds { get; set; }
        }

        public SearchHarmonyPatcher(
            IItemRepository itemRepository,
            ConfigurationStore configStore,
            SearchIndexRepository repository,
            ILogger logger)
        {
            _configStore = configStore;
            _repository = repository;
            _logger = logger;

            InstallPatches(itemRepository);
        }

        private void InstallPatches(IItemRepository itemRepository)
        {
            try
            {
                _harmony = new Harmony(HarmonyId);
                var repoType = itemRepository.GetType();
                var map = repoType.GetInterfaceMap(typeof(IItemRepository));

                var prefix = new HarmonyMethod(typeof(SearchHarmonyPatcher).GetMethod(
                    nameof(QueryPrefix), BindingFlags.Static | BindingFlags.NonPublic));
                var postfixResult = new HarmonyMethod(typeof(SearchHarmonyPatcher).GetMethod(
                    nameof(GetItemsPostfix), BindingFlags.Static | BindingFlags.NonPublic));
                var postfixRestore = new HarmonyMethod(typeof(SearchHarmonyPatcher).GetMethod(
                    nameof(RestoreOnlyPostfix), BindingFlags.Static | BindingFlags.NonPublic));

                var patchedCount = 0;
                for (var i = 0; i < map.InterfaceMethods.Length; i++)
                {
                    var ifaceMethod = map.InterfaceMethods[i];
                    var targetMethod = map.TargetMethods[i];
                    var ps = ifaceMethod.GetParameters();
                    if (ps.Length == 0 || ps[0].ParameterType != typeof(InternalItemsQuery))
                    {
                        continue;
                    }

                    if (ifaceMethod.Name == nameof(IItemRepository.GetItems))
                    {
                        _harmony.Patch(targetMethod, prefix: prefix, postfix: postfixResult);
                        patchedCount++;
                    }
                    else if (ifaceMethod.Name is nameof(IItemRepository.GetItemList)
                             or nameof(IItemRepository.GetInternalItemIdsList)
                             or nameof(IItemRepository.GetItemIdsList)
                             or nameof(IItemRepository.GetCount))
                    {
                        _harmony.Patch(targetMethod, prefix: prefix, postfix: postfixRestore);
                        patchedCount++;
                    }
                }

                _logger.Info($"[StrmAssistant] SearchHarmonyPatcher installed on {patchedCount} IItemRepository methods (impl={repoType.Name}).");
            }
            catch (Exception ex)
            {
                _logger.ErrorException("[StrmAssistant] Failed to install SearchHarmonyPatcher.", ex);
            }
        }

        private static void QueryPrefix(InternalItemsQuery query, out QueryRestoreState __state)
        {
            __state = null;
            if (_inHook || query == null || string.IsNullOrWhiteSpace(query.SearchTerm))
            {
                return;
            }

            var cfg = _configStore?.Current;
            var repo = _repository;
            if (cfg == null || !cfg.EnableChineseSearch || repo == null)
            {
                return;
            }

            _inHook = true;
            try
            {
                var matchedIds = repo.Search(query.SearchTerm, query.IncludeItemTypes, cfg, maxResults: 300);
                if (matchedIds.Length == 0)
                {
                    return;
                }

                __state = new QueryRestoreState
                {
                    OriginalSearchTerm = query.SearchTerm,
                    OriginalItemIds = query.ItemIds,
                    RankedIds = matchedIds
                };

                if (query.ItemIds != null && query.ItemIds.Length > 0)
                {
                    var allowed = new HashSet<long>(query.ItemIds);
                    var intersected = matchedIds.Where(id => allowed.Contains(id)).ToArray();
                    if (intersected.Length == 0)
                    {
                        // Let Emby return 0 cleanly using impossible ID
                        query.ItemIds = new[] { -1L };
                    }
                    else
                    {
                        query.ItemIds = intersected;
                    }
                }
                else
                {
                    query.ItemIds = matchedIds;
                }

                query.SearchTerm = null;
            }
            catch (Exception ex)
            {
                _logger?.Warn($"[StrmAssistant] Search interception error: {ex.Message}");
            }
            finally
            {
                _inHook = false;
            }
        }

        private static void GetItemsPostfix(InternalItemsQuery query, ref QueryResult<BaseItem> __result, QueryRestoreState __state)
        {
            if (__state == null)
            {
                return;
            }

            RestoreQuery(query, __state);

            if (__result?.Items == null || __result.Items.Length <= 1 || __state.RankedIds == null)
            {
                return;
            }

            // Reorder results by FTS5 BM25 relevance when no explicit sort was forced
            if (query.OrderBy == null || query.OrderBy.Length == 0)
            {
                var rank = new Dictionary<long, int>(__state.RankedIds.Length);
                for (var i = 0; i < __state.RankedIds.Length; i++)
                {
                    rank[__state.RankedIds[i]] = i;
                }

                Array.Sort(__result.Items, (a, b) =>
                {
                    var ra = rank.TryGetValue(a.InternalId, out var ia) ? ia : int.MaxValue;
                    var rb = rank.TryGetValue(b.InternalId, out var ib) ? ib : int.MaxValue;
                    return ra.CompareTo(rb);
                });
            }
        }

        private static void RestoreOnlyPostfix(InternalItemsQuery query, QueryRestoreState __state)
        {
            if (__state != null)
            {
                RestoreQuery(query, __state);
            }
        }

        private static void RestoreQuery(InternalItemsQuery query, QueryRestoreState state)
        {
            if (query != null)
            {
                query.SearchTerm = state.OriginalSearchTerm;
                query.ItemIds = state.OriginalItemIds;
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
