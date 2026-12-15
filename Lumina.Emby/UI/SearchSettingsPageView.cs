using System;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Elements;
using MediaBrowser.Model.Plugins.UI.Views;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.UI
{
    public sealed class SearchSettingsPageView : PluginPageViewBase
    {
        private readonly Plugin _plugin;

        public override string Caption => "Lumina.Emby";
        public override string SubCaption => LuminaLocalization.T("search.title");

        public SearchSettingsPageView(Plugin plugin) : base(plugin.Id.ToString("N"))
        {
            _plugin = plugin;
            ShowSave = true;
            AllowSave = true;
            ContentData = BuildOptions();
        }

        private SearchOptions BuildOptions()
        {
            var lang = LuminaLocalization.GetCurrentLanguage();
            var cfg = _plugin.ConfigStore?.CloneCurrent() ?? new PluginConfiguration();
            var opts = new SearchOptions
            {
                EnableChineseSearch = cfg.EnableChineseSearch,
                EnableTraditionalSimplified = cfg.EnableTraditionalSimplified,
                EnableEpisodeNameSearch = cfg.EnableEpisodeNameSearch,
                EnablePinyin = cfg.EnablePinyin,
                EnableFuzzyPinyin = cfg.EnableFuzzyPinyin,
                EnableJyutping = cfg.EnableJyutping,
                EnableShuangpin = cfg.EnableShuangpin,
                ShuangpinScheme = cfg.ShuangpinScheme.ToString(),
                IndexTriggerMode = cfg.IndexTriggerMode.ToString(),
                IndexDebounceSeconds = cfg.IndexDebounceSeconds,
                SearchScopeTypes = cfg.SearchScopeTypes
            };

            var svc = _plugin.SearchIndexService;
            if (svc != null)
            {
                var st = svc.GetStats();
                var timeStr = st.LastIndexedAt.HasValue
                    ? st.LastIndexedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                    : LuminaLocalization.T("dash.notBuilt", lang);
                opts.IndexStatus = new StatusItem(
                    LuminaLocalization.T("search.status", lang),
                    st.IsIndexing
                        ? LuminaLocalization.T("dash.indexing", lang)
                        : LuminaLocalization.Format(lang, "dash.searchStatsLine", st.TotalItems, st.SeriesCount, st.EpisodeCount, st.MovieCount, st.DatabaseSizeBytes / 1024.0, timeStr),
                    st.IsIndexing ? ItemStatus.InProgress : ItemStatus.Succeeded);
            }

            return opts;
        }

        public override Task<IPluginUIView> OnSaveCommand(string itemId, string commandId, string data)
        {
            if (ContentData is SearchOptions opts && _plugin.ConfigStore != null)
            {
                var prev = _plugin.ConfigStore.CloneCurrent();
                _plugin.ConfigStore.Update(cfg =>
                {
                    cfg.EnableChineseSearch = opts.EnableChineseSearch;
                    cfg.EnableTraditionalSimplified = opts.EnableTraditionalSimplified;
                    cfg.EnableEpisodeNameSearch = opts.EnableEpisodeNameSearch;
                    cfg.EnablePinyin = opts.EnablePinyin;
                    cfg.EnableFuzzyPinyin = opts.EnableFuzzyPinyin;
                    cfg.EnableJyutping = opts.EnableJyutping;
                    cfg.EnableShuangpin = opts.EnableShuangpin;
                    if (Enum.TryParse<ShuangpinScheme>(opts.ShuangpinScheme, true, out var sp))
                    {
                        cfg.ShuangpinScheme = sp;
                    }

                    if (Enum.TryParse<SearchIndexTriggerMode>(opts.IndexTriggerMode, true, out var trig))
                    {
                        cfg.IndexTriggerMode = trig;
                    }

                    cfg.IndexDebounceSeconds = opts.IndexDebounceSeconds;
                    cfg.SearchScopeTypes = opts.SearchScopeTypes;
                });

                var next = _plugin.ConfigStore.Current;
                var needsRebuild = next.EnableChineseSearch && (
                    prev.EnableTraditionalSimplified != next.EnableTraditionalSimplified ||
                    prev.EnableEpisodeNameSearch != next.EnableEpisodeNameSearch ||
                    prev.EnablePinyin != next.EnablePinyin ||
                    prev.EnableFuzzyPinyin != next.EnableFuzzyPinyin ||
                    prev.EnableJyutping != next.EnableJyutping ||
                    prev.EnableShuangpin != next.EnableShuangpin ||
                    prev.ShuangpinScheme != next.ShuangpinScheme ||
                    !string.Equals(prev.SearchScopeTypes, next.SearchScopeTypes, StringComparison.OrdinalIgnoreCase));

                if (needsRebuild && _plugin.SearchIndexService != null)
                {
                    _ = Task.Run(() => _plugin.SearchIndexService.RebuildFullIndexAsync(null, default));
                }
            }

            ContentData = BuildOptions();
            RaiseUIViewInfoChanged();
            return Task.FromResult<IPluginUIView>(this);
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            if (commandId != "RebuildSearchIndex")
            {
                return Task.FromResult<IPluginUIView>(null);
            }

            if (_plugin.SearchIndexService != null)
            {
                _ = Task.Run(() => _plugin.SearchIndexService.RebuildFullIndexAsync(null, default));
            }

            ContentData = BuildOptions();
            RaiseUIViewInfoChanged();
            return Task.FromResult<IPluginUIView>(this);
        }
    }
}
