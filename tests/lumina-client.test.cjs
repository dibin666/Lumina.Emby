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
    let canTranslate = true;
    let testApiResp = { Accepted: true, Message: "LLM 连接正常 (120ms)" };
    let testExaResp = { Accepted: false, Message: "Exa Key 无效" };
    let previewResp = { Ok: true, OutputFormat: "ASS", StylePreset: "AmberGoldSub", PrimaryColorHex: "#FFD54F", SecondaryColorHex: "#E8E8E8", TotalSourceLines: 220, PreviewedLines: 2, GlossaryCount: 4, TotalTokens: 480, UsageEstimated: false, ElapsedMs: 1400, Lines: [{ Index: 1, Original: "Frieren, let's go.", Translated: "芙莉莲，我们走吧。" }, { Index: 2, Original: "See you soon.", Translated: "回头见。" }] };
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
        if (endpoint.endsWith("/Permissions")) data = { CanTranslateSubtitles: canTranslate };
        else if (endpoint.includes("/Episode/")) data = {
            EpisodeId: 101, SeriesName: "测试剧集", EpisodeLabel: "S01E01 第一集",
            Tracks: [{ Path: "/media/episode.ja.srt", IsExternal: true, Format: "SRT", Language: "ja", DisplayName: "日语字幕", FileSizeBytes: 100 }]
        };
        else if (endpoint.endsWith("/Translate")) data = submitted;
        else if (endpoint.endsWith("/Preview")) data = previewResp;
        else if (endpoint.endsWith("/TestApi")) data = testApiResp;
        else if (endpoint.endsWith("/TestExa")) data = testExaResp;
        else if (endpoint.includes("/Job/")) {
            if (failNextPoll) { failNextPoll = false; throw new Error("temporary network error"); }
            data = jobState;
        }
        else if (endpoint.endsWith("/ActiveTasks")) data = active;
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
        canTranslate = true;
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
              <div class="inputContainer"><label>模型名称</label><input data-id="SubtitleModelName" value="unsaved-model"></div>
              <div class="buttonGroup"><button type="button" data-data1="TestSubtitleApi">测试翻译接口</button></div>
              <div class="inputContainer"><label>Exa 地址</label><input data-id="ExaApiBaseUrl" value="https://api.exa.ai"></div>
              <div class="buttonGroup"><button type="button" data-data1="TestExaApi">测试 Exa 接口</button></div>
              <h3 class="sectionTitle">手动翻译</h3>
              <div class="selectContainer"><label>选择剧集</label><select id="manual-series" data-id="ManualSeriesId"><option value="">-- 请选择剧集 --</option><option value="11" selected>测试剧集</option><option value="22">第二部剧集</option></select></div>
              <div class="selectContainer"><label>选择单集</label><select data-id="ManualEpisodeId"><option value="">全部单集</option><option value="101">S01E01</option></select></div>
              <div class="formDialogFooter"><button type="submit">保存</button></div>
            </div></form>
          </div></div></div></div>`;
        T.detectPages();
        return document.querySelector("form");
    };
    const dashboardFixture = () => {
        document.body.innerHTML = `<header class="skinHeader" style="position:fixed;top:0;left:0;width:100%;height:70px">
            <div class="headerTabs"><button class="emby-tab-button"><span class="emby-button-foreground">仪表盘</span></button><button class="emby-tab-button"><span class="emby-button-foreground">处理日志</span></button></div>
          </header>
          <div class="page"><div class="scrollFrameY" style="overflow-y:auto"><div class="scrollSlider"><div class="tabContent"><div class="readOnlyContent" style="max-width:720px">
            <h2 class="mainSubTitle">仪表盘</h2><p class="editorDescription">查看探测、翻译与搜索状态。</p>
            <form class="genericEditForm"><div class="genericEditContainer">
              <div class="fldContainer" data-id="DetectionStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">片头片尾探测</div><div class="listItemBodyText secondary">空闲待命 · 并发 4 线程</div></div></div></div></div>
              <div class="fldContainer statusItem" data-id="SubtitleStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">AI 字幕翻译</div><div class="listItemBodyText secondary">OpenAI Chat / gpt-4o-mini · 自动翻译已开 · 自动 2 部</div></div></div></div></div>
              <div class="fldContainer statusItem" data-id="SearchIndexStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">中文搜索索引</div><div class="listItemBodyText secondary">已索引 120 项（剧集 10 / 单集 100 / 电影 10）· 45.2 KB · 未构建</div></div></div></div></div>
              <div class="fldContainer statusItem hide" data-id="UpdateNoticeStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">插件更新提示</div><div class="listItemBodyText secondary">发现新版本 v1.3.0（当前 v1.2.0），请点击「立即更新」或「更新详情与设置」升级。</div></div></div></div></div>
              <div class="fldContainer progressItem hide" data-id="OverallProgress"><progress value="83" max="100"></progress><div class="progressText">10/12 集 (83%) · 片头 10 / 片尾 10</div></div>
              <div class="captionItem hide" data-id="ActiveCaption">正在处理（2 项）</div>
              <div class="fldContainer hide" data-id="ActiveTasksList"><div class="paperList">
                <div class="listItem"><div class="listItemBody"><div class="listItemBodyText">[字幕翻译] 测试剧集 · S01E01</div><div class="listItemBodyText secondary">AI 翻译第 4/8 批 · 批次 3/8 · 15/40 条</div></div><span class="itemTag">49%</span></div>
              </div></div>
              <div class="buttonGroup">
                <button type="button" data-data1="StartIntroDetection"><span class="emby-button-foreground">开始探测</span></button>
                <button type="button" data-data1="StopIntroDetection" disabled><span class="emby-button-foreground">停止探测</span></button>
                <button type="button" data-data1="StartAutoSubtitle"><span class="emby-button-foreground">自动翻译</span></button>
                <button type="button" data-data1="RebuildSearchIndex"><span class="emby-button-foreground">重建索引</span></button>
                <button type="button" data-data1="RefreshDashboard"><span class="emby-button-foreground">刷新</span></button>
                <button type="button" data-data1="OpenUpdateDialog"><span class="emby-button-foreground">插件更新</span></button>
              </div>
              <div class="fldContainer statusItem hide" data-id="OperationFeedbackStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">操作提示</div><div class="listItemBodyText secondary">媒体库概览已刷新。</div></div></div></div></div>
              <div class="captionItem" data-id="LibraryCaption">媒体库概览 · 更新于 12:34:56</div>
              <div class="fldContainer" data-id="LibraryProgressList"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">日剧库</div><div class="listItemBodyText secondary">10 部 · 已解析 100/100 集 · 片头 98 / 片尾 95 · 字幕 100 · 已译 42</div></div><span class="itemTag">100%</span></div></div></div>
              <div class="captionItem" data-id="SeriesCaption">剧集进度（第 1/3 页 · 共 30 部）</div>
              <div class="selectContainer"><label>媒体库</label><select id="dash-lib-filter" data-id="SelectedLibraryFilter"><option value="ALL">全部媒体库</option><option value="1">日剧库</option></select></div>
              <div class="inputContainer"><label>搜索剧集</label><input type="text" data-id="SeriesSearchKeyword"></div>
              <div class="selectContainer"><label>每页剧集数</label><select data-id="SelectedSeriesPageSize"><option value="6">6 部/页</option><option value="12">12 部/页</option></select></div>
              <div class="buttonGroup">
                <button type="button" data-data1="SearchSeries"><span class="emby-button-foreground">筛选剧集</span></button>
                <button type="button" data-data1="ClearSeriesSearch"><span class="emby-button-foreground">清空搜索</span></button>
                <button type="button" data-data1="DashboardPrevPage" disabled><span class="emby-button-foreground">上一页</span></button>
                <button type="button" data-data1="DashboardNextPage"><span class="emby-button-foreground">下一页</span></button>
              </div>
              <div class="fldContainer" data-id="SeriesProgressList"><div class="paperList">
                <div class="listItem">
                  <div class="listItemBody"><div class="listItemBodyText">测试剧集</div><div class="listItemBodyText secondary">已解析 10/12 · 片头 10 / 片尾 10 · 外挂字幕 12 · 已译 0</div></div>
                  <span class="itemTag">83%</span>
                  <button type="button" data-data1="ToggleAutoSeries:11"><span class="emby-button-foreground">自动翻译：开</span></button>
                  <button type="button" data-data1="OpenSeriesDetails:11"><span class="emby-button-foreground">单集详情</span></button>
                  <button type="button" data-data1="TranslateSeries:11"><span class="emby-button-foreground">翻译全剧</span></button>
                </div>
              </div></div>
              <div class="spacerItem"></div>
              <div class="captionItem" data-id="UpdateCaption">版本与更新</div>
              <div class="fldContainer statusItem" data-id="PluginVersionStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">版本信息</div><div class="listItemBodyText secondary">当前 v1.2.0 · GitHub：dibin666/Lumina.Emby · 发现新版本 v1.3.0 · 检查于 12:34:56</div></div></div></div></div>
              <div class="buttonGroup">
                <button type="button" data-data1="CheckPluginUpdate"><span class="emby-button-foreground">检查更新</span></button>
                <button type="button" data-data1="InstallPluginUpdate"><span class="emby-button-foreground">立即更新</span></button>
                <button type="button" data-data1="OpenUpdateSettings"><span class="emby-button-foreground">更新详情与设置</span></button>
                <button type="button" data-data1="RestartEmbyServer"><span class="emby-button-foreground">重启 Emby</span></button>
              </div>
            </div></form>
          </div></div></div></div></div>`;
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
        await step("native dashboard stays visible with wide polish, multi-column rows, native scroll, and localization", async () => {
            reset();
            const form = dashboardFixture();
            check(!document.getElementById("lumina-dashboard-root"), "custom #lumina-dashboard-root must not be mounted");
            check(window.getComputedStyle(form).display !== "none" && form.getBoundingClientRect().height > 0, "native dashboard form was hidden");
            check(form.classList.contains("lumina-native-shell") && !form.classList.contains("lumina-settings-shell"), "dashboard missing lumina-native-shell class");
            check(window.getComputedStyle(form).maxWidth === "1240px", "dashboard max-width should be 1240px, got " + window.getComputedStyle(form).maxWidth);
            const tab = document.querySelector(".tabContent");
            check(tab.classList.contains("lumina-active-tab") && tab.classList.contains("lumina-mode-wide"), "dashboard tab missing wide mode classes");
            const scroller = document.querySelector(".scrollFrameY");
            check(!scroller.classList.contains("lumina-scroll-locked") && window.getComputedStyle(scroller).overflowY !== "hidden", "dashboard should preserve native scrolling");
            // 3 contiguous status cards share a 3-column row when idle
            const detCard = document.querySelector('[data-id="DetectionStatus"]');
            const subCard = document.querySelector('[data-id="SubtitleStatus"]');
            const idxCard = document.querySelector('[data-id="SearchIndexStatus"]');
            check(detCard.classList.contains("lumina-col-4"), "DetectionStatus not in 3-col status row when idle");
            check(subCard.classList.contains("lumina-col-4"), "SubtitleStatus not in 3-col status row when idle");
            check(idxCard.classList.contains("lumina-col-4"), "SearchIndexStatus not in 3-col status row when idle");
            // BLOCKER 2 regression guard: StatusItem inner .paperList .listItem must have 0px padding (never double-padded) in light & dark themes
            const checkStatusCardPadding = (themeLabel) => {
                const cardCs = window.getComputedStyle(detCard);
                const innerListCs = window.getComputedStyle(detCard.querySelector(".paperList"));
                const innerItemCs = window.getComputedStyle(detCard.querySelector(".paperList .listItem"));
                check(cardCs.paddingTop === "10px" && cardCs.paddingLeft === "14px", `${themeLabel}: status card outer padding wrong: ${cardCs.padding}`);
                check(innerListCs.paddingTop === "0px" && innerListCs.paddingLeft === "0px", `${themeLabel}: status card .paperList padding leaked: ${innerListCs.padding}`);
                check(
                    innerItemCs.paddingTop === "0px" && innerItemCs.paddingRight === "0px" && innerItemCs.paddingBottom === "0px" && innerItemCs.paddingLeft === "0px",
                    `${themeLabel}: status card .paperList .listItem double-padded: ${innerItemCs.padding}`
                );
                const listItemCs = window.getComputedStyle(document.querySelector('[data-id="SeriesProgressList"] .paperList .listItem'));
                check(listItemCs.paddingTop === "10px" && listItemCs.paddingLeft === "14px", `${themeLabel}: regular list row lost padding: ${listItemCs.padding}`);
            };
            check(form.classList.contains("lumina-light"), "expected light theme on #f6f6f6 body");
            checkStatusCardPadding("light");
            document.body.style.backgroundColor = "#141414";
            T.detectPages();
            check(!form.classList.contains("lumina-light"), "expected dark theme on #141414 body");
            checkStatusCardPadding("dark");
            document.body.style.backgroundColor = "";
            T.detectPages();
            // BLOCKER 1 regression guard: revealing OverallProgress, ActiveCaption, ActiveTasksList & OperationFeedbackStatus keeps 3 status cards 3-up
            const overallProg = document.querySelector('[data-id="OverallProgress"]');
            const activeCap = document.querySelector('[data-id="ActiveCaption"]');
            const activeList = document.querySelector('[data-id="ActiveTasksList"]');
            const opFeedback = document.querySelector('[data-id="OperationFeedbackStatus"]');
            overallProg.classList.remove("hide");
            activeCap.classList.remove("hide");
            activeList.classList.remove("hide");
            opFeedback.classList.remove("hide");
            T.detectPages();
            check(detCard.classList.contains("lumina-col-4"), "DetectionStatus dropped out of 3-col row when active");
            check(subCard.classList.contains("lumina-col-4"), "SubtitleStatus dropped out of 3-col row when active");
            check(idxCard.classList.contains("lumina-col-4"), "SearchIndexStatus dropped out of 3-col row when active");
            check(overallProg.classList.contains("lumina-native-progress") && !overallProg.classList.contains("lumina-col-4"), "OverallProgress should be full-width progress bar");
            check(activeCap.classList.contains("lumina-native-caption") && !activeCap.classList.contains("lumina-col-4"), "ActiveCaption should be full-width caption");
            check(activeList.classList.contains("lumina-native-list") && !activeList.classList.contains("lumina-col-4"), "ActiveTasksList should be full-width list");
            check(opFeedback.classList.contains("lumina-native-status") && !opFeedback.classList.contains("lumina-col-4") && !opFeedback.classList.contains("lumina-col-6"), "standalone OperationFeedbackStatus should span full width");
            // 3 adjacent series filter controls should share a 3-column toolbar
            check(document.querySelector('[data-id="SelectedLibraryFilter"]').closest(".selectContainer").classList.contains("lumina-col-4"), "library filter not in 3-col toolbar");
            check(document.querySelector('[data-id="SeriesSearchKeyword"]').closest(".inputContainer").classList.contains("lumina-col-4"), "series search not in 3-col toolbar");
            check(document.querySelector('[data-id="SelectedSeriesPageSize"]').closest(".selectContainer").classList.contains("lumina-col-4"), "page size not in 3-col toolbar");
            // SeriesProgressList stays classified as list (not action row)
            check(document.querySelector('[data-id="SeriesProgressList"]').classList.contains("lumina-native-list"), "SeriesProgressList missing lumina-native-list");
            // Verify cached hidden Subtitle Settings tab in same scrollFrameY never locks Dashboard scroll
            const slider = document.querySelector(".scrollSlider");
            const hiddenSubTab = document.createElement("div");
            hiddenSubTab.className = "tabContent hide";
            hiddenSubTab.innerHTML = '<h2 class="mainSubTitle">字幕翻译</h2><form class="genericEditForm"><div class="genericEditContainer"><div class="checkboxContainer"><input type="checkbox" data-id="EnableSubtitleTranslation"></div><button type="button" data-data1="TestSubtitleApi">测试</button></div></form>';
            slider.appendChild(hiddenSubTab);
            T.detectPages();
            check(window.getComputedStyle(scroller).overflowY !== "hidden", "hidden Subtitle tab locked Dashboard scrollFrameY");
            // Switching tabs: Dashboard -> Subtitle Settings -> Dashboard cleanly swaps shells & scroll lock
            tab.classList.add("hide");
            hiddenSubTab.classList.remove("hide");
            T.detectPages();
            const subForm = hiddenSubTab.querySelector("form");
            check(subForm.classList.contains("lumina-settings-shell") && scroller.classList.contains("lumina-scroll-locked"), "switching to Subtitle Settings did not activate settings shell");
            hiddenSubTab.classList.add("hide");
            tab.classList.remove("hide");
            T.detectPages();
            check(form.classList.contains("lumina-native-shell") && !scroller.classList.contains("lumina-scroll-locked") && window.getComputedStyle(scroller).overflowY !== "hidden", "switching back to Dashboard left scrollFrameY locked");
            check(!subForm.classList.contains("lumina-settings-shell"), "stale settings shell class remained after switching to Dashboard");
            // Dynamic & static zh-TW localization on native dashboard + tabs (without mangling series titles)
            document.documentElement.lang = "zh-TW";
            T.detectPages();
            check(document.querySelector(".mainSubTitle").textContent === "儀表板", "dashboard title did not localize to zh-TW");
            check(document.querySelector('.headerTabs button').textContent.trim() === "儀表板", "header tab did not localize to zh-TW");
            check(detCard.querySelector(".secondary").textContent === "閒置待命 · 並行 4 執行緒", "detection status line did not localize: " + detCard.querySelector(".secondary").textContent);
            check(subCard.querySelector(".secondary").textContent === "OpenAI Chat / gpt-4o-mini · 自動翻譯已開啟 · 自動 2 部", "subtitle status line did not localize: " + subCard.querySelector(".secondary").textContent);
            check(idxCard.querySelector(".secondary").textContent === "已索引 120 項（劇集 10 / 單集 100 / 電影 10）· 45.2 KB · 未建置", "search index status line did not localize: " + idxCard.querySelector(".secondary").textContent);
            check(overallProg.querySelector(".progressText").textContent === "10/12 集 (83%) · 片頭 10 / 片尾 10", "overall progress text did not localize");
            check(activeCap.textContent === "正在處理（2 項）", "active caption count did not localize: " + activeCap.textContent);
            check(activeList.querySelector(".listItemBodyText").textContent === "[字幕翻譯] 测试剧集 · S01E01", "active task title badge or series preservation failed: " + activeList.querySelector(".listItemBodyText").textContent);
            check(activeList.querySelector(".secondary").textContent === "AI 翻譯第 4/8 批 · 批次 3/8 · 15/40 筆", "active task detail did not localize: " + activeList.querySelector(".secondary").textContent);
            check(opFeedback.querySelector(".secondary").textContent === "媒體庫概覽已重新整理。", "refresh feedback did not localize: " + opFeedback.querySelector(".secondary").textContent);
            check(document.querySelector('[data-id="LibraryCaption"]').textContent === "媒體庫概覽 · 更新於 12:34:56", "library updated caption did not localize");
            check(document.querySelector('[data-id="LibraryProgressList"] .secondary').textContent === "10 部 · 已解析 100/100 集 · 片頭 98 / 片尾 95 · 字幕 100 · 已譯 42", "library stats did not localize");
            check(document.querySelector('[data-id="SeriesCaption"]').textContent === "劇集進度（第 1/3 頁 · 共 30 部）", "paged series caption did not localize: " + document.querySelector('[data-id="SeriesCaption"]').textContent);
            check(document.querySelector('[data-id="SeriesProgressList"] .listItemBodyText').textContent === "测试剧集", "series title must not be altered by zh-TW localization");
            check(document.querySelector('[data-id="SeriesProgressList"] .secondary').textContent === "已解析 10/12 · 片頭 10 / 片尾 10 · 外掛字幕 12 · 已譯 0", "series metadata did not localize: " + document.querySelector('[data-id="SeriesProgressList"] .secondary').textContent);
            check(document.querySelector('[data-data1="OpenSeriesDetails:11"]').textContent.trim() === "單集詳情", "series detail button did not localize");
            check(document.querySelector('[data-data1="TranslateSeries:11"]').textContent.trim() === "翻譯全劇", "translate series button did not localize");
            check(document.querySelector('[data-data1="ToggleAutoSeries:11"]').textContent.trim() === "自動翻譯：開", "auto toggle did not localize");
            // Bidirectional round-trip back to zh-CN
            document.documentElement.lang = "zh-CN";
            T.detectPages();
            check(document.querySelector('[data-id="SeriesCaption"]').textContent === "剧集进度（第 1/3 页 · 共 30 部）", "paged series caption did not round-trip back to zh-CN");
            check(document.querySelector('[data-id="SeriesProgressList"] .secondary').textContent === "已解析 10/12 · 片头 10 / 片尾 10 · 外挂字幕 12 · 已译 0", "series metadata did not round-trip back to zh-CN");
        });
        await step("dashboard update notice preserves 3-up cards, bottom PluginVersionStatus has 0px inner padding, and PluginUpdateDialogView localizes cleanly", async () => {
            reset();
            const form = dashboardFixture();
            const detCard = document.querySelector('[data-id="DetectionStatus"]');
            const subCard = document.querySelector('[data-id="SubtitleStatus"]');
            const idxCard = document.querySelector('[data-id="SearchIndexStatus"]');
            const noticeCard = document.querySelector('[data-id="UpdateNoticeStatus"]');
            const verCard = document.querySelector('[data-id="PluginVersionStatus"]');

            // Reveal UpdateNoticeStatus while OverallProgress stays hidden (adjacent to top 3 status cards!)
            noticeCard.classList.remove("hide");
            T.detectPages();
            check(detCard.classList.contains("lumina-col-4"), "DetectionStatus dropped out of 3-up row when UpdateNoticeStatus became visible");
            check(subCard.classList.contains("lumina-col-4"), "SubtitleStatus dropped out of 3-up row when UpdateNoticeStatus became visible");
            check(idxCard.classList.contains("lumina-col-4"), "SearchIndexStatus dropped out of 3-up row when UpdateNoticeStatus became visible");
            check(
                noticeCard.classList.contains("lumina-native-status") &&
                !noticeCard.classList.contains("lumina-col-4") &&
                !noticeCard.classList.contains("lumina-col-6"),
                "UpdateNoticeStatus must render as a full-width status banner without joining the 3-up row"
            );

            // POLISH 4 guard: isBannerStatus also matches [data-property="UpdateNoticeStatus"] and [id$="UpdateNoticeStatus"] fallbacks (and same for OperationFeedbackStatus)
            noticeCard.removeAttribute("data-id");
            noticeCard.setAttribute("data-property", "UpdateNoticeStatus");
            T.detectPages();
            check(
                detCard.classList.contains("lumina-col-4") &&
                subCard.classList.contains("lumina-col-4") &&
                idxCard.classList.contains("lumina-col-4") &&
                !noticeCard.classList.contains("lumina-col-4") &&
                !noticeCard.classList.contains("lumina-col-6"),
                "data-property=\"UpdateNoticeStatus\" fallback failed to keep 3-up cards and full-width banner"
            );
            noticeCard.removeAttribute("data-property");
            noticeCard.id = "fld_UpdateNoticeStatus";
            T.detectPages();
            check(
                detCard.classList.contains("lumina-col-4") &&
                subCard.classList.contains("lumina-col-4") &&
                idxCard.classList.contains("lumina-col-4") &&
                !noticeCard.classList.contains("lumina-col-4") &&
                !noticeCard.classList.contains("lumina-col-6"),
                "id$=\"UpdateNoticeStatus\" fallback failed to keep 3-up cards and full-width banner"
            );
            noticeCard.removeAttribute("id");
            noticeCard.setAttribute("data-id", "UpdateNoticeStatus");

            const opFbCard = document.querySelector('[data-id="OperationFeedbackStatus"]');
            opFbCard.classList.remove("hide");
            opFbCard.removeAttribute("data-id");
            opFbCard.setAttribute("data-property", "OperationFeedbackStatus");
            T.detectPages();
            check(
                opFbCard.classList.contains("lumina-native-status") &&
                !opFbCard.classList.contains("lumina-col-4") &&
                !opFbCard.classList.contains("lumina-col-6"),
                "data-property=\"OperationFeedbackStatus\" fallback failed to keep full-width banner"
            );
            opFbCard.removeAttribute("data-property");
            opFbCard.id = "fld_OperationFeedbackStatus";
            T.detectPages();
            check(
                opFbCard.classList.contains("lumina-native-status") &&
                !opFbCard.classList.contains("lumina-col-4") &&
                !opFbCard.classList.contains("lumina-col-6"),
                "id$=\"OperationFeedbackStatus\" fallback failed to keep full-width banner"
            );
            opFbCard.removeAttribute("id");
            opFbCard.setAttribute("data-id", "OperationFeedbackStatus");
            opFbCard.classList.add("hide");
            T.detectPages();

            // Check 0px inner .listItem padding on both UpdateNoticeStatus and bottom PluginVersionStatus in light & dark themes
            const checkZeroInnerPadding = (el, name, theme) => {
                check(el.classList.contains("lumina-native-status"), `${theme}: ${name} missing lumina-native-status`);
                const innerItemCs = window.getComputedStyle(el.querySelector(".paperList .listItem"));
                check(
                    innerItemCs.paddingTop === "0px" && innerItemCs.paddingRight === "0px" &&
                    innerItemCs.paddingBottom === "0px" && innerItemCs.paddingLeft === "0px",
                    `${theme}: ${name} inner .listItem double-padded: ${innerItemCs.padding}`
                );
            };
            checkZeroInnerPadding(noticeCard, "UpdateNoticeStatus", "light");
            checkZeroInnerPadding(verCard, "PluginVersionStatus", "light");
            document.body.style.backgroundColor = "#141414";
            T.detectPages();
            checkZeroInnerPadding(noticeCard, "UpdateNoticeStatus", "dark");
            checkZeroInnerPadding(verCard, "PluginVersionStatus", "dark");
            document.body.style.backgroundColor = "";

            // Mount native PluginUpdateDialogView alongside Dashboard
            const updDlg = document.createElement("div");
            updDlg.className = "formDialog";
            updDlg.id = "plugin-update-dlg";
            updDlg.style.display = "block";
            updDlg.innerHTML = `<form class="genericEditForm">
              <h3 class="formDialogHeaderTitle">版本更新与设置</h3>
              <p class="editorDescription">检查并安装 GitHub Releases 插件更新，配置自动监测与加速代理。</p>
              <div class="fldContainer statusItem" data-id="UpdateStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">更新状态</div><div class="listItemBodyText secondary">当前版本 v1.2.0 · 最新版本 v1.3.0 · 发现新版本 v1.3.0 · 检查于 12:34:56</div></div></div></div></div>
              <div class="fldContainer progressItem" data-id="DownloadProgress"><progress value="65" max="100"></progress><div class="progressText">正在下载 Lumina v1.3.0 (65%)</div></div>
              <div class="labelItem" data-id="GitHubRepoLink"><a href="https://github.com/dibin666/Lumina.Emby">GitHub 仓库：dibin666/Lumina.Emby（打开发布页）</a></div>
              <div class="labelItem" data-id="ReleaseNotesLabel">更新说明（v1.3.0）：\n- 新增自动更新</div>
              <div class="buttonGroup">
                <button type="button" data-data1="CheckUpdateInDialog"><span class="emby-button-foreground">立即检查更新</span></button>
                <button type="button" data-data1="InstallUpdateInDialog"><span class="emby-button-foreground">下载并安装更新</span></button>
                <button type="button" data-data1="RestartServerInDialog"><span class="emby-button-foreground">立即重启 Emby</span></button>
              </div>
              <div class="captionItem" data-id="SettingsCaption">更新设置</div>
              <div class="checkboxContainer"><label><input type="checkbox" data-id="EnableAutoUpdateCheck" checked><span class="checkboxLabel">自动监测 GitHub 更新</span></label><div class="fieldDescription">启动后及每 12 小时自动检查 dibin666/Lumina.Emby 新版本。</div></div>
              <div class="checkboxContainer"><label><input type="checkbox" data-id="AutoInstallUpdates"><span class="checkboxLabel">发现新版本后自动下载安装</span></label><div class="fieldDescription">后台校验并替换插件文件，仍需重启 Emby 生效。</div></div>
              <div class="inputContainer"><label class="inputLabel">GitHub 加速代理（可选）</label><input type="text" data-id="GitHubProxyUrl"><div class="fieldDescription">留空直连；如网络受限可填写 https://gh-proxy.com/ 等前缀或含 {url} 模板。</div></div>
              <div class="formDialogFooter"><button type="submit"><span class="emby-button-foreground">保存设置</span></button></div>
            </form>`;
            document.body.appendChild(updDlg);

            document.documentElement.lang = "zh-TW";
            T.detectPages();

            // Dialog must NEVER be hijacked by page shells or scroll lock
            const dlgForm = updDlg.querySelector("form");
            check(!dlgForm.classList.contains("lumina-native-shell") && !dlgForm.classList.contains("lumina-settings-shell"),
                "PluginUpdateDialogView form must not be hijacked by page shell");
            check(!document.querySelector(".scrollFrameY").classList.contains("lumina-scroll-locked"),
                "PluginUpdateDialogView must not trigger scroll lock");
            check(window.getComputedStyle(updDlg).fontVariantNumeric === "tabular-nums",
                "PluginUpdateDialogView scoped dialog CSS did not match");
            check(window.getComputedStyle(updDlg.querySelector('[data-id="ReleaseNotesLabel"]')).whiteSpace === "pre-line",
                "PluginUpdateDialogView ReleaseNotesLabel white-space rule did not apply");

            // Verify Dashboard update strings localized to zh-TW
            check(noticeCard.querySelector(".secondary").textContent === "發現新版本 v1.3.0（目前 v1.2.0），請點擊「立即更新」或「更新詳情與設定」升級。",
                "UpdateNoticeStatus did not localize to zh-TW: " + noticeCard.querySelector(".secondary").textContent);
            check(document.querySelector('[data-data1="OpenUpdateDialog"]').textContent.trim() === "外掛更新",
                "OpenUpdateDialog button did not localize to zh-TW");
            check(document.querySelector('[data-id="UpdateCaption"]').textContent === "版本與更新",
                "UpdateCaption did not localize to zh-TW");
            check(verCard.querySelector(".secondary").textContent === "目前 v1.2.0 · GitHub：dibin666/Lumina.Emby · 發現新版本 v1.3.0 · 檢查於 12:34:56",
                "PluginVersionStatus did not localize to zh-TW: " + verCard.querySelector(".secondary").textContent);
            check(document.querySelector('[data-data1="CheckPluginUpdate"]').textContent.trim() === "檢查更新", "CheckPluginUpdate did not localize");
            check(document.querySelector('[data-data1="OpenUpdateSettings"]').textContent.trim() === "更新詳情與設定", "OpenUpdateSettings did not localize");
            check(document.querySelector('[data-data1="RestartEmbyServer"]').textContent.trim() === "重啟 Emby", "RestartEmbyServer did not localize");

            // Verify PluginUpdateDialogView strings localized to zh-TW
            check(updDlg.querySelector(".formDialogHeaderTitle").textContent === "版本更新與設定", "Dialog title did not localize");
            check(updDlg.querySelector('[data-id="UpdateStatus"] .secondary').textContent === "目前版本 v1.2.0 · 最新版本 v1.3.0 · 發現新版本 v1.3.0 · 檢查於 12:34:56",
                "Dialog UpdateStatus did not localize: " + updDlg.querySelector('[data-id="UpdateStatus"] .secondary').textContent);
            check(updDlg.querySelector('[data-id="DownloadProgress"] .progressText').textContent === "正在下載 Lumina v1.3.0 (65%)",
                "Dialog DownloadProgress did not localize: " + updDlg.querySelector('[data-id="DownloadProgress"] .progressText').textContent);
            check(updDlg.querySelector('[data-id="GitHubRepoLink"] a').textContent === "GitHub 倉庫：dibin666/Lumina.Emby（開啟發佈頁）",
                "Dialog GitHubRepoLink did not localize: " + updDlg.querySelector('[data-id="GitHubRepoLink"] a').textContent);
            check(updDlg.querySelector('[data-id="ReleaseNotesLabel"]').textContent.startsWith("更新說明（v1.3.0）："),
                "Dialog ReleaseNotesLabel did not localize: " + updDlg.querySelector('[data-id="ReleaseNotesLabel"]').textContent);
            check(updDlg.querySelector('[data-data1="CheckUpdateInDialog"]').textContent.trim() === "立即檢查更新", "CheckUpdateInDialog did not localize");
            check(updDlg.querySelector('[data-data1="InstallUpdateInDialog"]').textContent.trim() === "下載並安裝更新", "InstallUpdateInDialog did not localize");
            check(updDlg.querySelector('[data-data1="RestartServerInDialog"]').textContent.trim() === "立即重啟 Emby", "RestartServerInDialog did not localize");
            check(updDlg.querySelector(".formDialogFooter button").textContent.trim() === "儲存設定", "Dialog OK button did not localize");
            check(updDlg.querySelector(".checkboxLabel").textContent === "自動監測 GitHub 更新", "Dialog checkbox label did not localize");
            check(updDlg.querySelector(".inputLabel").textContent === "GitHub 加速代理（可選）", "Dialog proxy input label did not localize");

            // Bidirectional round-trip back to zh-CN
            document.documentElement.lang = "zh-CN";
            T.detectPages();
            check(updDlg.querySelector(".formDialogHeaderTitle").textContent === "版本更新与设置", "Dialog title did not round-trip back to zh-CN");
            check(updDlg.querySelector('[data-id="GitHubRepoLink"] a').textContent === "GitHub 仓库：dibin666/Lumina.Emby（打开发布页）", "Dialog repo link did not round-trip back to zh-CN");
            check(verCard.querySelector(".secondary").textContent === "当前 v1.2.0 · GitHub：dibin666/Lumina.Emby · 发现新版本 v1.3.0 · 检查于 12:34:56", "PluginVersionStatus did not round-trip back to zh-CN");
        });
        await step("native logs stays visible with wide polish, 4-column filters, native scroll, and localization", async () => {
            reset();
            document.body.innerHTML = `<div class="page"><div class="scrollFrameY" style="overflow-y:auto"><div class="scrollSlider"><div class="tabContent">
              <h2 class="mainSubTitle">处理日志</h2><p class="editorDescription">查看探测、翻译与搜索的执行记录。</p>
              <form class="genericEditForm"><div class="genericEditContainer">
                <div class="fldContainer statusItem" data-id="LogSummaryStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">处理日志</div><div class="listItemBodyText secondary">共 45 条 · 第 1/3 页 · 每页 15 条</div></div></div></div></div>
                <div class="selectContainer"><label>模块</label><select data-id="SelectedCategory"><option value="ALL">全部模块</option><option value="Subtitle">字幕翻译</option></select></div>
                <div class="selectContainer"><label>结果</label><select data-id="SelectedResult"><option value="ALL">全部结果</option><option value="Failed">失败</option></select></div>
                <div class="inputContainer"><label>关键词</label><input type="text" data-id="SearchKeyword"></div>
                <div class="selectContainer"><label>每页条数</label><select data-id="SelectedPageSize"><option value="15">15 条/页</option><option value="30">30 条/页</option></select></div>
                <div class="buttonGroup">
                  <button type="button" data-data1="FilterLogs"><span class="emby-button-foreground">查询</span></button>
                  <button type="button" data-data1="ResetLogsFilter"><span class="emby-button-foreground">清空筛选</span></button>
                  <button type="button" data-data1="LogsPrevPage"><span class="emby-button-foreground">上一页</span></button>
                  <button type="button" data-data1="LogsNextPage"><span class="emby-button-foreground">下一页</span></button>
                  <button type="button" data-data1="RefreshLogs"><span class="emby-button-foreground">刷新</span></button>
                  <button type="button" data-data1="ClearLogs"><span class="emby-button-foreground">清空日志</span></button>
                </div>
                <div class="fldContainer" data-id="LogItemsList"><div class="paperList">
                  <div class="listItem"><div class="listItemBody"><div class="listItemBodyText">测试剧集</div><div class="listItemBodyText secondary">2026-12-15 10:00:00 · 耗时 12.3s — ok</div></div><span class="itemTag">字幕翻译 · 成功</span></div>
                </div></div>
              </div></form>
            </div></div></div></div>`;
            T.detectPages();
            const form = document.querySelector("form");
            check(!document.getElementById("lumina-logs-root"), "custom #lumina-logs-root must not be mounted");
            check(window.getComputedStyle(form).display !== "none" && form.classList.contains("lumina-native-shell"), "native logs form was hidden or unpolished");
            check(window.getComputedStyle(form).maxWidth === "1240px", "logs max-width should be 1240px");
            check(!document.querySelector(".scrollFrameY").classList.contains("lumina-scroll-locked"), "logs should keep native scrolling");
            // Status summary row must not double-pad
            const logSummaryItemCs = window.getComputedStyle(document.querySelector('[data-id="LogSummaryStatus"] .paperList .listItem'));
            check(logSummaryItemCs.paddingTop === "0px" && logSummaryItemCs.paddingLeft === "0px", "LogSummaryStatus inner .listItem double-padded: " + logSummaryItemCs.padding);
            // 4 consecutive filter fields -> 4-column bar (span 3 each)
            check(document.querySelector('[data-id="SelectedCategory"]').closest(".selectContainer").classList.contains("lumina-col-3"), "category filter not in 4-col bar");
            check(document.querySelector('[data-id="SelectedPageSize"]').closest(".selectContainer").classList.contains("lumina-col-3"), "page size filter not in 4-col bar");
            document.documentElement.lang = "zh-TW";
            T.detectPages();
            check(document.querySelector(".mainSubTitle").textContent === "處理記錄", "logs title did not localize");
            check(document.querySelector('[data-id="LogSummaryStatus"] .secondary').textContent === "共 45 筆 · 第 1/3 頁 · 每頁 15 筆", "logs summary count did not localize: " + document.querySelector('[data-id="LogSummaryStatus"] .secondary').textContent);
            check(document.querySelector('[data-id="LogItemsList"] .listItemBodyText').textContent === "测试剧集", "log item series name must not be modified");
            check(document.querySelector('[data-id="LogItemsList"] .secondary').textContent === "2026-12-15 10:00:00 · 耗時 12.3s — ok", "log item duration did not localize");
            check(document.querySelector('[data-id="LogItemsList"] .itemTag').textContent === "字幕翻譯 · 成功", "log item composite tag did not localize: " + document.querySelector('[data-id="LogItemsList"] .itemTag').textContent);
            check(document.querySelector('[data-id="SelectedCategory"] option[value="ALL"]').textContent === "全部模組", "logs select option did not localize");
            check(document.querySelector('[data-id="SelectedPageSize"] option[value="15"]').textContent === "15 筆/頁", "logs page size option did not localize");
            check(document.querySelector('[data-data1="ClearLogs"]').textContent.trim() === "清空記錄", "clear logs button did not localize");
        });
        await step("user subtitle helper page never collides with admin subtitle settings and localizes native dialogs", async () => {
            reset();
            document.body.innerHTML = `<nav><span class="navMenuOptionText">字幕翻译助手</span></nav>
              <div class="page"><div class="scrollFrameY" style="overflow-y:auto"><div class="scrollSlider">
                <h2 class="mainSubTitle">AI 字幕翻译助手</h2><p class="editorDescription">搜索您有权限访问的剧集、单集或电影，在原生客户端中直接提交 AI 字幕翻译。</p>
                <form class="genericEditForm"><div class="genericEditContainer">
                  <div class="fldContainer statusItem" data-id="StatusCard"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">运行状态</div><div class="listItemBodyText secondary">就绪 · 输入关键词搜索剧集/电影，或从下方列表直接选择。</div></div></div></div></div>
                  <div class="captionItem">查找剧集与电影</div>
                  <div class="inputContainer"><label>搜索关键词</label><input type="text" data-id="SearchKeyword"></div>
                  <div class="buttonGroup">
                    <button type="button" data-data1="UserSubSearch"><span class="emby-button-foreground">搜索</span></button>
                    <button type="button" data-data1="UserSubClear"><span class="emby-button-foreground">清空</span></button>
                    <button type="button" data-data1="UserSubRefresh"><span class="emby-button-foreground">刷新</span></button>
                  </div>
                  <div class="captionItem" data-id="ResultsCaption">最近可访问的媒体（共 2 项）</div>
                  <div class="fldContainer" data-id="MediaResultsList"><div class="paperList">
                    <div class="listItem"><div class="listItemBody"><div class="listItemBodyText">剧集 A</div><div class="listItemBodyText secondary">日剧库 · 文本字幕 12 · 已译 4 · 点击「选择单集」</div></div><button type="button" data-data1="UserSubOpenSeries:11"><span class="emby-button-foreground">选择单集</span></button></div>
                    <div class="listItem"><div class="listItemBody"><div class="listItemBodyText">电影 B</div><div class="listItemBodyText secondary">电影库 · 文本字幕 2 · 已译 0</div></div><button type="button" data-data1="UserSubOpenEpisode:22"><span class="emby-button-foreground">翻译字幕</span></button></div>
                  </div></div>
                </div></form>
              </div></div></div>
              <div class="dialog" id="series-dlg" style="display:block"><form class="genericEditForm">
                <h2 class="mainSubTitle">剧集单集详情</h2>
                <div class="fldContainer statusItem" data-id="FeedbackStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">操作结果</div><div class="listItemBodyText secondary">已刷新单集列表。</div></div></div></div></div>
                <div class="fldContainer statusItem" data-id="AdminFeedbackStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">操作结果</div><div class="listItemBodyText secondary">仅管理员可执行该操作。</div></div></div></div></div>
                <button type="button" data-data1="TranslateSeriesFromDialog"><span class="emby-button-foreground">翻译全剧</span></button>
                <div class="captionItem" data-id="EpisodesCaption">单集列表（共 12 集）</div>
                <div class="fldContainer" data-id="EpisodesList"><div class="paperList">
                  <div class="listItem"><div class="listItemBody"><div class="listItemBodyText">S01E01 第一集</div><div class="listItemBodyText secondary">片头 01:12-02:42 | 片尾 22:30 · 外挂 2 / 内嵌 1 · 已译 0</div></div><span class="itemTag">翻译中 45%</span></div>
                </div></div>
              </form></div>
              <div class="formDialog" id="episode-dlg" style="display:block"><form class="genericEditForm">
                <h3 class="formDialogHeaderTitle">翻译字幕 · S01E01</h3>
                <div class="fldContainer statusItem" data-id="ItemSummaryStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">媒体信息</div><div class="listItemBodyText secondary">未发现可翻译的外挂或内嵌文本字幕（已自动跳过图片字幕）</div></div></div></div></div>
                <div class="selectContainer"><label>筛选源字幕语言</label><select data-id="SelectedSourceLanguage"><option value="ALL">全部源语言（共 3 条）</option><option value="ja">日语 (ja)（2 条）</option></select></div>
                <div class="selectContainer"><label>源字幕轨道</label><select data-id="TrackOptionsPreview"><option value="1">[外挂] 日语 (ja) · SRT · episode.ja.srt</option><option value="2">[内嵌 #3] 英语 (en) · ASS · English</option></select></div>
                <span class="itemTag">外挂</span>
              </form></div>`;
            T.detectPages();
            const form = document.querySelector(".page form");
            check(form.classList.contains("lumina-native-shell"), "user subtitle page missing lumina-native-shell");
            check(!form.classList.contains("lumina-settings-shell"), "user subtitle page misclassified as admin settings");
            check(!document.getElementById("lumina-subtitle-active"), "admin subtitle live progress leaked onto user subtitle page");
            const searchWrap = document.querySelector('[data-id="SearchKeyword"]').closest(".inputContainer");
            check(!searchWrap.classList.contains("lumina-col-6") && !searchWrap.classList.contains("lumina-col-4"), "standalone search input should span full width");
            const seriesDlg = document.getElementById("series-dlg");
            const episodeDlg = document.getElementById("episode-dlg");
            check(!seriesDlg.querySelector("form").classList.contains("lumina-native-shell") && !seriesDlg.querySelector("form").classList.contains("lumina-settings-shell"), "series dialog form must not be hijacked by page shell");
            check(!episodeDlg.querySelector("form").classList.contains("lumina-native-shell") && !episodeDlg.querySelector("form").classList.contains("lumina-settings-shell"), "episode dialog form must not be hijacked by page shell");
            // Verify [data-id="SelectedSourceLanguage"] triggers EpisodeTranslateDialogView CSS polish on its own
            check(window.getComputedStyle(episodeDlg).fontVariantNumeric === "tabular-nums", "episode dialog CSS :has([data-id=\"SelectedSourceLanguage\"]) did not match");
            check(window.getComputedStyle(episodeDlg.querySelector(".itemTag")).borderRadius === "999px", "episode dialog .itemTag CSS rule did not apply");
            document.documentElement.lang = "zh-TW";
            T.detectPages();
            check(document.querySelector(".navMenuOptionText").textContent === "字幕翻譯助手", "user menu item did not localize");
            check(document.querySelector(".page .mainSubTitle").textContent === "AI 字幕翻譯助手", "user subtitle heading did not localize");
            check(document.querySelector('[data-id="ResultsCaption"]').textContent === "最近可存取的媒體（共 2 項）", "user results caption did not localize");
            check(document.querySelector('[data-id="MediaResultsList"] .secondary').textContent === "日剧库 · 文字字幕 12 · 已譯 4 · 點擊「選擇單集」", "user series stats did not localize or altered library name");
            check(document.querySelector('[data-data1="UserSubOpenSeries:11"]').textContent.trim() === "選擇單集", "series button (UserSubOpenSeries) did not localize");
            check(document.querySelector('[data-data1="UserSubOpenEpisode:22"]').textContent.trim() === "翻譯字幕", "episode button (UserSubOpenEpisode) did not localize");
            // SeriesEpisodesDialogView static & dynamic zh-TW localization
            check(seriesDlg.querySelector(".mainSubTitle").textContent === "劇集單集詳情", "native series dialog title did not localize");
            check(seriesDlg.querySelector('[data-id="FeedbackStatus"] .secondary').textContent === "已重新整理單集清單。", "seriesDlg.refreshed did not localize");
            check(seriesDlg.querySelector('[data-id="AdminFeedbackStatus"] .secondary').textContent === "僅管理員可執行該操作。", "seriesDlg.adminOnly did not localize");
            check(seriesDlg.querySelector('[data-data1="TranslateSeriesFromDialog"]').textContent.trim() === "翻譯全劇", "native series dialog button did not localize");
            check(seriesDlg.querySelector('[data-id="EpisodesCaption"]').textContent === "單集清單（共 12 集）", "series dialog episodes caption did not localize");
            check(seriesDlg.querySelector('[data-id="EpisodesList"] .listItemBodyText').textContent === "S01E01 第一集", "episode title must not be modified");
            check(seriesDlg.querySelector('[data-id="EpisodesList"] .secondary').textContent === "片頭 01:12-02:42 | 片尾 22:30 · 外掛 2 / 內嵌 1 · 已譯 0", "episode marker/sub metadata did not localize: " + seriesDlg.querySelector('[data-id="EpisodesList"] .secondary').textContent);
            check(seriesDlg.querySelector('[data-id="EpisodesList"] .itemTag').textContent === "翻譯中 45%", "episode translating tag did not localize");
            // EpisodeTranslateDialogView detection via [data-id="SelectedSourceLanguage"] & zh-TW localization
            check(episodeDlg.querySelector(".formDialogHeaderTitle").textContent === "翻譯字幕 · S01E01", "episode dialog title did not localize");
            check(episodeDlg.querySelector('[data-id="ItemSummaryStatus"] .secondary').textContent === "未發現可翻譯的外掛或內嵌文字字幕（已自動略過圖片字幕）", "epDlg.itemSummaryNoTracks did not localize");
            check(episodeDlg.querySelector('[data-id="SelectedSourceLanguage"] option[value="ALL"]').textContent === "全部來源語言（共 3 條）", "episode dialog all source lang option did not localize");
            check(episodeDlg.querySelector('[data-id="SelectedSourceLanguage"] option[value="ja"]').textContent === "日語 (ja)（2 條）", "episode dialog source lang option did not localize");
            check(episodeDlg.querySelector('[data-id="TrackOptionsPreview"] option[value="1"]').textContent === "[外掛] 日語 (ja) · SRT · episode.ja.srt", "external track option did not localize");
            check(episodeDlg.querySelector('[data-id="TrackOptionsPreview"] option[value="2"]').textContent === "[內嵌 #3] 英語 (en) · ASS · English", "embedded track option did not localize");
            check(episodeDlg.querySelector(".itemTag").textContent === "外掛", "episode dialog tag did not localize");
        });
        await step("native wide select focus is preserved and unrelated pages have zero layout leakage", async () => {
            reset();
            const form = dashboardFixture();
            const select = document.getElementById("dash-lib-filter");
            select.focus();
            const observer = new MutationObserver(() => {});
            observer.observe(form, { subtree: true, attributes: true, childList: true, characterData: true });
            for (let i = 0; i < 10; i++) {
                T.detectPages();
                T.syncViewportShell(document.querySelector(".tabContent"), form, "wide");
            }
            check(observer.takeRecords().length === 0 && document.activeElement === select, "focused dashboard select was mutated or blurred");
            observer.disconnect();
            select.blur();
            // Navigate away to an unrelated Emby page
            document.body.innerHTML = `<div class="page"><div class="scrollFrameY"><div class="scrollSlider"><div class="tabContent">
              <h2 class="mainSubTitle">其他插件设置</h2>
              <form class="genericEditForm"><div class="genericEditContainer"><div class="inputContainer"><label>名称</label><input value="x"></div></div></form>
            </div></div></div></div>`;
            T.detectPages();
            const otherForm = document.querySelector("form");
            check(!otherForm.classList.contains("lumina-native-shell") && !otherForm.classList.contains("lumina-settings-shell"), "layout leaked onto unrelated page");
            check(!document.querySelector(".tabContent").classList.contains("lumina-active-tab"), "tab class leaked onto unrelated page");
            check(!document.querySelector(".scrollFrameY").classList.contains("lumina-scroll-locked"), "scroll lock leaked onto unrelated page");
        });
        await step("context menu enforces per-user permissions and subtitle settings inline API test & save work", async () => {
            reset();
            const cmdSource = T.createItemCommandSource();
            canTranslate = true;
            await T.refreshSubtitlePermissions(true);
            const epCmds = cmdSource.getCommands({ items: [{ Id: "101", Type: "Episode", Name: "S01E01" }] });
            const movieCmds = cmdSource.getCommands({ item: { Id: "202", Type: "Movie", Name: "电影" } });
            const seriesCmds = cmdSource.getCommands({ items: [{ Id: "303", Type: "Series", Name: "剧集" }] });
            check(epCmds.length === 1 && epCmds[0].name === "翻译字幕 (Lumina)" && epCmds[0].id === "luminaTranslateSubtitle", "episode menu command missing");
            check(movieCmds.length === 1 && movieCmds[0].id === "luminaTranslateSubtitle", "movie menu command missing");
            check(seriesCmds.length === 0, "series should not get direct episode/movie menu command");
            document.documentElement.lang = "zh-TW";
            const twCmds = cmdSource.getCommands({ items: [{ Id: "101", Type: "Episode" }] });
            check(twCmds.length === 1 && twCmds[0].name === "翻譯字幕 (Lumina)", "menu command did not localize to zh-TW");
            document.documentElement.lang = "zh-CN";
            canTranslate = false;
            await T.refreshSubtitlePermissions(true);
            check(cmdSource.getCommands({ items: [{ Id: "101", Type: "Episode" }] }).length === 0, "unauthorized user saw translate command");
            // Subtitle Settings inline API test interception & Save permission cache invalidation
            canTranslate = true;
            await T.refreshSubtitlePermissions(true);
            const form = settingsFixture();
            await wait(40);
            const testBtn = form.querySelector('button[data-data1="TestSubtitleApi"]');
            let bubbled = 0;
            form.addEventListener("click", () => bubbled++);
            testBtn.click();
            await until(() => {
                const res = form.querySelector('.lumina-inline-test-res[data-for="TestSubtitleApi"]');
                return res && res.classList.contains("lumina-tr-ok");
            });
            const apiReq = requests.find((r) => r.endpoint.endsWith("/TestApi"));
            check(apiReq && apiReq.body.SubtitleModelName === "unsaved-model", "inline TestApi did not post current unsaved model");
            check(form.querySelector('.lumina-inline-test-res[data-for="TestSubtitleApi"]').textContent.includes("LLM 连接正常"), "inline TestApi result missing");
            const exaBtn = form.querySelector('button[data-data1="TestExaApi"]');
            exaBtn.click();
            await until(() => {
                const res = form.querySelector('.lumina-inline-test-res[data-for="TestExaApi"]');
                return res && res.classList.contains("lumina-tr-err");
            });
            check(form.querySelector('.lumina-inline-test-res[data-for="TestExaApi"]').textContent.includes("Exa Key 无效"), "inline TestExa error missing");
            check(bubbled === 0, "inline test button click bubbled to generic edit form");
            // Save button invalidates permission cache immediately
            check(T.isPermCacheLoaded(), "expected permission cache to be loaded before save");
            form.dispatchEvent(new Event("submit", { cancelable: true }));
            check(!T.isPermCacheLoaded(), "saving subtitle settings did not invalidate permission cache");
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
        await step("ge-itemlist rows stay full-width left-aligned with compact pill buttons in native dashboard", async () => {
            reset();
            document.body.innerHTML = `<div class="page"><div class="scrollFrameY" style="overflow-y:auto"><div class="scrollSlider"><div class="tabContent">
              <h2 class="mainSubTitle">仪表盘</h2>
              <form class="genericEditForm"><div class="genericEditContainer">
                <div class="buttonGroup">
                  <button type="button" data-data1="StartIntroDetection">开始探测</button>
                  <button type="button" data-data1="StopIntroDetection">停止探测</button>
                </div>
                <div class="paperList ge-itemlist" id="SeriesProgressList" style="width:1000px">
                  <div class="listItem ge-itemlist-listitem" style="flex-direction:column">
                    <div class="ge-itemlist-listitem-listitemcontent listItem-inner">
                      <div class="listItemImageContainer ge-itemlist-listitem-imagecontainer"><i>tv</i></div>
                      <div class="listItemBody ge-listitembody">
                        <div class="listItemBodyText listItemBodyText-primary">CLAMP学园侦探团 <span class="ge-listitem-tag">100%</span></div>
                        <div class="listItemBodyText listItemBodyText-secondary">已解析 26/26 · 片头 26 / 片尾 26 · 外挂字幕 26 · 已译 0</div>
                        <div class="ge-progress" style="height:18px">100%</div>
                      </div>
                      <button type="button" class="raised raised-mini emby-button button1" data-data1="OpenSeriesDetails:11"><span>单集详情</span></button>
                      <button type="button" class="raised raised-mini emby-button button2" data-data1="TranslateSeries:11"><span>翻译全剧</span></button>
                      <div class="checkboxContainer ge-itemlist-listitem-togglecontainer"><label><input type="checkbox" class="emby-list-toggle"><div class="ge-togglelabel">自动翻译：关</div></label></div>
                    </div>
                  </div>
                </div>
              </div></form>
            </div></div></div></div>`;
            T.detectPages();
            const row = document.querySelector("#SeriesProgressList .ge-itemlist-listitem");
            const inner = row.querySelector(".listItem-inner");
            const b1 = row.querySelector(".button1");
            const rowRect = row.getBoundingClientRect();
            const innerRect = inner.getBoundingClientRect();
            const b1Rect = b1.getBoundingClientRect();
            check(window.getComputedStyle(row).alignItems === "stretch", "ge-itemlist-listitem must use align-items:stretch, got " + window.getComputedStyle(row).alignItems);
            check(innerRect.width > rowRect.width * 0.9, `listItem-inner collapsed/centered: inner=${innerRect.width}, row=${rowRect.width}`);
            check(Math.abs(innerRect.left - rowRect.left) <= 24, `listItem-inner must be left-aligned: innerLeft=${innerRect.left}, rowLeft=${rowRect.left}`);
            check(b1Rect.height <= 42 && b1Rect.height < innerRect.height - 8, `listItem button stretched vertically: btnH=${b1Rect.height}, innerH=${innerRect.height}`);
        });
        await step("subtitle modal dry-run preview renders translated/original pairs & swatches without closing", async () => {
            reset();
            T.openSubtitleModal(101);
            await until(() => {
                const btn = document.getElementById("lumina-sub-preview");
                return btn && !btn.disabled;
            });
            document.getElementById("lumina-sub-preview").click();
            await until(() => !!document.getElementById("lumina-sub-preview-box"));
            const box = document.getElementById("lumina-sub-preview-box");
            const previewReq = requests.find(r => r.endpoint.endsWith("/Preview"));
            check(!!document.getElementById("lumina-sub-modal"), "preview must NOT close the modal");
            check(previewReq && previewReq.body.EpisodeId === 101 && previewReq.body.PreviewLineCount === 15, "preview POST payload invalid");
            check(box.textContent.includes("芙莉莲，我们走吧。") && box.textContent.includes("术语 4 条") && box.textContent.includes("480 Tokens"),
                "preview box content missing: " + box.textContent);
            check(box.querySelectorAll(".lumina-swatch").length === 2, "ASS style color swatches missing");
            document.getElementById("lumina-sub-modal").dispatchEvent(new Event("lumina-close"));
        });
        await step("dashboard API usage cards render 2-up with 0px inner padding without splitting top 3-up cards", async () => {
            reset();
            document.body.innerHTML = `<div class="page"><div class="scrollFrameY" style="overflow-y:auto"><div class="scrollSlider"><div class="tabContent">
              <h2 class="mainSubTitle">仪表盘</h2>
              <form class="genericEditForm"><div class="genericEditContainer">
                <div class="fldContainer statusItem" data-id="DetectionStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">片头片尾探测</div><div class="listItemBodyText secondary">空闲</div></div></div></div></div>
                <div class="fldContainer statusItem" data-id="SubtitleStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">AI 字幕翻译</div><div class="listItemBodyText secondary">就绪</div></div></div></div></div>
                <div class="fldContainer statusItem" data-id="SearchIndexStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">中文搜索索引</div><div class="listItemBodyText secondary">就绪</div></div></div></div></div>
                <div class="buttonGroup"><button type="button" data-data1="StartIntroDetection">开始探测</button><button type="button" data-data1="StopIntroDetection">停止探测</button></div>
                <div class="captionItem"><h3>API 用量与耗时统计</h3></div>
                <div class="fldContainer statusItem" data-id="ApiUsageRecentStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">近 7 天统计</div><div class="listItemBodyText secondary">5 集 · 12.4K Tokens</div></div></div></div></div>
                <div class="fldContainer statusItem" data-id="ApiUsageTotalStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">累计统计与模型</div><div class="listItemBodyText secondary">累计 20 集 · 48.2K Tokens</div></div></div></div></div>
              </div></form>
            </div></div></div></div>`;
            T.detectPages();
            const det = document.querySelector('[data-id="DetectionStatus"]');
            const recent = document.querySelector('[data-id="ApiUsageRecentStatus"]');
            const total = document.querySelector('[data-id="ApiUsageTotalStatus"]');
            check(det.classList.contains("lumina-col-4"), "Top status card dropped out of 3-up row");
            check(recent.classList.contains("lumina-col-6") && total.classList.contains("lumina-col-6"),
                "ApiUsage cards must pair in a 2-up lumina-col-6 row");
            const innerPad = parseFloat(window.getComputedStyle(recent.querySelector(".listItem")).paddingTop);
            check(innerPad === 0, `ApiUsageRecentStatus inner listItem padding expected 0px, got ${innerPad}px`);
            const form = document.querySelector("form.genericEditForm");
            check(form.getBoundingClientRect().left <= 48, `Dashboard native shell was centered instead of left-aligned: left=${form.getBoundingClientRect().left}`);
        });
        await step("Emby 4.11 settings fieldsets, buttons, and status cards stay left-aligned at uniform width", async () => {
            reset();
            document.body.innerHTML = `<header class="skinHeader" style="position:fixed;top:0;left:0;width:100%;height:70px">Emby</header>
              <div class="page"><div class="scrollFrameY"><div class="scrollSlider"><div class="tabContent">
                <form class="genericEditForm"><div class="mainContentParent">
                  <div class="verticalSection"><div class="mainSubTitle">字幕翻译</div></div>
                  <div class="mainContent">
                    <div class="verticalSection" style="display:flex;flex-direction:column;align-items:center">
                      <fieldset class="auto-center" style="max-width:420px;margin-left:auto;margin-right:auto">
                        <div class="fieldset-fields"><div class="inputContainer fieldset-field"><input type="text" data-id="SubtitleConcurrency" value="2"></div></div>
                      </fieldset>
                    </div>
                    <div class="verticalSection"><div class="horizontalSection allSection" style="display:flex;justify-content:center">
                      <button type="button" class="raised btnButtonItem" data-data1="TestSubtitleApi" style="margin:0 auto">测试翻译接口</button>
                    </div></div>
                    <div class="infoBanner statusItem" data-id="ApiUsageSummaryStatus"><div class="infoBanner-primaryText">API 用量统计</div></div>
                    <fieldset class="auto-center" style="max-width:420px;margin-left:auto;margin-right:auto">
                      <legend>Exa 术语搜索</legend>
                      <div class="fieldset-fields">
                        <div class="toggleContainer fieldset-field"><input type="checkbox" data-id="EnableExaSearch"></div>
                        <div class="inputContainer fieldset-field"><input type="text" data-id="ExaApiBaseUrl" value="https://api.exa.ai"></div>
                      </div>
                    </fieldset>
                  </div>
                </div></form>
              </div></div></div></div>`;
            T.detectPages();
            const mainParent = document.querySelector(".mainContentParent");
            const testBtn = document.querySelector('button[data-data1="TestSubtitleApi"]');
            const usageCard = document.querySelector('[data-id="ApiUsageSummaryStatus"]');
            const exaFieldset = document.querySelectorAll("fieldset")[1];
            const parentRect = mainParent.getBoundingClientRect();
            const btnRect = testBtn.getBoundingClientRect();
            const usageRect = usageCard.getBoundingClientRect();
            const exaRect = exaFieldset.getBoundingClientRect();
            check(parentRect.left <= 48, `Settings form centered instead of left-aligned: left=${parentRect.left}`);
            check(Math.abs(btnRect.left - parentRect.left) <= 12, `Test button centered instead of left-aligned: btnLeft=${btnRect.left}, parentLeft=${parentRect.left}`);
            check(Math.abs(exaRect.left - usageRect.left) <= 12, `Exa fieldset not left-aligned with usage card: exaLeft=${exaRect.left}, usageLeft=${usageRect.left}`);
            check(Math.abs(exaRect.width - usageRect.width) <= 12, `Exa fieldset narrowed instead of matching full width: exaW=${exaRect.width}, usageW=${usageRect.width}`);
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
            formatActiveDetailText, renderActiveTaskItemHtml,
            openSubtitleModal, createItemCommandSource, refreshSubtitlePermissions,
            trackBackgroundSubtitleJob, pollBackgroundSubtitleJobs, refreshSubtitleSettingsProgress,
            setLanguage: (lang) => { currentLang = lang; },
            isPermCacheLoaded: () => !!permState.loaded,
            backgroundJobCount: () => bgSubJobs.size,
            backgroundTimerRunning: () => !!bgSubPollTimer,
            reset: () => {
                unmountSubtitleSettingsProgress(); releaseAllLayoutHosts(); resetSubtitlePermissionCache();
                bgSubJobs.clear(); if (bgSubPollTimer) clearInterval(bgSubPollTimer); bgSubPollTimer = null;
            }
        };\n})();`;
        fs.writeFileSync(path.join(directory, "client.js"), source.slice(0, start) + bridge);
        fs.writeFileSync(path.join(directory, "suite.js"), `(${browserSuite.toString()})().catch(error => {
            const pre = document.createElement("pre"); pre.id = "lumina-test-result";
            pre.textContent = JSON.stringify([{ name: "browser suite startup", ok: false, error: String(error.stack || error) }]);
            document.body.appendChild(pre);
        });`);
        fs.writeFileSync(path.join(directory, "index.html"), '<!doctype html><html lang="zh-CN"><head><style>body{margin:0;background:#f6f6f6}label{display:block}.hide{display:none!important}.selectContainer,.inputContainer,.checkboxContainer{min-width:0}</style></head><body><script src="client.js"></script><script src="suite.js"></script></body></html>');
        const output = execFileSync(executable, [
            "--headless", "--no-sandbox", "--disable-gpu", "--disable-dev-shm-usage", "--no-first-run", "--allow-file-access-from-files",
            "--window-size=1280,800", "--virtual-time-budget=10000", `--user-data-dir=${path.join(directory, "profile")}`,
            "--dump-dom", "file://" + path.join(directory, "index.html")
        ], { encoding: "utf8", timeout: 30000, maxBuffer: 4 * 1024 * 1024, stdio: ["ignore", "pipe", "pipe"] });
        const match = output.match(/<pre id="lumina-test-result">([\s\S]*?)<\/pre>/);
        assert.ok(match, "Chromium did not produce test results");
        const results = JSON.parse(match[1].replace(/&lt;/g, "<").replace(/&gt;/g, ">").replace(/&amp;/g, "&"));
        assert.equal(results.length, 17, "browser suite did not finish all tests");
        for (const result of results) await t.test(result.name, () => assert.ok(result.ok, result.error));
    } finally {
        fs.rmSync(directory, { recursive: true, force: true });
    }
});
