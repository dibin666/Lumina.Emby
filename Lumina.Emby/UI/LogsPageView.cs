using System;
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
        private const int PageSize = 15;
        private readonly Plugin _plugin;
        private readonly LogsOptions _options = new();
        private readonly object _uiLock = new();

        private string _selectedCategory = "ALL";
        private string _selectedResult = "ALL";
        private string _searchKeyword = string.Empty;
        private int _currentPage = 1;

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
            lock (_uiLock)
            {
                if (ContentData is LogsOptions posted)
                {
                    _selectedCategory = string.IsNullOrWhiteSpace(posted.SelectedCategory) ? "ALL" : posted.SelectedCategory;
                    _selectedResult = string.IsNullOrWhiteSpace(posted.SelectedResult) ? "ALL" : posted.SelectedResult;
                    _searchKeyword = posted.SearchKeyword ?? string.Empty;
                }

                switch (commandId)
                {
                    case "FilterLogs":
                        _currentPage = 1;
                        break;
                    case "LogsPrevPage":
                        _currentPage = Math.Max(1, _currentPage - 1);
                        break;
                    case "LogsNextPage":
                        _currentPage++;
                        break;
                    case "ClearLogs":
                        _plugin.LogRepository?.ClearAll();
                        _currentPage = 1;
                        break;
                    case "RefreshLogs":
                        break;
                    default:
                        return Task.FromResult<IPluginUIView>(null);
                }
            }

            RefreshInPlace();
            RaiseUIViewInfoChanged();
            return Task.FromResult<IPluginUIView>(this);
        }

        private void RefreshInPlace()
        {
            lock (_uiLock)
            {
                var lang = LuminaLocalization.GetCurrentLanguage();
                var opts = ContentData as LogsOptions ?? _options;
                ContentData = opts;
                opts.SelectedCategory = _selectedCategory;
                opts.SelectedResult = _selectedResult;
                opts.SearchKeyword = _searchKeyword;
                opts.CategoryFilterList = LogsOptions.BuildCategoryOptions();
                opts.ResultFilterList = LogsOptions.BuildResultOptions();
                opts.SearchLogsButton.Caption = LuminaLocalization.T("logs.btn.search", lang);
                opts.PrevPageButton.Caption = LuminaLocalization.T("dash.prevPage", lang);
                opts.NextPageButton.Caption = LuminaLocalization.T("dash.nextPage", lang);
                opts.RefreshLogsButton.Caption = LuminaLocalization.T("logs.btn.refresh", lang);
                opts.ClearLogsButton.Caption = LuminaLocalization.T("logs.btn.clear", lang);
                opts.ClearLogsButton.ConfirmationPrompt = LuminaLocalization.T("logs.btn.clearConfirm", lang);
                opts.LogItemsList.Clear();

                var repo = _plugin.LogRepository;
                if (repo == null)
                {
                    opts.LogSummaryStatus = new StatusItem(LuminaLocalization.T("logs.title", lang), LuminaLocalization.T("logs.notInit", lang), ItemStatus.None);
                    return;
                }

                var page = repo.QueryLogs(_selectedCategory, _selectedResult, _searchKeyword, _currentPage, PageSize);
                _currentPage = page.Page;

                opts.LogSummaryStatus = new StatusItem(
                    LuminaLocalization.T("logs.title", lang),
                    LuminaLocalization.Format(lang, "logs.summaryCount", page.TotalCount, page.Page, page.TotalPages),
                    page.TotalCount > 0 ? ItemStatus.Succeeded : ItemStatus.None);

                opts.PrevPageButton.IsEnabled = page.Page > 1;
                opts.NextPageButton.IsEnabled = page.Page < page.TotalPages;

                if (page.Items.Count == 0)
                {
                    opts.LogItemsList.Add(new GenericListItem(
                        IconNames.info,
                        LuminaLocalization.T("logs.empty", lang),
                        LuminaLocalization.T("logs.emptyDesc", lang)));
                    return;
                }

                foreach (var entry in page.Items)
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
                    var titleParts = $"[{catLabel}] {entry.SeriesName}";
                    if (!string.IsNullOrWhiteSpace(entry.EpisodeLabel))
                    {
                        titleParts += $" · {entry.EpisodeLabel}";
                    }

                    if (!string.IsNullOrWhiteSpace(entry.LibraryName))
                    {
                        titleParts += $" [{entry.LibraryName}]";
                    }

                    var durText = entry.DurationMs > 0 ? $" · {LuminaLocalization.Format(lang, "logs.duration", entry.DurationMs / 1000.0)}" : string.Empty;
                    var secondary = $"{entry.CreatedAtText}{durText} — {LuminaLocalization.ToLocaleText(entry.Content, lang)}";

                    // Strict 3-color palette: Emby green / soft coral red / neutral
                    var tagColor = entry.Result switch
                    {
                        nameof(LogResult.Success) => "#52B54B",
                        nameof(LogResult.Failed) => "#C6453E",
                        _ => null
                    };

                    opts.LogItemsList.Add(new GenericListItem(icon, titleParts, secondary)
                    {
                        IconMode = ItemListIconMode.SmallInCircle,
                        Status = status,
                        Tag = new TagItem(resLabel, TagTypes.Light, tagColor)
                    });
                }
            }
        }
    }
}
