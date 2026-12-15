using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Lumina.Emby;
using Lumina.Emby.Api;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;
using Lumina.Emby.Subtitle;
using Lumina.Emby.UI;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;

var tests = new (string Name, Func<Task> Run)[]
{
    ("progress snapshots retain batch/line counts and exclude finished jobs", TestTracker),
    ("manual dropdown changes preserve edits and do not send duplicate refreshes", TestManualSelectors),
    ("background API exposes detailed progress and live summaries", TestActiveApi),
    ("manual jobs return queued immediately and report real batch progress", TestTranslationProgress),
    ("auto scan reports intermediate progress within an episode", TestAutoProgress),
    ("cancelled queued jobs leave the active list without releasing an unowned slot", TestQueuedCancellation),
    ("duplicate jobs do not remove the running job's source lock", TestDuplicateSource)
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

static void SetPluginService(Plugin plugin, string name, object value) => typeof(Plugin).GetProperty(name)!.SetValue(plugin, value);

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

    public async ValueTask DisposeAsync()
    {
        ReleaseFirst.TrySetResult();
        _listener.Close();
        await _loop;
    }
}
