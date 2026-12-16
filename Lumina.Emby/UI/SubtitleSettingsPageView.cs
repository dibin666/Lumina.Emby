using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Common;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Plugins.UI.Views;
using MediaBrowser.Model.Querying;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.Subtitle;

namespace Lumina.Emby.UI
{
    public sealed class SubtitleSettingsPageView : PluginPageViewBase
    {
        private readonly Plugin _plugin;
        private string _manualSeriesId = string.Empty;
        private string _manualEpisodeId = string.Empty;
        private string _manualSourceLanguage = "AUTO";
        private string _manualSubtitlePath = string.Empty;
        private string _statusMessage = string.Empty;
        private ItemStatus _statusLevel = ItemStatus.None;
        private string _testApiMessage = string.Empty;
        private ItemStatus _testApiLevel = ItemStatus.None;
        private string _testExaMessage = string.Empty;
        private ItemStatus _testExaLevel = ItemStatus.None;
        private SubtitlePreviewResult _manualPreview;

        public override string Caption => "Lumina";
        public override string SubCaption => LuminaLocalization.T("sub.title");

        public SubtitleSettingsPageView(Plugin plugin) : base(plugin.Id.ToString("N"))
        {
            _plugin = plugin;
            ShowSave = true;
            AllowSave = true;
            ContentData = BuildOptions();
        }

        private SubtitleOptions BuildOptions()
        {
            var lang = LuminaLocalization.GetCurrentLanguage();
            var cfg = _plugin.ConfigStore?.CloneCurrent() ?? new PluginConfiguration();
            var opts = new SubtitleOptions
            {
                EnableSubtitleTranslation = cfg.EnableSubtitleTranslation,
                SubtitleApiProvider = cfg.SubtitleApiProvider.ToString(),
                SubtitleApiBaseUrl = cfg.SubtitleApiBaseUrl,
                SubtitleApiKey = cfg.SubtitleApiKey,
                SubtitleModelName = cfg.SubtitleModelName,
                SubtitleReasoningEffort = cfg.SubtitleReasoningEffort.ToString(),
                SubtitleThinkingBudgetTokens = cfg.SubtitleThinkingBudgetTokens,
                SubtitleBatchSize = cfg.SubtitleBatchSize,
                SubtitleTimeoutSeconds = cfg.SubtitleTimeoutSeconds,
                SubtitleConcurrency = cfg.SubtitleConcurrency,
                EnableExaSearch = cfg.EnableExaSearch,
                ExaApiBaseUrl = cfg.ExaApiBaseUrl,
                ExaApiKey = cfg.ExaApiKey,
                ExaMaxResults = cfg.ExaMaxResults,
                SubtitleTargetLanguage = cfg.SubtitleTargetLanguage,
                SubtitleOutputMode = cfg.SubtitleOutputMode.ToString(),
                SubtitleSourcePreference = cfg.SubtitleSourcePreference.ToString(),
                PreferredSourceLanguages = cfg.PreferredSourceLanguages,
                OverwriteExistingTranslatedSubtitles = cfg.OverwriteExistingTranslatedSubtitles,
                EnableAutoGlossaryExtraction = cfg.EnableAutoGlossaryExtraction,
                SubtitleAssStylePreset = cfg.SubtitleAssStylePreset.ToString(),
                IsStyledAssPreset = cfg.SubtitleAssStylePreset != SubtitleAssStylePreset.KeepOriginal,
                IsCustomAssStyle = cfg.SubtitleAssStylePreset == SubtitleAssStylePreset.Custom,
                SubtitleConvertSrtToAssForStyle = cfg.SubtitleConvertSrtToAssForStyle,
                SubtitleAssPrimaryFont = cfg.SubtitleAssPrimaryFont ?? string.Empty,
                SubtitleAssPrimaryFontSize = cfg.SubtitleAssPrimaryFontSize,
                SubtitleAssPrimaryColor = cfg.SubtitleAssPrimaryColor ?? "#FFFFFF",
                SubtitleAssSecondaryColor = cfg.SubtitleAssSecondaryColor ?? "#D0D0D0",
                SubtitleAssOutlineColor = cfg.SubtitleAssOutlineColor ?? "#000000",
                SubtitleAssSecondaryScalePercent = cfg.SubtitleAssSecondaryScalePercent,
                SubtitleAssOutlineWidth = cfg.SubtitleAssOutlineWidth,
                SubtitleCustomPrompt = cfg.SubtitleCustomPrompt,
                EnableAutoSubtitleTranslate = cfg.EnableAutoSubtitleTranslate,
                AutoSubtitleScope = cfg.AutoSubtitleScope.ToString(),
                AutoSubtitleSeriesIds = cfg.AutoSubtitleSeriesIds ?? string.Empty,
                AutoSubtitleLibraryIds = cfg.AutoSubtitleLibraryIds ?? string.Empty,
                ManualSeriesId = _manualSeriesId,
                ManualEpisodeId = _manualEpisodeId,
                ManualSourceLanguage = _manualSourceLanguage,
                ManualSubtitlePath = _manualSubtitlePath
            };

            PopulateLibraryAndSeriesLists(opts, lang);
            PopulateUserPermissionList(opts, cfg, lang);
            PopulateManualEpisodeAndSubtitleLists(opts, lang);

            opts.ShowTestApiResult = !string.IsNullOrEmpty(_testApiMessage);
            opts.TestApiResultStatus = new StatusItem(LuminaLocalization.T("sub.testApiResult", lang), LuminaLocalization.ToLocaleText(_testApiMessage, lang), _testApiLevel);
            opts.ShowTestExaResult = !string.IsNullOrEmpty(_testExaMessage);
            opts.TestExaResultStatus = new StatusItem(LuminaLocalization.T("sub.testExaResult", lang), LuminaLocalization.ToLocaleText(_testExaMessage, lang), _testExaLevel);

            var usageSnap = _plugin.LogRepository?.GetApiUsageSummary(7);
            var (recentLine, totalLine, hasUsage) = DashboardDataService.BuildApiUsageCardLines(usageSnap, lang);
            var usageCombined = hasUsage ? $"{recentLine} | {totalLine}" : recentLine;
            opts.ApiUsageSummaryStatus = new StatusItem(
                LuminaLocalization.T("sub.usageSummary", lang),
                usageCombined,
                hasUsage ? ItemStatus.Succeeded : ItemStatus.None);

            PopulateManualPreview(opts, lang);

            // This card is command feedback, not a frozen copy of a running job's progress.
            // Live progress is rendered separately so it never rebuilds the editable form.
            var statusText = string.IsNullOrEmpty(_statusMessage) ? LuminaLocalization.T("dash.ready", lang) : LuminaLocalization.ToLocaleText(_statusMessage, lang);
            opts.SubtitleStatus = new StatusItem(LuminaLocalization.T("dash.subtitleStatus", lang), statusText, _statusLevel);

            return opts;
        }

        private void PopulateManualPreview(SubtitleOptions opts, LuminaLanguage lang)
        {
            opts.ManualPreviewList ??= new GenericItemList();
            opts.ManualPreviewList.Clear();

            if (_manualPreview == null)
            {
                opts.HasManualPreview = false;
                opts.HasManualPreviewLines = false;
                opts.ManualPreviewStatus = new StatusItem(LuminaLocalization.T("sub.previewSummary", lang), string.Empty, ItemStatus.None);
                return;
            }

            opts.HasManualPreview = true;
            if (_manualPreview.Ok)
            {
                var tokensStr = DashboardDataService.FormatTokenCount(_manualPreview.TotalTokens, _manualPreview.UsageEstimated);
                var meta = NativeUiLocalization.Format(
                    lang,
                    "epDlg.previewMeta",
                    _manualPreview.ModelName,
                    _manualPreview.PreviewedLines,
                    _manualPreview.TotalSourceLines,
                    _manualPreview.OutputFormat,
                    _manualPreview.GlossaryCount,
                    tokensStr,
                    _manualPreview.ElapsedMs / 1000.0);
                opts.ManualPreviewStatus = new StatusItem(LuminaLocalization.T("sub.previewSummary", lang), meta, ItemStatus.Succeeded);

                foreach (var line in _manualPreview.Lines)
                {
                    opts.ManualPreviewList.Add(new GenericListItem(
                        IconNames.subtitles,
                        $"#{line.Index}  {line.Translated}",
                        line.Original)
                    {
                        IconMode = ItemListIconMode.SmallRegular,
                        Status = ItemStatus.None
                    });
                }

                opts.HasManualPreviewLines = opts.ManualPreviewList.Count > 0;
            }
            else
            {
                opts.ManualPreviewStatus = new StatusItem(
                    LuminaLocalization.T("sub.previewSummary", lang),
                    LuminaLocalization.ToLocaleText(_manualPreview.Message, lang),
                    ItemStatus.Failed);
                opts.HasManualPreviewLines = false;
            }
        }

        private void PopulateLibraryAndSeriesLists(SubtitleOptions opts, LuminaLanguage lang)
        {
            var libs = new List<EditorSelectOption>();
            var seriesMulti = new List<EditorSelectOption>();
            var manualSeries = new List<EditorSelectOption>
            {
                new EditorSelectOption { Value = string.Empty, Name = LuminaLocalization.T("sub.manualSeries.placeholder", lang), IsEnabled = true }
            };

            try
            {
                var vfs = _plugin.LibraryManager?.GetVirtualFolders();
                if (vfs != null)
                {
                    foreach (var vf in vfs)
                    {
                        if (!string.IsNullOrWhiteSpace(vf.Name))
                        {
                            libs.Add(new EditorSelectOption
                            {
                                Value = vf.ItemId ?? vf.Name,
                                Name = vf.Name,
                                IsEnabled = true
                            });
                        }
                    }
                }

                var allSeries = _plugin.LibraryManager?.GetItemList(new InternalItemsQuery
                {
                    IncludeItemTypes = new[] { "Series" },
                    Recursive = true,
                    IsVirtualItem = false
                }) ?? Array.Empty<BaseItem>();

                foreach (var item in allSeries.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    var idStr = item.InternalId.ToString();
                    var label = item.ProductionYear.HasValue ? $"{item.Name} ({item.ProductionYear})" : item.Name;
                    seriesMulti.Add(new EditorSelectOption { Value = idStr, Name = label, IsEnabled = true });
                    manualSeries.Add(new EditorSelectOption { Value = idStr, Name = label, IsEnabled = true });
                }
            }
            catch
            {
                // ignore
            }

            opts.LibrarySelectList = libs;
            opts.SeriesSelectList = seriesMulti;
            opts.ManualSeriesList = manualSeries;
        }

        private User[] GetAllUsers()
        {
            try
            {
                return _plugin.UserManager?.GetUserList(new UserQuery()) ?? Array.Empty<User>();
            }
            catch
            {
                return Array.Empty<User>();
            }
        }

        private void PopulateUserPermissionList(SubtitleOptions opts, PluginConfiguration cfg, LuminaLanguage lang)
        {
            var userOptions = new List<EditorSelectOption>();
            var users = GetAllUsers();
            var adminTag = LuminaLocalization.T("sub.perm.adminTag", lang);

            foreach (var user in users
                         .Where(u => u != null)
                         .OrderByDescending(u => SubtitlePermissionHelper.IsAdministrator(u, _plugin.UserManager))
                         .ThenBy(u => u.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                var normId = SubtitlePermissionHelper.NormalizeUserId(user);
                if (string.IsNullOrEmpty(normId))
                {
                    continue;
                }

                var isAdmin = SubtitlePermissionHelper.IsAdministrator(user, _plugin.UserManager);
                var name = string.IsNullOrWhiteSpace(user.Name) ? normId : user.Name;
                var displayName = isAdmin ? $"{name} ({adminTag})" : name;
                userOptions.Add(new EditorSelectOption
                {
                    Value = normId,
                    Name = displayName,
                    IsEnabled = true
                });
            }

            opts.UserSelectList = userOptions;
            opts.SubtitleAuthorizedUserIds = SubtitlePermissionHelper.BuildEffectiveAuthorizedUserIds(users, cfg, _plugin.UserManager);
        }

        private void PopulateManualEpisodeAndSubtitleLists(SubtitleOptions opts, LuminaLanguage lang)
        {
            var epList = new List<EditorSelectOption>
            {
                new EditorSelectOption { Value = string.Empty, Name = LuminaLocalization.T("sub.manualEpisode.all", lang), IsEnabled = true }
            };

            var subList = new List<EditorSelectOption>
            {
                new EditorSelectOption { Value = string.Empty, Name = LuminaLocalization.T("sub.manualTrack.auto", lang), IsEnabled = true }
            };

            if (long.TryParse(_manualSeriesId, out var seriesId) && seriesId > 0 && _plugin.LibraryManager != null)
            {
                try
                {
                    var eps = _plugin.LibraryManager.GetItemList(new InternalItemsQuery
                    {
                        IncludeItemTypes = new[] { "Episode" },
                        AncestorIds = new[] { seriesId },
                        Recursive = true,
                        IsVirtualItem = false
                    }) ?? Array.Empty<BaseItem>();

                    foreach (var ep in eps.OfType<Episode>()
                                 .OrderBy(e => e.ParentIndexNumber ?? 1)
                                 .ThenBy(e => e.IndexNumber ?? 0))
                    {
                        var label = $"S{(ep.ParentIndexNumber ?? 1):D2}E{(ep.IndexNumber ?? 0):D2} {ep.Name}";
                        epList.Add(new EditorSelectOption { Value = ep.InternalId.ToString(), Name = label, IsEnabled = true });
                    }
                }
                catch
                {
                    // ignore
                }
            }

            if (long.TryParse(_manualEpisodeId, out var episodeId) && episodeId > 0 && _plugin.SubtitleTranslationService != null)
            {
                try
                {
                    var tracks = _plugin.SubtitleTranslationService.ListEpisodeExternalSubtitles(episodeId);
                    foreach (var tr in tracks.Where(t => !t.IsTranslatedByLumina))
                    {
                        var origin = tr.IsExternal ? LuminaLocalization.T("sub.origin.external", lang) : LuminaLocalization.T("sub.origin.embedded", lang);
                        var langLabel = !string.IsNullOrWhiteSpace(tr.LanguageDisplayName)
                            ? LuminaLocalization.ToLocaleText(tr.LanguageDisplayName, lang)
                            : tr.Language;
                        var titlePart = !string.IsNullOrWhiteSpace(tr.Title) ? $" - {tr.Title}" : string.Empty;
                        subList.Add(new EditorSelectOption
                        {
                            Value = tr.Path,
                            Name = $"[{origin} {tr.Format}] {langLabel} ({tr.Language}){titlePart}" + (tr.IsExternal ? $" · {tr.FileName}" : $" · #{tr.StreamIndex}"),
                            IsEnabled = true
                        });
                    }
                }
                catch
                {
                    // ignore
                }
            }

            opts.ManualEpisodeList = epList;
            opts.ManualSubtitleTrackList = subList;

            if (epList.All(e => !string.Equals(e.Value, _manualEpisodeId, StringComparison.Ordinal)))
            {
                _manualEpisodeId = string.Empty;
                opts.ManualEpisodeId = string.Empty;
            }

            if (subList.All(s => !string.Equals(s.Value, _manualSubtitlePath, StringComparison.Ordinal)))
            {
                _manualSubtitlePath = string.Empty;
                opts.ManualSubtitlePath = string.Empty;
            }
        }

        private void ApplyOptionsToConfig(SubtitleOptions opts)
        {
            if (opts == null || _plugin.ConfigStore == null)
            {
                return;
            }

            _plugin.ConfigStore.Update(cfg =>
            {
                cfg.EnableSubtitleTranslation = opts.EnableSubtitleTranslation;
                if (Enum.TryParse<SubtitleApiProvider>(opts.SubtitleApiProvider, true, out var prov))
                {
                    cfg.SubtitleApiProvider = prov;
                }

                cfg.SubtitleApiBaseUrl = (opts.SubtitleApiBaseUrl ?? string.Empty).Trim();
                cfg.SubtitleApiKey = (opts.SubtitleApiKey ?? string.Empty).Trim();
                cfg.SubtitleModelName = (opts.SubtitleModelName ?? string.Empty).Trim();

                if (Enum.TryParse<ReasoningEffortLevel>(opts.SubtitleReasoningEffort, true, out var eff))
                {
                    cfg.SubtitleReasoningEffort = eff;
                }

                cfg.SubtitleThinkingBudgetTokens = opts.SubtitleThinkingBudgetTokens;
                cfg.SubtitleBatchSize = opts.SubtitleBatchSize;
                cfg.SubtitleTimeoutSeconds = opts.SubtitleTimeoutSeconds;
                cfg.SubtitleConcurrency = opts.SubtitleConcurrency;

                cfg.EnableExaSearch = opts.EnableExaSearch;
                cfg.ExaApiBaseUrl = (opts.ExaApiBaseUrl ?? string.Empty).Trim();
                cfg.ExaApiKey = (opts.ExaApiKey ?? string.Empty).Trim();
                cfg.ExaMaxResults = opts.ExaMaxResults;

                cfg.SubtitleTargetLanguage = (opts.SubtitleTargetLanguage ?? "zh-CN").Trim();
                if (Enum.TryParse<SubtitleOutputMode>(opts.SubtitleOutputMode, true, out var mode))
                {
                    cfg.SubtitleOutputMode = mode;
                }

                if (Enum.TryParse<SubtitleSourcePreference>(opts.SubtitleSourcePreference, true, out var srcPref))
                {
                    cfg.SubtitleSourcePreference = srcPref;
                }

                cfg.PreferredSourceLanguages = opts.PreferredSourceLanguages ?? string.Empty;
                cfg.OverwriteExistingTranslatedSubtitles = opts.OverwriteExistingTranslatedSubtitles;
                cfg.EnableAutoGlossaryExtraction = opts.EnableAutoGlossaryExtraction;
                if (Enum.TryParse<SubtitleAssStylePreset>(opts.SubtitleAssStylePreset, true, out var stylePreset))
                {
                    cfg.SubtitleAssStylePreset = stylePreset;
                }

                cfg.SubtitleConvertSrtToAssForStyle = opts.SubtitleConvertSrtToAssForStyle;
                cfg.SubtitleAssPrimaryFont = (opts.SubtitleAssPrimaryFont ?? string.Empty).Trim();
                cfg.SubtitleAssPrimaryFontSize = opts.SubtitleAssPrimaryFontSize;
                cfg.SubtitleAssPrimaryColor = PluginConfiguration.NormalizeHexColor(opts.SubtitleAssPrimaryColor, "#FFFFFF");
                cfg.SubtitleAssSecondaryColor = PluginConfiguration.NormalizeHexColor(opts.SubtitleAssSecondaryColor, "#D0D0D0");
                cfg.SubtitleAssOutlineColor = PluginConfiguration.NormalizeHexColor(opts.SubtitleAssOutlineColor, "#000000");
                cfg.SubtitleAssSecondaryScalePercent = opts.SubtitleAssSecondaryScalePercent;
                cfg.SubtitleAssOutlineWidth = opts.SubtitleAssOutlineWidth;
                cfg.SubtitleCustomPrompt = opts.SubtitleCustomPrompt ?? PluginConfiguration.DefaultSubtitlePrompt;

                cfg.EnableAutoSubtitleTranslate = opts.EnableAutoSubtitleTranslate;
                if (Enum.TryParse<AutoSubtitleScope>(opts.AutoSubtitleScope, true, out var scope))
                {
                    cfg.AutoSubtitleScope = scope;
                }

                cfg.AutoSubtitleSeriesIds = opts.AutoSubtitleSeriesIds ?? string.Empty;
                cfg.AutoSubtitleLibraryIds = opts.AutoSubtitleLibraryIds ?? string.Empty;

                var users = GetAllUsers();
                if (users.Length > 0)
                {
                    SubtitlePermissionHelper.ApplyAuthorizedUserSelection(opts.SubtitleAuthorizedUserIds, users, cfg, _plugin.UserManager);
                }
            });
        }

        public override Task<IPluginUIView> OnSaveCommand(string itemId, string commandId, string data)
        {
            if (ContentData is SubtitleOptions opts)
            {
                ApplyOptionsToConfig(opts);
                _statusMessage = LuminaLocalization.T("sub.msg.saved");
                _statusLevel = ItemStatus.Succeeded;
            }

            ContentData = BuildOptions();
            RaiseUIViewInfoChanged();
            return Task.FromResult<IPluginUIView>(this);
        }

        public override async Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            var posted = ContentData as SubtitleOptions;
            if (commandId == "ChangeAssStylePreset")
            {
                if (posted == null) return null;
                var preset = Enum.TryParse<SubtitleAssStylePreset>(posted.SubtitleAssStylePreset, true, out var p)
                    ? p
                    : SubtitleAssStylePreset.KeepOriginal;
                posted.IsStyledAssPreset = preset != SubtitleAssStylePreset.KeepOriginal;
                posted.IsCustomAssStyle = preset == SubtitleAssStylePreset.Custom;
                var lang = LuminaLocalization.GetCurrentLanguage();
                PopulateLibraryAndSeriesLists(posted, lang);
                PopulateUserPermissionList(posted, _plugin.ConfigStore?.CloneCurrent() ?? new PluginConfiguration(), lang);
                PopulateManualEpisodeAndSubtitleLists(posted, lang);
                PopulateManualPreview(posted, lang);
                return this;
            }

            if (commandId == "SelectManualSeries" || commandId == "SelectManualEpisode")
            {
                if (posted == null) return null;
                var seriesId = posted.ManualSeriesId ?? string.Empty;
                var episodeId = posted.ManualEpisodeId ?? string.Empty;
                var selectingSeries = commandId == "SelectManualSeries";
                if (selectingSeries
                    ? string.Equals(seriesId, _manualSeriesId, StringComparison.Ordinal)
                    : string.Equals(seriesId, _manualSeriesId, StringComparison.Ordinal) &&
                      string.Equals(episodeId, _manualEpisodeId, StringComparison.Ordinal))
                {
                    return null; // Opening/reselecting a dropdown must not rebuild the editor.
                }

                _manualSeriesId = seriesId;
                _manualEpisodeId = selectingSeries ? string.Empty : episodeId;
                _manualSubtitlePath = string.Empty;
                _manualSourceLanguage = string.IsNullOrWhiteSpace(posted.ManualSourceLanguage) ? "AUTO" : posted.ManualSourceLanguage;
                posted.ManualEpisodeId = _manualEpisodeId;
                posted.ManualSubtitlePath = string.Empty;
                PopulateManualEpisodeAndSubtitleLists(posted, LuminaLocalization.GetCurrentLanguage());

                // Preserve unsaved fields. The command response updates dependent dropdowns once;
                // sending UIViewInfoChanged as well would cause a second editor refresh/flicker.
                return this;
            }

            if (posted != null)
            {
                _manualSeriesId = posted.ManualSeriesId ?? string.Empty;
                _manualEpisodeId = posted.ManualEpisodeId ?? string.Empty;
                _manualSourceLanguage = string.IsNullOrWhiteSpace(posted.ManualSourceLanguage) ? "AUTO" : posted.ManualSourceLanguage;
                _manualSubtitlePath = posted.ManualSubtitlePath ?? string.Empty;
            }

            var svc = _plugin.SubtitleTranslationService;

            switch (commandId)
            {
                case "TestSubtitleApi":
                    if (posted != null)
                    {
                        ApplyOptionsToConfig(posted);
                    }

                    if (svc != null)
                    {
                        var (ok, msg) = await svc.TestLlmApiAsync(CancellationToken.None).ConfigureAwait(false);
                        _testApiMessage = msg;
                        _testApiLevel = ok ? ItemStatus.Succeeded : ItemStatus.Failed;
                    }
                    break;

                case "TestExaApi":
                    if (posted != null)
                    {
                        ApplyOptionsToConfig(posted);
                    }

                    if (svc != null)
                    {
                        var (ok, msg) = await svc.TestExaApiAsync(CancellationToken.None).ConfigureAwait(false);
                        _testExaMessage = msg;
                        _testExaLevel = ok ? ItemStatus.Succeeded : ItemStatus.Failed;
                    }
                    break;

                case "RunAutoSubtitleScan":
                    if (posted != null)
                    {
                        ApplyOptionsToConfig(posted);
                    }

                    svc?.StartAutoScanBackground();
                    _statusMessage = LuminaLocalization.T("sub.msg.autoStarted");
                    _statusLevel = ItemStatus.Succeeded;
                    break;

                case "PreviewManualSubtitle":
                    if (posted != null)
                    {
                        ApplyOptionsToConfig(posted);
                    }

                    if (svc == null)
                    {
                        _statusMessage = LuminaLocalization.T("sub.msg.notReady");
                        _statusLevel = ItemStatus.Failed;
                    }
                    else if (long.TryParse(_manualEpisodeId, out var previewEpId) && previewEpId > 0)
                    {
                        var lang = LuminaLocalization.GetCurrentLanguage();
                        _manualPreview = await svc.PreviewEpisodeTranslationAsync(new SubtitlePreviewRequest
                        {
                            EpisodeId = previewEpId,
                            SubtitlePath = string.IsNullOrWhiteSpace(_manualSubtitlePath) ? null : _manualSubtitlePath,
                            SourceLanguage = string.Equals(_manualSourceLanguage, "AUTO", StringComparison.OrdinalIgnoreCase) ? null : _manualSourceLanguage,
                            PreviewLineCount = 15
                        }, CancellationToken.None).ConfigureAwait(false);
                        _statusMessage = LuminaLocalization.ToLocaleText(_manualPreview.Message, lang);
                        _statusLevel = _manualPreview.Ok ? ItemStatus.Succeeded : ItemStatus.Failed;
                    }
                    else
                    {
                        _statusMessage = LuminaLocalization.T("sub.msg.previewSelectEp");
                        _statusLevel = ItemStatus.Warning;
                    }
                    break;

                case "ManualTranslateSubtitle":
                    if (posted != null)
                    {
                        ApplyOptionsToConfig(posted);
                    }

                    if (svc == null)
                    {
                        _statusMessage = LuminaLocalization.T("sub.msg.notReady");
                        _statusLevel = ItemStatus.Failed;
                    }
                    else if (long.TryParse(_manualEpisodeId, out var epId) && epId > 0)
                    {
                        var job = svc.StartManualEpisodeTranslation(new SubtitleJobRequest
                        {
                            EpisodeId = epId,
                            SubtitlePath = string.IsNullOrWhiteSpace(_manualSubtitlePath) ? null : _manualSubtitlePath,
                            SourceLanguage = string.Equals(_manualSourceLanguage, "AUTO", StringComparison.OrdinalIgnoreCase) ? null : _manualSourceLanguage,
                            TriggeredBy = "Manual-Plugin"
                        });
                        var failed = string.Equals(job.State, "Failed", StringComparison.OrdinalIgnoreCase);
                        _statusMessage = failed ? job.Stage : LuminaLocalization.Format("sub.msg.epSubmitted", job.EpisodeLabel);
                        _statusLevel = failed ? ItemStatus.Failed : ItemStatus.Succeeded;
                    }
                    else if (long.TryParse(_manualSeriesId, out var serId) && serId > 0)
                    {
                        var srcLang = string.Equals(_manualSourceLanguage, "AUTO", StringComparison.OrdinalIgnoreCase) ? null : _manualSourceLanguage;
                        var jobs = svc.StartManualSeriesTranslation(serId, sourceLanguage: srcLang);
                        _statusMessage = jobs.Count > 0
                            ? LuminaLocalization.Format("sub.msg.seriesSubmitted", jobs.Count)
                            : LuminaLocalization.T("sub.msg.noSubFound");
                        _statusLevel = jobs.Count > 0 ? ItemStatus.Succeeded : ItemStatus.None;
                    }
                    else
                    {
                        _statusMessage = LuminaLocalization.T("sub.msg.selectFirst");
                        _statusLevel = ItemStatus.None;
                    }
                    break;

                default:
                    return null;
            }

            ContentData = BuildOptions();
            RaiseUIViewInfoChanged();
            return this;
        }
    }
}
