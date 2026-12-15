using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Model.Plugins.UI.Views;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.UI
{
    public sealed class LogsPageView : PluginPageViewBase
    {
        private static readonly int[] SupportedPageSizes = { 15, 30, 50 };

        private readonly Plugin _plugin;
        private readonly LogsOptions _options = new();
        private readonly object _uiLock = new();

        private string _selectedCategory = "ALL";
        private string _selectedResult = "ALL";
        private string _searchKeyword = string.Empty;
        private int _pageSize = 15;
        private int _currentPage = 1;
        private bool _justCleared;

        public override string Caption => "Lumina.Emby";
        public override string SubCaption => LuminaLocalization.T("logs.title");

        public LogsPageView(Plugin plugin) : base(plugin.Id.ToString("N"))
        {
            _plugin = plugin;
            ShowSave = false;
            AllowSave = false;
            ContentData = _options;
            RefreshInPlace();
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            if (string.IsNullOrWhiteSpace(commandId))
            {
                return Task.FromResult<IPluginUIView>(null);
            }

            lock (_uiLock)
            {
                var posted = ContentData as LogsOptions;
                var nextCategory = posted != null ? NormalizeFilterValue(posted.SelectedCategory) : _selectedCategory;
                var nextResult = posted != null ? NormalizeFilterValue(posted.SelectedResult) : _selectedResult;
                var nextKeyword = posted != null ? (posted.SearchKeyword ?? string.Empty).Trim() : _searchKeyword;

                switch (commandId)
                {
                    case "FilterLogs":
                        if (posted != null &&
                            string.Equals(nextCategory, _selectedCategory, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(nextResult, _selectedResult, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(nextKeyword, _searchKeyword, StringComparison.Ordinal))
                        {
                            // Guard unchanged dropdown AutoPostBack to prevent editor flicker.
                            return Task.FromResult<IPluginUIView>(null);
                        }

                        _selectedCategory = nextCategory;
                        _selectedResult = nextResult;
                        _searchKeyword = nextKeyword;
                        if (posted != null && !string.IsNullOrWhiteSpace(posted.SelectedPageSize))
                        {
                            _pageSize = ParseSupportedPageSize(posted.SelectedPageSize, _pageSize);
                        }

                        _currentPage = 1;
                        _justCleared = false;
                        break;

                    case "ChangeLogsPageSize":
                    {
                        var rawSize = posted != null ? posted.SelectedPageSize : data;
                        var nextSize = ParseSupportedPageSize(rawSize, _pageSize);
                        if (nextSize == _pageSize)
                        {
                            return Task.FromResult<IPluginUIView>(null);
                        }

                        _pageSize = nextSize;
                        _selectedCategory = nextCategory;
                        _selectedResult = nextResult;
                        _searchKeyword = nextKeyword;
                        _currentPage = 1;
                        _justCleared = false;
                        break;
                    }

                    case "ResetLogsFilter":
                        _selectedCategory = "ALL";
                        _selectedResult = "ALL";
                        _searchKeyword = string.Empty;
                        _currentPage = 1;
                        _justCleared = false;
                        break;

                    case "LogsPrevPage":
                        _currentPage = Math.Max(1, _currentPage - 1);
                        _justCleared = false;
                        break;

                    case "LogsNextPage":
                        _currentPage++;
                        _justCleared = false;
                        break;

                    case "ClearLogs":
                        _plugin.LogRepository?.ClearAll();
                        _currentPage = 1;
                        _justCleared = true;
                        break;

                    case "RefreshLogs":
                        _selectedCategory = nextCategory;
                        _selectedResult = nextResult;
                        _searchKeyword = nextKeyword;
                        if (posted != null && !string.IsNullOrWhiteSpace(posted.SelectedPageSize))
                        {
                            _pageSize = ParseSupportedPageSize(posted.SelectedPageSize, _pageSize);
                        }

                        _justCleared = false;
                        break;

                    default:
                        return Task.FromResult<IPluginUIView>(null);
                }
            }

            RefreshInPlace();
            return Task.FromResult<IPluginUIView>(this);
        }

        private void RefreshInPlace()
        {
            lock (_uiLock)
            {
                var lang = LuminaLocalization.GetCurrentLanguage();
                var opts = ContentData as LogsOptions ?? _options;
                ContentData = opts;

                EnsureOptionElements(opts, lang);

                opts.SelectedCategory = _selectedCategory;
                opts.SelectedResult = _selectedResult;
                opts.SearchKeyword = _searchKeyword;
                opts.SelectedPageSize = _pageSize.ToString(CultureInfo.InvariantCulture);

                // Repopulate all [Browsable(false)] select lists on every refresh/postback.
                opts.CategoryFilterList = LogsOptions.BuildCategoryOptions(lang);
                opts.ResultFilterList = LogsOptions.BuildResultOptions(lang);
                opts.PageSizeList = LogsOptions.BuildPageSizeOptions(lang);

                // Preserve Web-UI compatibility buttons visible and DOM-present.
                opts.SearchLogsButton.IsVisible = true;
                opts.NextPageButton.IsVisible = true;
                opts.ClearLogsButton.IsVisible = true;

                opts.LogItemsList.Clear();

                var repo = _plugin.LogRepository;
                if (repo == null)
                {
                    opts.LogSummaryStatus = new StatusItem(
                        LuminaLocalization.T("logs.title", lang),
                        LuminaLocalization.T("logs.notInit", lang),
                        ItemStatus.None);
                    opts.PrevPageButton.IsEnabled = false;
                    opts.NextPageButton.IsEnabled = false;
                    return;
                }

                var page = repo.QueryLogs(_selectedCategory, _selectedResult, _searchKeyword, _currentPage, _pageSize);
                _currentPage = page.Page;

                if (_justCleared && page.TotalCount == 0)
                {
                    opts.LogSummaryStatus = new StatusItem(
                        LuminaLocalization.T("logs.title", lang),
                        LuminaLocalization.T("logs.summaryCleared", lang),
                        ItemStatus.Succeeded);
                    _justCleared = false;
                }
                else
                {
                    opts.LogSummaryStatus = new StatusItem(
                        LuminaLocalization.T("logs.title", lang),
                        LuminaLocalization.Format(lang, "logs.summaryPaged", page.TotalCount, page.Page, page.TotalPages, _pageSize),
                        page.TotalCount > 0 ? ItemStatus.Succeeded : ItemStatus.None);
                }

                opts.PrevPageButton.IsEnabled = page.Page > 1;
                opts.NextPageButton.IsEnabled = page.Page < page.TotalPages;

                if (page.Items.Count == 0)
                {
                    var hasFilter = !string.Equals(_selectedCategory, "ALL", StringComparison.OrdinalIgnoreCase) ||
                                    !string.Equals(_selectedResult, "ALL", StringComparison.OrdinalIgnoreCase) ||
                                    !string.IsNullOrWhiteSpace(_searchKeyword);
                    opts.LogItemsList.Add(new GenericListItem(
                        IconNames.info,
                        LuminaLocalization.T(hasFilter ? "logs.emptyFiltered" : "logs.empty", lang),
                        LuminaLocalization.T(hasFilter ? "logs.emptyFilteredDesc" : "logs.emptyDesc", lang))
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = ItemStatus.None
                    });
                    return;
                }

                foreach (var entry in page.Items)
                {
                    opts.LogItemsList.Add(BuildLogListItem(entry, lang));
                }
            }
        }

        private static GenericListItem BuildLogListItem(ProcessingLogEntry entry, LuminaLanguage lang)
        {
            var icon = entry.Category switch
            {
                nameof(LogCategory.Subtitle) => IconNames.translate,
                nameof(LogCategory.IntroSkip) => IconNames.speed,
                nameof(LogCategory.Search) => IconNames.manage_search,
                _ => IconNames.info
            };

            var status = entry.Result switch
            {
                nameof(LogResult.Success) => ItemStatus.Succeeded,
                nameof(LogResult.Failed) => ItemStatus.Failed,
                _ => ItemStatus.None
            };

            var catLabel = LuminaLocalization.CategoryLabel(entry.Category, lang);
            var resLabel = LuminaLocalization.ResultLabel(entry.Result, lang);

            var primaryText = !string.IsNullOrWhiteSpace(entry.SeriesName)
                ? LuminaLocalization.ToLocaleText(entry.SeriesName, lang)
                : catLabel;
            if (!string.IsNullOrWhiteSpace(entry.EpisodeLabel))
            {
                primaryText += $" · {LuminaLocalization.ToLocaleText(entry.EpisodeLabel, lang)}";
            }

            if (!string.IsNullOrWhiteSpace(entry.LibraryName))
            {
                primaryText += $" [{LuminaLocalization.ToLocaleText(entry.LibraryName, lang)}]";
            }

            var metaParts = new List<string>();
            if (entry.CreatedAtMs > 0)
            {
                metaParts.Add(DateTimeOffset.FromUnixTimeMilliseconds(entry.CreatedAtMs)
                    .ToLocalTime()
                    .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            }

            if (entry.DurationMs > 0)
            {
                metaParts.Add(LuminaLocalization.Format(lang, "logs.duration", entry.DurationMs / 1000.0));
            }

            var details = LuminaLocalization.ToLocaleText(entry.Content, lang);
            var metaText = string.Join(" · ", metaParts);
            var secondaryText = !string.IsNullOrWhiteSpace(metaText) && !string.IsNullOrWhiteSpace(details)
                ? $"{metaText} — {details}"
                : (!string.IsNullOrWhiteSpace(details) ? details : metaText);

            // Strict 3-color palette: Emby green / soft coral red / neutral
            var tagColor = entry.Result switch
            {
                nameof(LogResult.Success) => "#52B54B",
                nameof(LogResult.Failed) => "#C6453E",
                _ => null
            };

            return new GenericListItem(icon, primaryText, secondaryText)
            {
                IconMode = ItemListIconMode.SmallInCircle,
                Status = status,
                Tag = new TagItem($"{catLabel} · {resLabel}", TagTypes.Light, tagColor)
            };
        }

        private static void EnsureOptionElements(LogsOptions opts, LuminaLanguage lang)
        {
            opts.SearchLogsButton ??= new ButtonItem(LuminaLocalization.T("logs.btn.search", lang)) { Icon = IconNames.search, CommandId = "FilterLogs" };
            opts.ResetFilterButton ??= new ButtonItem(LuminaLocalization.T("logs.btn.resetFilter", lang)) { Icon = IconNames.filter_alt_off, CommandId = "ResetLogsFilter" };
            opts.PrevPageButton ??= new ButtonItem(LuminaLocalization.T("dash.prevPage", lang)) { Icon = IconNames.navigate_before, CommandId = "LogsPrevPage" };
            opts.NextPageButton ??= new ButtonItem(LuminaLocalization.T("dash.nextPage", lang)) { Icon = IconNames.navigate_next, CommandId = "LogsNextPage" };
            opts.RefreshLogsButton ??= new ButtonItem(LuminaLocalization.T("logs.btn.refresh", lang)) { Icon = IconNames.refresh, CommandId = "RefreshLogs" };
            opts.ClearLogsButton ??= new ButtonItem(LuminaLocalization.T("logs.btn.clear", lang)) { Icon = IconNames.delete, CommandId = "ClearLogs" };
            opts.LogItemsList ??= new GenericItemList();

            opts.SearchLogsButton.Caption = LuminaLocalization.T("logs.btn.search", lang);
            opts.ResetFilterButton.Caption = LuminaLocalization.T("logs.btn.resetFilter", lang);
            opts.PrevPageButton.Caption = LuminaLocalization.T("dash.prevPage", lang);
            opts.NextPageButton.Caption = LuminaLocalization.T("dash.nextPage", lang);
            opts.RefreshLogsButton.Caption = LuminaLocalization.T("logs.btn.refresh", lang);
            opts.ClearLogsButton.Caption = LuminaLocalization.T("logs.btn.clear", lang);
            opts.ClearLogsButton.ConfirmationPrompt = LuminaLocalization.T("logs.btn.clearConfirm", lang);
        }

        private static string NormalizeFilterValue(string raw)
        {
            return string.IsNullOrWhiteSpace(raw) ? "ALL" : raw.Trim();
        }

        private static int ParseSupportedPageSize(string raw, int fallback)
        {
            if (int.TryParse(raw?.Trim().Trim('"'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
                SupportedPageSizes.Contains(parsed))
            {
                return parsed;
            }

            return fallback;
        }
    }
}
