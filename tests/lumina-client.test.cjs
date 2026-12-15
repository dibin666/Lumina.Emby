const assert = require("node:assert/strict");
const { test } = require("node:test");
const { execFileSync } = require("node:child_process");
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");

// Run the real client and DOM/layout code in Chromium without requiring a live Emby server.
// Only the startup call is replaced with a test bridge; production files are not modified.
function browserSuite() {
    const T = window.__luminaTest;
    const results = [];
    const requests = [];
    let active = { IsAnyRunning: false, SubtitleRunning: false, Items: [] };
    let submitted = { JobId: "manual-job", State: "Queued", Percent: 0 };
    let jobState = { State: "Queued", Percent: 0 };
    let failNextPoll = false;
    let userId = "test-user";
    let itemReads = 0;
    window.ApiClient = {
        getCurrentUserId: () => userId,
        accessToken: () => "test-token",
        getUrl: (p) => "http://fixture.invalid/" + p,
        getItem: async () => { itemReads++; return {}; }
    };
    window.Emby = { importModule: async () => ({}) };
    window.fetch = async (url, opts = {}) => {
        const endpoint = new URL(url).pathname;
        requests.push({ endpoint, method: opts.method || "GET", body: opts.body && JSON.parse(opts.body) });
        let data;
        if (endpoint.endsWith("/Permissions")) data = { CanTranslateSubtitles: true };
        else if (endpoint.includes("/Episode/")) data = {
            EpisodeId: 101, SeriesName: "测试剧集", EpisodeLabel: "S01E01 第一集",
            Tracks: [{ Path: "/media/episode.ja.srt", IsExternal: true, Format: "SRT", Language: "ja", DisplayName: "日语字幕", FileSizeBytes: 100 }]
        };
        else if (endpoint.endsWith("/Translate")) data = submitted;
        else if (endpoint.includes("/Job/")) {
            if (failNextPoll) { failNextPoll = false; throw new Error("temporary network error"); }
            data = jobState;
        }
        else if (endpoint.endsWith("/ActiveTasks")) data = active;
        else if (endpoint.endsWith("/Overview")) data = { Summary: {}, Libraries: [] };
        else data = {};
        return { ok: true, status: 200, text: async () => JSON.stringify(data) };
    };
    const check = (ok, msg) => { if (!ok) throw new Error(msg); };
    const wait = (ms = 20) => new Promise((resolve) => setTimeout(resolve, ms));
    const until = async (fn) => {
        for (let i = 0; i < 100; i++) { if (fn()) return; await wait(10); }
        throw new Error("condition did not settle");
    };
    const reset = () => {
        const modal = document.getElementById("lumina-sub-modal");
        if (modal) modal.dispatchEvent(new Event("lumina-close"));
        T.reset();
        document.body.innerHTML = "";
        document.documentElement.lang = "zh-CN";
        T.setLanguage("zh-CN");
        requests.length = 0;
    };
    const step = async (name, run) => {
        try { await run(); results.push({ name, ok: true }); }
        catch (error) { results.push({ name, ok: false, error: String(error.stack || error) }); }
    };
    const settingsFixture = () => {
        document.body.innerHTML = `<header class="skinHeader" style="position:fixed;top:0;left:0;width:100%;height:70px">Emby</header>
          <div class="page"><div class="scrollFrameY"><div class="scrollSlider"><div class="tabContent">
            <h2 class="mainSubTitle">字幕翻译</h2><p class="editorDescription">配置大模型接口与字幕翻译规则。</p>
            <form class="genericEditForm"><div class="genericEditContainer">
              <div class="checkboxContainer"><label><input type="checkbox" data-id="EnableSubtitleTranslation" checked>启用字幕翻译</label></div>
              <h3 class="sectionTitle">手动翻译</h3>
              <div class="selectContainer"><label>选择剧集</label><select id="manual-series" data-id="ManualSeriesId"><option value="">-- 请选择剧集 --</option><option value="11" selected>测试剧集</option><option value="22">第二部剧集</option></select></div>
              <div class="selectContainer"><label>选择单集</label><select data-id="ManualEpisodeId"><option value="">全部单集</option><option value="101">S01E01</option></select></div>
              <div class="inputContainer"><label>模型名称</label><input data-id="SubtitleModelName" value="unsaved-model"></div>
              <div class="formDialogFooter"><button type="submit">保存</button></div>
            </div></form>
          </div></div></div></div>`;
        T.detectPages();
        return document.querySelector("form");
    };
    const running = () => ({
        IsAnyRunning: true, SubtitleRunning: true, SubtitlePercent: 49,
        SubtitleActiveCount: 1, SubtitleRunningCount: 1, SubtitleQueuedCount: 0,
        SubtitleCompletedCount: 2, SubtitleFailedCount: 0,
        SubtitleStatusText: "AI 翻译第 4/8 批 · 49%",
        Items: [{ TaskType: "Subtitle", TaskTypeLabel: "字幕翻译", State: "Running", SeriesName: "测试剧集", EpisodeLabel: "S01E01",
            SourceFile: "episode.ja.srt", Stage: "AI 翻译第 4/8 批", Percent: 49, CompletedBatches: 3, TotalBatches: 8, TranslatedLines: 15, TotalLines: 40, ElapsedSeconds: 75 }]
    });

    return (async () => {
        T.injectStyles();
        await step("progress cards show percentage, stage, batches, lines and elapsed time", async () => {
            reset();
            const html = T.renderActiveTaskItemHtml(running().Items[0], window.ApiClient, T.placeholderSvg());
            const el = document.createElement("div");
            el.innerHTML = html;
            check(el.textContent.includes("49%") && el.textContent.includes("AI 翻译第 4/8 批"), "missing stage/percentage");
            check(el.textContent.includes("批次 3/8 · 15/40 条") && el.textContent.includes("已用 1m15s"), "missing batch/line/elapsed details");
            T.setLanguage("zh-TW");
            check(T.formatActiveDetailText({ totalBatches: 8, completedBatches: 3, totalLines: 40, translatedLines: 15 }).includes("15/40 筆"), "traditional localization missing");
            T.setLanguage("zh-CN");
            check(T.formatActiveDetailText({ State: "Queued", Percent: 0 }) === "排队中", "queued state missing");
            const unsafe = T.renderActiveTaskItemHtml({ ...running().Items[0], Stage: '<img src=x onerror="alert(1)">' }, window.ApiClient, T.placeholderSvg());
            check(unsafe.includes("&lt;img") && !unsafe.includes('<img src=x'), "stage text is not escaped");
        });
        await step("dashboard polling updates the summary and detailed task progress", async () => {
            reset();
            const root = document.createElement("div");
            root.className = "lumina-root";
            root.innerHTML = '<div id="lumina-dash-top"></div><div id="lumina-dash-active"></div>';
            document.body.appendChild(root);
            T.dashState.mountedEl = root;
            T.dashState.cachedData = { Summary: { SubtitleStatusText: "old status" } };
            active = running();
            await T.refreshDashboardActive();
            check(root.querySelector("#lumina-dash-top").textContent.includes("49%"), "summary percentage did not update");
            check(root.querySelector("#lumina-dash-active").textContent.includes("批次 3/8 · 15/40 条"), "API details not rendered");
            const observer = new MutationObserver(() => {});
            observer.observe(root.querySelector("#lumina-dash-top"), { childList: true });
            T.renderDashboardSummary(root, {});
            check(observer.takeRecords().length === 0, "unchanged summary was rebuilt");
            observer.disconnect();
            active = { IsAnyRunning: false, SubtitleRunning: false, SubtitleStatusText: "就绪", Items: [] };
            await T.refreshDashboardActive();
            await wait();
            check(root.querySelector("#lumina-dash-active").textContent.includes("当前无正在处理的任务"), "completed tasks remain visible");
            check(!root.querySelector("#lumina-dash-top").textContent.includes("49%"), "summary remains stuck running");
        });
        await step("accepted translation closes the dialog and keeps watching in the background", async () => {
            reset();
            document.body.innerHTML = '<div class="page">Episode</div>';
            window.location.hash = "!/item?id=101";
            submitted = { JobId: "manual-job", State: "Queued", Percent: 0 };
            jobState = { State: "Queued", Percent: 0 };
            let completed = 0;
            T.openSubtitleModal(101, { onCompleted: () => completed++ });
            await until(() => !document.querySelector("#lumina-sub-start").disabled);
            const button = document.querySelector("#lumina-sub-start");
            button.click(); button.click();
            check(button.textContent === "提交中...", "button shows translating rather than submitting");
            await until(() => !document.getElementById("lumina-sub-modal"));
            check(requests.filter(r => r.method === "POST").length === 1, "duplicate submission");
            check(requests.find(r => r.method === "POST").body.SubtitlePath === "/media/episode.ja.srt", "selected track was lost");
            check(T.backgroundJobCount() === 1 && document.querySelector(".lumina-toast").textContent.includes("已转入后台"), "job was not handed off");
            await T.pollBackgroundSubtitleJobs();
            check(T.backgroundJobCount() === 1, "queued job disappeared");
            window.location.hash = "!/item?id=999";
            let pageRefreshes = 0;
            document.querySelector(".page").addEventListener("viewshow", () => pageRefreshes++);
            jobState = { State: "Completed", Percent: 100, OutputFile: "episode.自动翻译.srt" };
            await T.pollBackgroundSubtitleJobs();
            await wait();
            check(T.backgroundJobCount() === 0 && !T.backgroundTimerRunning(), "finished watcher did not stop");
            check(completed === 1 && pageRefreshes === 0 && itemReads === 0, "completion refreshed an unrelated item page");
            check(Array.from(document.querySelectorAll(".lumina-toast")).some(el => el.textContent.includes("episode.自动翻译.srt")), "output filename missing from completion");
        });
        await step("failed submissions stay editable; immediate skipped jobs are terminal", async () => {
            reset();
            submitted = { State: "Failed", ErrorMessage: "未配置模型" };
            T.openSubtitleModal(101);
            await until(() => !document.querySelector("#lumina-sub-start").disabled);
            document.querySelector("#lumina-sub-start").click();
            await until(() => !document.querySelector("#lumina-sub-start").disabled);
            check(document.querySelector("#lumina-sub-body").textContent.includes("未配置模型"), "submission error missing");
            check(document.querySelector("#lumina-sub-start").textContent === "开始翻译" && T.backgroundJobCount() === 0, "failed submission is stuck");
            submitted = { JobId: "skipped", State: "Skipped", Stage: "目标翻译字幕已存在" };
            document.querySelector("#lumina-sub-start").click();
            await until(() => !document.getElementById("lumina-sub-modal"));
            check(T.backgroundJobCount() === 0 && !T.backgroundTimerRunning(), "immediate skip was incorrectly watched forever");
            check(Array.from(document.querySelectorAll(".lumina-toast")).some(el => el.textContent.includes("已跳过")), "skip result missing");
        });
        await step("watcher survives network failures and never follows jobs across user changes", async () => {
            reset();
            jobState = { State: "Running", Percent: 25 };
            T.trackBackgroundSubtitleJob("network-job", 101, "第一集");
            failNextPoll = true;
            await T.pollBackgroundSubtitleJobs();
            check(T.backgroundJobCount() === 1, "transient failure dropped the job");
            jobState = { State: "Cancelled" };
            await T.pollBackgroundSubtitleJobs();
            check(T.backgroundJobCount() === 0 && document.querySelector(".lumina-toast").textContent.includes("已取消"), "cancelled state missing");
            T.trackBackgroundSubtitleJob("old-user-job", 101, "第一集");
            const polls = requests.length;
            userId = "different-user";
            await T.pollBackgroundSubtitleJobs();
            check(T.backgroundJobCount() === 0 && requests.length === polls, "old user's job was polled after account switch");
            userId = "test-user";
        });
        await step("repeated layout syncs do not remove/reapply the top margin", async () => {
            reset();
            active = { IsAnyRunning: false, Items: [] };
            const form = settingsFixture();
            await wait(80);
            const original = form.getBoundingClientRect().top;
            const observer = new MutationObserver(() => {});
            observer.observe(form, { attributes: true, attributeFilter: ["style"] });
            for (let i = 0; i < 20; i++) T.syncViewportShell(document.querySelector(".tabContent"), form, "settings");
            check(observer.takeRecords().length === 0, "stable layout keeps rewriting the form's style");
            check(Math.abs(original - form.getBoundingClientRect().top) < 1, "form position changes on repeated sync");
            observer.disconnect();
        });
        await step("focused manual select is not repainted or moved by progress updates", async () => {
            reset();
            active = running();
            const form = settingsFixture();
            await wait(80);
            const select = document.getElementById("manual-series");
            select.focus();
            const initialRect = select.getBoundingClientRect();
            const observer = new MutationObserver(() => {});
            observer.observe(form, { subtree: true, attributes: true, childList: true, characterData: true });
            active = { ...running(), SubtitlePercent: 81, Items: [{ ...running().Items[0], Percent: 81, Stage: "AI 翻译第 7/8 批", CompletedBatches: 6, TranslatedLines: 30 }] };
            await T.refreshSubtitleSettingsProgress();
            for (let i = 0; i < 20; i++) T.detectPages();
            check(observer.takeRecords().length === 0, "focused select/form was mutated");
            check(select === document.getElementById("manual-series") && select.value === "11" && document.activeElement === select, "selection or focus was lost");
            check(Math.abs(select.getBoundingClientRect().top - initialRect.top) < 1, "open select moved");
            observer.disconnect();
            select.blur();
            T.detectPages();
            check(document.getElementById("lumina-subtitle-active").textContent.includes("批次 6/8 · 30/40 条"), "deferred progress did not render after blur");
            check(document.querySelector('[data-id="SubtitleModelName"]').value === "unsaved-model", "unsaved field reset");
        });
        await step("page observer and resize events defer native-select work until focusout", async () => {
            reset();
            active = running();
            const form = settingsFixture();
            T.init();
            await wait(100);
            const select = document.getElementById("manual-series");
            select.focus();
            const observer = new MutationObserver(() => {});
            observer.observe(form, { subtree: true, attributes: true, childList: true, characterData: true });
            window.dispatchEvent(new Event("resize"));
            const unrelated = document.createElement("div");
            document.body.appendChild(unrelated);
            active = { ...running(), Items: [{ ...running().Items[0], Stage: "写入译文字幕", Percent: 93 }] };
            await T.refreshSubtitleSettingsProgress();
            await wait(100);
            check(observer.takeRecords().length === 0 && document.activeElement === select, "observer/resize interrupted the focused dropdown");
            observer.disconnect();
            select.blur();
            await until(() => document.getElementById("lumina-subtitle-active").textContent.includes("写入译文字幕"));
        });
        T.reset();
        const output = document.createElement("pre");
        output.id = "lumina-test-result";
        output.textContent = JSON.stringify(results);
        document.body.appendChild(output);
    })();
}

test("Lumina client browser regressions", async (t) => {
    const executable = process.env.CHROMIUM_PATH || "/usr/bin/chromium";
    if (!fs.existsSync(executable)) {
        t.skip("Set CHROMIUM_PATH to a Chromium executable to run real DOM/layout regressions");
        return;
    }
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), "lumina-client-tests-"));
    try {
        const source = fs.readFileSync(path.join(__dirname, "../Lumina.Emby/Resources/lumina-client.js"), "utf8");
        const start = source.lastIndexOf('    if (document.readyState === "loading")');
        assert.ok(start > 0, "startup marker missing");
        const bridge = `window.__luminaTest = {
            init, injectStyles, detectPages, syncViewportShell, placeholderSvg,
            formatActiveDetailText, renderActiveTaskItemHtml, renderDashboardSummary, refreshDashboardActive, dashState,
            openSubtitleModal, trackBackgroundSubtitleJob, pollBackgroundSubtitleJobs, refreshSubtitleSettingsProgress,
            setLanguage: (lang) => { currentLang = lang; },
            backgroundJobCount: () => bgSubJobs.size,
            backgroundTimerRunning: () => !!bgSubPollTimer,
            reset: () => {
                unmountDashboard(); unmountSubtitleSettingsProgress(); releaseAllLayoutHosts();
                bgSubJobs.clear(); if (bgSubPollTimer) clearInterval(bgSubPollTimer); bgSubPollTimer = null;
            }
        };\n})();`;
        fs.writeFileSync(path.join(directory, "client.js"), source.slice(0, start) + bridge);
        fs.writeFileSync(path.join(directory, "suite.js"), `(${browserSuite.toString()})().catch(error => {
            const pre = document.createElement("pre"); pre.id = "lumina-test-result";
            pre.textContent = JSON.stringify([{ name: "browser suite startup", ok: false, error: String(error.stack || error) }]);
            document.body.appendChild(pre);
        });`);
        fs.writeFileSync(path.join(directory, "index.html"), '<!doctype html><html lang="zh-CN"><head><style>body{margin:0;background:#f6f6f6}label{display:block}.selectContainer,.inputContainer,.checkboxContainer{min-width:0}</style></head><body><script src="client.js"></script><script src="suite.js"></script></body></html>');
        const output = execFileSync(executable, [
            "--headless", "--no-sandbox", "--disable-gpu", "--disable-dev-shm-usage", "--no-first-run", "--allow-file-access-from-files",
            "--window-size=1280,800", "--virtual-time-budget=10000", `--user-data-dir=${path.join(directory, "profile")}`,
            "--dump-dom", "file://" + path.join(directory, "index.html")
        ], { encoding: "utf8", timeout: 30000, maxBuffer: 4 * 1024 * 1024, stdio: ["ignore", "pipe", "pipe"] });
        const match = output.match(/<pre id="lumina-test-result">([\s\S]*?)<\/pre>/);
        assert.ok(match, "Chromium did not produce test results");
        const results = JSON.parse(match[1].replace(/&lt;/g, "<").replace(/&gt;/g, ">").replace(/&amp;/g, "&"));
        assert.equal(results.length, 8, "browser suite did not finish all tests");
        for (const result of results) await t.test(result.name, () => assert.ok(result.ok, result.error));
    } finally {
        fs.rmSync(directory, { recursive: true, force: true });
    }
});
