using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Emby.Web.GenericEdit.Elements;
using Lumina.Emby;
using Lumina.Emby.Api;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.IntroSkip;
using Lumina.Emby.Search;
using Lumina.Emby.Subtitle;
using Lumina.Emby.UI;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Attributes;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Plugins.UI;
using MediaBrowser.Model.Plugins.UI.Views;
using MediaBrowser.Model.Plugins.UI.Views.Enums;
using MediaBrowser.Model.Querying;
using MediaBrowser.Model.Tasks;
using MediaBrowser.Model.Users;
using ConfigurationStore = Lumina.Emby.Configuration.ConfigurationStore;

var tests = new (string Name, Func<Task> Run)[]
{
    ("progress snapshots retain batch/line counts and exclude finished jobs", TestTracker),
    ("manual dropdown changes preserve edits and do not send duplicate refreshes", TestManualSelectors),
    ("background API exposes detailed progress and live summaries", TestActiveApi),
    ("manual jobs return queued immediately and report real batch progress", TestTranslationProgress),
    ("auto scan reports intermediate progress within an episode", TestAutoProgress),
    ("cancelled queued jobs leave the active list without releasing an unowned slot", TestQueuedCancellation),
    ("duplicate jobs do not remove the running job's source lock", TestDuplicateSource),
    ("DashboardDataService cold non-blocking warm-up, OverviewCacheUpdated, filtering/paging and folder enforcement", TestDashboardDataService),
    ("DashboardPageView idle overview, filtering/search/pageSize, series actions, SeriesEpisodesDialogView, OnDialogResult and Dispose", TestDashboardPageView),
    ("SeriesEpisodesDialogView pagination, admin vs non-admin actions and nested EpisodeTranslateDialogView", TestSeriesEpisodesDialogView),
    ("EpisodeTranslateDialogView Episode/Movie tracks, FilterEpisodeSubLang guard and OnOkCommand validation/submission", TestEpisodeTranslateDialogView),
    ("UserSubtitlePageController security/registration and UserSubtitlePageView search, dialogs and Web-UI non-collision", TestUserSubtitleControllerAndPageView),
    ("LogsPageView filtering, SelectedPageSize, reset, clear and zh-TW localization", TestLogsPageView),
    ("Audit regression guards: layout order, VisibleCondition, virtual User, dialog disposal, folder access, cache invalidation race, feedback levels and elapsed format", TestAuditBlockerAndPolishFixes),
    ("Plugin rename checks (Plugin.Name, page/dialog captions, task categories, PluginGuid) and legacy data folder migration", TestRenameAndLegacyDataMigration),
    ("PluginUpdateService offline mock HTTP: version compare, proxy fallback, validation rejects, install + backup + restart, auto-install, UpToDate and 12h task", TestPluginUpdateServiceOffline),
    ("DashboardPageView update UI integration & PluginUpdateDialogView lifecycle, validation, disposal and parent OnDialogResult", TestDashboardAndPluginUpdateDialogView),
    ("GenericUI session isolation guards: nested dialog Cancel preservation, idempotent double-click/close commands, PageId filter and OwnerDeviceId propagation", TestGenericUiSessionAndDialogLifecycleGuards),
    ("Feature 2: ASS bilingual style templates, sign preservation, SRT-to-ASS export, dry-run preview and EpisodeTranslateDialog/SubtitleSettings preview UI", TestAssStyleTemplatesAndDryRunPreview),
    ("Feature 3: Series glossary repository, prompt injection, AI extraction, manual edit protection and SeriesGlossaryDialogView workflow", TestSeriesGlossaryWorkflowAndDialog),
    ("Feature 5: Episode intro/outro manual timestamp parsing, validation, save/clear, non-admin guard and EpisodeIntroEditDialogView workflow", TestEpisodeIntroManualEditAndDialog),
    ("Feature 7: Multi-provider token usage extraction, 7-day/cumulative/per-model API usage stats, Dashboard 2-up cards and REST API permissions", TestApiUsageAnalyticsAndDashboardCards),
    ("Bugfix: IntroSkip skips existing episodes without duplicate logs or source overwrite, search UpsertBatch deduplicates unchanged items, and SubtitleNamePatcher patches safely", TestIntroSkipDeduplicationAndPatcherGuards)
};
var failures = 0;
foreach (var (name, run) in tests)
{
    try { await run(); Console.WriteLine($"PASS {name}"); }
    catch (Exception ex) { failures++; Console.Error.WriteLine($"FAIL {name}\n{ex}"); }
}
return failures == 0 ? 0 : 1;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static Task TestTracker()
{
    var tracker = new SubtitleProgressTracker();
    tracker.RegisterJob(new SubtitleJobSnapshot { JobId = "queued", EpisodeId = 2, Percent = 0 });
    tracker.RegisterJob(new SubtitleJobSnapshot
    {
        JobId = "running", EpisodeId = 1, SeriesName = "剧集", EpisodeLabel = "S01E01",
        State = "Running", Stage = "AI 翻译第 3/8 批", Percent = 41,
        CompletedBatches = 2, TotalBatches = 8, TranslatedLines = 10, TotalLines = 40
    });
    var snapshot = tracker.GetSnapshot();
    Check(snapshot.RunningCount == 1 && snapshot.QueuedCount == 1 && snapshot.ActiveCount == 2, "running/queued counts");
    Check(snapshot.ActiveJobs[0].JobId == "running", "running jobs should precede queued jobs");
    var job = tracker.GetActiveJobsForEpisode(1).Single();
    Check(job.CompletedBatches == 2 && job.TotalBatches == 8 && job.TranslatedLines == 10 && job.TotalLines == 40, "detailed progress was lost");
    job.Percent = 999;
    job.CompletedBatches = 999;
    Check(tracker.GetJob("running").Percent == 41 && tracker.GetJob("running").CompletedBatches == 2, "snapshot is not isolated");
    tracker.CompleteJob("queued", "Skipped", "已存在");
    Check(tracker.GetSnapshot().Percent == 70, "removing a finished job reset overall progress");
    Check(tracker.GetSnapshot().StatusMessage.Contains("AI 翻译第 3/8 批") && tracker.GetSnapshot().StatusMessage.Contains("41%"), "single job summary lacks concrete progress");
    tracker.CompleteJob("running", "Completed", outputFile: "translated.srt");
    Check(!tracker.GetSnapshot().IsRunning && tracker.GetSnapshot().ActiveCount == 0, "finished jobs remain active");
    Check(tracker.GetJob("running").Percent == 100 && tracker.GetJob("running").FinishedAt.HasValue, "terminal progress missing");
    Check(tracker.GetSnapshot().CompletedCount == 2 && tracker.GetSnapshot().Percent == 100, "completed/skipped count or final workload progress");
    tracker.RegisterJob(new SubtitleJobSnapshot { JobId = "next", State = "Queued", Percent = 0 });
    Check(tracker.GetSnapshot().Percent == 0, "new workload inherited old progress");
    tracker.CompleteJob("next", "Failed", errorMessage: "test failure");
    Check(!tracker.GetSnapshot().IsRunning && tracker.GetSnapshot().FailedCount == 1, "failed job remains active");
    return Task.CompletedTask;
}

static async Task TestManualSelectors()
{
    using var fixture = new Fixture();
    using var language = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);
    var plugin = new Plugin();
    SetPluginService(plugin, nameof(Plugin.LibraryManager), fixture.Library);
    var view = new SubtitleSettingsPageView(plugin);
    var options = (SubtitleOptions)view.ContentData;
    var refreshes = 0;
    view.UIViewInfoChanged += (_, _) => refreshes++;
    options.SubtitleApiBaseUrl = "https://unsaved.example/v1";
    options.SubtitleModelName = "unsaved-model";
    Check(await view.RunCommand("", "SelectManualSeries", "") == null, "opening an unchanged select should be a no-op");
    options.ManualSeriesId = "11";
    options.ManualSubtitlePath = "previous.srt";
    Check(await view.RunCommand("", "SelectManualSeries", "") == view, "selection response missing");
    Check(ReferenceEquals(view.ContentData, options), "selection replaced the entire options object");
    Check(options.SubtitleApiBaseUrl == "https://unsaved.example/v1" && options.SubtitleModelName == "unsaved-model", "unsaved settings were reset");
    Check(options.ManualEpisodeId == "" && options.ManualSubtitlePath == "", "dependent selections were not cleared");
    Check(options.ManualEpisodeList.Any(x => x.Value == "101" && x.IsEnabled), "episode options were not populated");
    Check(await view.RunCommand("", "SelectManualSeries", "") == null, "reselecting a series refreshes the form");
    options.ManualEpisodeId = "101";
    options.ManualSubtitlePath = "previous.srt";
    Check(await view.RunCommand("", "SelectManualEpisode", "") == view, "episode selection response missing");
    Check(options.ManualEpisodeId == "101" && options.ManualSubtitlePath == "", "episode/track selection mismatch");
    Check(await view.RunCommand("", "SelectManualEpisode", "") == null, "reselecting an episode refreshes the form");
    Check(refreshes == 0, "command response was accompanied by a second UI refresh event");
}

static Task TestActiveApi()
{
    using var fixture = new Fixture();
    using var language = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);
    var plugin = new Plugin();
    SetPluginService(plugin, nameof(Plugin.LibraryManager), fixture.Library);
    SetPluginService(plugin, nameof(Plugin.SubtitleTranslationService), fixture.Service);
    fixture.Service.ProgressTracker.RegisterJob(new SubtitleJobSnapshot
    {
        JobId = "api-job", SeriesId = 11, EpisodeId = 101, SeriesName = "剧集", EpisodeLabel = "S01E01",
        State = "Running", Stage = "AI 翻译第 4/8 批", Percent = 49, SourceFile = "episode.ja.srt",
        CompletedBatches = 3, TotalBatches = 8, TranslatedLines = 15, TotalLines = 40
    });
    var api = new LuminaEmbyApiService(null, null, null, null);
    var response = api.Get(new GetDashboardActiveRequest());
    var item = response.Items.Single();
    Check(item.JobId == "api-job" && item.EpisodeId == 101 && item.State == "Running", "job identity/state missing");
    Check(item.SourceFile == "episode.ja.srt" && item.CompletedBatches == 3 && item.TotalBatches == 8 && item.TranslatedLines == 15 && item.TotalLines == 40, "API dropped detailed progress");
    Check(response.SubtitlePercent == 49 && response.SubtitleRunningCount == 1 && response.SubtitleQueuedCount == 0, "live summary counts/percentage missing");
    Check(response.SubtitleStatusText.Contains("AI 翻译第 4/8 批"), "summary is only a generic translating label");
    fixture.Service.ProgressTracker.CompleteJob("api-job", "Completed");
    response = api.Get(new GetDashboardActiveRequest());
    Check(!response.SubtitleRunning && response.Items.Count == 0, "API remains running after completion");
    return Task.CompletedTask;
}

static async Task TestTranslationProgress()
{
    await using var server = new FakeLlmServer(blockFirst: true);
    using var fixture = new Fixture(server.BaseUrl);
    var updates = new ConcurrentQueue<SubtitleJobSnapshot>();
    fixture.Service.ProgressTracker.ProgressUpdated += (_, s) =>
    {
        foreach (var job in s.ActiveJobs.Concat(s.RecentJobs)) updates.Enqueue(job);
    };
    var initial = fixture.Service.StartManualEpisodeTranslation(new SubtitleJobRequest { EpisodeId = 101, SubtitlePath = fixture.SourcePath });
    Check(initial.State == "Queued" && initial.Percent == 0, "submission must return a queued snapshot");
    await server.FirstRequest.Task.WaitAsync(TimeSpan.FromSeconds(5));
    var running = fixture.Service.ProgressTracker.GetJob(initial.JobId);
    Check(running.State == "Running" && running.TotalBatches == 3 && running.TotalLines == 12 && running.TranslatedLines == 0, "initial batch progress incorrect");
    server.ReleaseFirst.TrySetResult();
    await WaitUntil(() => fixture.Service.ProgressTracker.GetJob(initial.JobId).FinishedAt.HasValue);
    var final = fixture.Service.ProgressTracker.GetJob(initial.JobId);
    Check(final.State == "Completed" && final.Percent == 100 && final.CompletedBatches == 3 && final.TranslatedLines == 12, "final progress incorrect");
    Check(updates.Any(j => j.JobId == initial.JobId && j.CompletedBatches == 1 && j.TranslatedLines == 5 && j.Percent < 100), "first completed batch was not reported");
    Check(updates.Any(j => j.JobId == initial.JobId && j.CompletedBatches == 2 && j.TranslatedLines == 10), "second completed batch was not reported");
    Check(updates.Any(j => j.JobId == initial.JobId && j.Stage.StartsWith("写入译文字幕")), "write stage missing");
    Check(updates.Any(j => j.JobId == initial.JobId && j.Stage.StartsWith("刷新 Emby")), "refresh stage missing");
    Check(File.Exists(Path.Combine(fixture.DirectoryPath, final.OutputFile)), "translated subtitle was not written");
    Check(server.RequestCount == 3, "unexpected LLM requests");
}

static async Task TestAutoProgress()
{
    await using var server = new FakeLlmServer(blockFirst: false);
    using var fixture = new Fixture(server.BaseUrl);
    fixture.Config.Update(c => { c.EnableAutoSubtitleTranslate = true; c.AutoSubtitleScope = AutoSubtitleScope.AllSeries; });
    var percentages = new List<double>();
    await fixture.Service.RunAutoScanAsync(new CallbackProgress(p => percentages.Add(p)), CancellationToken.None);
    Check(percentages.Any(p => p > 0 && p < 100), "scheduled progress only updates when an episode finishes");
    Check(percentages.Last() == 100 && percentages.Zip(percentages.Skip(1)).All(p => p.First <= p.Second), "scheduled progress should be monotonic and finish at 100");
    Check(fixture.Service.ProgressTracker.GetSnapshot().CompletedCount == 1 && server.RequestCount == 3, "auto scan did not complete its job");
}

static async Task TestQueuedCancellation()
{
    using var fixture = new Fixture();
    var sem = (SemaphoreSlim)typeof(SubtitleTranslationService).GetField("_concurrencySem", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixture.Service)!;
    await sem.WaitAsync();
    await sem.WaitAsync();
    fixture.Service.ProgressTracker.RegisterJob(new SubtitleJobSnapshot { JobId = "cancelled", EpisodeId = 101, State = "Queued" });
    using var cts = new CancellationTokenSource();
    cts.Cancel();
    var method = typeof(SubtitleTranslationService).GetMethod("ExecuteEpisodeJobAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
    await (Task)method.Invoke(fixture.Service, new object?[] { "cancelled", fixture.Episode, new SubtitleJobRequest { EpisodeId = 101 }, cts.Token, null })!;
    Check(fixture.Service.ProgressTracker.GetJob("cancelled").State == "Cancelled", "queued cancellation leaves the job running forever");
    Check(!fixture.Service.ProgressTracker.GetSnapshot().IsRunning && sem.CurrentCount == 0, "cancellation released an unowned slot");
    sem.Release(2);
}

static async Task TestDuplicateSource()
{
    await using var server = new FakeLlmServer(blockFirst: true);
    using var fixture = new Fixture(server.BaseUrl);
    var request = new SubtitleJobRequest { EpisodeId = 101, SubtitlePath = fixture.SourcePath };
    var first = fixture.Service.StartManualEpisodeTranslation(request);
    await server.FirstRequest.Task.WaitAsync(TimeSpan.FromSeconds(5));
    var second = fixture.Service.StartManualEpisodeTranslation(request);
    await WaitUntil(() => fixture.Service.ProgressTracker.GetJob(second.JobId).FinishedAt.HasValue);
    Check(fixture.Service.ProgressTracker.GetJob(second.JobId).State == "Skipped", "duplicate was not skipped");
    var third = fixture.Service.StartManualEpisodeTranslation(request);
    await WaitUntil(() => fixture.Service.ProgressTracker.GetJob(third.JobId).FinishedAt.HasValue);
    Check(fixture.Service.ProgressTracker.GetJob(third.JobId).State == "Skipped" && server.RequestCount == 1, "a duplicate removed another job's lock");
    server.ReleaseFirst.TrySetResult();
    await WaitUntil(() => fixture.Service.ProgressTracker.GetJob(first.JobId).FinishedAt.HasValue);
    Check(fixture.Service.ProgressTracker.GetJob(first.JobId).State == "Completed", "original job did not finish");
}

static async Task WaitUntil(Func<bool> predicate)
{
    var deadline = DateTime.UtcNow.AddSeconds(5);
    while (!predicate())
    {
        if (DateTime.UtcNow > deadline) throw new TimeoutException("background job did not finish");
        await Task.Delay(10);
    }
}

static async Task TestDashboardDataService()
{
    using var fx = new NativeUiFixture(blockLibraryScan: true);
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);
    DashboardDataService.ClearDashboardCache();

    var warmSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    void OnUpdated(object? s, EventArgs e) => warmSignal.TrySetResult();
    DashboardDataService.OverviewCacheUpdated += OnUpdated;
    try
    {
        var cold = DashboardDataService.GetDashboardOverviewImmediate(libraryFilter: "ALL", keyword: "", page: 1, pageSize: 6, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);
        Check(!cold.IsCacheReady && cold.IsCacheWarming, "Cold immediate query must return non-blocking warming snapshot");
        Check(cold.Libraries.Count == 0 && cold.Series.Count == 0, "Cold snapshot should have empty libraries/series until warmed");

        fx.ReleaseScan();
        await warmSignal.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(DashboardDataService.IsOverviewCacheReady, "Overview cache should be ready after OverviewCacheUpdated");

        var full = DashboardDataService.GetDashboardOverviewImmediate(libraryFilter: "ALL", keyword: "", page: 1, pageSize: 6, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);
        Check(full.IsCacheReady && full.Libraries.Count == 2 && full.TotalSeries == 8 && full.TotalPages == 2 && full.Series.Count == 6,
            $"Unexpected full overview: libs={full.Libraries.Count}, total={full.TotalSeries}, pages={full.TotalPages}, pageCount={full.Series.Count}");

        var dramaOnly = DashboardDataService.GetDashboardOverviewImmediate(libraryFilter: "1002", keyword: "", page: 1, pageSize: 6, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);
        Check(dramaOnly.Libraries.Count == 2 && dramaOnly.TotalFilteredSeries == 2 && dramaOnly.Series.All(s => s.LibraryId == "1002"),
            "Library filter must filter series while keeping all libraries available for dropdown");

        // Traditional Chinese query matching Simplified series name
        var tradSearch = DashboardDataService.GetDashboardOverviewImmediate(libraryFilter: "ALL", keyword: "芙莉蓮", page: 1, pageSize: 6, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);
        Check(tradSearch.TotalFilteredSeries == 1 && tradSearch.Series[0].SeriesId == 11, "Trad/Simp keyword search failed");

        // Active series should sort first
        fx.SubService.ProgressTracker.RegisterJob(new SubtitleJobSnapshot
        {
            JobId = "sort-active",
            SeriesId = 22,
            EpisodeId = 202,
            SeriesName = "风骚律师",
            EpisodeLabel = "S01E01",
            State = "Running",
            Stage = "AI 翻译第 1/2 批",
            Percent = 50
        });
        var sorted = DashboardDataService.GetDashboardOverviewImmediate(libraryFilter: "ALL", keyword: "", page: 1, pageSize: 6, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);
        Check(sorted.Series[0].SeriesId == 22 && sorted.Series[0].IsActive, "Active series must be sorted first");
        fx.SubService.ProgressTracker.CompleteJob("sort-active", "Completed");

        // SearchTranslatableMedia user folder enforcement
        var restrictedResults = DashboardDataService.SearchTranslatableMedia(fx.AllowedRestrictedUser, keyword: "", limit: 30, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);
        Check(restrictedResults.Count > 0 && restrictedResults.All(r => r.LibraryId == "1001"),
            $"Restricted user saw unauthorized folders: {string.Join(",", restrictedResults.Select(r => r.LibraryId))}");
        Check(restrictedResults.Any(r => r.ItemType == "Series" && r.ItemId == 11) && restrictedResults.Any(r => r.ItemType == "Movie" && r.ItemId == 501),
            "Restricted user should see allowed Series and Movie");

        var restrictedDramaSearch = DashboardDataService.SearchTranslatableMedia(fx.AllowedRestrictedUser, keyword: "绝命毒师", limit: 30, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);
        Check(restrictedDramaSearch.Count == 0, "Restricted user must not see series from disallowed library when searching");

        var noFolderResults = DashboardDataService.SearchTranslatableMedia(fx.NoFoldersUser, keyword: "", limit: 30, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);
        Check(noFolderResults.Count == 0, "User with EnableAllFolders=false and empty EnabledFolders must receive 0 results");

        var adminResults = DashboardDataService.SearchTranslatableMedia(fx.AdminUser, keyword: "", limit: 30, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);
        Check(adminResults.Any(r => r.LibraryId == "1001") && adminResults.Any(r => r.LibraryId == "1002"), "Unrestricted admin should see all libraries");
    }
    finally
    {
        DashboardDataService.OverviewCacheUpdated -= OnUpdated;
    }
}

static async Task TestDashboardPageView()
{
    using var fx = new NativeUiFixture(blockLibraryScan: true);
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);
    DashboardDataService.ClearDashboardCache();

    // GenericEdit container & Web-UI compatibility guards
    var defaultOpts = new DashboardOptions();
    Check(defaultOpts.CreateEditContainer() != null, "DashboardOptions.CreateEditContainer failed");
    Check(defaultOpts.StopDetectionButton.CommandId == "StopIntroDetection" && defaultOpts.StopDetectionButton.IsVisible, "StopIntroDetection must remain visible");
    Check(defaultOpts.NextSeriesPageButton.CommandId == "DashboardNextPage" && defaultOpts.NextSeriesPageButton.IsVisible, "DashboardNextPage must remain visible");
    Check(typeof(DashboardOptions).GetProperty(nameof(DashboardOptions.StopDetectionButton))!.GetCustomAttribute<VisibleConditionAttribute>() == null, "StopDetectionButton must not have VisibleCondition");
    Check(typeof(DashboardOptions).GetProperty(nameof(DashboardOptions.NextSeriesPageButton))!.GetCustomAttribute<VisibleConditionAttribute>() == null, "NextSeriesPageButton must not have VisibleCondition");

    using var view = new DashboardPageView(fx.Plugin) { User = fx.AdminUserDto };
    Check(!view.ShowSave && !view.AllowSave && view.SubCaption == "仪表盘", "Dashboard page view metadata wrong");
    var opts = (DashboardOptions)view.ContentData;
    Check(opts.LibraryProgressList.Count == 1 && opts.LibraryProgressList[0].Status == ItemStatus.InProgress, "Cold view should show InProgress loading row");
    Check(!opts.LibraryProgressList[0].SecondaryText.Contains("Web 端会自动加载"), "Old idle Web placeholder must be removed");

    var warmed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var refreshCount = 0;
    void OnViewChanged(object? s, EventArgs e)
    {
        refreshCount++;
        warmed.TrySetResult();
    }
    view.UIViewInfoChanged += OnViewChanged;

    fx.ReleaseScan();
    await warmed.Task.WaitAsync(TimeSpan.FromSeconds(5));

    // Reset counter after async warm-up push
    refreshCount = 0;
    opts = (DashboardOptions)view.ContentData;
    Check(opts.DetectionStatus.Status == ItemStatus.Succeeded, "Idle takeover-on DetectionStatus should be Succeeded");
    Check(opts.LibraryProgressList.Count == 2, $"Expected 2 libraries, got {opts.LibraryProgressList.Count}");
    var animeLib = opts.LibraryProgressList.Single(l => l.PrimaryText == "动漫库");
    Check(animeLib.HasPercentage && animeLib.SecondaryText.Contains("已解析") && animeLib.SecondaryText.Contains("字幕") && animeLib.SecondaryText.Contains("已译"),
        $"Rich library stats missing: {animeLib.SecondaryText}");
    Check(opts.SeriesProgressList.Count == 6 && opts.SeriesProgressList.All(s => s.PrimaryText.Contains('[')),
        "ALL library filter should show [LibraryName] suffix on series rows");

    // Unchanged AutoPostBack guards -> null no-op
    Check(await view.RunCommand("", "FilterLibrary", "") == null, "Unchanged FilterLibrary must return null");
    Check(await view.RunCommand("", "ChangeDashboardPageSize", "") == null, "Unchanged ChangeDashboardPageSize must return null");

    // Filter to single library via simulated JSON postback object lacking [Browsable(false)] lists
    view.ContentData = new DashboardOptions { SelectedLibraryFilter = "1002", LibraryFilterList = new(), SeriesPageSizeList = new() };
    Check(await view.RunCommand("", "FilterLibrary", "") == view, "FilterLibrary change should return view");
    opts = (DashboardOptions)view.ContentData;
    Check(opts.LibraryFilterList.Count == 3 && opts.SeriesPageSizeList.Count == 4, "Select lists must repopulate after postback");
    Check(opts.SeriesProgressList.Count == 2 && opts.SeriesProgressList.All(s => !s.PrimaryText.Contains("[剧集库]")),
        "Single-library filter must omit redundant [LibraryName] suffix");

    // Back to ALL + pageSize 12 + Trad/Simp search + ClearSeriesSearch
    opts.SelectedLibraryFilter = "ALL";
    Check(await view.RunCommand("", "FilterLibrary", "") == view, "Reset FilterLibrary to ALL failed");
    opts = (DashboardOptions)view.ContentData;
    opts.SelectedSeriesPageSize = "12";
    Check(await view.RunCommand("", "ChangeDashboardPageSize", "") == view, "ChangeDashboardPageSize failed");
    opts = (DashboardOptions)view.ContentData;
    Check(opts.SeriesProgressList.Count == 8, $"Page size 12 should display all 8 series, got {opts.SeriesProgressList.Count}");

    opts.SeriesSearchKeyword = "芙莉蓮";
    Check(await view.RunCommand("", "SearchSeries", "") == view, "SearchSeries failed");
    opts = (DashboardOptions)view.ContentData;
    Check(opts.SeriesProgressList.Count == 1 && opts.SeriesProgressList[0].PrimaryText.Contains("葬送的芙莉莲"), "Trad/Simp SearchSeries failed");

    Check(await view.RunCommand("", "ClearSeriesSearch", "") == view, "ClearSeriesSearch failed");
    opts = (DashboardOptions)view.ContentData;
    Check(opts.SeriesSearchKeyword == "" && opts.SeriesProgressList.Count == 8, "ClearSeriesSearch did not restore full list");

    // ToggleAutoSeries
    Check(await view.RunCommand("", "ToggleAutoSeries:11", "") == view, "ToggleAutoSeries failed");
    opts = (DashboardOptions)view.ContentData;
    var frierenRow = opts.SeriesProgressList.Single(x => x.PrimaryText.Contains("葬送的芙莉莲"));
    Check(frierenRow.Toggle != null && frierenRow.Toggle.IsChecked && opts.HasOperationFeedback && opts.SubtitleStatus.StatusText.Contains("自动 1 部"),
        "ToggleAutoSeries did not update toggle, feedback, and auto count");

    // OpenSeriesDetails returns wired SeriesEpisodesDialogView
    var detailsView = await view.RunCommand("", "OpenSeriesDetails:11", "");
    Check(detailsView is SeriesEpisodesDialogView, $"OpenSeriesDetails must return SeriesEpisodesDialogView, got {detailsView?.GetType().Name ?? "null"}");
    using var seriesDlg = (SeriesEpisodesDialogView)detailsView!;
    Check(seriesDlg.SeriesId == 11, $"Expected SeriesId 11, got {seriesDlg.SeriesId}");

    // Mutate inside SeriesEpisodesDialogView and verify DashboardPageView.OnDialogResult
    Check(await seriesDlg.RunCommand("", "ToggleSeriesAutoFromDialog", "") == seriesDlg, "Toggle inside SeriesEpisodesDialogView failed");
    Check(seriesDlg.HasMutated && !string.IsNullOrWhiteSpace(seriesDlg.LastFeedbackMessage), "SeriesEpisodesDialogView should record mutation and feedback");
    Check(refreshCount == 0, $"Synchronous Dashboard commands must not emit duplicate UIViewInfoChanged (got {refreshCount})");

    view.OnDialogResult(seriesDlg, completedOk: false, data: null);
    opts = (DashboardOptions)view.ContentData;
    Check(refreshCount >= 1 && refreshCount <= 2, $"OnDialogResult must raise UIViewInfoChanged (got {refreshCount})");
    Check(opts.HasOperationFeedback && opts.OperationFeedbackStatus.StatusText == seriesDlg.LastFeedbackMessage,
        $"OnDialogResult did not propagate SeriesEpisodesDialogView.LastFeedbackMessage: {opts.OperationFeedbackStatus.StatusText}");

    // TranslateSeries + ActiveTasksList
    fx.SubService.ProgressTracker.RegisterJob(new SubtitleJobSnapshot
    {
        JobId = "dash-active",
        SeriesId = 11,
        EpisodeId = 101,
        SeriesName = "葬送的芙莉莲",
        LibraryName = "动漫库",
        EpisodeLabel = "S01E01",
        State = "Running",
        Stage = "AI 翻译第 2/4 批",
        Percent = 55,
        CompletedBatches = 1,
        TotalBatches = 4,
        TranslatedLines = 10,
        TotalLines = 40
    });
    Check(await view.RunCommand("", "TranslateSeries:11", "") == view, "TranslateSeries failed");
    opts = (DashboardOptions)view.ContentData;
    Check(opts.HasOperationFeedback && opts.HasActiveTasks && opts.ActiveTasksList.Any(a => a.HasPercentage && a.PercentComplete == 55),
        "TranslateSeries or ActiveTasksList rendering failed");
    fx.SubService.ProgressTracker.CompleteJob("dash-active", "Completed");

    // Dispose unsubscribes cleanly
    view.Dispose();
    var afterDispose = refreshCount;
    DashboardDataService.RefreshDashboardCacheInBackground(fx.Plugin);
    await WaitUntil(() => !DashboardDataService.IsOverviewCacheWarming);
    await Task.Delay(50);
    Check(refreshCount == afterDispose, "Disposed DashboardPageView must not react to OverviewCacheUpdated");
}

static async Task TestSeriesEpisodesDialogView()
{
    using var fx = new NativeUiFixture(blockLibraryScan: false, pagedSeriesEpisodeCount: 25);
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);

    // 1. Admin dialog with 25 episodes -> 2 pages
    using var adminDlg = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 13, allowAdminActions: true, user: fx.AdminUserDto);
    var adminOpts = (SeriesEpisodesDialogOptions)adminDlg.ContentData;
    Check(adminOpts.CreateEditContainer() != null, "SeriesEpisodesDialogOptions.CreateEditContainer failed");
    Check(adminDlg.ViewOptions.DialogSize == DialogSize.MediumTall && !adminDlg.AllowOk && adminDlg.AllowCancel, "Dialog options wrong");
    Check(adminOpts.ShowAdminActions && adminOpts.ToggleAutoButton.IsVisible, "Admin dialog must show ToggleAutoButton");
    Check(adminOpts.HasMultiplePages && adminOpts.EpisodesList.Count == 20 && adminOpts.NextPageButton.IsEnabled && !adminOpts.PrevPageButton.IsEnabled,
        $"Expected page 1 of 2 with 20 episodes, got count={adminOpts.EpisodesList.Count}, multi={adminOpts.HasMultiplePages}");

    Check(await adminDlg.RunCommand("", "SeriesDialogNextPage", "") == adminDlg, "SeriesDialogNextPage failed");
    adminOpts = (SeriesEpisodesDialogOptions)adminDlg.ContentData;
    Check(adminOpts.EpisodesList.Count == 5 && adminOpts.PrevPageButton.IsEnabled && !adminOpts.NextPageButton.IsEnabled,
        $"Expected page 2 with 5 episodes, got {adminOpts.EpisodesList.Count}");

    Check(await adminDlg.RunCommand("", "SeriesDialogPrevPage", "") == adminDlg, "SeriesDialogPrevPage failed");
    adminOpts = (SeriesEpisodesDialogOptions)adminDlg.ContentData;
    Check(adminOpts.EpisodesList.Count == 20, "Returning to page 1 failed");

    // 2. Single-page series hides pagination buttons
    using var singlePageDlg = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: true, user: fx.AdminUserDto);
    var singleOpts = (SeriesEpisodesDialogOptions)singlePageDlg.ContentData;
    Check(!singleOpts.HasMultiplePages && !singleOpts.PrevPageButton.IsVisible && !singleOpts.NextPageButton.IsVisible,
        "Single-page series should hide pagination controls");

    // 3. Non-admin dialog hides ToggleAutoButton and rejects admin toggle
    using var userDlg = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: false, user: fx.AllowedRestrictedUserDto);
    var userOpts = (SeriesEpisodesDialogOptions)userDlg.ContentData;
    Check(!userOpts.ShowAdminActions && !userOpts.ToggleAutoButton.IsVisible, "Non-admin dialog must hide ToggleAutoButton");
    Check(await userDlg.RunCommand("", "ToggleSeriesAutoFromDialog", "") == userDlg, "Rejected non-admin toggle should refresh with error feedback");
    userOpts = (SeriesEpisodesDialogOptions)userDlg.ContentData;
    Check(!userDlg.HasMutated && userOpts.HasFeedback && userOpts.FeedbackStatus.Status == ItemStatus.Failed,
        "Non-admin ToggleSeriesAutoFromDialog must fail without mutating");

    // 4. Nested EpisodeTranslateDialogView opening + OnDialogResult
    var nested = await userDlg.RunCommand("", "OpenEpisodeTranslate:101", "");
    Check(nested is EpisodeTranslateDialogView, $"OpenEpisodeTranslate must return EpisodeTranslateDialogView, got {nested?.GetType().Name ?? "null"}");
    using var epDlg = (EpisodeTranslateDialogView)nested!;
    Check(epDlg.EpisodeId == 101, "Nested EpisodeTranslateDialogView episodeId mismatch");

    var dlgChanged = false;
    userDlg.UIViewInfoChanged += (_, _) => dlgChanged = true;
    await epDlg.OnOkCommand("", "OK", "");
    userDlg.OnDialogResult(epDlg, completedOk: true, data: null);
    Check(dlgChanged && userDlg.HasMutated && !string.IsNullOrWhiteSpace(userDlg.LastFeedbackMessage),
        "SeriesEpisodesDialogView.OnDialogResult did not propagate nested dialog submission");
}

static async Task TestEpisodeTranslateDialogView()
{
    using var fx = new NativeUiFixture(blockLibraryScan: false);
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);

    // 1. Episode with external (ja + en) and embedded (#3 en) tracks
    using var epDlg = new EpisodeTranslateDialogView(fx.Plugin, episodeId: 101, user: fx.AllowedRestrictedUserDto);
    var epOpts = (EpisodeTranslateDialogOptions)epDlg.ContentData;
    Check(epOpts.CreateEditContainer() != null, "EpisodeTranslateDialogOptions.CreateEditContainer failed");
    Check(epDlg.AllowOk && epDlg.AllowCancel && epOpts.HasTranslatableTracks && epOpts.HasTranslatedTracks, "Episode dialog should have translatable and translated tracks");
    Check(epOpts.SourceTrackList.Count == 3, $"Expected 3 tracks (2 ext + 1 emb), got {epOpts.SourceTrackList.Count}");
    Check(epOpts.SourceTrackList.Any(t => t.Name.StartsWith("[外挂]")), "External track crisp label missing");
    Check(epOpts.SourceTrackList.Any(t => t.Name.StartsWith("[内嵌 #3]")), "Embedded track crisp label missing");

    var refreshes = 0;
    epDlg.UIViewInfoChanged += (_, _) => refreshes++;

    // Unchanged FilterEpisodeSubLang returns null (no-op)
    Check(await epDlg.RunCommand("", "FilterEpisodeSubLang", "") == null, "Unchanged FilterEpisodeSubLang must return null");

    // Changed FilterEpisodeSubLang via fresh deserialized postback object repopulates all select lists
    epDlg.ContentData = new EpisodeTranslateDialogOptions
    {
        SelectedSourceLanguage = "en",
        TargetLanguage = "zh-TW",
        SourceLanguageList = new(),
        SourceTrackList = new(),
        TargetLanguageList = new(),
        OutputModeList = new()
    };
    Check(await epDlg.RunCommand("", "FilterEpisodeSubLang", "") == epDlg, "Changed FilterEpisodeSubLang must return dialog view");
    epOpts = (EpisodeTranslateDialogOptions)epDlg.ContentData;
    Check(epOpts.SourceLanguageList.Count >= 3 && epOpts.TargetLanguageList.Count >= 8 && epOpts.OutputModeList.Count == 3,
        "Postback must repopulate all [Browsable(false)] select lists");
    Check(epOpts.SourceTrackList.Count == 2 && epOpts.SourceTrackList.All(o => !o.Name.Contains("(ja)") && (o.Name.Contains("英语") || o.Name.Contains("(en"))),
        $"Expected 2 English tracks after filtering, got [{string.Join("; ", epOpts.SourceTrackList.Select(o => o.Name))}]");
    Check(refreshes == 0, "FilterEpisodeSubLang must not send duplicate UIViewInfoChanged");

    // 2. Unauthorized user throws EmbyUserException on OnOkCommand
    using var deniedDlg = new EpisodeTranslateDialogView(fx.Plugin, episodeId: 101, user: fx.DeniedUserDto);
    var threwDenied = false;
    try { await deniedDlg.OnOkCommand("", "OK", ""); }
    catch (EmbyUserException ex) { threwDenied = !string.IsNullOrWhiteSpace(ex.Message); }
    Check(threwDenied, "Unauthorized user must throw EmbyUserException on OnOkCommand");

    // 3. Episode with no translatable tracks throws EmbyUserException on OnOkCommand
    using var noTrackDlg = new EpisodeTranslateDialogView(fx.Plugin, episodeId: 103, user: fx.AdminUserDto);
    var threwNoTrack = false;
    try { await noTrackDlg.OnOkCommand("", "OK", ""); }
    catch (EmbyUserException ex) { threwNoTrack = !string.IsNullOrWhiteSpace(ex.Message); }
    Check(threwNoTrack, "Episode with no tracks must throw EmbyUserException on OnOkCommand");

    // 4. Authorized submission for Movie succeeds
    using var movieDlg = new EpisodeTranslateDialogView(fx.Plugin, episodeId: 501, user: fx.AllowedRestrictedUserDto);
    var movieOpts = (EpisodeTranslateDialogOptions)movieDlg.ContentData;
    Check(movieOpts.HasTranslatableTracks && movieOpts.SourceTrackList.Count == 1, "Movie dialog should find external subtitle track");
    await movieDlg.OnOkCommand("", "OK", "");
    Check(movieDlg.SubmittedJob != null && !movieDlg.SubmittedFailed && !string.IsNullOrWhiteSpace(movieDlg.ResultMessage),
        $"Movie translation submission failed: {movieDlg.ResultMessage}");
}

static async Task TestUserSubtitleControllerAndPageView()
{
    using var fx = new NativeUiFixture(blockLibraryScan: false);
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);

    // 1. Controller registration & PluginPageInfo flags
    var controller = fx.Plugin.UIPageControllers.OfType<UserSubtitlePageController>().SingleOrDefault();
    Check(controller != null, "UserSubtitlePageController must be registered in Plugin.UIPageControllers");
    var info = controller!.PageInfo;
    Check(info.EnableInUserMenu && !info.EnableInMainMenu && !info.IsMainConfigPage,
        $"PageInfo flags wrong: EnableInUserMenu={info.EnableInUserMenu}, EnableInMainMenu={info.EnableInMainMenu}, IsMainConfigPage={info.IsMainConfigPage}");

    // 2. IPluginPageSecurity allow/deny
    var createdView = await controller.CreateDefaultPageView();
    Check(createdView is UserSubtitlePageView, "CreateDefaultPageView must return UserSubtitlePageView");
    using var userView = (UserSubtitlePageView)createdView;

    var threwSec = false;
    try { await controller.CheckIsUserAuthorised(fx.DeniedUserDto, userView); }
    catch (SecurityException) { threwSec = true; }
    Check(threwSec, "Unauthorized user must be rejected with SecurityException");

    await controller.CheckIsUserAuthorised(fx.AllowedRestrictedUserDto, userView);
    Check(userView.User?.Id == fx.AllowedRestrictedUserDto.Id, "CheckIsUserAuthorised must bind User to view");

    // 3. Web-UI non-collision SubCaption check in both ZhCn and ZhTw
    Check(!string.Equals(userView.SubCaption, "字幕翻译", StringComparison.Ordinal) && !string.Equals(userView.SubCaption, "字幕翻譯", StringComparison.Ordinal),
        $"UserSubtitlePageView.SubCaption collides with admin Subtitle tab: {userView.SubCaption}");
    using (LuminaLocalization.UseLanguage(LuminaLanguage.ZhTw))
    {
        Check(!string.Equals(userView.SubCaption, "字幕翻译", StringComparison.Ordinal) && !string.Equals(userView.SubCaption, "字幕翻譯", StringComparison.Ordinal),
            $"ZhTw UserSubtitlePageView.SubCaption collides with admin Subtitle tab: {userView.SubCaption}");
    }

    var opts = (UserSubtitleOptions)userView.ContentData;
    Check(opts.CreateEditContainer() != null, "UserSubtitleOptions.CreateEditContainer failed");
    Check(opts.MediaResultsList.Count >= 2 && opts.MediaResultsList.All(item => !item.PrimaryText.Contains("绝命毒师")),
        "UserSubtitlePageView must honor user folder restrictions");

    // 4. Search + Clear + Open Series & Movie dialogs + OnDialogResult
    opts.SearchKeyword = "千与千寻";
    Check(await userView.RunCommand("", "UserSubSearch", "") == userView, "UserSubSearch failed");
    opts = (UserSubtitleOptions)userView.ContentData;
    Check(opts.MediaResultsList.Count == 1 && opts.MediaResultsList[0].PrimaryText.Contains("千与千寻"),
        $"Expected Movie search result '千与千寻', got {opts.MediaResultsList.Count}");

    var movieDlgView = await userView.RunCommand("", "UserSubOpenEpisode:501", "");
    Check(movieDlgView is EpisodeTranslateDialogView, "UserSubOpenEpisode must return EpisodeTranslateDialogView");
    using var movieDlg = (EpisodeTranslateDialogView)movieDlgView!;
    await movieDlg.OnOkCommand("", "OK", "");

    var userViewChanged = false;
    userView.UIViewInfoChanged += (_, _) => userViewChanged = true;
    userView.OnDialogResult(movieDlg, completedOk: true, data: null);
    opts = (UserSubtitleOptions)userView.ContentData;
    Check(userViewChanged && opts.HasFeedback, "UserSubtitlePageView.OnDialogResult must surface feedback and raise UIViewInfoChanged");

    Check(await userView.RunCommand("", "UserSubClear", "") == userView, "UserSubClear failed");
    opts = (UserSubtitleOptions)userView.ContentData;
    Check(opts.SearchKeyword == "" && opts.MediaResultsList.Count >= 2, "UserSubClear did not restore recent accessible media");

    var seriesDlgView = await userView.RunCommand("", "UserSubOpenSeries:11", "");
    Check(seriesDlgView is SeriesEpisodesDialogView, "UserSubOpenSeries must return SeriesEpisodesDialogView");
    using var nonAdminSeriesDlg = (SeriesEpisodesDialogView)seriesDlgView!;
    Check(!((SeriesEpisodesDialogOptions)nonAdminSeriesDlg.ContentData).ShowAdminActions,
        "Series dialog opened from UserSubtitlePageView must have allowAdminActions=false");
}

static async Task TestLogsPageView()
{
    InMemorySqliteShim.EnsureRegistered();
    var tempDir = Path.Combine(Path.GetTempPath(), "lumina-logs-reg-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempDir);
    try
    {
        using var repo = new ProcessingLogRepository(tempDir, null);
        for (var i = 1; i <= 20; i++)
        {
            var cat = i % 3 == 0 ? LogCategory.Subtitle : (i % 3 == 1 ? LogCategory.IntroSkip : LogCategory.Search);
            var res = i % 4 == 0 ? LogResult.Failed : (i % 4 == 1 ? LogResult.Success : LogResult.Skipped);
            repo.AddLog(cat, res, $"测试剧集 {i}", $"处理日志内容 {i}", "动漫库", i, i * 10, $"S01E{i:D2}", durationMs: 1400);
        }

        var plugin = new Plugin();
        TestHelpers.SetPluginService(plugin, nameof(Plugin.LogRepository), repo);

        using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);
        var defaultOpts = new LogsOptions();
        Check(defaultOpts.CreateEditContainer() != null, "LogsOptions.CreateEditContainer failed");

        using var view = new LogsPageView(plugin);
        Check(!view.ShowSave && !view.AllowSave && view.SubCaption == "处理日志", "LogsPageView metadata wrong");

        var refreshes = 0;
        view.UIViewInfoChanged += (_, _) => refreshes++;

        var opts = (LogsOptions)view.ContentData;
        Check(opts.LogItemsList.Count == 15 && !opts.PrevPageButton.IsEnabled && opts.NextPageButton.IsEnabled, "Initial logs page should show 15 items");
        Check(opts.LogItemsList[0].Tag != null && opts.LogItemsList[0].Tag.Text.Contains(" · "), "Log item should have module + result badge");
        Check(opts.LogItemsList[0].SecondaryText.Contains("耗时 1.4s"), $"Log duration missing: {opts.LogItemsList[0].SecondaryText}");

        // Unchanged AutoPostBack guards -> null no-op
        Check(await view.RunCommand("", "FilterLogs", "") == null, "Unchanged FilterLogs must return null");
        Check(await view.RunCommand("", "ChangeLogsPageSize", "") == null, "Unchanged ChangeLogsPageSize must return null");

        // Change page size to 30 via fresh postback options
        view.ContentData = new LogsOptions { SelectedPageSize = "30", CategoryFilterList = new(), ResultFilterList = new(), PageSizeList = new() };
        Check(await view.RunCommand("", "ChangeLogsPageSize", "") == view, "ChangeLogsPageSize to 30 failed");
        opts = (LogsOptions)view.ContentData;
        Check(opts.LogItemsList.Count == 20 && opts.SelectedPageSize == "30" && !opts.NextPageButton.IsEnabled, "Page size 30 did not load all 20 items");
        Check(opts.CategoryFilterList.Count == 4 && opts.ResultFilterList.Count == 5 && opts.PageSizeList.Count == 3, "Logs select lists must repopulate on postback");

        // Filter by category = Subtitle
        opts.SelectedCategory = "Subtitle";
        Check(await view.RunCommand("", "FilterLogs", "") == view, "FilterLogs by Subtitle failed");
        opts = (LogsOptions)view.ContentData;
        Check(opts.LogItemsList.Count == 6 && opts.LogItemsList.All(x => x.Tag.Text.StartsWith("字幕翻译 · ")), $"Expected 6 Subtitle entries, got {opts.LogItemsList.Count}");

        // zh-TW localization check
        using (LuminaLocalization.UseLanguage(LuminaLanguage.ZhTw))
        {
            Check(view.SubCaption == "處理記錄", $"Unexpected ZhTw Logs SubCaption: {view.SubCaption}");
            Check(await view.RunCommand("", "RefreshLogs", "") == view, "RefreshLogs in ZhTw failed");
            opts = (LogsOptions)view.ContentData;
            Check(opts.LogItemsList[0].Tag.Text.StartsWith("字幕翻譯 · "), $"ZhTw log badge missing: {opts.LogItemsList[0].Tag.Text}");
            Check(opts.ResetFilterButton.Caption == "清空篩選" && opts.PageSizeList[0].Name == "15 筆/頁", "ZhTw logs controls not localized");
        }

        // ResetLogsFilter restores all 20
        Check(await view.RunCommand("", "ResetLogsFilter", "") == view, "ResetLogsFilter failed");
        opts = (LogsOptions)view.ContentData;
        Check(opts.SelectedCategory == "ALL" && opts.SelectedResult == "ALL" && opts.SearchKeyword == "" && opts.LogItemsList.Count == 20, "ResetLogsFilter failed");

        // ClearLogs empties repository
        Check(await view.RunCommand("", "ClearLogs", "") == view, "ClearLogs failed");
        opts = (LogsOptions)view.ContentData;
        Check(opts.LogItemsList.Count == 1 && opts.LogItemsList[0].PrimaryText == "暂无记录", "ClearLogs did not clear list");
        Check(refreshes == 0, $"Logs synchronous commands must not emit duplicate UIViewInfoChanged (got {refreshes})");
    }
    finally
    {
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }
}

static async Task TestAuditBlockerAndPolishFixes()
{
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);

    // 1. BLOCKER 1 & POLISH 2: DashboardOptions contiguous 3-status order & explicit [VisibleCondition] on captions
    {
        var dashProps = typeof(DashboardOptions)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(p => p.GetCustomAttribute<System.ComponentModel.BrowsableAttribute>()?.Browsable != false)
            .OrderBy(p => p.MetadataToken)
            .Select(p => p.Name)
            .ToList();

        var idxDet = dashProps.IndexOf(nameof(DashboardOptions.DetectionStatus));
        var idxSub = dashProps.IndexOf(nameof(DashboardOptions.SubtitleStatus));
        var idxSearch = dashProps.IndexOf(nameof(DashboardOptions.SearchIndexStatus));
        var idxProg = dashProps.IndexOf(nameof(DashboardOptions.OverallProgress));
        var idxActCap = dashProps.IndexOf(nameof(DashboardOptions.ActiveCaption));
        var idxActList = dashProps.IndexOf(nameof(DashboardOptions.ActiveTasksList));

        Check(idxDet >= 0 && idxSub == idxDet + 1 && idxSearch == idxSub + 1,
            $"DashboardOptions 3 status cards must be contiguous (got det={idxDet}, sub={idxSub}, search={idxSearch})");
        Check(idxProg > idxSearch && idxActCap > idxSearch && idxActList > idxSearch,
            $"OverallProgress/ActiveCaption/ActiveTasksList must follow SearchIndexStatus (got search={idxSearch}, prog={idxProg}, cap={idxActCap}, list={idxActList})");

        var dashCapCond = typeof(DashboardOptions).GetProperty(nameof(DashboardOptions.ActiveCaption))!
            .GetCustomAttribute<VisibleConditionAttribute>();
        Check(dashCapCond != null, "DashboardOptions.ActiveCaption must declare [VisibleCondition]");
        Check(new DashboardOptions().CreateEditContainer() != null, "DashboardOptions.CreateEditContainer failed after layout/VisibleCondition update");

        var userCapCond = typeof(UserSubtitleOptions).GetProperty(nameof(UserSubtitleOptions.ActiveJobsCaption))!
            .GetCustomAttribute<VisibleConditionAttribute>();
        Check(userCapCond != null, "UserSubtitleOptions.ActiveJobsCaption must declare [VisibleCondition]");
        Check(new UserSubtitleOptions().CreateEditContainer() != null, "UserSubtitleOptions.CreateEditContainer failed after VisibleCondition update");
    }

    // 2. BLOCKER 3: Polymorphic IPluginUIView.User dispatch on UserSubtitlePageView
    {
        using var fx = new NativeUiFixture(blockLibraryScan: false);
        var baseUserProp = typeof(PluginPageViewBase).GetProperty(nameof(PluginPageViewBase.User))!;
        Check(baseUserProp.GetSetMethod()!.IsVirtual && !baseUserProp.GetSetMethod()!.IsFinal,
            "PluginPageViewBase.User must be virtual");

        using var polyView = new UserSubtitlePageView(fx.Plugin);
        var initialOpts = (UserSubtitleOptions)polyView.ContentData;
        Check(initialOpts.MediaResultsList.Count == 1 && initialOpts.MediaResultsList[0].PrimaryText == "暂无可浏览媒体",
            "Unbound UserSubtitlePageView should show empty state before User assignment");

        IPluginUIView uiView = polyView;
        uiView.User = fx.AllowedRestrictedUserDto;
        var boundOpts = (UserSubtitleOptions)polyView.ContentData;
        Check(boundOpts.MediaResultsList.Count >= 2 &&
              boundOpts.MediaResultsList.All(i => !i.PrimaryText.Contains("绝命毒师")) &&
              boundOpts.MediaResultsList.All(i => i.PrimaryText != "暂无可浏览媒体"),
            "Setting IPluginUIView.User must dispatch polymorphically to UserSubtitlePageView.User and refresh media list");
    }

    // 3. BLOCKER 4: SeriesEpisodesDialogView unsubscribes on OnCancelCommand/Cancel and parent OnDialogResult disposes dialog
    {
        using var fx = new NativeUiFixture(blockLibraryScan: false);
        DashboardDataService.ClearDashboardCache();

        void TriggerProgressTick(string jobId, int pct)
        {
            fx.SubService.ProgressTracker.RegisterJob(new SubtitleJobSnapshot
            {
                JobId = jobId,
                SeriesId = 11,
                EpisodeId = 101,
                SeriesName = "葬送的芙莉莲",
                LibraryName = "动漫库",
                EpisodeLabel = "S01E01",
                State = "Running",
                Stage = $"AI 翻译第 {pct}/100 批",
                Percent = pct
            });
            fx.SubService.ProgressTracker.CompleteJob(jobId, "Completed");
        }

        // 3a. OnCancelCommand unsubscribes while preserving HasMutated/LastFeedbackMessage/LastFeedbackLevel
        var cancelCmdDlg = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: true, user: fx.AdminUserDto);
        var cancelCmdTicks = 0;
        cancelCmdDlg.UIViewInfoChanged += (_, _) => cancelCmdTicks++;
        TriggerProgressTick("tick-open-1", 10);
        Check(cancelCmdTicks > 0, "Open SeriesEpisodesDialogView should receive progress updates");
        Check(await cancelCmdDlg.RunCommand("", "ToggleSeriesAutoFromDialog", "") == cancelCmdDlg, "Toggle before OnCancelCommand failed");
        await cancelCmdDlg.OnCancelCommand();
        Check(cancelCmdDlg.HasMutated && !string.IsNullOrWhiteSpace(cancelCmdDlg.LastFeedbackMessage) && cancelCmdDlg.LastFeedbackLevel == ItemStatus.Succeeded,
            "OnCancelCommand must preserve HasMutated/LastFeedbackMessage/LastFeedbackLevel for parent OnDialogResult");
        cancelCmdTicks = 0;
        TriggerProgressTick("tick-after-oncancel", 20);
        Check(cancelCmdTicks == 0, $"SeriesEpisodesDialogView leaked ProgressUpdated subscription after OnCancelCommand (ticks={cancelCmdTicks})");

        // 3b. Cancel unsubscribes cleanly
        var cancelDlg = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: true, user: fx.AdminUserDto);
        var cancelTicks = 0;
        cancelDlg.UIViewInfoChanged += (_, _) => cancelTicks++;
        await cancelDlg.Cancel();
        TriggerProgressTick("tick-after-cancel", 30);
        Check(cancelTicks == 0, $"SeriesEpisodesDialogView leaked ProgressUpdated subscription after Cancel (ticks={cancelTicks})");

        // 3c. DashboardPageView.OnDialogResult disposes dialog
        using var dashView = new DashboardPageView(fx.Plugin) { User = fx.AdminUserDto };
        var dashChildDlg = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: true, user: fx.AdminUserDto);
        var dashChildTicks = 0;
        dashChildDlg.UIViewInfoChanged += (_, _) => dashChildTicks++;
        dashView.OnDialogResult(dashChildDlg, completedOk: false, data: null);
        TriggerProgressTick("tick-after-dash-result", 40);
        Check(dashChildTicks == 0, $"DashboardPageView.OnDialogResult did not dispose dialog (ticks={dashChildTicks})");

        // 3d. UserSubtitlePageView.OnDialogResult disposes dialog
        using var userView = new UserSubtitlePageView(fx.Plugin, fx.AllowedRestrictedUserDto);
        var userChildDlg = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: false, user: fx.AllowedRestrictedUserDto);
        var userChildTicks = 0;
        userChildDlg.UIViewInfoChanged += (_, _) => userChildTicks++;
        userView.OnDialogResult(userChildDlg, completedOk: false, data: null);
        TriggerProgressTick("tick-after-user-result", 50);
        Check(userChildTicks == 0, $"UserSubtitlePageView.OnDialogResult did not dispose dialog (ticks={userChildTicks})");
    }

    // 4. BLOCKER 5 & POLISH 4: Non-admin folder-access enforcement & elapsed >= 60s formatting
    {
        using var fx = new NativeUiFixture(blockLibraryScan: false);

        // 4a. CanUserAccessSeries / CanUserAccessItem / GetSeriesDetails
        Check(DashboardDataService.CanUserAccessSeries(fx.AllowedRestrictedUser, 11, fx.Plugin), "Restricted user should access allowed series 11");
        Check(!DashboardDataService.CanUserAccessSeries(fx.AllowedRestrictedUser, 21, fx.Plugin), "Restricted user must NOT access disallowed series 21");
        Check(!DashboardDataService.CanUserAccessSeries(fx.NoFoldersUser, 11, fx.Plugin), "NoFoldersUser must NOT access series 11");
        Check(DashboardDataService.CanUserAccessSeries(fx.AdminUser, 21, fx.Plugin), "AdminUser should access series 21");

        var deniedDetails = DashboardDataService.GetSeriesDetails(21, LuminaLanguage.ZhCn, fx.Plugin, fx.AllowedRestrictedUser);
        Check(deniedDetails.Episodes.Count == 0 && deniedDetails.TotalEpisodes == 0 && deniedDetails.TranslatableEpisodesCount == 0 &&
              deniedDetails.SeriesName != "绝命毒师" && deniedDetails.LibraryName != "剧集库",
            $"GetSeriesDetails leaked unauthorized series metadata/episodes: name={deniedDetails.SeriesName}, lib={deniedDetails.LibraryName}, eps={deniedDetails.Episodes.Count}");

        var noFolderDetails = DashboardDataService.GetSeriesDetails(11, LuminaLanguage.ZhCn, fx.Plugin, fx.NoFoldersUser);
        Check(noFolderDetails.Episodes.Count == 0 && noFolderDetails.SeriesName != "葬送的芙莉莲",
            "GetSeriesDetails must return empty snapshot for NoFoldersUser");

        var allowedDetails = DashboardDataService.GetSeriesDetails(11, LuminaLanguage.ZhCn, fx.Plugin, fx.AllowedRestrictedUser);
        Check(allowedDetails.SeriesName == "葬送的芙莉莲" && allowedDetails.Episodes.Count == 2,
            "GetSeriesDetails must allow authorized series for restricted user");

        // 4b. SeriesEpisodesDialogView rejects TranslateSeriesFromDialog & OpenEpisodeTranslate on unauthorized series/episode
        using var unauthSerDlg = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 21, allowAdminActions: false, user: fx.AllowedRestrictedUserDto);
        var unauthOpts = (SeriesEpisodesDialogOptions)unauthSerDlg.ContentData;
        Check(!unauthOpts.DynamicTitle.Contains("绝命毒师") && !unauthOpts.TranslateSeriesButton.IsEnabled,
            "Unauthorized SeriesEpisodesDialogView must not leak title or enable TranslateSeriesButton");

        Check(await unauthSerDlg.RunCommand("", "TranslateSeriesFromDialog", "") == unauthSerDlg,
            "Unauthorized TranslateSeriesFromDialog should return dialog with failure feedback");
        unauthOpts = (SeriesEpisodesDialogOptions)unauthSerDlg.ContentData;
        Check(!unauthSerDlg.HasMutated && unauthSerDlg.LastFeedbackLevel == ItemStatus.Failed &&
              unauthOpts.HasFeedback && unauthOpts.FeedbackStatus.Status == ItemStatus.Failed &&
              fx.SubService.ProgressTracker.GetActiveJobsForEpisode(201).Count == 0,
            "Unauthorized TranslateSeriesFromDialog must deny without mutating or queueing jobs");

        var threwOpenUnauthEp = false;
        try { await unauthSerDlg.RunCommand("", "OpenEpisodeTranslate:201", ""); }
        catch (EmbyUserException) { threwOpenUnauthEp = true; }
        Check(threwOpenUnauthEp, "Unauthorized OpenEpisodeTranslate must throw EmbyUserException");

        // 4c. UserSubtitlePageView rejects opening unauthorized series/episode directly
        using var restrictedPage = new UserSubtitlePageView(fx.Plugin, fx.AllowedRestrictedUserDto);
        var threwPageSeries = false;
        try { await restrictedPage.RunCommand("", "UserSubOpenSeries:21", ""); }
        catch (EmbyUserException) { threwPageSeries = true; }
        Check(threwPageSeries, "UserSubOpenSeries on unauthorized series must throw EmbyUserException");

        var threwPageEp = false;
        try { await restrictedPage.RunCommand("", "UserSubOpenEpisode:201", ""); }
        catch (EmbyUserException) { threwPageEp = true; }
        Check(threwPageEp, "UserSubOpenEpisode on unauthorized episode must throw EmbyUserException");

        // 4d. GetActiveSubtitleJobs folder filtering + UserSubtitlePageView elapsed >= 60s formatting
        fx.SubService.ProgressTracker.RegisterJob(new SubtitleJobSnapshot
        {
            JobId = "job-allowed-1001",
            SeriesId = 11,
            EpisodeId = 101,
            SeriesName = "葬送的芙莉莲",
            LibraryName = "动漫库",
            EpisodeLabel = "S01E01",
            State = "Running",
            Stage = "AI 翻译第 2/4 批",
            Percent = 50,
            StartedAt = DateTimeOffset.UtcNow.AddSeconds(-125)
        });
        fx.SubService.ProgressTracker.RegisterJob(new SubtitleJobSnapshot
        {
            JobId = "job-denied-1002",
            SeriesId = 21,
            EpisodeId = 201,
            SeriesName = "绝命毒师",
            LibraryName = "剧集库",
            EpisodeLabel = "S01E01",
            State = "Running",
            Stage = "AI 翻译第 1/2 批",
            Percent = 30,
            StartedAt = DateTimeOffset.UtcNow.AddSeconds(-20)
        });

        try
        {
            var restrictedJobs = DashboardDataService.GetActiveSubtitleJobs(language: LuminaLanguage.ZhCn, plugin: fx.Plugin, user: fx.AllowedRestrictedUser);
            Check(restrictedJobs.Count == 1 && restrictedJobs[0].JobId == "job-allowed-1001",
                $"GetActiveSubtitleJobs leaked unauthorized library jobs: [{string.Join(",", restrictedJobs.Select(j => j.JobId))}]");

            var noFolderJobs = DashboardDataService.GetActiveSubtitleJobs(language: LuminaLanguage.ZhCn, plugin: fx.Plugin, user: fx.NoFoldersUser);
            Check(noFolderJobs.Count == 0, "GetActiveSubtitleJobs must return 0 jobs for NoFoldersUser");

            var adminJobs = DashboardDataService.GetActiveSubtitleJobs(language: LuminaLanguage.ZhCn, plugin: fx.Plugin, user: fx.AdminUser);
            Check(adminJobs.Count == 2, $"Admin should see both active jobs, got {adminJobs.Count}");

            Check(await restrictedPage.RunCommand("", "UserSubRefresh", "") == restrictedPage, "UserSubRefresh failed");
            var pageOpts = (UserSubtitleOptions)restrictedPage.ContentData;
            Check(pageOpts.HasActiveJobs && pageOpts.ActiveJobsList.Count == 1 &&
                  pageOpts.ActiveJobsList[0].PrimaryText.Contains("葬送的芙莉莲") &&
                  !pageOpts.ActiveJobsList[0].PrimaryText.Contains("绝命毒师"),
                "UserSubtitlePageView.ActiveJobsList must show only accessible library jobs");
            Check(pageOpts.StatusCard.StatusText.Contains("1 项"),
                $"UserSubtitlePageView.StatusCard leaked unauthorized job count: {pageOpts.StatusCard.StatusText}");
            Check(pageOpts.ActiveJobsList[0].SecondaryText.Contains("已用 2m") &&
                  !pageOpts.ActiveJobsList[0].SecondaryText.Contains("已用 125s"),
                $"UserSubtitlePageView must format elapsed >= 60s with dash.elapsedMin: {pageOpts.ActiveJobsList[0].SecondaryText}");

            // Complete allowed job so only disallowed job remains active -> restricted user sees ready state & 0 active jobs
            fx.SubService.ProgressTracker.CompleteJob("job-allowed-1001", "Completed");
            Check(await restrictedPage.RunCommand("", "UserSubRefresh", "") == restrictedPage, "UserSubRefresh after completing allowed job failed");
            pageOpts = (UserSubtitleOptions)restrictedPage.ContentData;
            Check(!pageOpts.HasActiveJobs && pageOpts.ActiveJobsList.Count == 0 && pageOpts.StatusCard.Status == ItemStatus.Succeeded,
                $"Hidden job in disallowed library leaked into StatusCard/ActiveJobsList: status={pageOpts.StatusCard.Status}, text={pageOpts.StatusCard.StatusText}");
        }
        finally
        {
            fx.SubService.ProgressTracker.CompleteJob("job-allowed-1001", "Completed");
            fx.SubService.ProgressTracker.CompleteJob("job-denied-1002", "Completed");
        }
    }

    // 5. POLISH 1: Mid-flight cache invalidation generation counter & follow-up refresh
    {
        var scan1Entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scan1Release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scan2Entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scan2Release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scanCount = 0;

        using var fx = new NativeUiFixture(blockLibraryScan: false, onSeriesScan: () =>
        {
            var n = Interlocked.Increment(ref scanCount);
            if (n == 1)
            {
                scan1Entered.TrySetResult();
                scan1Release.Task.Wait(TimeSpan.FromSeconds(5));
            }
            else if (n == 2)
            {
                scan2Entered.TrySetResult();
                scan2Release.Task.Wait(TimeSpan.FromSeconds(5));
            }
        });

        DashboardDataService.ClearDashboardCache();
        var updatedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnCacheUpdated(object? s, EventArgs e) => updatedTcs.TrySetResult();
        DashboardDataService.OverviewCacheUpdated += OnCacheUpdated;
        try
        {
            var cold = DashboardDataService.GetDashboardOverviewImmediate(language: LuminaLanguage.ZhCn, plugin: fx.Plugin);
            Check(!cold.IsCacheReady && cold.IsCacheWarming, "Expected cold warming snapshot");

            await scan1Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

            // Invalidate mid-flight while scan #1 is running
            DashboardDataService.InvalidateDashboardCache();
            scan1Release.TrySetResult();

            // Follow-up scan #2 must automatically start, and scan #1 must NOT have stamped LastCacheBuiltAt fresh
            await scan2Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Check(DashboardDataService.LastCacheBuiltAt == null,
                "Mid-flight invalidated scan #1 must NOT stamp _cacheBuiltAt as fresh");
            Check(Volatile.Read(ref scanCount) == 2,
                $"Expected follow-up scan #2 after mid-flight invalidation, got scanCount={Volatile.Read(ref scanCount)}");

            scan2Release.TrySetResult();
            await updatedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await WaitUntil(() => !DashboardDataService.IsOverviewCacheWarming);
            Check(DashboardDataService.LastCacheBuiltAt.HasValue && DashboardDataService.IsOverviewCacheReady,
                "Follow-up scan #2 must stamp _cacheBuiltAt fresh once generation stabilizes");
        }
        finally
        {
            scan1Release.TrySetResult();
            scan2Release.TrySetResult();
            DashboardDataService.OverviewCacheUpdated -= OnCacheUpdated;
        }
    }

    // 6. POLISH 3: Benign RefreshSeriesDialog non-leak & feedback level propagation to both parents
    {
        using var fx = new NativeUiFixture(blockLibraryScan: false);
        DashboardDataService.ClearDashboardCache();
        // Warm cache synchronously so DashboardPageView starts cleanly
        DashboardDataService.GetDashboardOverview(forceRefresh: true, allowBlockingBuild: true, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);

        using var cleanUserView = new UserSubtitlePageView(fx.Plugin, fx.AllowedRestrictedUserDto);
        using var cleanDashView = new DashboardPageView(fx.Plugin) { User = fx.AdminUserDto };

        // 6a. Benign RefreshSeriesDialog keeps feedback inside dialog and does NOT leak onto parent
        var refreshDlg1 = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: false, user: fx.AllowedRestrictedUserDto);
        Check(await refreshDlg1.RunCommand("", "RefreshSeriesDialog", "") == refreshDlg1, "RefreshSeriesDialog failed");
        var refreshOpts = (SeriesEpisodesDialogOptions)refreshDlg1.ContentData;
        Check(refreshOpts.HasFeedback && refreshOpts.FeedbackStatus.StatusText.Contains("已刷新"),
            "RefreshSeriesDialog should still display feedback inside the dialog");
        Check(string.IsNullOrEmpty(refreshDlg1.LastFeedbackMessage) && !refreshDlg1.HasMutated,
            $"Benign RefreshSeriesDialog must not set LastFeedbackMessage (got '{refreshDlg1.LastFeedbackMessage}')");

        cleanUserView.OnDialogResult(refreshDlg1, completedOk: false, data: null);
        Check(!((UserSubtitleOptions)cleanUserView.ContentData).HasFeedback,
            "Benign RefreshSeriesDialog leaked feedback onto UserSubtitlePageView");

        var refreshDlg2 = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: true, user: fx.AdminUserDto);
        await refreshDlg2.RunCommand("", "RefreshSeriesDialog", "");
        cleanDashView.OnDialogResult(refreshDlg2, completedOk: false, data: null);
        Check(!((DashboardOptions)cleanDashView.ContentData).HasOperationFeedback,
            "Benign RefreshSeriesDialog leaked feedback onto DashboardPageView");

        // 6b. Failed SeriesEpisodesDialogView feedback propagates ItemStatus.Failed (not hardcoded Succeeded/None)
        var failedDlg1 = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: false, user: fx.AllowedRestrictedUserDto);
        await failedDlg1.RunCommand("", "ToggleSeriesAutoFromDialog", "");
        Check(failedDlg1.LastFeedbackLevel == ItemStatus.Failed && !string.IsNullOrWhiteSpace(failedDlg1.LastFeedbackMessage),
            "Failed dialog action must expose LastFeedbackLevel == Failed");

        cleanUserView.OnDialogResult(failedDlg1, completedOk: false, data: null);
        var userOptsAfterFail = (UserSubtitleOptions)cleanUserView.ContentData;
        Check(userOptsAfterFail.HasFeedback && userOptsAfterFail.FeedbackStatus.Status == ItemStatus.Failed,
            $"UserSubtitlePageView must propagate LastFeedbackLevel=Failed (got {userOptsAfterFail.FeedbackStatus.Status})");

        var failedDlg2 = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: false, user: fx.AllowedRestrictedUserDto);
        await failedDlg2.RunCommand("", "ToggleSeriesAutoFromDialog", "");
        cleanDashView.OnDialogResult(failedDlg2, completedOk: false, data: null);
        var dashOptsAfterFail = (DashboardOptions)cleanDashView.ContentData;
        Check(dashOptsAfterFail.HasOperationFeedback && dashOptsAfterFail.OperationFeedbackStatus.Status == ItemStatus.Failed,
            $"DashboardPageView must propagate LastFeedbackLevel=Failed (got {dashOptsAfterFail.OperationFeedbackStatus.Status})");

        // 6c. EpisodeTranslateDialogView with SubmittedFailed propagates ItemStatus.Failed
        var unauthEpDlg1 = new EpisodeTranslateDialogView(fx.Plugin, episodeId: 201, user: fx.AllowedRestrictedUserDto);
        var epFailedThrew = false;
        try { await unauthEpDlg1.OnOkCommand("", "OK", ""); }
        catch (EmbyUserException) { epFailedThrew = true; }
        Check(epFailedThrew && unauthEpDlg1.SubmittedFailed && !string.IsNullOrWhiteSpace(unauthEpDlg1.ResultMessage),
            "EpisodeTranslateDialogView submitting unauthorized folder item must set SubmittedFailed=true and throw EmbyUserException");

        using var userViewForEpFail = new UserSubtitlePageView(fx.Plugin, fx.AllowedRestrictedUserDto);
        userViewForEpFail.OnDialogResult(unauthEpDlg1, completedOk: false, data: null);
        var epFailUserOpts = (UserSubtitleOptions)userViewForEpFail.ContentData;
        Check(epFailUserOpts.HasFeedback && epFailUserOpts.FeedbackStatus.Status == ItemStatus.Failed,
            $"UserSubtitlePageView must propagate EpisodeTranslateDialogView.SubmittedFailed (got {epFailUserOpts.FeedbackStatus.Status})");

        var unauthEpDlg2 = new EpisodeTranslateDialogView(fx.Plugin, episodeId: 201, user: fx.AllowedRestrictedUserDto);
        try { await unauthEpDlg2.OnOkCommand("", "OK", ""); } catch (EmbyUserException) { }
        using var dashViewForEpFail = new DashboardPageView(fx.Plugin) { User = fx.AdminUserDto };
        dashViewForEpFail.OnDialogResult(unauthEpDlg2, completedOk: false, data: null);
        var epFailDashOpts = (DashboardOptions)dashViewForEpFail.ContentData;
        Check(epFailDashOpts.HasOperationFeedback && epFailDashOpts.OperationFeedbackStatus.Status == ItemStatus.Failed,
            $"DashboardPageView must propagate EpisodeTranslateDialogView.SubmittedFailed (got {epFailDashOpts.OperationFeedbackStatus.Status})");
    }
}

static Task TestRenameAndLegacyDataMigration()
{
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);
    using var fx = new NativeUiFixture(blockLibraryScan: false);

    // 1. Plugin identity & GUID preservation
    Check(fx.Plugin.Name == "Lumina", $"Plugin.Name must be 'Lumina', got '{fx.Plugin.Name}'");
    Check(Plugin.PluginGuid == new Guid("7e3c91a4-6b28-4d5f-a812-3f9e4c7b2d15"), $"PluginGuid changed: {Plugin.PluginGuid}");
    Check(fx.Plugin.Id == Plugin.PluginGuid, "Plugin.Id must match Plugin.PluginGuid");

    var mainController = fx.Plugin.UIPageControllers.OfType<MainPageController>().Single();
    Check(mainController.PageInfo.DisplayName == "Lumina", $"MainPageController.PageInfo.DisplayName must be 'Lumina', got '{mainController.PageInfo.DisplayName}'");

    // 2. All page & dialog views expose Caption == "Lumina"
    using var dashView = new DashboardPageView(fx.Plugin);
    using var subView = new SubtitleSettingsPageView(fx.Plugin);
    using var logsView = new LogsPageView(fx.Plugin);
    using var searchView = new SearchSettingsPageView(fx.Plugin);
    using var introView = new IntroSkipSettingsPageView(fx.Plugin);
    using var userSubView = new UserSubtitlePageView(fx.Plugin, fx.AllowedRestrictedUserDto);
    using var seriesDlg = new SeriesEpisodesDialogView(fx.Plugin, seriesId: 11, allowAdminActions: true, user: fx.AdminUserDto);
    using var epDlg = new EpisodeTranslateDialogView(fx.Plugin, episodeId: 101, user: fx.AdminUserDto);
    using var updDlg = new PluginUpdateDialogView(fx.Plugin, user: fx.AdminUserDto);

    foreach (var v in new IPluginUIView[] { dashView, subView, logsView, searchView, introView, userSubView, seriesDlg, epDlg, updDlg })
    {
        Check(v.Caption == "Lumina", $"{v.GetType().Name}.Caption must be 'Lumina', got '{v.Caption}'");
    }

    // 3. All scheduled tasks expose Category == "Lumina"
    IScheduledTask[] tasks =
    {
        new IntroDetectionTask(),
        new RebuildSearchIndexTask(),
        new SubtitleTranslationTask(),
        new PluginUpdateCheckTask()
    };
    foreach (var task in tasks)
    {
        Check(task.Category == "Lumina", $"{task.GetType().Name}.Category must be 'Lumina', got '{task.Category}'");
    }

    // 4. Legacy data folder migration: copies config.json + .db, preserves legacy folder, idempotent
    var tempRoot = Path.Combine(Path.GetTempPath(), "lumina-migrate-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempRoot);
    try
    {
        var legacyDir = Path.Combine(tempRoot, "Lumina.Emby");
        var targetDir = Path.Combine(tempRoot, "Lumina");
        Directory.CreateDirectory(Path.Combine(legacyDir, "sub"));

        var legacyConfigContent = "{\"EnableAutoUpdateCheck\":true,\"SubtitleModelName\":\"migrated-model\"}";
        var legacyDbBytes = Encoding.UTF8.GetBytes("SQLITE-MOCK-DB-PAYLOAD");
        File.WriteAllText(Path.Combine(legacyDir, "config.json"), legacyConfigContent);
        File.WriteAllBytes(Path.Combine(legacyDir, "logs.db"), legacyDbBytes);
        File.WriteAllText(Path.Combine(legacyDir, "sub", "cache.db"), "nested-cache");

        var migratedFirst = PluginEntryPoint.MigrateLegacyDataFolderIfNeeded(targetDir, tempRoot);
        Check(migratedFirst, "First legacy migration must return true");
        Check(File.Exists(Path.Combine(targetDir, "config.json")) && File.ReadAllText(Path.Combine(targetDir, "config.json")) == legacyConfigContent,
            "Migrated config.json content mismatch");
        Check(File.Exists(Path.Combine(targetDir, "logs.db")) && File.ReadAllBytes(Path.Combine(targetDir, "logs.db")).SequenceEqual(legacyDbBytes),
            "Migrated logs.db content mismatch");
        Check(File.Exists(Path.Combine(targetDir, "sub", "cache.db")), "Nested legacy file was not migrated");
        Check(Directory.Exists(legacyDir) && File.Exists(Path.Combine(legacyDir, "config.json")) && File.Exists(Path.Combine(legacyDir, "logs.db")),
            "Legacy Lumina.Emby folder and its files must remain intact after migration");

        // Modify target config and re-run migration -> idempotent no-op
        File.WriteAllText(Path.Combine(targetDir, "config.json"), "{\"SubtitleModelName\":\"newer-model\"}");
        var migratedSecond = PluginEntryPoint.MigrateLegacyDataFolderIfNeeded(targetDir, tempRoot);
        Check(!migratedSecond, "Second migration call must be an idempotent no-op");
        Check(File.ReadAllText(Path.Combine(targetDir, "config.json")).Contains("newer-model"),
            "Idempotent migration must not overwrite existing target config.json");

        // 4b. Symlink skipping + partial migration resume + stale .migrate.tmp cleanup + config.json copied last
        var safeRoot = Path.Combine(tempRoot, "safe-migrate");
        var safeLegacy = Path.Combine(safeRoot, "Lumina.Emby");
        var safeTarget = Path.Combine(safeRoot, "Lumina");
        var outsideDir = Path.Combine(tempRoot, "outside-secret");
        Directory.CreateDirectory(Path.Combine(safeLegacy, "sub"));
        Directory.CreateDirectory(outsideDir);
        var outsideFile = Path.Combine(outsideDir, "secret.txt");
        File.WriteAllText(outsideFile, "TOP-SECRET");
        File.WriteAllText(Path.Combine(safeLegacy, "config.json"), "{\"SubtitleModelName\":\"safe-config\"}");
        File.WriteAllText(Path.Combine(safeLegacy, "logs.db"), "legacy-logs");
        File.WriteAllText(Path.Combine(safeLegacy, "intro_cache.db"), "legacy-intro");
        File.WriteAllText(Path.Combine(safeLegacy, "sub", "cache.db"), "legacy-sub-cache");

        // Create file and directory symlinks inside legacy folder to verify they are skipped
        var symlinksCreated = false;
        try
        {
            File.CreateSymbolicLink(Path.Combine(safeLegacy, "linked.db"), outsideFile);
            Directory.CreateSymbolicLink(Path.Combine(safeLegacy, "linked_dir"), outsideDir);
            symlinksCreated = true;
        }
        catch
        {
            // Ignore on restricted environments that disallow creating symlinks
        }

        // Simulate an interrupted prior migration: logs.db already copied + leftover .migrate.tmp, no config.json yet
        Directory.CreateDirectory(safeTarget);
        File.WriteAllText(Path.Combine(safeTarget, "logs.db"), "already-copied-logs");
        File.WriteAllText(Path.Combine(safeTarget, "intro_cache.db.migrate.tmp"), "truncated-partial");
        File.WriteAllText(Path.Combine(safeTarget, "config.json.migrate.tmp"), "truncated-config");

        var resumed = PluginEntryPoint.MigrateLegacyDataFolderIfNeeded(safeTarget, safeRoot);
        Check(resumed, "Partial migration resume must return true");
        Check(File.ReadAllText(Path.Combine(safeTarget, "logs.db")) == "already-copied-logs",
            "Resumed migration must not overwrite already-migrated logs.db");
        Check(File.ReadAllText(Path.Combine(safeTarget, "intro_cache.db")) == "legacy-intro",
            "Resumed migration did not copy missing intro_cache.db");
        Check(File.ReadAllText(Path.Combine(safeTarget, "sub", "cache.db")) == "legacy-sub-cache",
            "Resumed migration did not copy missing nested cache.db");
        Check(File.ReadAllText(Path.Combine(safeTarget, "config.json")).Contains("safe-config"),
            "Resumed migration did not copy config.json");
        Check(!Directory.EnumerateFiles(safeTarget, "*.migrate.tmp", SearchOption.AllDirectories).Any(),
            "Leftover *.migrate.tmp files must be cleaned up");
        if (symlinksCreated)
        {
            Check(!File.Exists(Path.Combine(safeTarget, "linked.db")), "File symlink must be skipped during migration");
            Check(!Directory.Exists(Path.Combine(safeTarget, "linked_dir")) && !File.Exists(Path.Combine(safeTarget, "linked_dir", "secret.txt")),
                "Directory symlink must be skipped during migration");
        }

        // Verify config.json is copied LAST: pre-blocking target config.json with a directory must not prevent non-config DBs from migrating first
        var orderRoot = Path.Combine(tempRoot, "order-migrate");
        var orderLegacy = Path.Combine(orderRoot, "Lumina.Emby");
        var orderTarget = Path.Combine(orderRoot, "Lumina");
        Directory.CreateDirectory(orderLegacy);
        Directory.CreateDirectory(Path.Combine(orderTarget, "config.json"));
        File.WriteAllText(Path.Combine(orderLegacy, "config.json"), "{\"SubtitleModelName\":\"last-config\"}");
        File.WriteAllText(Path.Combine(orderLegacy, "z_after_config.db"), "db-payload");
        var orderMigrated = PluginEntryPoint.MigrateLegacyDataFolderIfNeeded(orderTarget, orderRoot);
        Check(orderMigrated && File.ReadAllText(Path.Combine(orderTarget, "z_after_config.db")) == "db-payload",
            "Non-config DB files must migrate before config.json");
        Check(!File.Exists(Path.Combine(orderTarget, "config.json.migrate.tmp")),
            "Failed config.json copy must clean up its .migrate.tmp file");
        Directory.Delete(Path.Combine(orderTarget, "config.json"), true);
        Check(PluginEntryPoint.MigrateLegacyDataFolderIfNeeded(orderTarget, orderRoot) &&
              File.ReadAllText(Path.Combine(orderTarget, "config.json")).Contains("last-config"),
            "Subsequent run after resolving config.json blocker must migrate config.json cleanly");

        // Stale updater file cleanup removes .old / .download.tmp while preserving .dll and .bak
        var dllPath = Path.Combine(tempRoot, "Lumina.Emby.dll");
        File.WriteAllText(dllPath, "live");
        File.WriteAllText(dllPath + ".bak", "backup");
        File.WriteAllText(dllPath + ".old", "stale-old");
        File.WriteAllText(dllPath + ".12345.old", "stale-ts-old");
        File.WriteAllText(dllPath + ".download.tmp", "stale-tmp");
        PluginUpdateService.CleanupStaleUpdateFiles(dllPath);
        Check(File.Exists(dllPath) && File.Exists(dllPath + ".bak"), "Cleanup must keep live DLL and .bak");
        Check(!File.Exists(dllPath + ".old") && !File.Exists(dllPath + ".12345.old") && !File.Exists(dllPath + ".download.tmp"),
            "Cleanup must remove .old and .download.tmp files");
    }
    finally
    {
        if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
    }

    return Task.CompletedTask;
}

static async Task TestPluginUpdateServiceOffline()
{
    // 1. Version parsing & comparison
    Check(PluginUpdateService.TryParseReleaseVersion("v1.2.0", out var v120), "Parse v1.2.0 failed");
    Check(PluginUpdateService.TryParseReleaseVersion("1.2.0.0", out var v1200), "Parse 1.2.0.0 failed");
    Check(PluginUpdateService.TryParseReleaseVersion("v1.2.0-beta.1", out var v120Beta1), "Parse v1.2.0-beta.1 failed");
    Check(PluginUpdateService.TryParseReleaseVersion("v1.2.0-beta.2+meta99", out var v120Beta2), "Parse v1.2.0-beta.2+meta99 failed");
    Check(PluginUpdateService.TryParseReleaseVersion("v1.3.0", out var v130), "Parse v1.3.0 failed");
    Check(PluginUpdateService.TryParseReleaseVersion("1.2.0.1", out var v1201), "Parse 1.2.0.1 failed");
    Check(!PluginUpdateService.TryParseReleaseVersion("", out _) &&
          !PluginUpdateService.TryParseReleaseVersion("not-a-ver", out _) &&
          !PluginUpdateService.TryParseReleaseVersion("v1.2.0-", out _) &&
          !PluginUpdateService.TryParseReleaseVersion("1.2.3.4.5", out _), "Invalid version strings must fail parsing");

    Check(v120.CompareTo(v1200) == 0, "1.2.0 must equal 1.2.0.0");
    Check(v120Beta1.CompareTo(v120Beta2) < 0, "beta.1 must sort before beta.2");
    Check(v120Beta2.CompareTo(v120) < 0, "pre-release must sort lower than stable");
    Check(v120.CompareTo(v1201) < 0 && v1201.CompareTo(v130) < 0, "1.2.0 < 1.2.0.1 < 1.3.0 failed");
    Check(PluginUpdateService.FormatVersion(new Version(1, 2, 0, 0)) == "1.2.0" &&
          PluginUpdateService.FormatVersion(new Version(1, 2, 0, 3)) == "1.2.0.3", "FormatVersion output mismatch");

    // 2. Proxy URL normalization
    Check(PluginConfiguration.NormalizeGitHubProxyUrl("") == "", "Empty proxy should remain empty");
    Check(PluginConfiguration.NormalizeGitHubProxyUrl("gh-proxy.com") == "https://gh-proxy.com/", "Bare host proxy should normalize to https://.../");
    Check(PluginConfiguration.NormalizeGitHubProxyUrl("https://proxy.example/fetch?u={url}") == "https://proxy.example/fetch?u={url}", "{url} template must be preserved");
    Check(PluginConfiguration.NormalizeGitHubProxyUrl("ftp://bad.example/") == "" &&
          PluginConfiguration.NormalizeGitHubProxyUrl("javascript:alert(1)") == "", "Non-http(s) proxy URL must normalize to empty");

    var tempDir = Path.Combine(Path.GetTempPath(), "lumina-updater-test-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempDir);
    try
    {
        var originalDllBytes = BuildValidPePayload(40 * 1024, seed: 1);
        var validNewDllBytes = BuildValidPePayload(48 * 1024, seed: 2);
        var validNewSha256 = Convert.ToHexString(SHA256.HashData(validNewDllBytes)).ToLowerInvariant();
        var tooSmallPeBytes = BuildValidPePayload(8 * 1024, seed: 3);
        var nonPeBytes = new byte[48 * 1024];
        Array.Fill(nonPeBytes, (byte)'X');

        var dllPath = Path.Combine(tempDir, "Lumina.Emby.dll");
        File.WriteAllBytes(dllPath, originalDllBytes);

        var config = new ConfigurationStore(tempDir, null);
        var canSelfRestart = true;
        var pendingRestartNotified = 0;
        var restartRequested = 0;
        var appHost = StubProxy.Create<IServerApplicationHost>((method, _) => method.Name switch
        {
            "get_CanSelfRestart" => canSelfRestart,
            "NotifyPendingRestart" => (object?)(++pendingRestartNotified > 0 ? null : null),
            "Restart" => (object?)(++restartRequested > 0 ? null : null),
            _ => StubProxy.EmptyReturn(method.ReturnType)
        });
        var appPaths = StubProxy.Create<IApplicationPaths>((method, _) => method.Name switch
        {
            "get_PluginsPath" => tempDir,
            "get_PluginConfigurationsPath" => tempDir,
            _ => StubProxy.EmptyReturn(method.ReturnType)
        });

        const string assetUrl = "https://github.com/dibin666/Lumina.Emby/releases/download/v1.3.0/Lumina.Emby.dll";
        var requestedUrls = new List<string>();
        var currentReleaseJson = BuildReleaseJson("v1.3.0", "Lumina v1.3.0", "## Release Notes\n- Added updater", assetUrl, validNewDllBytes.Length, validNewSha256);
        byte[] currentAssetBytes = validNewDllBytes;
        var failProxyRequests = true;

        using var mockHandler = new MockHttpMessageHandler(req =>
        {
            var url = req.RequestUri!.ToString();
            requestedUrls.Add(url);
            if (url.StartsWith("https://mock-proxy.invalid/", StringComparison.OrdinalIgnoreCase) && failProxyRequests)
            {
                return new HttpResponseMessage(HttpStatusCode.BadGateway) { ReasonPhrase = "Bad Gateway" };
            }

            if (url.Contains("/releases/latest", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(currentReleaseJson, Encoding.UTF8, "application/json")
                };
            }

            if (url.EndsWith("/Lumina.Emby.dll", StringComparison.OrdinalIgnoreCase))
            {
                var content = new ByteArrayContent(currentAssetBytes);
                content.Headers.ContentLength = currentAssetBytes.Length;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        // 3. Proxy-to-direct fallback on check + invalid PE/size/SHA-256 rejections
        config.Update(c =>
        {
            c.GitHubProxyUrl = "https://mock-proxy.invalid/";
            c.AutoInstallUpdates = false;
        });

        using var svc = new PluginUpdateService(
            config,
            appPaths,
            appHost,
            logRepo: null,
            logger: null,
            targetDllPathResolver: () => dllPath,
            currentVersionResolver: () => new Version(1, 2, 0, 0),
            httpHandler: mockHandler);

        var checkSnap = await svc.CheckForUpdatesAsync(manual: true);
        Check(checkSnap.State == PluginUpdateState.UpdateAvailable && checkSnap.HasUpdate && checkSnap.LatestVersion == "1.3.0",
            $"Expected UpdateAvailable v1.3.0, got state={checkSnap.State}, err={checkSnap.ErrorMessage}");
        Check(requestedUrls.Count == 2 &&
              requestedUrls[0].StartsWith("https://mock-proxy.invalid/", StringComparison.OrdinalIgnoreCase) &&
              requestedUrls[1] == PluginUpdateService.LatestReleaseApiUrl,
            $"Proxy-to-direct fallback did not trigger as expected: [{string.Join(", ", requestedUrls)}]");

        // 3a. Reject < 32KB payload
        currentAssetBytes = tooSmallPeBytes;
        var smallSnap = await svc.InstallLatestUpdateAsync();
        Check(smallSnap.State == PluginUpdateState.Failed && smallSnap.ErrorMessage.Contains("32 KB"),
            $"Expected <32KB rejection, got state={smallSnap.State}, err={smallSnap.ErrorMessage}");
        Check(File.ReadAllBytes(dllPath).SequenceEqual(originalDllBytes), "Original DLL must remain untouched after <32KB rejection");

        // 3b. Reject non-PE (missing MZ header)
        currentAssetBytes = nonPeBytes;
        var nonPeSnap = await svc.InstallLatestUpdateAsync();
        Check(nonPeSnap.State == PluginUpdateState.Failed && nonPeSnap.ErrorMessage.Contains("MZ"),
            $"Expected MZ rejection, got state={nonPeSnap.State}, err={nonPeSnap.ErrorMessage}");
        Check(File.ReadAllBytes(dllPath).SequenceEqual(originalDllBytes), "Original DLL must remain untouched after non-PE rejection");

        // 3c. Reject SHA-256 mismatch
        currentAssetBytes = BuildValidPePayload(48 * 1024, seed: 99);
        var badHashSnap = await svc.InstallLatestUpdateAsync();
        Check(badHashSnap.State == PluginUpdateState.Failed && badHashSnap.ErrorMessage.Contains("SHA-256"),
            $"Expected SHA-256 rejection, got state={badHashSnap.State}, err={badHashSnap.ErrorMessage}");
        Check(File.ReadAllBytes(dllPath).SequenceEqual(originalDllBytes), "Original DLL must remain untouched after SHA-256 rejection");

        // 3d. Reject truncated DLL when GitHub digest (SHA-256) is absent via expectedSizeBytes
        var noDigestDllPath = Path.Combine(tempDir, "NoDigestLumina.dll");
        File.WriteAllBytes(noDigestDllPath, originalDllBytes);
        currentReleaseJson = BuildReleaseJson("v1.3.0", "Lumina v1.3.0 (no digest)", "No digest release", assetUrl, 64 * 1024, sha256Hex: null);
        currentAssetBytes = BuildValidPePayload(40 * 1024, seed: 55); // >= 32KB & valid MZ, but truncated vs 64KB expected
        using (var noDigestSvc = new PluginUpdateService(
            config,
            appPaths,
            appHost,
            null,
            null,
            targetDllPathResolver: () => noDigestDllPath,
            currentVersionResolver: () => new Version(1, 2, 0, 0),
            httpHandler: mockHandler))
        {
            var noDigestCheck = await noDigestSvc.CheckForUpdatesAsync(manual: true);
            Check(noDigestCheck.HasUpdate && string.IsNullOrEmpty(noDigestCheck.AssetSha256) && noDigestCheck.AssetSizeBytes == 64 * 1024,
                "Expected no-digest release metadata with 64KB expected size");
            var truncatedSnap = await noDigestSvc.InstallLatestUpdateAsync();
            Check(truncatedSnap.State == PluginUpdateState.Failed &&
                  truncatedSnap.ErrorMessage.Contains("40960") &&
                  truncatedSnap.ErrorMessage.Contains("65536"),
                $"Expected expectedSizeBytes rejection for truncated DLL without digest, got state={truncatedSnap.State}, err={truncatedSnap.ErrorMessage}");
            Check(File.ReadAllBytes(noDigestDllPath).SequenceEqual(originalDllBytes), "Original DLL must remain untouched after truncated download rejection");
            Check(!File.Exists(noDigestDllPath + ".download.tmp"), "Temp download file must be cleaned up after size mismatch rejection");
        }
        currentReleaseJson = BuildReleaseJson("v1.3.0", "Lumina v1.3.0", "## Release Notes\n- Added updater", assetUrl, validNewDllBytes.Length, validNewSha256);

        // 4. Valid download + proxy fallback + .bak + replacement + NotifyPendingRestart + RequestServerRestart
        requestedUrls.Clear();
        currentAssetBytes = validNewDllBytes;
        var installSnap = await svc.InstallLatestUpdateAsync();
        Check(installSnap.State == PluginUpdateState.PendingRestart && installSnap.PendingRestart && !installSnap.HasUpdate && installSnap.InstalledVersion == "1.3.0",
            $"Expected PendingRestart v1.3.0, got state={installSnap.State}, err={installSnap.ErrorMessage}");
        Check(requestedUrls.Count == 2 &&
              requestedUrls[0].StartsWith("https://mock-proxy.invalid/", StringComparison.OrdinalIgnoreCase) &&
              requestedUrls[1] == assetUrl,
            $"Download proxy-to-direct fallback failed: [{string.Join(", ", requestedUrls)}]");
        Check(File.Exists(dllPath + ".bak") && File.ReadAllBytes(dllPath + ".bak").SequenceEqual(originalDllBytes), ".bak backup missing or corrupted");
        Check(File.ReadAllBytes(dllPath).SequenceEqual(validNewDllBytes), "Target DLL was not replaced with new bytes");
        Check(!File.Exists(dllPath + ".download.tmp"), "Temp download file was not removed");
        Check(pendingRestartNotified == 1, $"Expected NotifyPendingRestart once, got {pendingRestartNotified}");

        Check(svc.RequestServerRestart() && restartRequested == 1, "RequestServerRestart should invoke appHost.Restart when CanSelfRestart=true");
        canSelfRestart = false;
        Check(!svc.RequestServerRestart() && restartRequested == 1, "RequestServerRestart must return false when CanSelfRestart=false");
        canSelfRestart = true;

        // 5. AutoInstallUpdates on background check (manual=false) + manual=true does not auto-install
        var autoDllPath = Path.Combine(tempDir, "AutoLumina.dll");
        File.WriteAllBytes(autoDllPath, originalDllBytes);
        config.Update(c => { c.GitHubProxyUrl = ""; c.AutoInstallUpdates = true; });
        using var autoSvc = new PluginUpdateService(
            config,
            appPaths,
            appHost,
            null,
            null,
            targetDllPathResolver: () => autoDllPath,
            currentVersionResolver: () => new Version(1, 2, 0, 0),
            httpHandler: mockHandler);

        var manualAutoSnap = await autoSvc.CheckForUpdatesAsync(manual: true);
        Check(manualAutoSnap.State == PluginUpdateState.UpdateAvailable && File.ReadAllBytes(autoDllPath).SequenceEqual(originalDllBytes),
            "Manual check must not auto-install even when AutoInstallUpdates=true");

        var autoInstalledSnap = await autoSvc.CheckForUpdatesAsync(manual: false);
        Check(autoInstalledSnap.State == PluginUpdateState.PendingRestart && autoInstalledSnap.PendingRestart &&
              File.ReadAllBytes(autoDllPath).SequenceEqual(validNewDllBytes),
            $"AutoInstallUpdates failed: state={autoInstalledSnap.State}, err={autoInstalledSnap.ErrorMessage}");

        // 6. UpToDate when latest == current, followed by InstallLatestUpdateAsync re-checking GitHub when a new release drops
        var recheckDllPath = Path.Combine(tempDir, "RecheckLumina.dll");
        File.WriteAllBytes(recheckDllPath, originalDllBytes);
        currentReleaseJson = BuildReleaseJson("v1.2.0", "Lumina v1.2.0", "Same version", assetUrl, validNewDllBytes.Length, validNewSha256);
        using var upToDateSvc = new PluginUpdateService(
            config,
            appPaths,
            appHost,
            null,
            null,
            targetDllPathResolver: () => recheckDllPath,
            currentVersionResolver: () => new Version(1, 2, 0, 0),
            httpHandler: mockHandler);
        var upToDateSnap = await upToDateSvc.CheckForUpdatesAsync(manual: true);
        Check(upToDateSnap.State == PluginUpdateState.UpToDate && !upToDateSnap.HasUpdate,
            $"Expected UpToDate, got state={upToDateSnap.State}");

        // 7. PluginUpdateCheckTask 12h trigger, Execute, and EnableAutoUpdateCheck == false skip guard
        var updateTask = new PluginUpdateCheckTask();
        Check(updateTask.Key == "LuminaPluginUpdateCheck" && updateTask.Category == "Lumina", "PluginUpdateCheckTask metadata mismatch");
        var triggers = updateTask.GetDefaultTriggers().ToList();
        Check(triggers.Count == 1 && triggers[0].Type == TaskTriggerInfo.TriggerInterval && triggers[0].IntervalTicks == TimeSpan.FromHours(12).Ticks,
            "PluginUpdateCheckTask must declare a 12-hour interval trigger");

        var pluginForTask = new Plugin();
        TestHelpers.SetPluginService(pluginForTask, nameof(Plugin.ConfigStore), config);
        TestHelpers.SetPluginService(pluginForTask, nameof(Plugin.UpdateService), upToDateSvc);
        var progressValues = new List<double>();
        await updateTask.Execute(CancellationToken.None, new CallbackProgress(p => progressValues.Add(p)));
        Check(progressValues.Count >= 2 && progressValues.Last() == 100, "PluginUpdateCheckTask did not report completion progress");

        // When EnableAutoUpdateCheck == false, PluginUpdateCheckTask must skip without hitting GitHub or auto-installing
        var skipDllPath = Path.Combine(tempDir, "SkipTaskLumina.dll");
        File.WriteAllBytes(skipDllPath, originalDllBytes);
        currentReleaseJson = BuildReleaseJson("v1.3.0", "Lumina v1.3.0", "New version", assetUrl, validNewDllBytes.Length, validNewSha256);
        currentAssetBytes = validNewDllBytes;
        config.Update(c => { c.EnableAutoUpdateCheck = false; c.AutoInstallUpdates = true; });
        using (var skipTaskSvc = new PluginUpdateService(
            config,
            appPaths,
            appHost,
            null,
            null,
            targetDllPathResolver: () => skipDllPath,
            currentVersionResolver: () => new Version(1, 2, 0, 0),
            httpHandler: mockHandler))
        {
            TestHelpers.SetPluginService(pluginForTask, nameof(Plugin.UpdateService), skipTaskSvc);
            requestedUrls.Clear();
            var skipProgress = new List<double>();
            await updateTask.Execute(CancellationToken.None, new CallbackProgress(p => skipProgress.Add(p)));
            Check(requestedUrls.Count == 0, $"PluginUpdateCheckTask must not hit GitHub when EnableAutoUpdateCheck=false (got {requestedUrls.Count} requests)");
            Check(skipProgress.Count == 1 && skipProgress[0] == 100, "Skipped PluginUpdateCheckTask must report 100% completion");
            Check(skipTaskSvc.GetSnapshot().State == PluginUpdateState.Idle && File.ReadAllBytes(skipDllPath).SequenceEqual(originalDllBytes),
                "Skipped PluginUpdateCheckTask must not change state or auto-install DLL");
        }
        config.Update(c => { c.EnableAutoUpdateCheck = true; c.AutoInstallUpdates = false; });

        // 8. InstallLatestUpdateAsync after prior UpToDate check re-checks GitHub and installs new v1.3.0
        requestedUrls.Clear();
        var recheckInstallSnap = await upToDateSvc.InstallLatestUpdateAsync();
        Check(requestedUrls.Any(u => u.Contains("/releases/latest", StringComparison.OrdinalIgnoreCase)) &&
              requestedUrls.Any(u => u.EndsWith("/Lumina.Emby.dll", StringComparison.OrdinalIgnoreCase)),
            $"InstallLatestUpdateAsync after UpToDate must re-check GitHub before installing: [{string.Join(", ", requestedUrls)}]");
        Check(recheckInstallSnap.State == PluginUpdateState.PendingRestart &&
              recheckInstallSnap.PendingRestart &&
              recheckInstallSnap.InstalledVersion == "1.3.0" &&
              File.ReadAllBytes(recheckDllPath).SequenceEqual(validNewDllBytes),
            $"InstallLatestUpdateAsync after UpToDate failed: state={recheckInstallSnap.State}, err={recheckInstallSnap.ErrorMessage}");

        // 9. Dispose race safety: concurrent StartBackgroundCheck + Dispose + post-dispose calls must never throw ObjectDisposedException
        var disposeSvc = new PluginUpdateService(
            config,
            appPaths,
            appHost,
            null,
            null,
            targetDllPathResolver: () => recheckDllPath,
            currentVersionResolver: () => new Version(1, 2, 0, 0),
            httpHandler: mockHandler);
        disposeSvc.StartBackgroundCheck(manual: true);
        disposeSvc.StartBackgroundInstall();
        disposeSvc.Dispose();
        disposeSvc.Dispose(); // idempotent
        _ = await disposeSvc.CheckForUpdatesAsync(manual: true);
        _ = await disposeSvc.InstallLatestUpdateAsync();
        disposeSvc.StartBackgroundCheck(manual: true);
        disposeSvc.StartBackgroundInstall();
    }
    finally
    {
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }
}

static async Task TestDashboardAndPluginUpdateDialogView()
{
    using var fx = new NativeUiFixture(blockLibraryScan: false);
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);
    DashboardDataService.ClearDashboardCache();
    DashboardDataService.GetDashboardOverview(forceRefresh: true, allowBlockingBuild: true, language: LuminaLanguage.ZhCn, plugin: fx.Plugin);

    // 1. DashboardOptions & PluginUpdateDialogOptions CreateEditContainer + contiguous 3-status layout rule
    {
        var dashOpts = new DashboardOptions();
        Check(dashOpts.CreateEditContainer() != null, "DashboardOptions.CreateEditContainer failed with update UI elements");

        var dashProps = typeof(DashboardOptions)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(p => p.GetCustomAttribute<System.ComponentModel.BrowsableAttribute>()?.Browsable != false)
            .OrderBy(p => p.MetadataToken)
            .Select(p => p.Name)
            .ToList();

        var idxDet = dashProps.IndexOf(nameof(DashboardOptions.DetectionStatus));
        var idxSub = dashProps.IndexOf(nameof(DashboardOptions.SubtitleStatus));
        var idxSearch = dashProps.IndexOf(nameof(DashboardOptions.SearchIndexStatus));
        var idxUpdateNotice = dashProps.IndexOf(nameof(DashboardOptions.UpdateNoticeStatus));
        var idxSeriesList = dashProps.IndexOf(nameof(DashboardOptions.SeriesProgressList));
        var idxUpdateCap = dashProps.IndexOf(nameof(DashboardOptions.UpdateCaption));
        var idxPluginVer = dashProps.IndexOf(nameof(DashboardOptions.PluginVersionStatus));

        Check(idxDet == 0 || (idxDet >= 0 && idxSub == idxDet + 1 && idxSearch == idxSub + 1),
            $"Top 3 status cards must be strictly contiguous (det={idxDet}, sub={idxSub}, search={idxSearch})");
        Check(idxSub == idxDet + 1 && idxSearch == idxSub + 1, "DetectionStatus/SubtitleStatus/SearchIndexStatus not contiguous");
        Check(idxUpdateNotice > idxSearch, $"UpdateNoticeStatus must be below SearchIndexStatus (search={idxSearch}, notice={idxUpdateNotice})");
        Check(idxUpdateCap > idxSeriesList && idxPluginVer > idxUpdateCap,
            "Version & Update section must appear below SeriesProgressList");

        var dlgOpts = new PluginUpdateDialogOptions();
        Check(dlgOpts.CreateEditContainer() != null, "PluginUpdateDialogOptions.CreateEditContainer failed");
    }

    // 2. Wire offline mock PluginUpdateService into fixture plugin
    var tempDir = Path.Combine(Path.GetTempPath(), "lumina-upd-ui-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempDir);
    try
    {
        var validDllBytes = BuildValidPePayload(40 * 1024, seed: 7);
        var validSha256 = Convert.ToHexString(SHA256.HashData(validDllBytes)).ToLowerInvariant();
        var dllPath = Path.Combine(tempDir, "Lumina.Emby.dll");
        File.WriteAllBytes(dllPath, BuildValidPePayload(36 * 1024, seed: 5));

        const string releaseUrl = "https://github.com/dibin666/Lumina.Emby/releases/tag/v1.3.0";
        const string assetUrl = "https://github.com/dibin666/Lumina.Emby/releases/download/v1.3.0/Lumina.Emby.dll";
        var releaseMode = "available"; // "available" | "v140" | "uptodate" | "fail"
        var restartCalls = 0;

        var appHost = StubProxy.Create<IServerApplicationHost>((method, _) => method.Name switch
        {
            "get_CanSelfRestart" => true,
            "Restart" => (object?)(++restartCalls > 0 ? null : null),
            _ => StubProxy.EmptyReturn(method.ReturnType)
        });
        var appPaths = StubProxy.Create<IApplicationPaths>((method, _) => method.Name switch
        {
            "get_PluginsPath" => tempDir,
            "get_PluginConfigurationsPath" => tempDir,
            _ => StubProxy.EmptyReturn(method.ReturnType)
        });

        using var mockHandler = new MockHttpMessageHandler(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("/releases/latest", StringComparison.OrdinalIgnoreCase))
            {
                if (releaseMode == "fail")
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError) { ReasonPhrase = "Server Error" };
                }

                var tag = releaseMode switch
                {
                    "uptodate" => "v1.2.0",
                    "v140" => "v1.4.0",
                    _ => "v1.3.0"
                };
                var json = BuildReleaseJson(tag, $"Lumina {tag}", "## Highlights\n- Feature A\n- Feature B", assetUrl, validDllBytes.Length, validSha256, releaseUrl);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
            }

            if (url.EndsWith("/Lumina.Emby.dll", StringComparison.OrdinalIgnoreCase))
            {
                var content = new ByteArrayContent(validDllBytes);
                content.Headers.ContentLength = validDllBytes.Length;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var updSvc = new PluginUpdateService(
            fx.Config,
            appPaths,
            appHost,
            null,
            null,
            targetDllPathResolver: () => dllPath,
            currentVersionResolver: () => new Version(1, 2, 0, 0),
            httpHandler: mockHandler);

        TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.UpdateService), updSvc);
        TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.ApplicationHost), appHost);

        using var dashView = new DashboardPageView(fx.Plugin) { User = fx.AdminUserDto };
        var dashRefreshes = 0;
        dashView.UIViewInfoChanged += (_, _) => dashRefreshes++;

        // Idle state: UpdateNoticeStatus hidden, top button says "插件更新"
        var dOpts = (DashboardOptions)dashView.ContentData;
        Check(!dOpts.HasUpdateNotice, "UpdateNoticeStatus must be hidden when Idle");
        Check(dOpts.OpenUpdateDialogButton.Caption == "插件更新", $"Expected '插件更新', got '{dOpts.OpenUpdateDialogButton.Caption}'");
        Check(dOpts.PluginVersionStatus.StatusText.Contains("v1.2.0") && dOpts.PluginVersionStatus.StatusText.Contains("dibin666/Lumina.Emby"),
            $"PluginVersionStatus missing version/repo: {dOpts.PluginVersionStatus.StatusText}");
        Check(!dOpts.InstallUpdateButton.IsEnabled && !string.IsNullOrWhiteSpace(dOpts.InstallUpdateButton.ConfirmationPrompt),
            "InstallUpdateButton should be disabled when Idle and carry ConfirmationPrompt");
        Check(!dOpts.CanRestartForUpdate && !dOpts.RestartEmbyButton.IsVisible, "RestartEmbyButton must be hidden when Idle");

        // UpToDate state: UpdateNoticeStatus remains hidden
        releaseMode = "uptodate";
        await updSvc.CheckForUpdatesAsync(manual: true);
        dOpts = (DashboardOptions)dashView.ContentData;
        Check(!dOpts.HasUpdateNotice && dOpts.PluginVersionStatus.Status == ItemStatus.Succeeded,
            "UpdateNoticeStatus must stay hidden when UpToDate");

        // UpdateAvailable state: UpdateNoticeStatus visible, top button shows "更新 v1.3.0", InstallUpdateButton enabled
        releaseMode = "available";
        await updSvc.CheckForUpdatesAsync(manual: true);
        dOpts = (DashboardOptions)dashView.ContentData;
        Check(dOpts.HasUpdateNotice && dOpts.UpdateNoticeStatus.StatusText.Contains("v1.3.0") && dOpts.UpdateNoticeStatus.StatusText.Contains("v1.2.0"),
            $"UpdateNoticeStatus not populated for UpdateAvailable: {dOpts.UpdateNoticeStatus.StatusText}");
        Check(dOpts.OpenUpdateDialogButton.Caption == "更新 v1.3.0", $"Expected '更新 v1.3.0', got '{dOpts.OpenUpdateDialogButton.Caption}'");
        Check(dOpts.InstallUpdateButton.IsEnabled && dOpts.InstallUpdateButton.ConfirmationPrompt.Contains("v1.3.0"),
            "InstallUpdateButton must be enabled with versioned ConfirmationPrompt");

        // OpenUpdateDialog & OpenUpdateSettings return PluginUpdateDialogView
        var opened1 = await dashView.RunCommand("", "OpenUpdateDialog", "");
        Check(opened1 is PluginUpdateDialogView, "OpenUpdateDialog must return PluginUpdateDialogView");
        using var updDlg1 = (PluginUpdateDialogView)opened1!;
        Check(updDlg1.Caption == "Lumina" && updDlg1.SubCaption == "版本更新与设置" &&
              updDlg1.ViewOptions.DialogSize == DialogSize.MediumTall &&
              updDlg1.AllowOk && updDlg1.AllowCancel &&
              updDlg1.ViewOptions.OKButtonCaption == "保存设置",
            "PluginUpdateDialogView metadata/options wrong");

        var uOpts = (PluginUpdateDialogOptions)updDlg1.ContentData;
        Check(uOpts.GitHubRepoLink.HyperLink == releaseUrl && uOpts.HasReleaseNotes && uOpts.ReleaseNotesLabel.Text.Contains("Feature A"),
            "PluginUpdateDialogView missing GitHub link or release notes");
        Check(uOpts.InstallUpdateInDialogButton.IsEnabled && !string.IsNullOrWhiteSpace(uOpts.InstallUpdateInDialogButton.ConfirmationPrompt),
            "Dialog Install button should be enabled with confirmation prompt");

        // CheckUpdateInDialog updates via StatusChanged and clears stale InProgress feedback banner on settle
        var dlgTicks = 0;
        updDlg1.UIViewInfoChanged += (_, _) => dlgTicks++;
        Check(await updDlg1.RunCommand("", "CheckUpdateInDialog", "") == updDlg1, "CheckUpdateInDialog failed");
        await WaitUntil(() => !updSvc.GetSnapshot().IsBusy && dlgTicks > 0);
        Check(dlgTicks > 0, "PluginUpdateDialogView did not receive live StatusChanged updates");
        var settledDlgOpts = (PluginUpdateDialogOptions)updDlg1.ContentData;
        Check(!settledDlgOpts.HasFeedback || settledDlgOpts.FeedbackStatus.Status != ItemStatus.InProgress,
            $"PluginUpdateDialogView left stale InProgress feedback after check settled: has={settledDlgOpts.HasFeedback}, status={settledDlgOpts.FeedbackStatus.Status}, text='{settledDlgOpts.FeedbackStatus.StatusText}'");

        // OnOkCommand rejects invalid GitHub proxy with EmbyUserException (dialog stays alive)
        updDlg1.ContentData = new PluginUpdateDialogOptions
        {
            EnableAutoUpdateCheck = false,
            AutoInstallUpdates = true,
            GitHubProxyUrl = "ftp://invalid.proxy"
        };
        var threwInvalidProxy = false;
        try { await updDlg1.OnOkCommand("", "OK", ""); }
        catch (EmbyUserException ex) { threwInvalidProxy = !string.IsNullOrWhiteSpace(ex.Message); }
        Check(threwInvalidProxy, "Invalid GitHubProxyUrl must throw EmbyUserException");
        Check(fx.Config.Current.EnableAutoUpdateCheck && !fx.Config.Current.AutoInstallUpdates,
            "Failed validation must not mutate persisted config");

        // OnOkCommand saves valid normalized settings, sets feedback, and disposes cleanly
        updDlg1.ContentData = new PluginUpdateDialogOptions
        {
            EnableAutoUpdateCheck = false,
            AutoInstallUpdates = true,
            GitHubProxyUrl = "gh-proxy.com"
        };
        await updDlg1.OnOkCommand("", "OK", "");
        Check(!fx.Config.Current.EnableAutoUpdateCheck && fx.Config.Current.AutoInstallUpdates &&
              fx.Config.Current.GitHubProxyUrl == "https://gh-proxy.com/",
            $"Saved config mismatch: autoCheck={fx.Config.Current.EnableAutoUpdateCheck}, autoInstall={fx.Config.Current.AutoInstallUpdates}, proxy='{fx.Config.Current.GitHubProxyUrl}'");
        Check(updDlg1.HasMutated && !string.IsNullOrWhiteSpace(updDlg1.LastFeedbackMessage) && updDlg1.LastFeedbackLevel == ItemStatus.Succeeded,
            "OnOkCommand must record HasMutated and Succeeded feedback");

        // Verify OnOkCommand unsubscribed from StatusChanged
        dlgTicks = 0;
        fx.Config.Update(c => { c.GitHubProxyUrl = ""; c.AutoInstallUpdates = false; });
        await updSvc.CheckForUpdatesAsync(manual: true);
        Check(dlgTicks == 0, "PluginUpdateDialogView leaked StatusChanged subscription after OnOkCommand");

        // Parent OnDialogResult propagates feedback & does NOT invalidate dashboard library cache
        var cacheBuiltBefore = DashboardDataService.LastCacheBuiltAt;
        var dashRefreshesBefore = dashRefreshes;
        dashView.OnDialogResult(updDlg1, completedOk: true, data: null);
        dOpts = (DashboardOptions)dashView.ContentData;
        Check(dashRefreshes == dashRefreshesBefore + 1, "DashboardPageView.OnDialogResult must raise UIViewInfoChanged once");
        Check(dOpts.HasOperationFeedback && dOpts.OperationFeedbackStatus.StatusText == updDlg1.LastFeedbackMessage &&
              dOpts.OperationFeedbackStatus.Status == ItemStatus.Succeeded,
            "DashboardPageView.OnDialogResult did not propagate PluginUpdateDialogView feedback");
        Check(DashboardDataService.LastCacheBuiltAt == cacheBuiltBefore,
            "Closing PluginUpdateDialogView must not invalidate media library dashboard cache");

        // OnCancelCommand & Cancel unsubscribe cleanly + DashboardPageView.OnDialogResult disposes dialog
        var cancelCmdDlg = (PluginUpdateDialogView)(await dashView.RunCommand("", "OpenUpdateSettings", ""))!;
        var cancelCmdTicks = 0;
        cancelCmdDlg.UIViewInfoChanged += (_, _) => cancelCmdTicks++;
        await cancelCmdDlg.OnCancelCommand();
        await updSvc.CheckForUpdatesAsync(manual: true);
        Check(cancelCmdTicks == 0, "PluginUpdateDialogView leaked StatusChanged after OnCancelCommand");

        var cancelDlg = (PluginUpdateDialogView)(await dashView.RunCommand("", "OpenUpdateDialog", ""))!;
        var cancelTicks = 0;
        cancelDlg.UIViewInfoChanged += (_, _) => cancelTicks++;
        await cancelDlg.Cancel();
        await updSvc.CheckForUpdatesAsync(manual: true);
        Check(cancelTicks == 0, "PluginUpdateDialogView leaked StatusChanged after Cancel");

        var parentDisposedDlg = (PluginUpdateDialogView)(await dashView.RunCommand("", "OpenUpdateDialog", ""))!;
        var parentDisposedTicks = 0;
        parentDisposedDlg.UIViewInfoChanged += (_, _) => parentDisposedTicks++;
        dashView.OnDialogResult(parentDisposedDlg, completedOk: false, data: null);
        await updSvc.CheckForUpdatesAsync(manual: true);
        Check(parentDisposedTicks == 0, "DashboardPageView.OnDialogResult did not dispose PluginUpdateDialogView");

        // PendingRestart shows RestartEmbyButton and top button caption "待重启生效", RestartEmbyServer calls RequestServerRestart
        await updSvc.InstallLatestUpdateAsync();
        dOpts = (DashboardOptions)dashView.ContentData;
        Check(dOpts.HasUpdateNotice && dOpts.OpenUpdateDialogButton.Caption == "待重启生效" &&
              !dOpts.InstallUpdateButton.IsEnabled &&
              dOpts.CanRestartForUpdate && dOpts.RestartEmbyButton.IsVisible && dOpts.RestartEmbyButton.IsEnabled &&
              !string.IsNullOrWhiteSpace(dOpts.RestartEmbyButton.ConfirmationPrompt),
            $"PendingRestart Dashboard UI mismatch: btn='{dOpts.OpenUpdateDialogButton.Caption}', canRestart={dOpts.CanRestartForUpdate}");
        Check(await dashView.RunCommand("", "RestartEmbyServer", "") == dashView && restartCalls == 1,
            "RestartEmbyServer command did not call RequestServerRestart");

        // Newer v1.4.0 arrives while v1.3.0 is PendingRestart -> Install enabled in Dashboard & Dialog, top button shows "更新 v1.4.0"
        releaseMode = "v140";
        await updSvc.CheckForUpdatesAsync(manual: true);
        dOpts = (DashboardOptions)dashView.ContentData;
        Check(dOpts.OpenUpdateDialogButton.Caption == "更新 v1.4.0",
            $"Expected top button '更新 v1.4.0' when v1.4.0 drops during v1.3.0 PendingRestart, got '{dOpts.OpenUpdateDialogButton.Caption}'");
        Check(dOpts.InstallUpdateButton.IsEnabled && dOpts.InstallUpdateButton.ConfirmationPrompt.Contains("v1.4.0"),
            "Dashboard InstallUpdateButton must be enabled for newer v1.4.0 during v1.3.0 PendingRestart");
        Check(dOpts.CanRestartForUpdate && dOpts.RestartEmbyButton.IsVisible,
            "RestartEmbyButton should stay available while prior v1.3.0 is still pending restart");
        using (var v140Dlg = new PluginUpdateDialogView(fx.Plugin, user: fx.AdminUserDto))
        {
            var v140Opts = (PluginUpdateDialogOptions)v140Dlg.ContentData;
            Check(v140Opts.InstallUpdateInDialogButton.IsEnabled && v140Opts.InstallUpdateInDialogButton.ConfirmationPrompt.Contains("v1.4.0"),
                "Dialog InstallUpdateInDialogButton must be enabled for newer v1.4.0 during v1.3.0 PendingRestart");
        }

        // Stale InProgress banner cleared/updated on StatusChanged while non-update feedback stays untouched
        // 1) Dashboard CheckPluginUpdate settling to UpdateAvailable clears stale InProgress banner
        releaseMode = "available";
        var ticksBeforeCheck = dashRefreshes;
        Check(await dashView.RunCommand("", "CheckPluginUpdate", "") == dashView, "Dashboard CheckPluginUpdate failed");
        await WaitUntil(() => !updSvc.GetSnapshot().IsBusy && dashRefreshes > ticksBeforeCheck);
        dOpts = (DashboardOptions)dashView.ContentData;
        Check(!dOpts.HasOperationFeedback || dOpts.OperationFeedbackStatus.Status != ItemStatus.InProgress,
            $"Dashboard left stale InProgress banner after UpdateAvailable: has={dOpts.HasOperationFeedback}, status={dOpts.OperationFeedbackStatus.Status}, text='{dOpts.OperationFeedbackStatus.StatusText}'");

        // 2) Non-update feedback (ToggleAutoSeries) must NOT be cleared when UpdateService fires StatusChanged
        Check(await dashView.RunCommand("", "ToggleAutoSeries:11", "") == dashView, "ToggleAutoSeries failed");
        var seriesFeedbackText = ((DashboardOptions)dashView.ContentData).OperationFeedbackStatus.StatusText;
        Check(!string.IsNullOrWhiteSpace(seriesFeedbackText) && seriesFeedbackText.Contains("葬送的芙莉莲"),
            $"Expected series feedback before update check, got '{seriesFeedbackText}'");
        await updSvc.CheckForUpdatesAsync(manual: true);
        dOpts = (DashboardOptions)dashView.ContentData;
        Check(dOpts.HasOperationFeedback && dOpts.OperationFeedbackStatus.StatusText == seriesFeedbackText,
            $"UpdateService.StatusChanged clobbered non-update feedback: '{dOpts.OperationFeedbackStatus.StatusText}'");

        // 3) Dashboard CheckPluginUpdate settling to Failed clears stale InProgress banner
        releaseMode = "fail";
        ticksBeforeCheck = dashRefreshes;
        Check(await dashView.RunCommand("", "CheckPluginUpdate", "") == dashView, "Dashboard CheckPluginUpdate (fail) failed");
        await WaitUntil(() => !updSvc.GetSnapshot().IsBusy && dashRefreshes > ticksBeforeCheck);
        dOpts = (DashboardOptions)dashView.ContentData;
        Check(!dOpts.HasOperationFeedback && dOpts.HasUpdateNotice && dOpts.UpdateNoticeStatus.Status == ItemStatus.Failed,
            $"Dashboard CheckPluginUpdate failure should clear stale InProgress feedback and show Failed UpdateNoticeStatus (hasFb={dOpts.HasOperationFeedback}, status={dOpts.OperationFeedbackStatus.Status})");

        // 4) PluginUpdateDialogView CheckUpdateInDialog settling to UpToDate updates stale InProgress feedback to Succeeded (on a clean non-PendingRestart service)
        releaseMode = "uptodate";
        using (var cleanUpdSvc = new PluginUpdateService(
            fx.Config,
            appPaths,
            appHost,
            null,
            null,
            targetDllPathResolver: () => dllPath,
            currentVersionResolver: () => new Version(1, 2, 0, 0),
            httpHandler: mockHandler))
        {
            TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.UpdateService), cleanUpdSvc);
            using var cleanDash = new DashboardPageView(fx.Plugin) { User = fx.AdminUserDto };
            var cleanDashTicks = 0;
            cleanDash.UIViewInfoChanged += (_, _) => cleanDashTicks++;
            Check(await cleanDash.RunCommand("", "CheckPluginUpdate", "") == cleanDash, "cleanDash CheckPluginUpdate failed");
            await WaitUntil(() => !cleanUpdSvc.GetSnapshot().IsBusy && cleanDashTicks > 0);
            var cleanDashOpts = (DashboardOptions)cleanDash.ContentData;
            Check(cleanDashOpts.HasOperationFeedback && cleanDashOpts.OperationFeedbackStatus.Status == ItemStatus.Succeeded,
                $"Dashboard CheckPluginUpdate settling to UpToDate should replace InProgress with Succeeded (has={cleanDashOpts.HasOperationFeedback}, status={cleanDashOpts.OperationFeedbackStatus.Status})");

            using var cleanDlg = new PluginUpdateDialogView(fx.Plugin, user: fx.AdminUserDto);
            var cleanDlgTicks = 0;
            cleanDlg.UIViewInfoChanged += (_, _) => cleanDlgTicks++;
            Check(await cleanDlg.RunCommand("", "CheckUpdateInDialog", "") == cleanDlg, "cleanDlg CheckUpdateInDialog failed");
            await WaitUntil(() => !cleanUpdSvc.GetSnapshot().IsBusy && cleanDlgTicks > 0);
            var cleanDlgOpts = (PluginUpdateDialogOptions)cleanDlg.ContentData;
            Check(cleanDlgOpts.HasFeedback && cleanDlgOpts.FeedbackStatus.Status == ItemStatus.Succeeded,
                $"Dialog CheckUpdateInDialog settling to UpToDate should replace InProgress with Succeeded (has={cleanDlgOpts.HasFeedback}, status={cleanDlgOpts.FeedbackStatus.Status})");
        }
        TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.UpdateService), updSvc);

        // Non-admin SecurityException enforcement on /LuminaEmby/Update/{Status,Check,Install,Restart}
        foreach (var nonAdminUser in new User?[] { fx.DeniedUser, fx.AllowedRestrictedUser, null })
        {
            var nonAdminSession = StubProxy.Create<ISessionContext>((method, _) =>
                method.Name == "GetUser" ? nonAdminUser : StubProxy.EmptyReturn(method.ReturnType));
            var nonAdminApi = new LuminaEmbyApiService(null, nonAdminSession, null, fx.Plugin.UserManager);
            var label = nonAdminUser?.Name ?? "anonymous";

            var threwStatus = false;
            try { nonAdminApi.Get(new GetPluginUpdateStatusRequest()); } catch (SecurityException) { threwStatus = true; }
            Check(threwStatus, $"/LuminaEmby/Update/Status must reject non-admin '{label}' with SecurityException");

            var threwCheck = false;
            try { nonAdminApi.Post(new CheckPluginUpdateRequest()); } catch (SecurityException) { threwCheck = true; }
            Check(threwCheck, $"/LuminaEmby/Update/Check must reject non-admin '{label}' with SecurityException");

            var threwInstall = false;
            try { nonAdminApi.Post(new InstallPluginUpdateRequest()); } catch (SecurityException) { threwInstall = true; }
            Check(threwInstall, $"/LuminaEmby/Update/Install must reject non-admin '{label}' with SecurityException");

            var threwRestart = false;
            try { nonAdminApi.Post(new RestartServerForUpdateRequest()); } catch (SecurityException) { threwRestart = true; }
            Check(threwRestart, $"/LuminaEmby/Update/Restart must reject non-admin '{label}' with SecurityException");
        }

        var adminSession = StubProxy.Create<ISessionContext>((method, _) =>
            method.Name == "GetUser" ? fx.AdminUser : StubProxy.EmptyReturn(method.ReturnType));
        var adminApi = new LuminaEmbyApiService(null, adminSession, null, fx.Plugin.UserManager);
        var adminStatusSnap = adminApi.Get(new GetPluginUpdateStatusRequest());
        Check(adminStatusSnap != null && !string.IsNullOrWhiteSpace(adminStatusSnap.CurrentVersion),
            "Admin user must be permitted on /LuminaEmby/Update/Status");

        // ZhTw localization check on PluginUpdateDialogView & DashboardPageView update UI
        using (LuminaLocalization.UseLanguage(LuminaLanguage.ZhTw))
        {
            using var twUpdDlg = new PluginUpdateDialogView(fx.Plugin, user: fx.AdminUserDto);
            Check(twUpdDlg.Caption == "Lumina" && twUpdDlg.SubCaption == "版本更新與設定" &&
                  twUpdDlg.ViewOptions.OKButtonCaption == "儲存設定",
                $"ZhTw PluginUpdateDialogView metadata wrong: sub='{twUpdDlg.SubCaption}', ok='{twUpdDlg.ViewOptions.OKButtonCaption}'");
            var twOpts = (PluginUpdateDialogOptions)twUpdDlg.ContentData;
            Check(twOpts.GitHubRepoLink.Text == "GitHub 倉庫：dibin666/Lumina.Emby（開啟發佈頁）" &&
                  twOpts.CheckUpdateInDialogButton.Caption == "立即檢查更新" &&
                  twOpts.InstallUpdateInDialogButton.Caption == "下載並安裝更新" &&
                  twOpts.RestartServerInDialogButton.Caption == "立即重啟 Emby",
                "ZhTw PluginUpdateDialogView controls not localized");
        }

        // Failed state shows UpdateNoticeStatus with Failed level
        releaseMode = "fail";
        await updSvc.CheckForUpdatesAsync(manual: true);
        dOpts = (DashboardOptions)dashView.ContentData;
        Check(dOpts.HasUpdateNotice && dOpts.UpdateNoticeStatus.Status == ItemStatus.Failed,
            $"Failed update check must show UpdateNoticeStatus with Failed level (has={dOpts.HasUpdateNotice}, status={dOpts.UpdateNoticeStatus.Status})");

        // DashboardPageView.Dispose unsubscribes from UpdateService.StatusChanged
        dashView.Dispose();
        var afterDisposeRefreshes = dashRefreshes;
        releaseMode = "uptodate";
        await updSvc.CheckForUpdatesAsync(manual: true);
        Check(dashRefreshes == afterDisposeRefreshes, "Disposed DashboardPageView must not react to UpdateService.StatusChanged");
    }
    finally
    {
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }
}

static async Task TestGenericUiSessionAndDialogLifecycleGuards()
{
    using var fx = new NativeUiFixture(blockLibraryScan: false);
    DashboardDataService.InvalidateDashboardCache();
    DashboardDataService.RefreshDashboardCacheInBackground(fx.Plugin);
    await WaitUntil(() => DashboardDataService.GetDashboardOverviewImmediate(plugin: fx.Plugin).IsCacheReady);

    // 1. GenericUiSessionPatcher.IsLuminaPageId matches Lumina PageIds only
    Check(GenericUiSessionPatcher.IsLuminaPageId("7e3c91:LuminaEmby"), "Expected Lumina dashboard PageId match");
    Check(GenericUiSessionPatcher.IsLuminaPageId("7e3c91:LuminaEmbyUserSubtitle"), "Expected Lumina user subtitle PageId match");
    Check(!GenericUiSessionPatcher.IsLuminaPageId("abcdef:OtherPlugin"), "Unrelated plugin PageId must not match");
    Check(!GenericUiSessionPatcher.IsLuminaPageId("dashboard"), "Built-in page must not match");
    Check(!GenericUiSessionPatcher.IsLuminaPageId(""), "Empty PageId must not match");

    // 2. OwnerDeviceId propagates from GenericUiSessionContext into pages and child dialogs
    var ctxType = typeof(GenericUiSessionPatcher).Assembly.GetType("Lumina.Emby.UI.GenericUiSessionContext")!;
    var pushReqDevice = ctxType.GetMethod("PushRequestDevice", BindingFlags.Public | BindingFlags.Static)!;
    string? GetOwnerDeviceId(object viewObj) =>
        viewObj.GetType().GetProperty("OwnerDeviceId", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(viewObj) as string;

    using ((IDisposable)pushReqDevice.Invoke(null, new object[] { "emby-beta-dev-1" })!)
    {
        using var dash = new DashboardPageView(fx.Plugin) { User = fx.AdminUserDto };
        Check(GetOwnerDeviceId(dash) == "emby-beta-dev-1", $"DashboardPageView OwnerDeviceId mismatch: '{GetOwnerDeviceId(dash)}'");

        // Idempotent double-close guard on DashboardPageView
        Check(await dash.RunCommand("", "DialogCancel", "") == dash,
            "DashboardPageView must treat duplicate DialogCancel idempotently");

        // Open SeriesEpisodesDialogView -> inherits OwnerDeviceId + idempotent double-click guard
        var serView = await dash.RunCommand("", "OpenSeriesDetails:11", "");
        Check(serView is SeriesEpisodesDialogView, "Expected SeriesEpisodesDialogView");
        var serDlg = (SeriesEpisodesDialogView)serView!;
        Check(GetOwnerDeviceId(serDlg) == "emby-beta-dev-1", $"SeriesEpisodesDialogView OwnerDeviceId mismatch: '{GetOwnerDeviceId(serDlg)}'");
        Check(await serDlg.RunCommand("", "OpenSeriesDetails:11", "") == serDlg,
            "SeriesEpisodesDialogView must treat duplicate OpenSeriesDetails for same series idempotently");
        Check(await serDlg.RunCommand("", "OpenSeriesDetails:999", "") == null,
            "SeriesEpisodesDialogView must not swallow OpenSeriesDetails for a different series");

        // 3. CRITICAL: Opening nested EpisodeTranslateDialogView triggers Emby's Cancel() on parent SeriesEpisodesDialogView.
        //    Cancel() must NOT dispose parent while transitioning to child dialog; OnDialogResult must still refresh parent!
        var epView = await serDlg.RunCommand("", "OpenEpisodeTranslate:101", "");
        Check(epView is EpisodeTranslateDialogView, "Expected EpisodeTranslateDialogView");
        var epDlg = (EpisodeTranslateDialogView)epView!;
        Check(GetOwnerDeviceId(epDlg) == "emby-beta-dev-1", $"EpisodeTranslateDialogView OwnerDeviceId mismatch: '{GetOwnerDeviceId(epDlg)}'");

        // Idempotent double-click guard on EpisodeTranslateDialogView
        Check(await epDlg.RunCommand("", "OpenEpisodeTranslate:101", "") == epDlg,
            "EpisodeTranslateDialogView must treat duplicate OpenEpisodeTranslate for same episode idempotently");
        Check(await epDlg.RunCommand("", "OpenEpisodeTranslate:999", "") == null,
            "EpisodeTranslateDialogView must not swallow OpenEpisodeTranslate for a different episode");

        // Simulate Emby PageControllerHostBase.SetcurrentView calling Cancel() on parent before switching to child
        await serDlg.Cancel();

        // Simulate returning from child dialog -> OnDialogResult must still run & refresh parent (not dropped as disposed!)
        var parentRefreshCount = 0;
        serDlg.UIViewInfoChanged += (_, _) => parentRefreshCount++;
        serDlg.OnDialogResult(null, completedOk: true, data: "翻译任务已提交");
        Check(parentRefreshCount == 1 && serDlg.HasMutated && serDlg.LastFeedbackMessage == "翻译任务已提交",
            $"Parent SeriesEpisodesDialogView was wrongly disposed on child transition (refreshes={parentRefreshCount}, mutated={serDlg.HasMutated}, fb='{serDlg.LastFeedbackMessage}')");

        // Subsequent RefreshSeriesDialog on parent must still update content (not blocked by _disposed)
        Check(await serDlg.RunCommand("", "RefreshSeriesDialog", "") == serDlg,
            "SeriesEpisodesDialogView must remain responsive after returning from child dialog");
        var serOptsAfterRefresh = (SeriesEpisodesDialogOptions)serDlg.ContentData;
        Check(serOptsAfterRefresh.HasFeedback && serOptsAfterRefresh.FeedbackStatus.StatusText.Contains("已刷新"),
            "SeriesEpisodesDialogView did not refresh options after returning from child dialog");

        // Final OnCancelCommand DOES dispose parent cleanly
        await serDlg.OnCancelCommand();
        var afterCloseRefreshes = parentRefreshCount;
        serDlg.OnDialogResult(null, completedOk: true, data: "ignored");
        Check(parentRefreshCount == afterCloseRefreshes, "Disposed SeriesEpisodesDialogView after OnCancelCommand must stop refreshing");

        // 4. PluginUpdateDialogView idempotent double-click guard
        var updView = await dash.RunCommand("", "OpenUpdateSettings", "");
        Check(updView is PluginUpdateDialogView, "Expected PluginUpdateDialogView");
        var updDlg = (PluginUpdateDialogView)updView!;
        Check(GetOwnerDeviceId(updDlg) == "emby-beta-dev-1", $"PluginUpdateDialogView OwnerDeviceId mismatch: '{GetOwnerDeviceId(updDlg)}'");
        Check(await updDlg.RunCommand("", "OpenUpdateDialog", "") == updDlg,
            "PluginUpdateDialogView must treat duplicate OpenUpdateDialog idempotently");
        Check(await updDlg.RunCommand("", "OpenUpdateSettings", "") == updDlg,
            "PluginUpdateDialogView must treat duplicate OpenUpdateSettings idempotently");
        await updDlg.OnCancelCommand();

        // 5. UserSubtitlePageView idempotent DialogCancel guard
        using var userSubView = new UserSubtitlePageView(fx.Plugin, fx.AdminUserDto);
        Check(GetOwnerDeviceId(userSubView) == "emby-beta-dev-1", $"UserSubtitlePageView OwnerDeviceId mismatch: '{GetOwnerDeviceId(userSubView)}'");
        Check(await userSubView.RunCommand("", "DialogCancel", "") == userSubView,
            "UserSubtitlePageView must treat duplicate DialogCancel idempotently");
    }
}

static async Task TestAssStyleTemplatesAndDryRunPreview()
{
    InMemorySqliteShim.EnsureRegistered();
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);

    // 1. ASS style templates & positioned fansub sign preservation
    var sampleAss = string.Join("\r\n", new[]
    {
        "[Script Info]",
        "ScriptType: v4.00+",
        "[V4+ Styles]",
        "Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding",
        "Style: Default,Arial,20,&H00FFFFFF,&H000000FF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,2,2,2,10,10,10,1",
        "[Events]",
        "Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text",
        "Dialogue: 0,0:00:01.00,0:00:03.00,Default,,0,0,0,,Hello world",
        "Dialogue: 0,0:00:04.00,0:00:06.00,Default,,0,0,0,,{\\an8\\pos(640,120)}Episode 1 Sign"
    });

    var assDoc = AssSubtitleProcessor.Parse(sampleAss);
    var assTrans = new Dictionary<int, string> { [0] = "你好世界", [1] = "第一集招牌" };

    // KeepOriginal keeps legacy \fscx82\fscy82 behavior
    var keepOut = AssSubtitleProcessor.ApplyTranslations(assDoc, assTrans, SubtitleOutputMode.BilingualTranslatedTop,
        SubtitleAssStyleOptions.FromConfiguration(new PluginConfiguration { SubtitleAssStylePreset = SubtitleAssStylePreset.KeepOriginal }));
    Check(keepOut.Contains(@"你好世界\N{\fscx82\fscy82}Hello world"), "KeepOriginal ASS output altered");

    // AmberGoldSub applies gold primary (&H004FD5FF&) to normal dialogue while protecting positioned \pos sign!
    var amberCfg = new PluginConfiguration { SubtitleAssStylePreset = SubtitleAssStylePreset.AmberGoldSub };
    var amberOut = AssSubtitleProcessor.ApplyTranslations(assDoc, assTrans, SubtitleOutputMode.BilingualTranslatedTop,
        SubtitleAssStyleOptions.FromConfiguration(amberCfg));
    Check(amberOut.Contains(@"\1c&H004FD5FF&") && amberOut.Contains("你好世界") && amberOut.Contains(@"\fscx76\fscy76"),
        $"AmberGoldSub did not apply expected primary/secondary ASS overrides:\n{amberOut}");
    Check(amberOut.Contains(@"{\an8\pos(640,120)}第一集招牌\N{\fscx76\fscy76}Episode 1 Sign"),
        $"Positioned fansub sign must preserve original positioning without style clobber:\n{amberOut}");

    // Custom style normalizes hex color and applies font/size/outline
    var customCfg = new PluginConfiguration
    {
        SubtitleAssStylePreset = SubtitleAssStylePreset.Custom,
        SubtitleAssPrimaryFont = "Noto Sans CJK SC",
        SubtitleAssPrimaryFontSize = 58,
        SubtitleAssPrimaryColor = "ff8800",
        SubtitleAssSecondaryColor = "#aaaaaa",
        SubtitleAssOutlineColor = "#112233",
        SubtitleAssSecondaryScalePercent = 72,
        SubtitleAssOutlineWidth = 2.5
    };
    customCfg.Normalize();
    Check(customCfg.SubtitleAssPrimaryColor == "#FF8800", $"Hex color normalize failed: {customCfg.SubtitleAssPrimaryColor}");
    var customOut = AssSubtitleProcessor.ApplyTranslations(assDoc, assTrans, SubtitleOutputMode.BilingualOriginalTop,
        SubtitleAssStyleOptions.FromConfiguration(customCfg));
    Check(customOut.Contains(@"\fnNoto Sans CJK SC") && customOut.Contains(@"\fs58") && customOut.Contains(@"\1c&H000088FF&"),
        $"Custom ASS style tags missing:\n{customOut}");

    // 2. SRT -> Styled ASS export
    var sampleSrt = "1\n00:00:01,250 --> 00:00:03,750\n<i>Hello</i>, Frieren!\n\n2\n00:00:05,000 --> 00:00:07,500\nLet's go.\n";
    var parsedSrt = SrtVttSubtitleProcessor.Parse("ep1.en.srt", sampleSrt);
    var srtTrans = new Dictionary<int, string> { [0] = "⟪T0⟫你好⟪T1⟫，芙莉莲！", [1] = "我们走吧。" };
    var netflixStyle = SubtitleAssStyleOptions.FromConfiguration(new PluginConfiguration
    {
        SubtitleAssStylePreset = SubtitleAssStylePreset.NetflixClean,
        SubtitleConvertSrtToAssForStyle = true
    });
    var exportedAss = SrtVttSubtitleProcessor.ExportAsStyledAss(parsedSrt, srtTrans, SubtitleOutputMode.BilingualTranslatedTop, netflixStyle);
    Check(exportedAss.Contains("[V4+ Styles]") &&
          exportedAss.Contains("PlayResX: 1920") &&
          exportedAss.Contains("Style: LuminaPrimary,Noto Sans CJK SC,64,") &&
          exportedAss.Contains("Dialogue: 0,0:00:01.25,0:00:03.75,LuminaPrimary,,0,0,0,,{\\i1}你好{\\i0}，芙莉莲！\\N"),
        $"ExportAsStyledAss output unexpected:\n{exportedAss}");

    // 3. Dry-run Preview via offline mock LLM + Glossary injection + zero files written + Preview API usage logged
    using var fx = new NativeUiFixture(blockLibraryScan: false);
    var tempDbDir = Path.Combine(fx.DirectoryPath, "dbs");
    Directory.CreateDirectory(tempDbDir);
    using var logRepo = new ProcessingLogRepository(tempDbDir, null);
    using var glossaryRepo = new SeriesGlossaryRepository(tempDbDir, null);
    glossaryRepo.ReplaceSeriesGlossary(11, new[]
    {
        new GlossaryEntry { SourceTerm = "Frieren", TargetTerm = "芙莉莲", Note = "主角" }
    });

    string? capturedRequestBody = null;
    using var mockHandler = new MockHttpMessageHandler(req =>
    {
        capturedRequestBody = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        var payload = "{\"choices\":[{\"message\":{\"content\":\"{\\\"translations\\\":[{\\\"id\\\":0,\\\"text\\\":\\\"你好，芙莉莲！\\\"}]}\"}}],\"usage\":{\"prompt_tokens\":120,\"completion_tokens\":35,\"total_tokens\":155}}";
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
    });

    fx.Config.Update(c =>
    {
        c.SubtitleApiProvider = SubtitleApiProvider.OpenAIChatCompletions;
        c.SubtitleApiBaseUrl = "http://mock.local/v1";
        c.SubtitleModelName = "gpt-4o-mini";
        c.SubtitleAssStylePreset = SubtitleAssStylePreset.AmberGoldSub;
        c.SubtitleConvertSrtToAssForStyle = true;
    });

    using var subSvc = new SubtitleTranslationService(
        fx.Plugin.LibraryManager, null, null, fx.Config, logRepo, tempDbDir, null,
        glossaryRepo: glossaryRepo, llmHttpHandler: mockHandler);
    TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.SubtitleTranslationService), subSvc);
    TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.LogRepository), logRepo);
    TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.GlossaryRepository), glossaryRepo);

    var frierenDir = Path.Combine(fx.DirectoryPath, "frieren");
    var beforeFiles = Directory.GetFiles(frierenDir).OrderBy(x => x).ToArray();

    // 3a. Preview from EpisodeTranslateDialogView
    using var epDlg = new EpisodeTranslateDialogView(fx.Plugin, 101, fx.AdminUserDto);
    var epOpts = (EpisodeTranslateDialogOptions)epDlg.ContentData;
    epOpts.TargetLanguage = "zh-TW";
    var cmdRes = await epDlg.RunCommand("", "PreviewEpisodeSubtitle", "");
    Check(cmdRes == epDlg, "PreviewEpisodeSubtitle must return dialog in-place");
    Check(epOpts.HasPreviewResult && epOpts.HasPreviewLines && epOpts.PreviewLinesList.Count == 1,
        $"EpisodeTranslateDialogView preview lines missing (hasRes={epOpts.HasPreviewResult}, count={epOpts.PreviewLinesList.Count})");
    Check(epOpts.PreviewLinesList[0].PrimaryText.Contains("你好，芙莉莲！"), $"Unexpected preview line: {epOpts.PreviewLinesList[0].PrimaryText}");
    Check(epOpts.TargetLanguage == "zh-TW", "Preview must preserve editable TargetLanguage");
    Check(capturedRequestBody != null && capturedRequestBody.Contains("Frieren => 芙莉莲"),
        "Preview LLM prompt must include series glossary");

    var afterFiles = Directory.GetFiles(frierenDir).OrderBy(x => x).ToArray();
    Check(beforeFiles.SequenceEqual(afterFiles), "Dry-run preview must NOT write any files to disk");

    // Preview usage recorded with isPreview = true
    var usage = logRepo.GetApiUsageSummary(7);
    Check(usage.RecentPreviewCalls == 1 && usage.RecentJobs == 0 && usage.RecentTotalTokens == 155,
        $"Preview usage mismatch: previews={usage.RecentPreviewCalls}, jobs={usage.RecentJobs}, tokens={usage.RecentTotalTokens}");

    // 3b. SubtitleSettingsPageView ChangeAssStylePreset + Save + PreviewManualSubtitle
    using var subPage = new SubtitleSettingsPageView(fx.Plugin);
    var sOpts = (SubtitleOptions)subPage.ContentData;
    Check(sOpts.IsStyledAssPreset && !sOpts.IsCustomAssStyle, "AmberGoldSub should set IsStyledAssPreset=true, IsCustomAssStyle=false");
    sOpts.SubtitleAssStylePreset = SubtitleAssStylePreset.Custom.ToString();
    var presetRes = await subPage.RunCommand("", "ChangeAssStylePreset", "");
    Check(presetRes == subPage && sOpts.IsStyledAssPreset && sOpts.IsCustomAssStyle, "ChangeAssStylePreset -> Custom failed");
    sOpts.SubtitleAssPrimaryColor = "#00FFAA";
    sOpts.EnableAutoGlossaryExtraction = false;
    await subPage.OnSaveCommand("", "PageSave", "");
    Check(fx.Config.Current.SubtitleAssStylePreset == SubtitleAssStylePreset.Custom &&
          fx.Config.Current.SubtitleAssPrimaryColor == "#00FFAA" &&
          !fx.Config.Current.EnableAutoGlossaryExtraction,
        "SubtitleSettingsPageView did not persist ASS style & auto-glossary fields");
}

static async Task TestSeriesGlossaryWorkflowAndDialog()
{
    InMemorySqliteShim.EnsureRegistered();
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);
    using var fx = new NativeUiFixture(blockLibraryScan: false);
    var tempDbDir = Path.Combine(fx.DirectoryPath, "glossary-dbs");
    Directory.CreateDirectory(tempDbDir);
    using var logRepo = new ProcessingLogRepository(tempDbDir, null);
    using var glossaryRepo = new SeriesGlossaryRepository(tempDbDir, null);

    // 1. Parse/Format/Merge rules (manual entries never overwritten by auto-extracted)
    var parsed = SeriesGlossaryRepository.ParseGlossaryText(
        "// comment line\nFrieren = 芙莉莲 # 主角\nFern => 菲伦\nStark -> 修塔尔克\nHimmel：辛美尔\n");
    Check(parsed.Count == 4 && parsed[0].Note == "主角" && parsed[3].TargetTerm == "辛美尔",
        $"ParseGlossaryText unexpected count/content: {parsed.Count}");

    glossaryRepo.ReplaceSeriesGlossary(11, parsed);
    Check(glossaryRepo.GetCount(11) == 4, "Expected 4 saved glossary entries");

    var added = glossaryRepo.MergeExtractedTerms(11, new[]
    {
        new GlossaryEntry { SourceTerm = "frieren", TargetTerm = "弗里伦(不应覆盖)" },
        new GlossaryEntry { SourceTerm = "Eisen", TargetTerm = "艾泽", Note = "矮人战士" }
    });
    Check(added == 1, $"Expected 1 merged term (ignoring existing frieren), got {added}");
    var listAfterMerge = glossaryRepo.ListEntries(11);
    Check(listAfterMerge.First(e => e.SourceTerm.Equals("Frieren", StringComparison.OrdinalIgnoreCase)).TargetTerm == "芙莉莲",
        "MergeExtractedTerms must never overwrite user's manual glossary entry");
    Check(listAfterMerge.Any(e => e.SourceTerm == "Eisen" && e.AutoExtracted), "New extracted term Eisen missing");

    // 2. SeriesEpisodesDialogView -> OpenSeriesGlossary -> AI Extract -> Save -> Parent refreshes button count
    using var mockHandler = new MockHttpMessageHandler(_ =>
    {
        var payload = "{\"choices\":[{\"message\":{\"content\":\"{\\\"terms\\\":[{\\\"source\\\":\\\"Heiter\\\",\\\"target\\\":\\\"海塔\\\",\\\"note\\\":\\\"僧侣\\\"}]}\"}}],\"usage\":{\"prompt_tokens\":80,\"completion_tokens\":25,\"total_tokens\":105}}";
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
    });

    fx.Config.Update(c =>
    {
        c.SubtitleApiBaseUrl = "http://mock.local/v1";
        c.SubtitleModelName = "gpt-4o-mini";
    });
    using var subSvc = new SubtitleTranslationService(
        fx.Plugin.LibraryManager, null, null, fx.Config, logRepo, tempDbDir, null,
        glossaryRepo: glossaryRepo, llmHttpHandler: mockHandler);
    TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.SubtitleTranslationService), subSvc);
    TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.GlossaryRepository), glossaryRepo);
    TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.LogRepository), logRepo);

    using var serDlg = new SeriesEpisodesDialogView(fx.Plugin, 11, allowAdminActions: true, user: fx.AdminUserDto);
    var serOpts = (SeriesEpisodesDialogOptions)serDlg.ContentData;
    Check(serOpts.GlossaryButton.Caption == "术语表 (5)", $"Expected GlossaryButton '术语表 (5)', got '{serOpts.GlossaryButton.Caption}'");

    var gView = await serDlg.RunCommand("", "OpenSeriesGlossary", "");
    Check(gView is SeriesGlossaryDialogView, "Expected SeriesGlossaryDialogView");
    var gDlg = (SeriesGlossaryDialogView)gView!;
    await serDlg.Cancel(); // Emby calls Cancel on parent before pushing child

    // AI extract merges into editor without losing existing entries
    var extCmd = await gDlg.RunCommand("", "AutoExtractGlossary", "");
    Check(extCmd == gDlg, "AutoExtractGlossary should refresh dialog in-place");
    var gOpts = (SeriesGlossaryDialogOptions)gDlg.ContentData;
    Check(gOpts.GlossaryText.Contains("Heiter = 海塔") && gOpts.GlossaryText.Contains("Frieren = 芙莉莲"),
        $"AI extract did not merge into editor text:\n{gOpts.GlossaryText}");

    await gDlg.OnOkCommand("", "DialogOk", "");
    Check(glossaryRepo.GetCount(11) == 6, $"Expected 6 glossary entries after save, got {glossaryRepo.GetCount(11)}");

    serDlg.OnDialogResult(gDlg, completedOk: true, data: null);
    Check(serDlg.HasMutated && serOpts.GlossaryButton.Caption == "术语表 (6)",
        $"Parent SeriesEpisodesDialogView did not update glossary count (caption='{serOpts.GlossaryButton.Caption}')");

    // Non-admin user must NOT see GlossaryButton or open SeriesGlossaryDialogView
    using var nonAdminSerDlg = new SeriesEpisodesDialogView(fx.Plugin, 11, allowAdminActions: false, user: fx.AllowedRestrictedUserDto);
    var nonAdminOpts = (SeriesEpisodesDialogOptions)nonAdminSerDlg.ContentData;
    Check(!nonAdminOpts.GlossaryButton.IsVisible, "Non-admin must not see GlossaryButton");
    var deniedGlossary = false;
    try { await nonAdminSerDlg.RunCommand("", "OpenSeriesGlossary", ""); } catch (EmbyUserException) { deniedGlossary = true; }
    Check(deniedGlossary, "Non-admin must be blocked from OpenSeriesGlossary");
}

static async Task TestEpisodeIntroManualEditAndDialog()
{
    InMemorySqliteShim.EnsureRegistered();
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);

    // 1. MarkerTimeHelper parsing & formatting
    Check(MarkerTimeHelper.TryParseTimeInput("01:30", out var t1) && Math.Abs(t1!.Value - 90.0) < 0.01, "01:30 parse failed");
    Check(MarkerTimeHelper.TryParseTimeInput("00:01:30.5", out var t2) && Math.Abs(t2!.Value - 90.5) < 0.01, "hh:mm:ss.5 parse failed");
    Check(MarkerTimeHelper.TryParseTimeInput("1365", out var t3) && Math.Abs(t3!.Value - 1365.0) < 0.01, "raw seconds parse failed");
    Check(MarkerTimeHelper.TryParseTimeInput("01：25", out var t4) && Math.Abs(t4!.Value - 85.0) < 0.01, "full-width colon parse failed");
    Check(MarkerTimeHelper.TryParseTimeInput("   ", out var tEmpty) && !tEmpty.HasValue, "blank should yield null");
    Check(!MarkerTimeHelper.TryParseTimeInput("abc", out _), "invalid text must fail");
    Check(!MarkerTimeHelper.TryParseTimeInput("-5", out _), "negative seconds must fail");
    Check(MarkerTimeHelper.FormatSeconds(90.0) == "01:30" && MarkerTimeHelper.FormatSeconds(90.5) == "01:30.5",
        $"FormatSeconds unexpected: {MarkerTimeHelper.FormatSeconds(90.0)} / {MarkerTimeHelper.FormatSeconds(90.5)}");

    // 2. IntroDetectionEngine manual save/validate/clear preserving regular chapters
    using var fx = new NativeUiFixture(blockLibraryScan: false);
    var tempDbDir = Path.Combine(fx.DirectoryPath, "intro-dbs");
    Directory.CreateDirectory(tempDbDir);
    using var logRepo = new ProcessingLogRepository(tempDbDir, null);
    using var cacheRepo = new IntroCacheRepository(tempDbDir, null);

    var ep101 = (Episode)fx.Plugin.LibraryManager.GetItemById(101);
    ep101.RunTimeTicks = TimeSpan.FromMinutes(24).Ticks;

    var chapterStore = new Dictionary<long, List<ChapterInfo>>
    {
        [101] = new()
        {
            new ChapterInfo { Name = "Prologue", MarkerType = MarkerType.Chapter, StartPositionTicks = 0 },
            new ChapterInfo { Name = "Part A", MarkerType = MarkerType.Chapter, StartPositionTicks = TimeSpan.FromSeconds(120).Ticks }
        }
    };

    var itemRepo = StubProxy.Create<IItemRepository>((method, args) =>
    {
        if (method.Name == "GetChapters" && args![0] is BaseItem bi)
            return chapterStore.TryGetValue(bi.InternalId, out var ch) ? new List<ChapterInfo>(ch) : new List<ChapterInfo>();
        if (method.Name == "SaveChapters" && args![0] is long id && args[2] is List<ChapterInfo> saved)
        {
            chapterStore[id] = new List<ChapterInfo>(saved);
            return null;
        }
        return StubProxy.EmptyReturn(method.ReturnType);
    });

    using var engine = new IntroDetectionEngine(fx.Plugin.LibraryManager, itemRepo, "ffmpeg", fx.Config, cacheRepo, null, logRepo);
    TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.ItemRepository), itemRepo);
    TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.IntroDetectionEngine), engine);
    TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.LogRepository), logRepo);

    // Validation rejections
    Check(!engine.SaveManualMarkers(101, 10, null, null).Ok, "IntroStart without IntroEnd must fail");
    Check(!engine.SaveManualMarkers(101, 90, 80, null).Ok, "IntroEnd <= IntroStart must fail");
    Check(!engine.SaveManualMarkers(101, 0, 2000, null).Ok, "IntroEnd > duration must fail");
    Check(!engine.SaveManualMarkers(101, 0, 90, 80).Ok, "CreditsStart <= IntroEnd must fail");

    // 3. SeriesEpisodesDialogView -> OpenEpisodeMarkers:101 -> Save -> Parent refreshes MarkerText!
    using var serDlg = new SeriesEpisodesDialogView(fx.Plugin, 11, allowAdminActions: true, user: fx.AdminUserDto);
    var serOpts = (SeriesEpisodesDialogOptions)serDlg.ContentData;
    Check(serOpts.EpisodesList[0].Button2?.CommandId == "OpenEpisodeMarkers:101",
        $"Admin episode row missing OpenEpisodeMarkers Button2: {serOpts.EpisodesList[0].Button2?.CommandId}");

    var mView = await serDlg.RunCommand("", "OpenEpisodeMarkers:101", "");
    Check(mView is EpisodeIntroEditDialogView, "Expected EpisodeIntroEditDialogView");
    var mDlg = (EpisodeIntroEditDialogView)mView!;
    await serDlg.Cancel();

    var mOpts = (EpisodeIntroEditDialogOptions)mDlg.ContentData;
    mOpts.IntroStartText = "00:15";
    mOpts.IntroEndText = "01:45";
    mOpts.OutroStartText = "22:30";
    await mDlg.OnOkCommand("", "DialogOk", "");

    // Verify native Emby chapters updated AND regular chapters preserved!
    var savedCh = chapterStore[101];
    Check(savedCh.Any(c => c.Name == "Prologue" && c.MarkerType == MarkerType.Chapter) &&
          savedCh.Any(c => c.MarkerType == MarkerType.IntroStart && c.StartPositionTicks == TimeSpan.FromSeconds(15).Ticks) &&
          savedCh.Any(c => c.MarkerType == MarkerType.IntroEnd && c.StartPositionTicks == TimeSpan.FromSeconds(105).Ticks) &&
          savedCh.Any(c => c.MarkerType == MarkerType.CreditsStart && c.StartPositionTicks == TimeSpan.FromSeconds(1350).Ticks),
        "Manual markers not persisted cleanly alongside regular chapters");

    var info = cacheRepo.GetEpisodeAnalyzedInfo(101);
    Check(info.Exists && info.Source == "Manual", $"Expected Manual source in cache, got ({info.Exists}, '{info.Source}')");

    serDlg.OnDialogResult(mDlg, completedOk: true, data: null);
    Check(serDlg.HasMutated && serOpts.EpisodesList[0].SecondaryText.Contains("片头 00:15-01:45") &&
          serOpts.EpisodesList[0].SecondaryText.Contains("片尾 22:30"),
        $"Parent SeriesEpisodesDialogView did not refresh MarkerText: {serOpts.EpisodesList[0].SecondaryText}");

    // Clear removes only Intro/Credits while keeping Prologue & Part A
    var clearRes = engine.ClearEpisodeMarkers(101);
    Check(clearRes.Ok &&
          chapterStore[101].Count == 2 &&
          chapterStore[101].All(c => c.MarkerType == MarkerType.Chapter),
        "ClearEpisodeMarkers must remove only intro/outro markers");

    // Non-admin user must NOT see Button2 or open EpisodeIntroEditDialogView
    using var nonAdminSerDlg = new SeriesEpisodesDialogView(fx.Plugin, 11, allowAdminActions: false, user: fx.AllowedRestrictedUserDto);
    var naOpts = (SeriesEpisodesDialogOptions)nonAdminSerDlg.ContentData;
    Check(naOpts.EpisodesList[0].Button2 == null, "Non-admin episode row must not expose intro marker button");
    var deniedMarker = false;
    try { await nonAdminSerDlg.RunCommand("", "OpenEpisodeMarkers:101", ""); } catch (EmbyUserException) { deniedMarker = true; }
    Check(deniedMarker, "Non-admin must be blocked from OpenEpisodeMarkers");
}

static async Task TestApiUsageAnalyticsAndDashboardCards()
{
    InMemorySqliteShim.EnsureRegistered();
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);

    // 1. Multi-provider token usage extraction (OpenAI Chat, OpenAI Responses, Anthropic, Gemini + fallback estimation)
    var oaiChat = LlmTranslationClient.ExtractUsageStats(SubtitleApiProvider.OpenAIChatCompletions,
        "{\"usage\":{\"prompt_tokens\":300,\"completion_tokens\":120,\"total_tokens\":420}}", "", "", "");
    Check(!oaiChat.IsEstimated && oaiChat.PromptTokens == 300 && oaiChat.CompletionTokens == 120 && oaiChat.TotalTokens == 420,
        "OpenAI Chat usage parse failed");

    var oaiResp = LlmTranslationClient.ExtractUsageStats(SubtitleApiProvider.OpenAIResponses,
        "{\"usage\":{\"input_tokens\":210,\"output_tokens\":90}}", "", "", "");
    Check(!oaiResp.IsEstimated && oaiResp.TotalTokens == 300, "OpenAI Responses usage parse failed");

    var anth = LlmTranslationClient.ExtractUsageStats(SubtitleApiProvider.Anthropic,
        "{\"usage\":{\"input_tokens\":500,\"output_tokens\":250}}", "", "", "");
    Check(!anth.IsEstimated && anth.TotalTokens == 750, "Anthropic usage parse failed");

    var gem = LlmTranslationClient.ExtractUsageStats(SubtitleApiProvider.Gemini,
        "{\"usageMetadata\":{\"promptTokenCount\":400,\"candidatesTokenCount\":150,\"thoughtsTokenCount\":50,\"totalTokenCount\":600}}", "", "", "");
    Check(!gem.IsEstimated && gem.PromptTokens == 400 && gem.CompletionTokens == 200 && gem.TotalTokens == 600,
        "Gemini usage parse failed");

    var est = LlmTranslationClient.ExtractUsageStats(SubtitleApiProvider.OpenAIChatCompletions,
        "{\"choices\":[]}", "系统提示", "用户文本", "中文译文");
    Check(est.IsEstimated && est.TotalTokens > 0, "Fallback token estimation failed");

    // 2. 7-day vs cumulative aggregation, failure rate, avg latency, top models
    using var fx = new NativeUiFixture(blockLibraryScan: false);
    var tempDbDir = Path.Combine(fx.DirectoryPath, "usage-dbs");
    Directory.CreateDirectory(tempDbDir);
    using var logRepo = new ProcessingLogRepository(tempDbDir, null);
    TestHelpers.SetPluginService(fx.Plugin, nameof(Plugin.LogRepository), logRepo);

    var tenDaysAgoMs = DateTimeOffset.UtcNow.AddDays(-10).ToUnixTimeMilliseconds();
    logRepo.RecordApiUsage("OpenAIChatCompletions", "gpt-4o-mini", LogResult.Success, 4, 120, 2000, 1000, 3000, false, 12000, 11, 101, "葬送的芙莉莲", "S01E01", isPreview: false, createdAtMsOverride: tenDaysAgoMs);
    logRepo.RecordApiUsage("Gemini", "gemini-2.5-flash", LogResult.Success, 3, 90, 1500, 700, 2200, false, 8000, 11, 102, "葬送的芙莉莲", "S01E02", isPreview: false);
    logRepo.RecordApiUsage("Gemini", "gemini-2.5-flash", LogResult.Failed, 1, 0, 500, 0, 500, false, 4000, 11, 103, "葬送的芙莉莲", "S01E03", isPreview: false);
    logRepo.RecordApiUsage("Gemini", "gemini-2.5-flash", LogResult.Success, 1, 15, 200, 100, 300, true, 2500, 11, 101, "葬送的芙莉莲", "S01E01", isPreview: true);

    var summary = logRepo.GetApiUsageSummary(7);
    Check(summary.RecentJobs == 2 && summary.RecentSucceeded == 1 && summary.RecentFailed == 1 && summary.RecentPreviewCalls == 1,
        $"Recent 7d counts wrong: jobs={summary.RecentJobs}, succ={summary.RecentSucceeded}, fail={summary.RecentFailed}, prev={summary.RecentPreviewCalls}");
    Check(Math.Abs(summary.RecentFailureRatePercent - 50.0) < 0.1 && summary.RecentAvgDurationMs == 8000 && summary.RecentTotalTokens == 3000,
        $"Recent 7d metrics wrong: failRate={summary.RecentFailureRatePercent}, avgMs={summary.RecentAvgDurationMs}, tokens={summary.RecentTotalTokens}");
    Check(summary.TotalJobs == 3 && summary.TotalSucceeded == 2 && summary.TotalTokens == 6000 && summary.TotalAvgDurationMs == 10000,
        $"Total metrics wrong: jobs={summary.TotalJobs}, tokens={summary.TotalTokens}, avgMs={summary.TotalAvgDurationMs}");
    Check(summary.TopModels.Count == 2, $"Expected 2 models in TopModels, got {summary.TopModels.Count}");

    // 3. DashboardPageView renders ApiUsage cards live + ResetApiUsage command + layout invariants intact
    using var dashView = new DashboardPageView(fx.Plugin);
    var dOpts = (DashboardOptions)dashView.ContentData;
    Check(dOpts.ApiUsageRecentStatus.StatusText.Contains("2 集") &&
          dOpts.ApiUsageRecentStatus.StatusText.Contains("3.0K Tokens") &&
          dOpts.ApiUsageRecentStatus.StatusText.Contains("试翻 1 次"),
        $"Dashboard ApiUsageRecentStatus unexpected: {dOpts.ApiUsageRecentStatus.StatusText}");
    Check(dOpts.ApiUsageTotalStatus.StatusText.Contains("累计 3 集") &&
          dOpts.ApiUsageTotalStatus.StatusText.Contains("6.0K Tokens") &&
          dOpts.ResetApiUsageButton.IsEnabled,
        $"Dashboard ApiUsageTotalStatus unexpected: {dOpts.ApiUsageTotalStatus.StatusText}");

    // Reset clears stats and updates cards
    await dashView.RunCommand("", "ResetApiUsage", "");
    Check(dOpts.ApiUsageRecentStatus.StatusText == "暂无翻译调用记录" && !dOpts.ResetApiUsageButton.IsEnabled,
        $"ResetApiUsage did not clear Dashboard cards: {dOpts.ApiUsageRecentStatus.StatusText}");

    // 4. REST API permissions: non-admin rejected on Usage / Glossary / Intro markers
    var nonAdminSession = StubProxy.Create<ISessionContext>((m, _) =>
        m.Name == "GetUser" ? fx.AllowedRestrictedUser : StubProxy.EmptyReturn(m.ReturnType));
    var nonAdminApi = new LuminaEmbyApiService(null, nonAdminSession, null, fx.Plugin.UserManager);

    var threwUsage = false;
    try { nonAdminApi.Get(new GetSubtitleApiUsageRequest()); } catch (SecurityException) { threwUsage = true; }
    Check(threwUsage, "/LuminaEmby/Subtitles/Usage must reject non-admin");

    var threwGlossary = false;
    try { nonAdminApi.Get(new GetSeriesGlossaryRequest { SeriesId = 11 }); } catch (SecurityException) { threwGlossary = true; }
    Check(threwGlossary, "/LuminaEmby/Series/{id}/Glossary must reject non-admin");

    var threwMarker = false;
    try { nonAdminApi.Get(new GetEpisodeIntroMarkersRequest { EpisodeId = 101 }); } catch (SecurityException) { threwMarker = true; }
    Check(threwMarker, "/LuminaEmby/Intro/Episode/{id} must reject non-admin");

    var adminSession = StubProxy.Create<ISessionContext>((m, _) =>
        m.Name == "GetUser" ? fx.AdminUser : StubProxy.EmptyReturn(m.ReturnType));
    var adminApi = new LuminaEmbyApiService(null, adminSession, null, fx.Plugin.UserManager);
    var adminUsage = adminApi.Get(new GetSubtitleApiUsageRequest { Days = 7 });
    Check(adminUsage != null && adminUsage.RecentDays == 7, "Admin /LuminaEmby/Subtitles/Usage must succeed");
}

static async Task TestIntroSkipDeduplicationAndPatcherGuards()
{
    InMemorySqliteShim.EnsureRegistered();
    using var lang = LuminaLocalization.UseLanguage(LuminaLanguage.ZhCn);

    var tempDir = Path.Combine(Path.GetTempPath(), "lumina-intro-dedup-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempDir);
    try
    {
        var ep1Path = Path.Combine(tempDir, "ep01.mkv");
        var ep2Path = Path.Combine(tempDir, "ep02.mkv");
        var ep3Path = Path.Combine(tempDir, "ep03.mkv");
        File.WriteAllText(ep1Path, "video1");
        File.WriteAllText(ep2Path, "video2");
        File.WriteAllText(ep3Path, "video3");

        var ep1 = new Episode
        {
            InternalId = 201,
            SeriesId = 20,
            SeriesName = "美妙旋律",
            Name = "第 1 集",
            ParentIndexNumber = 3,
            IndexNumber = 1,
            Path = ep1Path,
            RunTimeTicks = TimeSpan.FromMinutes(24).Ticks
        };
        var ep2 = new Episode
        {
            InternalId = 202,
            SeriesId = 20,
            SeriesName = "美妙旋律",
            Name = "第 2 集",
            ParentIndexNumber = 3,
            IndexNumber = 2,
            Path = ep2Path,
            RunTimeTicks = TimeSpan.FromMinutes(24).Ticks
        };
        var ep3 = new Episode
        {
            InternalId = 203,
            SeriesId = 20,
            SeriesName = "美妙旋律",
            Name = "第 3 集",
            ParentIndexNumber = 3,
            IndexNumber = 3,
            Path = ep3Path,
            RunTimeTicks = TimeSpan.FromMinutes(24).Ticks
        };

        var episodes = new List<BaseItem> { ep1, ep2 };
        var libFolder = new Folder { InternalId = 9001, Name = "完结动画" };
        var lm = StubProxy.Create<ILibraryManager>((m, args) => m.Name switch
        {
            "GetItemList" => episodes.ToArray(),
            "GetItemById" => episodes.FirstOrDefault(e => e.InternalId == Convert.ToInt64(args![0])),
            "GetVirtualFolders" => new List<VirtualFolderInfo> { new() { ItemId = "9001", Name = "完结动画" } },
            "GetCollectionFolders" => new[] { libFolder },
            _ => StubProxy.EmptyReturn(m.ReturnType)
        });

        var chapterStore = new Dictionary<long, List<ChapterInfo>>
        {
            [201] = new()
            {
                new ChapterInfo { Name = "Intro", MarkerType = MarkerType.IntroStart, StartPositionTicks = TimeSpan.FromSeconds(30).Ticks },
                new ChapterInfo { Name = "Intro End", MarkerType = MarkerType.IntroEnd, StartPositionTicks = TimeSpan.FromSeconds(120).Ticks },
                new ChapterInfo { Name = "Credits", MarkerType = MarkerType.CreditsStart, StartPositionTicks = TimeSpan.FromSeconds(1174).Ticks }
            },
            [202] = new()
            {
                new ChapterInfo { Name = "Intro", MarkerType = MarkerType.IntroStart, StartPositionTicks = TimeSpan.FromSeconds(45).Ticks },
                new ChapterInfo { Name = "Intro End", MarkerType = MarkerType.IntroEnd, StartPositionTicks = TimeSpan.FromSeconds(135).Ticks },
                new ChapterInfo { Name = "Credits", MarkerType = MarkerType.CreditsStart, StartPositionTicks = TimeSpan.FromSeconds(1174).Ticks }
            }
        };

        var saveChaptersCalls = 0;
        var itemRepo = StubProxy.Create<IItemRepository>((m, args) =>
        {
            if (m.Name == "GetChapters" && args![0] is BaseItem bi)
                return chapterStore.TryGetValue(bi.InternalId, out var ch) ? new List<ChapterInfo>(ch) : new List<ChapterInfo>();
            if (m.Name == "SaveChapters" && args![0] is long id && args[2] is List<ChapterInfo> saved)
            {
                saveChaptersCalls++;
                chapterStore[id] = new List<ChapterInfo>(saved);
                return null;
            }
            return StubProxy.EmptyReturn(m.ReturnType);
        });

        var cfgStore = new ConfigurationStore(tempDir, null);
        cfgStore.Update(c =>
        {
            c.DetectIntro = true;
            c.DetectOutro = true;
            c.OverwriteExistingMarkers = false;
            c.EnableBoundaryRefinement = false;
            c.EnableBlackFrameFallback = false;
            c.DetectionStrategy = DetectionStrategy.HybridSmart;
        });

        using var logRepo = new ProcessingLogRepository(tempDir, null);
        using var cacheRepo = new IntroCacheRepository(tempDir, null);

        // ep1 already analyzed as Chromaprint; ep2 has existing Emby markers without cache row yet
        var fi1 = new FileInfo(ep1Path);
        cacheRepo.MarkEpisodeAnalyzed(201, fi1.LastWriteTimeUtc.Ticks, fi1.Length, true, true, "Chromaprint");

        using var engine = new IntroDetectionEngine(lm, itemRepo, "ffmpeg", cfgStore, cacheRepo, null, logRepo);

        // 1. Full run when all episodes already have markers -> 0 logs, 0 chapter saves, ep1 source stays Chromaprint, ep2 backfilled once as Existing
        await engine.RunAllAsync(null, CancellationToken.None);
        var logsAfterRun1 = logRepo.QueryLogs(pageSize: 50);
        Check(logsAfterRun1.TotalCount == 0, $"Expected 0 logs when all episodes skipped, got {logsAfterRun1.TotalCount}");
        Check(saveChaptersCalls == 0, $"Expected 0 SaveChapters calls, got {saveChaptersCalls}");
        Check(cacheRepo.GetEpisodeAnalyzedInfo(201).Source == "Chromaprint",
            $"Expected ep1 source preserved as Chromaprint, got '{cacheRepo.GetEpisodeAnalyzedInfo(201).Source}'");
        var ep2Info = cacheRepo.GetEpisodeAnalyzedInfo(202);
        Check(ep2Info.Exists && ep2Info.Source == "Existing",
            $"Expected ep2 backfilled as Existing once, got ({ep2Info.Exists}, '{ep2Info.Source}')");
        Check(engine.ProgressTracker.GetSnapshot().StatusMessage.Contains("已跳过全部 2 集"),
            $"Unexpected skip summary: {engine.ProgressTracker.GetSnapshot().StatusMessage}");

        // 2. Add ep3 with Tier-1 named chapters (OP / ED) -> ONLY ep3 processed & logged; ep1/ep2 untouched
        chapterStore[203] = new()
        {
            new ChapterInfo { Name = "Prologue", MarkerType = MarkerType.Chapter, StartPositionTicks = 0 },
            new ChapterInfo { Name = "OP", MarkerType = MarkerType.Chapter, StartPositionTicks = TimeSpan.FromSeconds(60).Ticks },
            new ChapterInfo { Name = "Part A", MarkerType = MarkerType.Chapter, StartPositionTicks = TimeSpan.FromSeconds(150).Ticks },
            new ChapterInfo { Name = "ED", MarkerType = MarkerType.Chapter, StartPositionTicks = TimeSpan.FromSeconds(1260).Ticks }
        };
        episodes.Add(ep3);

        await engine.RunAllAsync(null, CancellationToken.None);
        var logsAfterRun2 = logRepo.QueryLogs(pageSize: 50);
        Check(logsAfterRun2.TotalCount == 1 && logsAfterRun2.Items[0].EpisodeId == 203 &&
              logsAfterRun2.Items[0].Content.Contains("[Chapter]"),
            $"Expected exactly 1 log entry for newly added ep3 [Chapter], got total={logsAfterRun2.TotalCount}");
        Check(saveChaptersCalls == 1, $"Expected exactly 1 SaveChapters call for ep3, got {saveChaptersCalls}");
        Check(cacheRepo.GetEpisodeAnalyzedInfo(201).Source == "Chromaprint",
            $"ep1 source must still be Chromaprint after ep3 added, got '{cacheRepo.GetEpisodeAnalyzedInfo(201).Source}'");
        Check(cacheRepo.GetEpisodeAnalyzedInfo(203).Source == "Chapter",
            $"ep3 source must be Chapter, got '{cacheRepo.GetEpisodeAnalyzedInfo(203).Source}'");

        // 3. Re-running full scan again immediately writes 0 additional logs
        await engine.RunAllAsync(null, CancellationToken.None);
        Check(logRepo.QueryLogs(pageSize: 50).TotalCount == 1,
            $"Re-run should still have total 1 log, got {logRepo.QueryLogs(pageSize: 50).TotalCount}");

        // 4. Single-episode RedetectEpisodeAsync only logs target ep3 (not ep1/ep2!)
        await engine.RedetectEpisodeAsync(203, CancellationToken.None);
        var logsAfterRedetect = logRepo.QueryLogs(pageSize: 50);
        Check(logsAfterRedetect.TotalCount == 2 && logsAfterRedetect.Items.All(x => x.EpisodeId == 203),
            $"RedetectEpisodeAsync should only log target ep3, got total={logsAfterRedetect.TotalCount}, eps={string.Join(",", logsAfterRedetect.Items.Select(x => x.EpisodeId))}");
        Check(cacheRepo.GetEpisodeAnalyzedInfo(201).Source == "Chromaprint",
            "RedetectEpisodeAsync must not overwrite sibling ep1 source");

        // 5. OverwriteExistingMarkers = true DOES re-process existing episodes
        cfgStore.Update(c => { c.OverwriteExistingMarkers = true; c.DetectionStrategy = DetectionStrategy.ChapterAndBlackFrame; });
        await engine.RunAllAsync(null, CancellationToken.None);
        Check(logRepo.QueryLogs(pageSize: 50).TotalCount == 5,
            $"OverwriteExistingMarkers=true should process all 3 episodes (2+3=5 logs), got {logRepo.QueryLogs(pageSize: 50).TotalCount}");

        // 6. SearchIndexRepository.UpsertBatch deduplicates unchanged docs
        using var searchRepo = new SearchIndexRepository(tempDir, null);
        var searchCfg = new PluginConfiguration();
        var doc1 = new SearchDocument { ItemId = 1001, ItemType = "Series", Name = "美妙旋律", DateModifiedTicks = 1000 };
        var doc2 = new SearchDocument { ItemId = 1002, ItemType = "Episode", Name = "第 1 集", SeriesName = "美妙旋律", DateModifiedTicks = 2000 };
        Check(searchRepo.UpsertBatch(new[] { doc1, doc2 }, searchCfg) == 2, "Initial UpsertBatch must upsert 2 docs");
        Check(searchRepo.UpsertBatch(new[] { doc1, doc2 }, searchCfg) == 0, "Identical UpsertBatch must skip unchanged docs");
        doc2.DateModifiedTicks = 3000;
        Check(searchRepo.UpsertBatch(new[] { doc1, doc2 }, searchCfg) == 1, "Modified doc must trigger single upsert");

        // 7. SubtitleNamePatcher patches concrete IMediaSourceManager methods without ref-object mismatch
        var fakeManager = new FakeMediaSourceManager();
        using var patcher = new SubtitleNamePatcher(fakeManager, null);
        var subPath = Path.Combine(tempDir, "ep01.zh-CN.自动翻译-简体中文.ass");
        var stream1 = new MediaStream { Type = MediaStreamType.Subtitle, IsExternal = true, Path = subPath, Codec = "ass", DisplayTitle = "Chinese" };
        fakeManager.NormalizeMediaStreams(new List<MediaStream> { stream1 });
        Check(stream1.DisplayTitle.StartsWith("自动翻译-", StringComparison.Ordinal),
            $"NormalizeMediaStreams postfix failed: '{stream1.DisplayTitle}'");

        var stream2 = new MediaStream { Type = MediaStreamType.Subtitle, IsExternal = true, Path = subPath, Codec = "ass", DisplayTitle = "Chinese" };
        fakeManager.NextStreams = new List<MediaStream> { stream2 };
        var returnedStreams = fakeManager.GetMediaStreams(new MediaStreamQuery());
        Check(returnedStreams[0].DisplayTitle.StartsWith("自动翻译-", StringComparison.Ordinal),
            $"GetMediaStreams postfix failed: '{returnedStreams[0].DisplayTitle}'");

        var stream3 = new MediaStream { Type = MediaStreamType.Subtitle, IsExternal = true, Path = subPath, Codec = "srt", DisplayTitle = "Chinese" };
        fakeManager.NextSources = new List<MediaSourceInfo> { new() { MediaStreams = new List<MediaStream> { stream3 } } };
        var returnedSources = fakeManager.GetStaticMediaSources(ep1, false, false, null!, null!);
        Check(returnedSources[0].MediaStreams[0].DisplayTitle.StartsWith("自动翻译-", StringComparison.Ordinal),
            $"GetStaticMediaSources postfix failed: '{returnedSources[0].MediaStreams[0].DisplayTitle}'");

        var stream4 = new MediaStream { Type = MediaStreamType.Subtitle, IsExternal = true, Path = subPath, Codec = "ass", DisplayTitle = "Chinese" };
        fakeManager.NextSources = new List<MediaSourceInfo> { new() { MediaStreams = new List<MediaStream> { stream4 } } };
        var playbackSources = await fakeManager.GetPlayackMediaSources(ep1, null!, false, false, CancellationToken.None);
        Check(playbackSources[0].MediaStreams[0].DisplayTitle.StartsWith("自动翻译-", StringComparison.Ordinal),
            $"GetPlayackMediaSources task postfix failed: '{playbackSources[0].MediaStreams[0].DisplayTitle}'");
    }
    finally
    {
        try { Directory.Delete(tempDir, recursive: true); } catch { }
    }
}

static byte[] BuildValidPePayload(int sizeBytes, byte seed)
{
    var data = new byte[sizeBytes];
    data[0] = 0x4D; // 'M'
    data[1] = 0x5A; // 'Z'
    for (var i = 2; i < sizeBytes; i++)
    {
        data[i] = (byte)((i + seed) % 251);
    }
    return data;
}

static string BuildReleaseJson(
    string tagName,
    string releaseName,
    string body,
    string assetDownloadUrl,
    long assetSizeBytes,
    string? sha256Hex,
    string htmlUrl = "https://github.com/dibin666/Lumina.Emby/releases/latest")
{
    return JsonSerializer.Serialize(new
    {
        tag_name = tagName,
        name = releaseName,
        body,
        html_url = htmlUrl,
        published_at = "2026-12-15T12:00:00Z",
        assets = new[]
        {
            new
            {
                name = "Lumina.Emby.dll",
                browser_download_url = assetDownloadUrl,
                size = assetSizeBytes,
                digest = string.IsNullOrWhiteSpace(sha256Hex) ? null : "sha256:" + sha256Hex
            }
        }
    });
}

static void SetPluginService(Plugin plugin, string name, object value) => TestHelpers.SetPluginService(plugin, name, value);

sealed class FakeMediaSourceManager : IMediaSourceManager
{
    public List<MediaStream> NextStreams { get; set; } = new();
    public List<MediaSourceInfo> NextSources { get; set; } = new();

    public void AddParts(IEnumerable<IMediaSourceProvider> providers) { }
    public List<MediaStream> GetMediaStreams(BaseItem item) => NextStreams;
    public List<MediaStream> GetMediaStreams(BaseItem item, CancellationToken cancellationToken) => NextStreams;
    public List<MediaStream> GetMediaStreams(long itemId) => NextStreams;
    public List<MediaStream> GetMediaStreams(MediaStreamQuery query) => NextStreams;
    public List<MediaStream> GetMediaStreams(MediaStreamQuery query, CancellationToken cancellationToken) => NextStreams;
    public Task<List<MediaSourceInfo>> GetPlayackMediaSources(BaseItem item, User user, bool allowMediaProbe, bool enablePathSubstitution, CancellationToken cancellationToken) => Task.FromResult(NextSources);
    public Task<List<MediaSourceInfo>> GetPlayackMediaSources(BaseItem item, User user, bool allowMediaProbe, bool enablePathSubstitution, bool fillChapters, CancellationToken cancellationToken) => Task.FromResult(NextSources);
    public Task<List<MediaSourceInfo>> GetPlayackMediaSources(BaseItem item, User user, bool allowMediaProbe, string probeMediaSourceId, bool enablePathSubstitution, bool fillChapters, CancellationToken cancellationToken) => Task.FromResult(NextSources);
    public Task<List<MediaSourceInfo>> GetPlayackMediaSources(BaseItem item, User user, bool allowMediaProbe, string probeMediaSourceId, bool enablePathSubstitution, bool fillChapters, MediaBrowser.Model.Dlna.DeviceProfile deviceProfile, CancellationToken cancellationToken) => Task.FromResult(NextSources);
    public List<MediaSourceInfo> GetStaticMediaSources(BaseItem item, bool enablePathSubstitution, bool fillChapters, MediaBrowser.Model.Dlna.DeviceProfile deviceProfile, User user) => NextSources;
    public List<MediaSourceInfo> GetStaticMediaSources(BaseItem item, bool enableAlternateMediaSources, bool enablePathSubstitution, bool fillChapters, BaseItem[] collectionFolders, MediaBrowser.Model.Configuration.LibraryOptions libraryOptions, MediaBrowser.Model.Dlna.DeviceProfile deviceProfile, User user) => NextSources;
    public List<MediaSourceInfo> GetStaticMediaSources(BaseItem item, bool enableAlternateMediaSources, bool enablePathSubstitution, bool fillMediaStreams, bool fillChapters, BaseItem[] collectionFolders, MediaBrowser.Model.Configuration.LibraryOptions libraryOptions, MediaBrowser.Model.Dlna.DeviceProfile deviceProfile, User user, CancellationToken cancellationToken) => NextSources;
    public Task<MediaSourceInfo> GetMediaSource(BaseItem item, string mediaSourceId, string liveStreamId, bool enablePathSubstitution, CancellationToken cancellationToken) => Task.FromResult<MediaSourceInfo>(null!);
    public Task<MediaBrowser.Model.MediaInfo.LiveStreamResponse> OpenLiveStream(MediaBrowser.Model.MediaInfo.LiveStreamRequest request, CancellationToken cancellationToken) => Task.FromResult<MediaBrowser.Model.MediaInfo.LiveStreamResponse>(null!);
    public Task<Tuple<MediaBrowser.Model.MediaInfo.LiveStreamResponse, ILiveStream>> OpenLiveStreamInternal(MediaBrowser.Model.MediaInfo.LiveStreamRequest request, CancellationToken cancellationToken) => Task.FromResult<Tuple<MediaBrowser.Model.MediaInfo.LiveStreamResponse, ILiveStream>>(null!);
    public MediaSourceInfo GetLiveStreamMediaSource(string id) => null!;
    public ILiveStream GetLiveStreamInfo(string id) => null!;
    public ILiveStream GetLiveStreamInfoByUniqueId(string uniqueId) => null!;
    public Task CloseLiveStream(string id, string consumerId) => Task.CompletedTask;
    public bool SupportsDirectStream(ReadOnlySpan<char> path, MediaBrowser.Model.MediaInfo.MediaProtocol protocol) => false;
    public MediaBrowser.Model.MediaInfo.MediaProtocol GetPathProtocol(ReadOnlySpan<char> path) => MediaBrowser.Model.MediaInfo.MediaProtocol.File;
    public void SetDefaultAudioAndSubtitleStreamIndexes(BaseItem item, MediaSourceInfo[] sources, User user, CancellationToken cancellationToken) { }
    public Task AddMediaInfoWithProbe(MediaSourceInfo mediaSource, bool isAudio, bool addProbeDelay, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task AddMediaInfoWithProbeSafe(MediaSourceInfo mediaSource, bool isAudio, bool addProbeDelay, CancellationToken cancellationToken) => Task.CompletedTask;
    public void NormalizeMediaStreams(List<MediaStream> streams) { }
}

sealed class MockHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(responder(request));
    }
}

sealed class CallbackProgress(Action<double> callback) : IProgress<double>
{
    public void Report(double value) => callback(value);
}

sealed class Fixture : IDisposable
{
    public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "lumina-regression-" + Guid.NewGuid().ToString("N"));
    public string SourcePath { get; }
    public Episode Episode { get; }
    public ILibraryManager Library { get; }
    public ConfigurationStore Config { get; }
    public SubtitleTranslationService Service { get; }

    public Fixture(string? llmBaseUrl = null)
    {
        Directory.CreateDirectory(DirectoryPath);
        SourcePath = Path.Combine(DirectoryPath, "episode.ja.srt");
        File.WriteAllText(SourcePath, string.Join("\n", Enumerable.Range(1, 12).Select(i => $"{i}\n00:00:{i:D2},000 --> 00:00:{i:D2},900\nLine {i}\n")));
        Episode = new Episode { InternalId = 101, SeriesId = 11, SeriesName = "测试剧集", Name = "第一集", Path = Path.Combine(DirectoryPath, "episode.mkv"), ParentIndexNumber = 1, IndexNumber = 1 };
        var series = new Series { InternalId = 11, Name = "测试剧集" };
        Library = StubProxy.Create<ILibraryManager>((method, args) => method.Name switch
        {
            "GetItemById" => Convert.ToInt64(args![0]) == 101 ? Episode : series,
            "GetItemList" => ((InternalItemsQuery)args![0]!).IncludeItemTypes.Contains("Series") ? new BaseItem[] { series } : new BaseItem[] { Episode },
            _ => StubProxy.EmptyReturn(method.ReturnType)
        });
        Config = new ConfigurationStore(DirectoryPath, null);
        Config.Update(c =>
        {
            c.SubtitleBatchSize = 5;
            c.SubtitleConcurrency = 2;
            c.SubtitleApiBaseUrl = llmBaseUrl ?? "http://127.0.0.1:1/v1";
            c.SubtitleApiKey = "test-only";
            c.SubtitleModelName = "stub-model";
            c.EnableExaSearch = false;
        });
        Service = new SubtitleTranslationService(Library, null, null, Config, null, DirectoryPath, null);
    }

    public void Dispose()
    {
        Service.Dispose();
        Directory.Delete(DirectoryPath, true);
    }
}

public class StubProxy : DispatchProxy
{
    private Func<MethodInfo, object?[]?, object?> _handler = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => _handler(method!, args);
    public static T Create<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var instance = DispatchProxy.Create<T, StubProxy>();
        ((StubProxy)(object)instance)._handler = handler;
        return instance;
    }
    public static object? EmptyReturn(Type type) => type == typeof(void) ? null : type.IsArray ? Array.CreateInstance(type.GetElementType()!, 0) : type.IsValueType ? Activator.CreateInstance(type) : null;
}

sealed class FakeLlmServer : IAsyncDisposable
{
    private readonly HttpListener _listener = new();
    private readonly Task _loop;
    private int _requestCount;
    public int RequestCount => Volatile.Read(ref _requestCount);
    public string BaseUrl { get; }
    public TaskCompletionSource FirstRequest { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource ReleaseFirst { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public FakeLlmServer(bool blockFirst)
    {
        var portProbe = new TcpListener(IPAddress.Loopback, 0);
        portProbe.Start();
        var port = ((IPEndPoint)portProbe.LocalEndpoint).Port;
        portProbe.Stop();
        BaseUrl = $"http://127.0.0.1:{port}/v1";
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        _listener.Start();
        if (!blockFirst) ReleaseFirst.TrySetResult();
        _loop = Run();
    }

    private async Task Run()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try { context = await _listener.GetContextAsync(); }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException) { return; }
            var number = Interlocked.Increment(ref _requestCount);
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            using var payload = JsonDocument.Parse(await reader.ReadToEndAsync());
            var prompt = payload.RootElement.GetProperty("messages").EnumerateArray().Last().GetProperty("content").GetString()!;
            var arrayLine = prompt.Split('\n').First(l => l.TrimStart().StartsWith("[{"));
            using var items = JsonDocument.Parse(arrayLine);
            var translated = JsonSerializer.Serialize(new { translations = items.RootElement.EnumerateArray().Select(i => new { id = i.GetProperty("id").GetInt32(), text = "译文 " + i.GetProperty("id").GetInt32() }).ToArray() });
            if (number == 1) { FirstRequest.TrySetResult(); await ReleaseFirst.Task; }
            var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = translated } } } }));
            context.Response.ContentType = "application/json";
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes);
            context.Response.Close();
        }
    }

    public ValueTask DisposeAsync()
    {
        ReleaseFirst.TrySetResult();
        _listener.Close();
        return new ValueTask(_loop);
    }
}

static class TestHelpers
{
    public static void SetPluginService(Plugin plugin, string name, object? value) =>
        typeof(Plugin).GetProperty(name)!.SetValue(plugin, value);
}

sealed class NativeUiFixture : IDisposable
{
    private readonly ManualResetEventSlim _scanGate;
    public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "lumina-native-ui-" + Guid.NewGuid().ToString("N"));
    public Plugin Plugin { get; }
    public ConfigurationStore Config { get; }
    public SubtitleTranslationService SubService { get; }
    public User AdminUser { get; }
    public UserDto AdminUserDto { get; }
    public User AllowedRestrictedUser { get; }
    public UserDto AllowedRestrictedUserDto { get; }
    public User DeniedUser { get; }
    public UserDto DeniedUserDto { get; }
    public User NoFoldersUser { get; }

    public NativeUiFixture(bool blockLibraryScan, int pagedSeriesEpisodeCount = 1, Action? onSeriesScan = null)
    {
        Directory.CreateDirectory(DirectoryPath);
        _scanGate = new ManualResetEventSlim(!blockLibraryScan);

        var subDir = Path.Combine(DirectoryPath, "frieren");
        Directory.CreateDirectory(subDir);
        var ep1JaSub = Path.Combine(subDir, "ep1.ja.srt");
        var ep1EnSub = Path.Combine(subDir, "ep1.en.srt");
        File.WriteAllText(ep1JaSub, "1\n00:00:01,000 --> 00:00:02,000\nこんにちは\n");
        File.WriteAllText(ep1EnSub, "1\n00:00:01,000 --> 00:00:02,000\nHello\n");
        File.WriteAllText(Path.Combine(subDir, "ep1.自动翻译-简体中文.srt"), "1\n00:00:01,000 --> 00:00:02,000\n你好\n");

        var dramaDir = Path.Combine(DirectoryPath, "breakingbad");
        Directory.CreateDirectory(dramaDir);
        File.WriteAllText(Path.Combine(dramaDir, "s21.en.srt"), "1\n00:00:01,000 --> 00:00:02,000\nSay my name\n");

        var movieDir = Path.Combine(DirectoryPath, "movie");
        Directory.CreateDirectory(movieDir);
        File.WriteAllText(Path.Combine(movieDir, "spirited.ja.srt"), "1\n00:00:01,000 --> 00:00:02,000\n千尋\n");

        var animeFolder = new CollectionFolder { InternalId = 1001, Name = "动漫库" };
        var dramaFolder = new CollectionFolder { InternalId = 1002, Name = "剧集库" };

        var seriesList = new List<Series>
        {
            new() { InternalId = 11, Name = "葬送的芙莉莲" },
            new() { InternalId = 12, Name = "无字幕测试剧" },
            new() { InternalId = 13, Name = "进击的巨人" },
            new() { InternalId = 14, Name = "鬼灭之刃" },
            new() { InternalId = 15, Name = "咒术回战" },
            new() { InternalId = 16, Name = "链锯人" },
            new() { InternalId = 21, Name = "绝命毒师" },
            new() { InternalId = 22, Name = "风骚律师" }
        };

        var movie = new Movie { InternalId = 501, Name = "千与千寻", Path = Path.Combine(movieDir, "spirited.mkv"), ProductionYear = 2001 };

        var episodes = new List<Episode>
        {
            new() { InternalId = 101, SeriesId = 11, SeriesName = "葬送的芙莉莲", Name = "冒险的终点", Path = Path.Combine(subDir, "ep1.mkv"), ParentIndexNumber = 1, IndexNumber = 1 },
            new() { InternalId = 102, SeriesId = 11, SeriesName = "葬送的芙莉莲", Name = "魔法师", Path = Path.Combine(subDir, "ep2.mkv"), ParentIndexNumber = 1, IndexNumber = 2 },
            new() { InternalId = 103, SeriesId = 12, SeriesName = "无字幕测试剧", Name = "第一集", Path = Path.Combine(DirectoryPath, "nosub.mkv"), ParentIndexNumber = 1, IndexNumber = 1 },
            new() { InternalId = 105, SeriesId = 14, SeriesName = "鬼灭之刃", Name = "残酷", Path = Path.Combine(DirectoryPath, "s14.mkv"), ParentIndexNumber = 1, IndexNumber = 1 },
            new() { InternalId = 106, SeriesId = 15, SeriesName = "咒术回战", Name = "两面宿傩", Path = Path.Combine(DirectoryPath, "s15.mkv"), ParentIndexNumber = 1, IndexNumber = 1 },
            new() { InternalId = 107, SeriesId = 16, SeriesName = "链锯人", Name = "狗与链锯", Path = Path.Combine(DirectoryPath, "s16.mkv"), ParentIndexNumber = 1, IndexNumber = 1 },
            new() { InternalId = 201, SeriesId = 21, SeriesName = "绝命毒师", Name = "Pilot", Path = Path.Combine(dramaDir, "s21.mkv"), ParentIndexNumber = 1, IndexNumber = 1 },
            new() { InternalId = 202, SeriesId = 22, SeriesName = "风骚律师", Name = "Uno", Path = Path.Combine(DirectoryPath, "s22.mkv"), ParentIndexNumber = 1, IndexNumber = 1 }
        };

        for (var i = 1; i <= pagedSeriesEpisodeCount; i++)
        {
            episodes.Add(new Episode
            {
                InternalId = 300 + i,
                SeriesId = 13,
                SeriesName = "进击的巨人",
                Name = $"第 {i} 集",
                Path = Path.Combine(DirectoryPath, $"aot_{i}.mkv"),
                ParentIndexNumber = 1,
                IndexNumber = i
            });
        }

        var allItems = seriesList.Cast<BaseItem>().Concat(episodes).Append(movie).ToList();
        var byId = allItems.ToDictionary(x => x.InternalId);

        var adminGuid = Guid.NewGuid();
        var allowedGuid = Guid.NewGuid();
        var deniedGuid = Guid.NewGuid();
        var noFoldersGuid = Guid.NewGuid();

        AdminUser = new User { InternalId = 1, Id = adminGuid, Name = "admin" };
        AdminUserDto = new UserDto { Id = adminGuid.ToString("N"), Name = "admin" };
        AllowedRestrictedUser = new User { InternalId = 2, Id = allowedGuid, Name = "alice" };
        AllowedRestrictedUserDto = new UserDto { Id = allowedGuid.ToString("N"), Name = "alice" };
        DeniedUser = new User { InternalId = 3, Id = deniedGuid, Name = "bob" };
        DeniedUserDto = new UserDto { Id = deniedGuid.ToString("N"), Name = "bob" };
        NoFoldersUser = new User { InternalId = 4, Id = noFoldersGuid, Name = "charlie" };

        var policies = new Dictionary<Guid, UserPolicy>
        {
            [adminGuid] = new UserPolicy { IsAdministrator = true, EnableAllFolders = true },
            [allowedGuid] = new UserPolicy { IsAdministrator = false, EnableAllFolders = false, EnabledFolders = new[] { "1001" } },
            [deniedGuid] = new UserPolicy { IsAdministrator = false, EnableAllFolders = true },
            [noFoldersGuid] = new UserPolicy { IsAdministrator = false, EnableAllFolders = false, EnabledFolders = Array.Empty<string>() }
        };

        var users = new[] { AdminUser, AllowedRestrictedUser, DeniedUser, NoFoldersUser };
        var userManager = StubProxy.Create<IUserManager>((method, args) =>
        {
            switch (method.Name)
            {
                case "GetUserById":
                    if (args![0] is Guid g) return users.FirstOrDefault(u => u.Id == g);
                    if (args[0] is long lid) return users.FirstOrDefault(u => u.InternalId == lid);
                    if (args[0] is string sid) return users.FirstOrDefault(u => string.Equals(u.Id.ToString("N"), sid, StringComparison.OrdinalIgnoreCase) || string.Equals(u.Id.ToString("D"), sid, StringComparison.OrdinalIgnoreCase));
                    return null;
                case "GetUserByName":
                    return users.FirstOrDefault(u => string.Equals(u.Name, args![0]?.ToString(), StringComparison.OrdinalIgnoreCase));
                case "GetUserPolicy":
                    return args![0] is User u && policies.TryGetValue(u.Id, out var p) ? p : new UserPolicy();
                case "GetUserList":
                    return users;
                default:
                    return StubProxy.EmptyReturn(method.ReturnType);
            }
        });

        var library = StubProxy.Create<ILibraryManager>((method, args) =>
        {
            switch (method.Name)
            {
                case "GetItemById":
                {
                    var id = Convert.ToInt64(args![0]);
                    return byId.TryGetValue(id, out var found) ? found : null;
                }
                case "GetItemList":
                case "QueryItems":
                {
                    var q = (InternalItemsQuery)args![0]!;
                    if (q.IncludeItemTypes != null && q.IncludeItemTypes.Contains("Series") && string.IsNullOrEmpty(q.SearchTerm) && q.User == null)
                    {
                        onSeriesScan?.Invoke();
                        _scanGate.Wait(TimeSpan.FromSeconds(5));
                    }

                    IEnumerable<BaseItem> matches = allItems;
                    if (q.IncludeItemTypes != null && q.IncludeItemTypes.Length > 0)
                    {
                        var types = new HashSet<string>(q.IncludeItemTypes, StringComparer.OrdinalIgnoreCase);
                        matches = matches.Where(x =>
                            (x is Series && types.Contains("Series")) ||
                            (x is Episode && types.Contains("Episode")) ||
                            (x is Movie && types.Contains("Movie")));
                    }

                    if (q.AncestorIds != null && q.AncestorIds.Length > 0)
                    {
                        var ancestors = new HashSet<long>(q.AncestorIds);
                        matches = matches.Where(x => x is Episode e && ancestors.Contains(e.SeriesId));
                    }

                    if (!string.IsNullOrWhiteSpace(q.SearchTerm))
                    {
                        matches = matches.Where(x => (x.Name ?? "").Contains(q.SearchTerm, StringComparison.OrdinalIgnoreCase));
                    }

                    var arr = matches.ToArray();
                    return method.Name == "QueryItems"
                        ? new QueryResult<BaseItem> { Items = arr, TotalRecordCount = arr.Length }
                        : arr;
                }
                case "GetCollectionFolders":
                {
                    var item = args![0] as BaseItem;
                    var sid = item is Episode ep ? ep.SeriesId : (item?.InternalId ?? 0);
                    return (sid >= 20 && sid < 30) ? new[] { dramaFolder } : new[] { animeFolder };
                }
                case "GetVirtualFolders":
                {
                    if (args != null && args.Length > 0 && args[0] is User u && policies.TryGetValue(u.Id, out var pol) && !pol.EnableAllFolders)
                    {
                        var enabled = new HashSet<string>(pol.EnabledFolders ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
                        var vfList = new List<VirtualFolderInfo>();
                        if (enabled.Contains("1001")) vfList.Add(new VirtualFolderInfo { ItemId = "1001", Name = "动漫库" });
                        if (enabled.Contains("1002")) vfList.Add(new VirtualFolderInfo { ItemId = "1002", Name = "剧集库" });
                        return vfList;
                    }

                    return new List<VirtualFolderInfo>
                    {
                        new() { ItemId = "1001", Name = "动漫库" },
                        new() { ItemId = "1002", Name = "剧集库" }
                    };
                }
                default:
                    return StubProxy.EmptyReturn(method.ReturnType);
            }
        });

        var analyzedChapters = new List<ChapterInfo>
        {
            new() { MarkerType = MarkerType.IntroStart, StartPositionTicks = TimeSpan.FromSeconds(10).Ticks },
            new() { MarkerType = MarkerType.IntroEnd, StartPositionTicks = TimeSpan.FromSeconds(100).Ticks },
            new() { MarkerType = MarkerType.CreditsStart, StartPositionTicks = TimeSpan.FromMinutes(22).Ticks }
        };
        var itemRepo = StubProxy.Create<IItemRepository>((method, args) =>
        {
            if (method.Name == "GetChapters" && args![0] is BaseItem bi && (bi.InternalId == 101 || bi.InternalId == 201))
            {
                return new List<ChapterInfo>(analyzedChapters);
            }

            return StubProxy.EmptyReturn(method.ReturnType);
        });

        var mediaSourceManager = StubProxy.Create<IMediaSourceManager>((method, args) =>
        {
            if (method.Name == "GetMediaStreams" && args != null && args.Length > 0 && Convert.ToInt64(args[0]) == 101)
            {
                return new List<MediaStream>
                {
                    new()
                    {
                        Type = MediaStreamType.Subtitle,
                        IsExternal = false,
                        Index = 3,
                        Codec = "ass",
                        Language = "eng",
                        Title = "English Signs"
                    }
                };
            }

            return StubProxy.EmptyReturn(method.ReturnType);
        });

        Config = new ConfigurationStore(DirectoryPath, null);
        Config.Update(c =>
        {
            c.EnableSubtitleTranslation = true;
            c.SubtitleApiBaseUrl = "http://127.0.0.1:1/v1";
            c.SubtitleApiKey = "test-key";
            c.SubtitleModelName = "test-model";
            c.DashboardSeriesPageSize = 6;
            c.SubtitleAllowedUserIds = allowedGuid.ToString("N");
        });

        SubService = new SubtitleTranslationService(library, null, mediaSourceManager, Config, null, DirectoryPath, null);

        Plugin = new Plugin();
        TestHelpers.SetPluginService(Plugin, nameof(Plugin.LibraryManager), library);
        TestHelpers.SetPluginService(Plugin, nameof(Plugin.ItemRepository), itemRepo);
        TestHelpers.SetPluginService(Plugin, nameof(Plugin.UserManager), userManager);
        TestHelpers.SetPluginService(Plugin, nameof(Plugin.ConfigStore), Config);
        TestHelpers.SetPluginService(Plugin, nameof(Plugin.SubtitleTranslationService), SubService);
    }

    public void ReleaseScan() => _scanGate.Set();

    public void Dispose()
    {
        _scanGate.Set();
        SubService.Dispose();
        _scanGate.Dispose();
        if (Directory.Exists(DirectoryPath))
        {
            Directory.Delete(DirectoryPath, true);
        }
    }
}

/// <summary>
/// Portable managed in-memory SQLitePCL.pretty assembly emitted via Reflection.Emit so
/// ProcessingLogRepository and LogsPageView regression tests run without external sqlite3 binaries.
/// </summary>
public static class InMemorySqliteShim
{
    private static int _registered;
    private static readonly ConcurrentDictionary<string, List<LogRow>> Tables = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, List<UsageRow>> UsageTables = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, List<GlossaryRow>> GlossaryTables = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, Dictionary<long, AnalyzedRow>> AnalyzedTables = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, Dictionary<long, IndexedItemRow>> IndexedTables = new(StringComparer.OrdinalIgnoreCase);

    public sealed class IndexedItemRow
    {
        public long ItemId;
        public string ItemType = "";
        public string Name = "";
        public string SeriesName = "";
        public long DateModified;
        public long UpdatedAt;
    }

    public sealed class UsageRow
    {
        public long Id;
        public long CreatedAt;
        public string Provider = "";
        public string Model = "";
        public long SeriesId;
        public long EpisodeId;
        public string SeriesName = "";
        public string EpisodeLabel = "";
        public string Result = "";
        public int Batches;
        public int TranslatedLines;
        public long PromptTokens;
        public long CompletionTokens;
        public long TotalTokens;
        public int UsageEstimated;
        public long DurationMs;
        public int IsPreview;
    }

    public sealed class GlossaryRow
    {
        public long Id;
        public long SeriesId;
        public string SourceTerm = "";
        public string TargetTerm = "";
        public string Note = "";
        public int AutoExtracted;
        public long UpdatedAt;
    }

    public sealed class AnalyzedRow
    {
        public long ItemId;
        public long MtimeTicks;
        public long FileSize;
        public int HasIntro;
        public int HasOutro;
        public string Source = "";
        public long UpdatedAt;
    }

    public sealed class LogRow
    {
        public long Id;
        public long CreatedAt;
        public string Category = "";
        public string Result = "";
        public string LibraryName = "";
        public long SeriesId;
        public string SeriesName = "";
        public long EpisodeId;
        public string EpisodeLabel = "";
        public string Content = "";
        public long DurationMs;
    }

    public sealed class StmtState
    {
        public string DbPath = "";
        public string Sql = "";
        public Dictionary<int, object?> Params = new();
        public List<object?[]>? Results;
        public int Cursor = -1;
        public bool Executed;
    }

    public static object OpenDb(string path)
    {
        Tables.GetOrAdd(path, _ => new List<LogRow>());
        return path;
    }

    public static void CloseDb(object state) { }

    public static void ExecuteSql(object connState, string sql)
    {
        var dbPath = (string)connState;
        if (sql.StartsWith("DELETE FROM processing_logs", StringComparison.OrdinalIgnoreCase))
        {
            var rows = Tables.GetOrAdd(dbPath, _ => new List<LogRow>());
            lock (rows) rows.Clear();
        }
        else if (sql.StartsWith("DELETE FROM api_usage_records", StringComparison.OrdinalIgnoreCase))
        {
            var rows = UsageTables.GetOrAdd(dbPath, _ => new List<UsageRow>());
            lock (rows) rows.Clear();
        }
        else if (sql.StartsWith("DELETE FROM analyzed_episodes", StringComparison.OrdinalIgnoreCase) && !sql.Contains("WHERE", StringComparison.OrdinalIgnoreCase))
        {
            var dict = AnalyzedTables.GetOrAdd(dbPath, _ => new Dictionary<long, AnalyzedRow>());
            lock (dict) dict.Clear();
        }
    }

    public static object PrepareSql(object connState, string sql) => new StmtState { DbPath = (string)connState, Sql = sql };
    public static void BindValue(object stmtState, int index, object? value) => ((StmtState)stmtState).Params[index] = value;

    public static bool StepStmt(object stmtObj)
    {
        var st = (StmtState)stmtObj;
        if (!st.Executed)
        {
            st.Executed = true;
            if (TryHandleAuxiliaryTables(st))
            {
                st.Cursor++;
                return st.Results != null && st.Cursor < st.Results.Count;
            }

            var rows = Tables.GetOrAdd(st.DbPath, _ => new List<LogRow>());
            lock (rows)
            {
                if (st.Sql.StartsWith("INSERT INTO processing_logs", StringComparison.OrdinalIgnoreCase))
                {
                    var nextId = rows.Count == 0 ? 1 : rows[^1].Id + 1;
                    rows.Add(new LogRow
                    {
                        Id = nextId,
                        CreatedAt = Convert.ToInt64(st.Params[0] ?? 0L),
                        Category = Convert.ToString(st.Params[1]) ?? "",
                        Result = Convert.ToString(st.Params[2]) ?? "",
                        LibraryName = Convert.ToString(st.Params[3]) ?? "",
                        SeriesId = Convert.ToInt64(st.Params[4] ?? 0L),
                        SeriesName = Convert.ToString(st.Params[5]) ?? "",
                        EpisodeId = Convert.ToInt64(st.Params[6] ?? 0L),
                        EpisodeLabel = Convert.ToString(st.Params[7]) ?? "",
                        Content = Convert.ToString(st.Params[8]) ?? "",
                        DurationMs = Convert.ToInt64(st.Params[9] ?? 0L)
                    });
                    st.Results = new List<object?[]>();
                }
                else if (st.Sql.StartsWith("SELECT COUNT(*)", StringComparison.OrdinalIgnoreCase))
                {
                    var filtered = ApplyFilters(rows, st.Sql, st.Params, out _);
                    st.Results = new List<object?[]> { new object?[] { (long)filtered.Count } };
                }
                else if (st.Sql.StartsWith("SELECT ", StringComparison.OrdinalIgnoreCase))
                {
                    var filtered = ApplyFilters(rows, st.Sql, st.Params, out var nextParamIdx);
                    var limit = st.Params.TryGetValue(nextParamIdx, out var l) ? Convert.ToInt32(l) : 100;
                    var offset = st.Params.TryGetValue(nextParamIdx + 1, out var o) ? Convert.ToInt32(o) : 0;
                    st.Results = filtered
                        .OrderByDescending(r => r.Id)
                        .Skip(offset)
                        .Take(limit)
                        .Select(r => new object?[] { r.Id, r.CreatedAt, r.Category, r.Result, r.LibraryName, r.SeriesId, r.SeriesName, r.EpisodeId, r.EpisodeLabel, r.Content, r.DurationMs })
                        .ToList();
                }
                else
                {
                    st.Results = new List<object?[]>();
                }
            }
        }

        st.Cursor++;
        return st.Results != null && st.Cursor < st.Results.Count;
    }

    private static bool TryHandleAuxiliaryTables(StmtState st)
    {
        var sql = st.Sql;

        // --- api_usage_records ---
        if (sql.Contains("api_usage_records", StringComparison.OrdinalIgnoreCase))
        {
            var rows = UsageTables.GetOrAdd(st.DbPath, _ => new List<UsageRow>());
            lock (rows)
            {
                if (sql.StartsWith("INSERT INTO api_usage_records", StringComparison.OrdinalIgnoreCase))
                {
                    var nextId = rows.Count == 0 ? 1 : rows[^1].Id + 1;
                    rows.Add(new UsageRow
                    {
                        Id = nextId,
                        CreatedAt = Convert.ToInt64(st.Params[0] ?? 0L),
                        Provider = Convert.ToString(st.Params[1]) ?? "",
                        Model = Convert.ToString(st.Params[2]) ?? "",
                        SeriesId = Convert.ToInt64(st.Params[3] ?? 0L),
                        EpisodeId = Convert.ToInt64(st.Params[4] ?? 0L),
                        SeriesName = Convert.ToString(st.Params[5]) ?? "",
                        EpisodeLabel = Convert.ToString(st.Params[6]) ?? "",
                        Result = Convert.ToString(st.Params[7]) ?? "",
                        Batches = Convert.ToInt32(st.Params[8] ?? 0),
                        TranslatedLines = Convert.ToInt32(st.Params[9] ?? 0),
                        PromptTokens = Convert.ToInt64(st.Params[10] ?? 0L),
                        CompletionTokens = Convert.ToInt64(st.Params[11] ?? 0L),
                        TotalTokens = Convert.ToInt64(st.Params[12] ?? 0L),
                        UsageEstimated = Convert.ToInt32(st.Params[13] ?? 0),
                        DurationMs = Convert.ToInt64(st.Params[14] ?? 0L),
                        IsPreview = Convert.ToInt32(st.Params[15] ?? 0)
                    });
                    st.Results = new List<object?[]>();
                    return true;
                }

                if (sql.StartsWith("DELETE FROM api_usage_records", StringComparison.OrdinalIgnoreCase))
                {
                    rows.Clear();
                    st.Results = new List<object?[]>();
                    return true;
                }

                if (sql.Contains("GROUP BY provider, model", StringComparison.OrdinalIgnoreCase))
                {
                    st.Results = rows
                        .Where(r => !string.IsNullOrEmpty(r.Model))
                        .GroupBy(r => (r.Provider, r.Model))
                        .Select(g =>
                        {
                            var succDurs = g.Where(x => x.IsPreview == 0 && x.Result == "Success" && x.DurationMs > 0).Select(x => (double)x.DurationMs).ToList();
                            return new
                            {
                                Key = g.Key,
                                Jobs = g.Count(x => x.IsPreview == 0),
                                Succ = g.Count(x => x.IsPreview == 0 && x.Result == "Success"),
                                Fail = g.Count(x => x.IsPreview == 0 && x.Result == "Failed"),
                                Toks = g.Sum(x => x.TotalTokens),
                                AvgMs = succDurs.Count > 0 ? succDurs.Average() : 0.0
                            };
                        })
                        .OrderByDescending(x => x.Toks)
                        .ThenByDescending(x => x.Jobs)
                        .Take(3)
                        .Select(x => new object?[] { x.Key.Provider, x.Key.Model, x.Jobs, x.Succ, x.Fail, x.Toks, x.AvgMs })
                        .ToList();
                    return true;
                }

                if (sql.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
                {
                    IEnumerable<UsageRow> q = rows;
                    if (sql.Contains("created_at >= ?", StringComparison.OrdinalIgnoreCase))
                    {
                        var cutoff = Convert.ToInt64(st.Params[0] ?? 0L);
                        q = q.Where(r => r.CreatedAt >= cutoff);
                    }
                    var list = q.ToList();
                    var succDurs = list.Where(x => x.IsPreview == 0 && x.Result == "Success" && x.DurationMs > 0).Select(x => (double)x.DurationMs).ToList();
                    st.Results = new List<object?[]>
                    {
                        new object?[]
                        {
                            list.Count(x => x.IsPreview == 0),
                            list.Count(x => x.IsPreview == 0 && x.Result == "Success"),
                            list.Count(x => x.IsPreview == 0 && x.Result == "Failed"),
                            list.Count(x => x.IsPreview == 1),
                            list.Where(x => x.IsPreview == 0).Sum(x => (long)x.TranslatedLines),
                            list.Sum(x => x.PromptTokens),
                            list.Sum(x => x.CompletionTokens),
                            list.Sum(x => x.TotalTokens),
                            succDurs.Count > 0 ? succDurs.Average() : 0.0,
                            list.Any(x => x.UsageEstimated != 0) ? 1 : 0
                        }
                    };
                    return true;
                }
            }

            st.Results = new List<object?[]>();
            return true;
        }

        // --- series_glossaries ---
        if (sql.Contains("series_glossaries", StringComparison.OrdinalIgnoreCase))
        {
            var rows = GlossaryTables.GetOrAdd(st.DbPath, _ => new List<GlossaryRow>());
            lock (rows)
            {
                if (sql.StartsWith("DELETE FROM series_glossaries", StringComparison.OrdinalIgnoreCase))
                {
                    var sid = Convert.ToInt64(st.Params[0] ?? 0L);
                    rows.RemoveAll(r => r.SeriesId == sid);
                    st.Results = new List<object?[]>();
                    return true;
                }

                if (sql.StartsWith("INSERT", StringComparison.OrdinalIgnoreCase))
                {
                    var sid = Convert.ToInt64(st.Params[0] ?? 0L);
                    var src = Convert.ToString(st.Params[1]) ?? "";
                    var tgt = Convert.ToString(st.Params[2]) ?? "";
                    var note = Convert.ToString(st.Params[3]) ?? "";
                    var isIgnore = sql.Contains("OR IGNORE", StringComparison.OrdinalIgnoreCase);
                    var auto = isIgnore ? 1 : Convert.ToInt32(st.Params[4] ?? 0);
                    var upd = isIgnore ? Convert.ToInt64(st.Params[4] ?? 0L) : Convert.ToInt64(st.Params[5] ?? 0L);

                    var existing = rows.FirstOrDefault(r => r.SeriesId == sid && string.Equals(r.SourceTerm, src, StringComparison.OrdinalIgnoreCase));
                    if (existing != null)
                    {
                        if (!isIgnore)
                        {
                            existing.TargetTerm = tgt;
                            existing.Note = note;
                            existing.AutoExtracted = auto;
                            existing.UpdatedAt = upd;
                        }
                    }
                    else
                    {
                        var nextId = rows.Count == 0 ? 1 : rows[^1].Id + 1;
                        rows.Add(new GlossaryRow
                        {
                            Id = nextId,
                            SeriesId = sid,
                            SourceTerm = src,
                            TargetTerm = tgt,
                            Note = note,
                            AutoExtracted = auto,
                            UpdatedAt = upd
                        });
                    }
                    st.Results = new List<object?[]>();
                    return true;
                }

                if (sql.Contains("GROUP BY series_id", StringComparison.OrdinalIgnoreCase))
                {
                    st.Results = rows.GroupBy(r => r.SeriesId)
                        .Select(g => new object?[] { g.Key, g.Count() })
                        .ToList();
                    return true;
                }

                if (sql.StartsWith("SELECT COUNT(*)", StringComparison.OrdinalIgnoreCase))
                {
                    var sid = Convert.ToInt64(st.Params[0] ?? 0L);
                    st.Results = new List<object?[]> { new object?[] { (long)rows.Count(r => r.SeriesId == sid) } };
                    return true;
                }

                if (sql.StartsWith("SELECT ", StringComparison.OrdinalIgnoreCase))
                {
                    var sid = Convert.ToInt64(st.Params[0] ?? 0L);
                    st.Results = rows
                        .Where(r => r.SeriesId == sid)
                        .OrderBy(r => r.AutoExtracted)
                        .ThenBy(r => r.Id)
                        .Select(r => new object?[] { r.SourceTerm, r.TargetTerm, r.Note, r.AutoExtracted, r.UpdatedAt })
                        .ToList();
                    return true;
                }
            }

            st.Results = new List<object?[]>();
            return true;
        }

        // --- analyzed_episodes & fp_cache ---
        if (sql.Contains("analyzed_episodes", StringComparison.OrdinalIgnoreCase) ||
            sql.Contains("fp_cache", StringComparison.OrdinalIgnoreCase))
        {
            var dict = AnalyzedTables.GetOrAdd(st.DbPath, _ => new Dictionary<long, AnalyzedRow>());
            lock (dict)
            {
                if (sql.StartsWith("INSERT OR REPLACE INTO analyzed_episodes", StringComparison.OrdinalIgnoreCase))
                {
                    var id = Convert.ToInt64(st.Params[0] ?? 0L);
                    dict[id] = new AnalyzedRow
                    {
                        ItemId = id,
                        MtimeTicks = Convert.ToInt64(st.Params[1] ?? 0L),
                        FileSize = Convert.ToInt64(st.Params[2] ?? 0L),
                        HasIntro = Convert.ToInt32(st.Params[3] ?? 0),
                        HasOutro = Convert.ToInt32(st.Params[4] ?? 0),
                        Source = Convert.ToString(st.Params[5]) ?? "",
                        UpdatedAt = Convert.ToInt64(st.Params[6] ?? 0L)
                    };
                    st.Results = new List<object?[]>();
                    return true;
                }

                if (sql.StartsWith("DELETE FROM analyzed_episodes", StringComparison.OrdinalIgnoreCase))
                {
                    if (st.Params.TryGetValue(0, out var rawId)) dict.Remove(Convert.ToInt64(rawId ?? 0L));
                    else dict.Clear();
                    st.Results = new List<object?[]>();
                    return true;
                }

                if (sql.StartsWith("SELECT source FROM analyzed_episodes", StringComparison.OrdinalIgnoreCase))
                {
                    var id = Convert.ToInt64(st.Params[0] ?? 0L);
                    st.Results = dict.TryGetValue(id, out var row)
                        ? new List<object?[]> { new object?[] { row.Source } }
                        : new List<object?[]>();
                    return true;
                }

                if (sql.StartsWith("SELECT mtime_ticks, file_size FROM analyzed_episodes", StringComparison.OrdinalIgnoreCase))
                {
                    var id = Convert.ToInt64(st.Params[0] ?? 0L);
                    st.Results = dict.TryGetValue(id, out var row)
                        ? new List<object?[]> { new object?[] { row.MtimeTicks, row.FileSize } }
                        : new List<object?[]>();
                    return true;
                }

                if (sql.StartsWith("SELECT item_id FROM analyzed_episodes", StringComparison.OrdinalIgnoreCase))
                {
                    st.Results = dict.Keys.Select(k => new object?[] { k }).ToList();
                    return true;
                }

                if (sql.StartsWith("SELECT item_id, mtime_ticks, file_size, has_intro, has_outro, source FROM analyzed_episodes", StringComparison.OrdinalIgnoreCase))
                {
                    st.Results = dict.Values
                        .Select(r => new object?[] { r.ItemId, r.MtimeTicks, r.FileSize, r.HasIntro, r.HasOutro, r.Source })
                        .ToList();
                    return true;
                }
            }

            st.Results = new List<object?[]>();
            return true;
        }

        // --- indexed_items & search_fts ---
        if (sql.Contains("indexed_items", StringComparison.OrdinalIgnoreCase) ||
            sql.Contains("search_fts", StringComparison.OrdinalIgnoreCase))
        {
            var dict = IndexedTables.GetOrAdd(st.DbPath, _ => new Dictionary<long, IndexedItemRow>());
            lock (dict)
            {
                if (sql.StartsWith("INSERT OR REPLACE INTO indexed_items", StringComparison.OrdinalIgnoreCase))
                {
                    var id = Convert.ToInt64(st.Params[0] ?? 0L);
                    dict[id] = new IndexedItemRow
                    {
                        ItemId = id,
                        ItemType = Convert.ToString(st.Params[1]) ?? "",
                        Name = Convert.ToString(st.Params[2]) ?? "",
                        SeriesName = Convert.ToString(st.Params[3]) ?? "",
                        DateModified = Convert.ToInt64(st.Params[4] ?? 0L),
                        UpdatedAt = Convert.ToInt64(st.Params[5] ?? 0L)
                    };
                    st.Results = new List<object?[]>();
                    return true;
                }

                if (sql.StartsWith("SELECT item_id, item_type, name, series_name, date_modified FROM indexed_items", StringComparison.OrdinalIgnoreCase))
                {
                    st.Results = dict.Values
                        .Select(r => new object?[] { r.ItemId, r.ItemType, r.Name, r.SeriesName, r.DateModified })
                        .ToList();
                    return true;
                }
            }

            st.Results = new List<object?[]>();
            return true;
        }

        return false;
    }

    private static List<LogRow> ApplyFilters(List<LogRow> rows, string sql, Dictionary<int, object?> prm, out int nextIdx)
    {
        IEnumerable<LogRow> q = rows;
        var idx = 0;
        if (sql.Contains("category = ?", StringComparison.OrdinalIgnoreCase))
        {
            var cat = Convert.ToString(prm[idx++]) ?? "";
            q = q.Where(r => string.Equals(r.Category, cat, StringComparison.OrdinalIgnoreCase));
        }
        if (sql.Contains("result = ?", StringComparison.OrdinalIgnoreCase))
        {
            var res = Convert.ToString(prm[idx++]) ?? "";
            q = q.Where(r => string.Equals(r.Result, res, StringComparison.OrdinalIgnoreCase));
        }
        if (sql.Contains("LIKE ?", StringComparison.OrdinalIgnoreCase))
        {
            var pattern = (Convert.ToString(prm[idx]) ?? "").Trim('%');
            idx += 4;
            q = q.Where(r =>
                r.SeriesName.Contains(pattern, StringComparison.OrdinalIgnoreCase) ||
                r.EpisodeLabel.Contains(pattern, StringComparison.OrdinalIgnoreCase) ||
                r.LibraryName.Contains(pattern, StringComparison.OrdinalIgnoreCase) ||
                r.Content.Contains(pattern, StringComparison.OrdinalIgnoreCase));
        }
        nextIdx = idx;
        return q.ToList();
    }

    public static bool ColIsNull(object st, int col) => ((StmtState)st).Results![((StmtState)st).Cursor][col] == null;
    public static long ColInt64(object st, int col) => Convert.ToInt64(((StmtState)st).Results![((StmtState)st).Cursor][col] ?? 0L);
    public static int ColInt(object st, int col) => Convert.ToInt32(((StmtState)st).Results![((StmtState)st).Cursor][col] ?? 0);
    public static double ColDouble(object st, int col) => Convert.ToDouble(((StmtState)st).Results![((StmtState)st).Cursor][col] ?? 0.0);
    public static string ColString(object st, int col) => Convert.ToString(((StmtState)st).Results![((StmtState)st).Cursor][col]) ?? "";
    public static byte[] ColBlob(object st, int col) => ((StmtState)st).Results![((StmtState)st).Cursor][col] as byte[] ?? Array.Empty<byte>();

    public static void EnsureRegistered()
    {
        if (Interlocked.Exchange(ref _registered, 1) != 0) return;

        var ab = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("SQLitePCL.pretty"), AssemblyBuilderAccess.Run);
        var mb = ab.DefineDynamicModule("SQLitePCL.pretty");

        // 1. ConnectionFlags enum
        var flagsEnum = mb.DefineEnum("SQLitePCL.pretty.ConnectionFlags", TypeAttributes.Public, typeof(int));
        flagsEnum.DefineLiteral("ReadWrite", 2);
        flagsEnum.DefineLiteral("Create", 4);
        flagsEnum.DefineLiteral("FullMutex", 65536);
        var flagsType = flagsEnum.CreateType()!;

        // 2. IDatabaseConnection : IDisposable
        var iDbConn = mb.DefineType("SQLitePCL.pretty.IDatabaseConnection", TypeAttributes.Public | TypeAttributes.Interface | TypeAttributes.Abstract, null, new[] { typeof(IDisposable) });
        var iDbConnType = iDbConn.CreateType()!;

        // 3. IBindParameter
        var iBind = mb.DefineType("SQLitePCL.pretty.IBindParameter", TypeAttributes.Public | TypeAttributes.Interface | TypeAttributes.Abstract);
        var mBindStr = iBind.DefineMethod("Bind", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(void), new[] { typeof(string) });
        var mBindLong = iBind.DefineMethod("Bind", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(void), new[] { typeof(long) });
        var mBindInt = iBind.DefineMethod("Bind", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(void), new[] { typeof(int) });
        var mBindDbl = iBind.DefineMethod("Bind", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(void), new[] { typeof(double) });
        var mBindBytes = iBind.DefineMethod("Bind", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(void), new[] { typeof(byte[]) });
        var mBindNull = iBind.DefineMethod("BindNull", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(void), Type.EmptyTypes);
        var iBindType = iBind.CreateType()!;

        // 4. IResultSet
        var iRs = mb.DefineType("SQLitePCL.pretty.IResultSet", TypeAttributes.Public | TypeAttributes.Interface | TypeAttributes.Abstract);
        var mRsNull = iRs.DefineMethod("IsDBNull", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(bool), new[] { typeof(int) });
        var mRsLong = iRs.DefineMethod("GetInt64", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(long), new[] { typeof(int) });
        var mRsInt = iRs.DefineMethod("GetInt", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(int), new[] { typeof(int) });
        var mRsDbl = iRs.DefineMethod("GetDouble", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(double), new[] { typeof(int) });
        var mRsStr = iRs.DefineMethod("GetString", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(string), new[] { typeof(int) });
        var mRsBlob = iRs.DefineMethod("GetBlob", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual, typeof(byte[]), new[] { typeof(int) });
        var iRsType = iRs.CreateType()!;

        // 5. BindParamImpl : IBindParameter
        var bindImpl = mb.DefineType("SQLitePCL.pretty.BindParamImpl", TypeAttributes.Public | TypeAttributes.Sealed, typeof(object), new[] { iBindType });
        var bpState = bindImpl.DefineField("_st", typeof(object), FieldAttributes.Private);
        var bpIdx = bindImpl.DefineField("_idx", typeof(int), FieldAttributes.Private);
        var bpCtor = bindImpl.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, new[] { typeof(object), typeof(int) });
        var il = bpCtor.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Stfld, bpState);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldarg_2); il.Emit(OpCodes.Stfld, bpIdx);
        il.Emit(OpCodes.Ret);

        var bindHelper = typeof(InMemorySqliteShim).GetMethod(nameof(BindValue))!;
        void EmitBind(MethodInfo ifaceMethod, Type[] paramTypes, Type? boxType)
        {
            var m = bindImpl.DefineMethod(ifaceMethod.Name, MethodAttributes.Public | MethodAttributes.Virtual, typeof(void), paramTypes);
            var g = m.GetILGenerator();
            g.Emit(OpCodes.Ldarg_0); g.Emit(OpCodes.Ldfld, bpState);
            g.Emit(OpCodes.Ldarg_0); g.Emit(OpCodes.Ldfld, bpIdx);
            if (paramTypes.Length == 0) { g.Emit(OpCodes.Ldnull); }
            else
            {
                g.Emit(OpCodes.Ldarg_1);
                if (boxType != null) g.Emit(OpCodes.Box, boxType);
            }
            g.Emit(OpCodes.Call, bindHelper);
            g.Emit(OpCodes.Ret);
            bindImpl.DefineMethodOverride(m, ifaceMethod);
        }
        EmitBind(mBindStr, new[] { typeof(string) }, null);
        EmitBind(mBindLong, new[] { typeof(long) }, typeof(long));
        EmitBind(mBindInt, new[] { typeof(int) }, typeof(int));
        EmitBind(mBindDbl, new[] { typeof(double) }, typeof(double));
        EmitBind(mBindBytes, new[] { typeof(byte[]) }, null);
        EmitBind(mBindNull, Type.EmptyTypes, null);
        var bindImplType = bindImpl.CreateType()!;

        // 6. BindParameterOrderedDictionary
        var bindDict = mb.DefineType("SQLitePCL.pretty.BindParameterOrderedDictionary", TypeAttributes.Public | TypeAttributes.Sealed);
        var bdState = bindDict.DefineField("_st", typeof(object), FieldAttributes.Private);
        var bdCtor = bindDict.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, new[] { typeof(object) });
        il = bdCtor.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Stfld, bdState);
        il.Emit(OpCodes.Ret);
        var bdItemProp = bindDict.DefineProperty("Item", PropertyAttributes.None, iBindType, new[] { typeof(int) });
        var bdGet = bindDict.DefineMethod("get_Item", MethodAttributes.Public | MethodAttributes.SpecialName, iBindType, new[] { typeof(int) });
        il = bdGet.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, bdState);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Newobj, bindImplType.GetConstructor(new[] { typeof(object), typeof(int) })!);
        il.Emit(OpCodes.Ret);
        bdItemProp.SetGetMethod(bdGet);
        var bindDictType = bindDict.CreateType()!;

        // 7. IStatement : IEnumerator<IResultSet>, IDisposable
        var iEnumRsType = typeof(IEnumerator<>).MakeGenericType(iRsType);
        var iStmt = mb.DefineType("SQLitePCL.pretty.IStatement", TypeAttributes.Public | TypeAttributes.Interface | TypeAttributes.Abstract, null, new[] { iEnumRsType, typeof(IDisposable) });
        var pBindParams = iStmt.DefineProperty("BindParameters", PropertyAttributes.None, bindDictType, Type.EmptyTypes);
        var mGetBindParams = iStmt.DefineMethod("get_BindParameters", MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual | MethodAttributes.SpecialName, bindDictType, Type.EmptyTypes);
        pBindParams.SetGetMethod(mGetBindParams);
        var iStmtType = iStmt.CreateType()!;

        // 8. ResultSetImpl : IResultSet
        var rsImpl = mb.DefineType("SQLitePCL.pretty.ResultSetImpl", TypeAttributes.Public | TypeAttributes.Sealed, typeof(object), new[] { iRsType });
        var rsState = rsImpl.DefineField("_st", typeof(object), FieldAttributes.Private);
        var rsCtor = rsImpl.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, new[] { typeof(object) });
        il = rsCtor.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Stfld, rsState);
        il.Emit(OpCodes.Ret);
        void EmitRs(MethodInfo ifaceMethod, string helperName)
        {
            var m = rsImpl.DefineMethod(ifaceMethod.Name, MethodAttributes.Public | MethodAttributes.Virtual, ifaceMethod.ReturnType, new[] { typeof(int) });
            var g = m.GetILGenerator();
            g.Emit(OpCodes.Ldarg_0); g.Emit(OpCodes.Ldfld, rsState);
            g.Emit(OpCodes.Ldarg_1);
            g.Emit(OpCodes.Call, typeof(InMemorySqliteShim).GetMethod(helperName)!);
            g.Emit(OpCodes.Ret);
            rsImpl.DefineMethodOverride(m, ifaceMethod);
        }
        EmitRs(mRsNull, nameof(ColIsNull)); EmitRs(mRsLong, nameof(ColInt64)); EmitRs(mRsInt, nameof(ColInt));
        EmitRs(mRsDbl, nameof(ColDouble)); EmitRs(mRsStr, nameof(ColString)); EmitRs(mRsBlob, nameof(ColBlob));
        var rsImplType = rsImpl.CreateType()!;

        // 9. ConnImpl : IDatabaseConnection
        var connImpl = mb.DefineType("SQLitePCL.pretty.ConnImpl", TypeAttributes.Public | TypeAttributes.Sealed, typeof(object), new[] { iDbConnType });
        var connState = connImpl.DefineField("State", typeof(object), FieldAttributes.Public);
        var connCtor = connImpl.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, new[] { typeof(object) });
        il = connCtor.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Stfld, connState);
        il.Emit(OpCodes.Ret);
        var mConnDisp = connImpl.DefineMethod("Dispose", MethodAttributes.Public | MethodAttributes.Virtual, typeof(void), Type.EmptyTypes);
        il = mConnDisp.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, connState);
        il.Emit(OpCodes.Call, typeof(InMemorySqliteShim).GetMethod(nameof(CloseDb))!);
        il.Emit(OpCodes.Ret);
        connImpl.DefineMethodOverride(mConnDisp, typeof(IDisposable).GetMethod("Dispose")!);
        var connImplType = connImpl.CreateType()!;

        // 10. StmtImpl : IStatement
        var stmtImpl = mb.DefineType("SQLitePCL.pretty.StmtImpl", TypeAttributes.Public | TypeAttributes.Sealed, typeof(object), new[] { iStmtType });
        var stState = stmtImpl.DefineField("_st", typeof(object), FieldAttributes.Private);
        var stRs = stmtImpl.DefineField("_rs", iRsType, FieldAttributes.Private);
        var stBp = stmtImpl.DefineField("_bp", bindDictType, FieldAttributes.Private);
        var stmtCtor = stmtImpl.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, new[] { typeof(object) });
        il = stmtCtor.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Stfld, stState);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Newobj, rsImplType.GetConstructor(new[] { typeof(object) })!); il.Emit(OpCodes.Stfld, stRs);
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Newobj, bindDictType.GetConstructor(new[] { typeof(object) })!); il.Emit(OpCodes.Stfld, stBp);
        il.Emit(OpCodes.Ret);

        var mStmtBp = stmtImpl.DefineMethod("get_BindParameters", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName, bindDictType, Type.EmptyTypes);
        il = mStmtBp.GetILGenerator(); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, stBp); il.Emit(OpCodes.Ret);
        stmtImpl.DefineMethodOverride(mStmtBp, mGetBindParams);

        var mMoveNext = stmtImpl.DefineMethod("MoveNext", MethodAttributes.Public | MethodAttributes.Virtual, typeof(bool), Type.EmptyTypes);
        il = mMoveNext.GetILGenerator(); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, stState); il.Emit(OpCodes.Call, typeof(InMemorySqliteShim).GetMethod(nameof(StepStmt))!); il.Emit(OpCodes.Ret);
        stmtImpl.DefineMethodOverride(mMoveNext, typeof(IEnumerator).GetMethod("MoveNext")!);

        var mCurrGen = stmtImpl.DefineMethod("get_Current", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName, iRsType, Type.EmptyTypes);
        il = mCurrGen.GetILGenerator(); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, stRs); il.Emit(OpCodes.Ret);
        stmtImpl.DefineMethodOverride(mCurrGen, iEnumRsType.GetProperty("Current")!.GetGetMethod()!);

        var mCurrObj = stmtImpl.DefineMethod("System.Collections.IEnumerator.get_Current", MethodAttributes.Private | MethodAttributes.Virtual | MethodAttributes.SpecialName, typeof(object), Type.EmptyTypes);
        il = mCurrObj.GetILGenerator(); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, stRs); il.Emit(OpCodes.Ret);
        stmtImpl.DefineMethodOverride(mCurrObj, typeof(IEnumerator).GetProperty("Current")!.GetGetMethod()!);

        var mReset = stmtImpl.DefineMethod("Reset", MethodAttributes.Public | MethodAttributes.Virtual, typeof(void), Type.EmptyTypes);
        il = mReset.GetILGenerator(); il.Emit(OpCodes.Ret);
        stmtImpl.DefineMethodOverride(mReset, typeof(IEnumerator).GetMethod("Reset")!);

        var mStmtDisp = stmtImpl.DefineMethod("Dispose", MethodAttributes.Public | MethodAttributes.Virtual, typeof(void), Type.EmptyTypes);
        il = mStmtDisp.GetILGenerator(); il.Emit(OpCodes.Ret);
        stmtImpl.DefineMethodOverride(mStmtDisp, typeof(IDisposable).GetMethod("Dispose")!);
        var stmtImplType = stmtImpl.CreateType()!;

        // 11. SQLite3.Open
        var sqlite3 = mb.DefineType("SQLitePCL.pretty.SQLite3", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var mOpen = sqlite3.DefineMethod("Open", MethodAttributes.Public | MethodAttributes.Static, iDbConnType, new[] { typeof(string), flagsType, typeof(string), typeof(bool) });
        il = mOpen.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Call, typeof(InMemorySqliteShim).GetMethod(nameof(OpenDb))!);
        il.Emit(OpCodes.Newobj, connImplType.GetConstructor(new[] { typeof(object) })!);
        il.Emit(OpCodes.Ret);
        sqlite3.CreateType();

        // 12. DatabaseConnection.Execute & PrepareStatement
        var dbConn = mb.DefineType("SQLitePCL.pretty.DatabaseConnection", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var mExec = dbConn.DefineMethod("Execute", MethodAttributes.Public | MethodAttributes.Static, typeof(void), new[] { iDbConnType, typeof(string) });
        il = mExec.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, connImplType); il.Emit(OpCodes.Ldfld, connImplType.GetField("State")!);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Call, typeof(InMemorySqliteShim).GetMethod(nameof(ExecuteSql))!);
        il.Emit(OpCodes.Ret);

        var mPrep = dbConn.DefineMethod("PrepareStatement", MethodAttributes.Public | MethodAttributes.Static, iStmtType, new[] { iDbConnType, typeof(string) });
        il = mPrep.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, connImplType); il.Emit(OpCodes.Ldfld, connImplType.GetField("State")!);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Call, typeof(InMemorySqliteShim).GetMethod(nameof(PrepareSql))!);
        il.Emit(OpCodes.Newobj, stmtImplType.GetConstructor(new[] { typeof(object) })!);
        il.Emit(OpCodes.Ret);
        dbConn.CreateType();
    }
}
