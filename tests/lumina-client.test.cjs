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
              <div class="fldContainer" data-id="DetectionStatus"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">片头片尾探测</div><div class="listItemBodyText secondary">空闲</div></div></div></div></div>
              <div class="fldContainer statusItem" data-id="SubtitleStatus"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">AI 字幕翻译</div><div class="listItemBodyText secondary">就绪</div></div></div></div>
              <div class="fldContainer progressItem hide" data-id="OverallProgress"><progress value="0" max="100"></progress></div>
              <div class="captionItem hide">正在处理</div>
              <div class="fldContainer hide" data-id="ActiveTasksList"><div class="paperList"></div></div>
              <div class="fldContainer statusItem" data-id="SearchIndexStatus"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">中文搜索索引</div><div class="listItemBodyText secondary">就绪</div></div></div></div>
              <div class="buttonGroup">
                <button type="button" data-data1="StartIntroDetection"><span class="emby-button-foreground">开始探测</span></button>
                <button type="button" data-data1="StopIntroDetection" disabled><span class="emby-button-foreground">停止探测</span></button>
                <button type="button" data-data1="StartAutoSubtitle"><span class="emby-button-foreground">自动翻译</span></button>
                <button type="button" data-data1="RebuildSearchIndex"><span class="emby-button-foreground">重建索引</span></button>
                <button type="button" data-data1="RefreshDashboard"><span class="emby-button-foreground">刷新</span></button>
              </div>
              <div class="captionItem">媒体库概览</div>
              <div class="fldContainer" data-id="LibraryProgressList"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">日剧库</div><div class="listItemBodyText secondary">10 部 · 已解析 100/100 集</div></div><span class="itemTag">100%</span></div></div></div>
              <div class="captionItem">剧集进度</div>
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
                  <div class="listItemBody"><div class="listItemBodyText">测试剧集</div><div class="listItemBodyText secondary">已解析 12/12 · 片头 12 / 片尾 12 · 外挂字幕 12 · 已译 12</div></div>
                  <span class="itemTag">100%</span>
                  <button type="button" data-data1="ToggleAutoSeries:11"><span class="emby-button-foreground">自动翻译：开</span></button>
                  <button type="button" data-data1="OpenSeriesDetails:11"><span class="emby-button-foreground">单集详情</span></button>
                  <button type="button" data-data1="TranslateSeries:11"><span class="emby-button-foreground">翻译全剧</span></button>
                </div>
              </div></div>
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
            // 3 visible status cards (separated only by hidden elements) should share a 3-column row
            check(document.querySelector('[data-id="DetectionStatus"]').classList.contains("lumina-col-4"), "DetectionStatus not in 3-col status row");
            check(document.querySelector('[data-id="SubtitleStatus"]').classList.contains("lumina-col-4"), "SubtitleStatus not in 3-col status row");
            check(document.querySelector('[data-id="SearchIndexStatus"]').classList.contains("lumina-col-4"), "SearchIndexStatus not in 3-col status row");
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
            // Dynamic zh-TW localization on native dashboard + tabs
            document.documentElement.lang = "zh-TW";
            T.detectPages();
            check(document.querySelector(".mainSubTitle").textContent === "儀表板", "dashboard title did not localize to zh-TW");
            check(document.querySelector('.headerTabs button').textContent.trim() === "儀表板", "header tab did not localize to zh-TW");
            check(document.querySelector('[data-data1="OpenSeriesDetails:11"]').textContent.trim() === "單集詳情", "series detail button did not localize");
            check(document.querySelector('[data-data1="TranslateSeries:11"]').textContent.trim() === "翻譯全劇", "translate series button did not localize");
            check(document.querySelector('[data-data1="ToggleAutoSeries:11"]').textContent.trim() === "自動翻譯：開", "auto toggle did not localize");
        });
        await step("native logs stays visible with wide polish, 4-column filters, native scroll, and localization", async () => {
            reset();
            document.body.innerHTML = `<div class="page"><div class="scrollFrameY" style="overflow-y:auto"><div class="scrollSlider"><div class="tabContent">
              <h2 class="mainSubTitle">处理日志</h2><p class="editorDescription">查看探测、翻译与搜索的执行记录。</p>
              <form class="genericEditForm"><div class="genericEditContainer">
                <div class="fldContainer statusItem" data-id="LogSummaryStatus"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">处理日志</div><div class="listItemBodyText secondary">暂无记录</div></div></div></div>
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
                <div class="fldContainer" data-id="LogItemsList"><div class="paperList"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">测试剧集</div></div><span class="itemTag">失败</span></div></div></div>
              </div></form>
            </div></div></div></div>`;
            T.detectPages();
            const form = document.querySelector("form");
            check(!document.getElementById("lumina-logs-root"), "custom #lumina-logs-root must not be mounted");
            check(window.getComputedStyle(form).display !== "none" && form.classList.contains("lumina-native-shell"), "native logs form was hidden or unpolished");
            check(window.getComputedStyle(form).maxWidth === "1240px", "logs max-width should be 1240px");
            check(!document.querySelector(".scrollFrameY").classList.contains("lumina-scroll-locked"), "logs should keep native scrolling");
            // 4 consecutive filter fields -> 4-column bar (span 3 each)
            check(document.querySelector('[data-id="SelectedCategory"]').closest(".selectContainer").classList.contains("lumina-col-3"), "category filter not in 4-col bar");
            check(document.querySelector('[data-id="SelectedPageSize"]').closest(".selectContainer").classList.contains("lumina-col-3"), "page size filter not in 4-col bar");
            document.documentElement.lang = "zh-TW";
            T.detectPages();
            check(document.querySelector(".mainSubTitle").textContent === "處理記錄", "logs title did not localize");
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
                  <div class="fldContainer statusItem" data-id="StatusCard"><div class="listItem"><div class="listItemBody"><div class="listItemBodyText">运行状态</div><div class="listItemBodyText secondary">就绪 · 输入关键词搜索剧集/电影，或从下方列表直接选择。</div></div></div></div>
                  <div class="captionItem">查找剧集与电影</div>
                  <div class="inputContainer"><label>搜索关键词</label><input type="text" data-id="SearchKeyword"></div>
                  <div class="buttonGroup">
                    <button type="button" data-data1="UserSubSearch"><span class="emby-button-foreground">搜索</span></button>
                    <button type="button" data-data1="UserSubClear"><span class="emby-button-foreground">清空</span></button>
                    <button type="button" data-data1="UserSubRefresh"><span class="emby-button-foreground">刷新</span></button>
                  </div>
                  <div class="fldContainer" data-id="MediaResultsList"><div class="paperList">
                    <div class="listItem"><div class="listItemBody"><div class="listItemBodyText">剧集 A</div></div><button type="button" data-data1="OpenUserSeries:11"><span class="emby-button-foreground">选择单集</span></button></div>
                    <div class="listItem"><div class="listItemBody"><div class="listItemBodyText">电影 B</div></div><button type="button" data-data1="OpenUserEpisodeTranslate:22"><span class="emby-button-foreground">翻译字幕</span></button></div>
                  </div></div>
                </div></form>
              </div></div></div>
              <div class="dialog" style="display:block"><form class="genericEditForm">
                <h2 class="mainSubTitle">剧集单集详情</h2>
                <button type="button" data-data1="TranslateSeriesFromDialog"><span class="emby-button-foreground">翻译全剧</span></button>
              </form></div>`;
            T.detectPages();
            const form = document.querySelector(".page form");
            check(form.classList.contains("lumina-native-shell"), "user subtitle page missing lumina-native-shell");
            check(!form.classList.contains("lumina-settings-shell"), "user subtitle page misclassified as admin settings");
            check(!document.getElementById("lumina-subtitle-active"), "admin subtitle live progress leaked onto user subtitle page");
            const searchWrap = document.querySelector('[data-id="SearchKeyword"]').closest(".inputContainer");
            check(!searchWrap.classList.contains("lumina-col-6") && !searchWrap.classList.contains("lumina-col-4"), "standalone search input should span full width");
            const dlgForm = document.querySelector(".dialog form");
            check(!dlgForm.classList.contains("lumina-native-shell") && !dlgForm.classList.contains("lumina-settings-shell"), "native dialog form must not be hijacked by page shell");
            document.documentElement.lang = "zh-TW";
            T.detectPages();
            check(document.querySelector(".navMenuOptionText").textContent === "字幕翻譯助手", "user menu item did not localize");
            check(document.querySelector(".page .mainSubTitle").textContent === "AI 字幕翻譯助手", "user subtitle heading did not localize");
            check(document.querySelector('[data-data1="OpenUserSeries:11"]').textContent.trim() === "選擇單集", "series button did not localize");
            check(document.querySelector(".dialog .mainSubTitle").textContent === "劇集單集詳情", "native dialog title did not localize");
            check(document.querySelector('[data-data1="TranslateSeriesFromDialog"]').textContent.trim() === "翻譯全劇", "native dialog button did not localize");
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
        assert.equal(results.length, 12, "browser suite did not finish all tests");
        for (const result of results) await t.test(result.name, () => assert.ok(result.ok, result.error));
    } finally {
        fs.rmSync(directory, { recursive: true, force: true });
    }
});
