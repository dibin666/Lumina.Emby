(function () {
    "use strict";

    if (window.__luminaEmbyClientLoaded) return;
    window.__luminaEmbyClientLoaded = true;

    // ==================== 1. Strict 3-Color SVG Icons & Placeholders ====================
    const PLACEHOLDER_DARK =
        "data:image/svg+xml;utf8," +
        encodeURIComponent(
            '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 180">' +
            '<rect width="120" height="180" rx="6" fill="#23272e"/>' +
            '<rect x="30" y="60" width="60" height="42" rx="4" fill="none" stroke="#6c7580" stroke-width="3.5"/>' +
            '<polygon points="53,72 73,81 53,90" fill="#6c7580"/>' +
            '<line x1="42" y1="114" x2="78" y2="114" stroke="#6c7580" stroke-width="3.5" stroke-linecap="round"/>' +
            "</svg>"
        );

    const PLACEHOLDER_LIGHT =
        "data:image/svg+xml;utf8," +
        encodeURIComponent(
            '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 180">' +
            '<rect width="120" height="180" rx="6" fill="#e6eaef"/>' +
            '<rect x="30" y="60" width="60" height="42" rx="4" fill="none" stroke="#8b95a1" stroke-width="3.5"/>' +
            '<polygon points="53,72 73,81 53,90" fill="#8b95a1"/>' +
            '<line x1="42" y1="114" x2="78" y2="114" stroke="#8b95a1" stroke-width="3.5" stroke-linecap="round"/>' +
            "</svg>"
        );

    const ICONS = {
        play: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M8 5v14l11-7z"/></svg>',
        stop: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M6 6h12v12H6z"/></svg>',
        translate: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M12.87 15.07l-2.54-2.51.03-.03A17.52 17.52 0 0014.07 6H17V4h-7V2H8v2H1v2h11.17C11.5 7.92 10.44 9.75 9 11.35 8.07 10.32 7.3 9.19 6.69 8h-2c.73 1.63 1.73 3.17 2.98 4.56l-5.09 5.02L4 19l5-5 3.11 3.11.76-2.04zM18.5 10h-2L12 22h2l1.12-3h4.75L21 22h2l-4.5-12zm-2.62 7l1.62-4.33L19.12 17h-3.24z"/></svg>',
        search: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M15.5 14h-.79l-.28-.27A6.47 6.47 0 0016 9.5 6.5 6.5 0 109.5 16c1.61 0 3.09-.59 4.23-1.57l.27.28v.79l5 4.99L20.49 19l-4.99-5zm-6 0C7.01 14 5 11.99 5 9.5S7.01 5 9.5 5 14 7.01 14 9.5 11.99 14 9.5 14z"/></svg>',
        refresh: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M17.65 6.35A7.96 7.96 0 0012 4a8 8 0 108 8h-2a6 6 0 11-1.76-4.24L13 11h7V4l-2.35 2.35z"/></svg>',
        trash: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M6 19a2 2 0 002 2h8a2 2 0 002-2V7H6v12zM19 4h-3.5l-1-1h-5l-1 1H5v2h14V4z"/></svg>',
        close: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M19 6.41L17.59 5 12 10.59 6.41 5 5 6.41 10.59 12 5 17.59 6.41 19 12 13.41 17.59 19 19 17.59 13.41 12z"/></svg>',
        prev: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M15.41 7.41L14 6l-6 6 6 6 1.41-1.41L10.83 12z"/></svg>',
        next: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M10 6L8.59 7.41 13.17 12l-4.58 4.59L10 18l6-6z"/></svg>',
        check: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M9 16.17L4.83 12l-1.42 1.41L9 19 21 7l-1.41-1.41z"/></svg>',
        list: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M3 13h2v-2H3v2zm0 4h2v-2H3v2zm0-8h2V7H3v2zm4 4h14v-2H7v2zm0 4h14v-2H7v2zM7 7v2h14V7H7z"/></svg>'
    };

    // ==================== 2. Localization (zh-CN / zh-TW, Auto from Emby) ====================
    const I18N = {
        "zh-CN": {
            menuTranslate: "翻译字幕 (Lumina)",
            dashIntroTitle: "片头片尾探测",
            dashSubTitle: "AI 字幕翻译",
            dashSearchTitle: "中文搜索",
            dashReady: "就绪",
            dashIdle: "空闲",
            dashTranslating: "翻译中",
            dashIndexing: "索引中",
            dashAutoCount: "自动 {0} 部",
            btnStartIntro: "开始探测",
            btnStopIntro: "停止探测",
            btnStarting: "启动中...",
            btnStopping: "停止中...",
            btnAutoSub: "自动翻译",
            btnRebuildSearch: "重建索引",
            btnRefresh: "刷新",
            btnClose: "关闭",
            btnResetFilter: "清空筛选",
            dashAllLibs: "全部媒体库",
            dashSearchPlaceholder: "筛选剧集名称...",
            dashNoMatch: "未找到匹配的剧集",
            perPageAuto: "自适应",
            perPageAutoVal: "自适应 ({0}/页)",
            logSummaryCount: "共 {0} 条 · 第 {1}/{2} 页",
            logPerPage: "{0} 条/页",
            btnStartTranslate: "开始翻译",
            btnSubmitting: "提交中...",
            btnTranslating: "翻译中...",
            btnTranslateAll: "翻译全剧",
            btnTranslateSub: "翻译字幕",
            btnEpDetail: "单集详情",
            btnPrev: "上一页",
            btnNext: "下一页",
            btnQuery: "查询",
            btnClearLogs: "清空日志",
            activeConnecting: "正在连接状态...",
            activeIdle: "当前无正在处理的任务",
            activeRunning: "正在处理（{0} 项）",
            activeElapsed: "已用 {0}s",
            activeElapsedMin: "已用 {0}m{1}s",
            activeStateQueued: "排队中",
            activeBatchProgress: "批次 {0}/{1} · {2}/{3} 条",
            activeLinesProgress: "已译 {0}/{1} 条",
            subSettingsLiveTitle: "后台翻译进度",
            loadingShelves: "正在加载媒体库...",
            emptyShelves: "暂无剧集媒体库",
            loadDashErr: "加载失败：{0}",
            libStats: "{0} 部 · 已解析 {1}/{2} 集 · 片头 {3} / 片尾 {4} · 已译 {5}",
            pageLabel: "第 {0}/{1} 页",
            perPage: "{0}/页",
            pageSizeTitle: "每页数量",
            cardIntroMeta: "已解析 {0}/{1} · 片头 {2} / 片尾 {3}",
            cardSubBoth: "字幕 {0}（外挂 {1}/内嵌 {2}）· 已译 {3}",
            cardSubEmb: "内嵌字幕 {0} · 已译 {1}",
            cardSubExt: "外挂字幕 {0} · 已译 {1}",
            autoOn: "自动翻译：开",
            autoOff: "自动翻译：关",
            toggleAutoErr: "切换失败：{0}",
            opErr: "操作失败：{0}",
            toastIntroStart: "已开始片头片尾探测",
            toastIntroStop: "已请求停止探测",
            toastAutoSub: "已启动自动翻译扫描",
            toastRebuild: "已开始重建索引",
            toastSeriesQueued: "已加入 {0} 个单集翻译任务",
            toastSeriesEmpty: "暂无可翻译的文本字幕",
            toastSeriesErr: "启动失败：{0}",
            toastSubQueued: "已转入后台翻译：{0}，可在仪表盘查看进度",
            toastSubDone: "后台翻译完成：{0}",
            toastSubFail: "后台翻译失败：{0}",
            toastSubSkipped: "后台翻译已跳过：{0}",
            toastSubCancelled: "后台翻译已取消：{0}",
            activeSubSummary: "运行 {0} · 排队 {1} · 已完成 {2} · 失败 {3}",
            toastLogsCleared: "日志已清空",
            toastLogsClearErr: "清空失败：{0}",
            subModalTitle: "字幕翻译",
            subModalLoading: "正在加载字幕轨道...",
            subModalBgRunning: "当前有后台翻译任务进行中",
            subModalSelectTrack: "选择源字幕",
            subModalFilterLang: "源语言筛选",
            subModalAllLangs: "全部语言 ({0})",
            subModalNoTracks: "未找到可翻译的外挂或内嵌文本字幕。",
            subModalExisting: "已有自动翻译字幕 ({0})",
            subModalTargetLang: "目标语言",
            subModalOutputMode: "输出样式",
            subModeBiTop: "双语（译文在上）",
            subModeBiBottom: "双语（原文在上）",
            subModeOnly: "仅译文",
            subModalExa: "启用 Exa 术语搜索",
            subModalOverwrite: "覆盖已有译文",
            subModalLoadErr: "加载失败：{0}",
            subModalDone: "翻译完成{0}，已刷新字幕轨道。",
            subModalFail: "翻译失败{0}",
            subModalStartFail: "启动失败",
            subOriginExt: "外挂",
            subOriginEmb: "内嵌",
            subSteps: ["解析字幕", "术语搜索", "AI 翻译", "写入字幕"],
            serModalTitle: "单集详情",
            serModalLoading: "正在加载单集...",
            serModalSummary: "共 {0} 集 · 自动翻译：{1}",
            serModalAutoOn: "已开启",
            serModalAutoOff: "未开启",
            serModalSrcAuto: "源语言：自动",
            serModalEmpty: "暂无单集",
            serModalNoSubTip: "无可翻译文本字幕",
            serModalLoadErr: "加载失败：{0}",
            epSubBoth: "字幕 {0}（外挂 {1}/内嵌 {2}）",
            epSubEmb: "内嵌 {0}",
            epSubExt: "外挂 {0}",
            epTranslated: "已译 {0}",
            logCatAll: "全部模块",
            logCatIntro: "片头片尾",
            logCatSub: "字幕翻译",
            logCatSearch: "中文搜索",
            logResAll: "全部结果",
            logResSuccess: "成功",
            logResFailed: "失败",
            logResSkipped: "跳过",
            logResCancelled: "已取消",
            logSearchPlaceholder: "搜索剧集、单集或内容...",
            logConfirmClear: "确认清空全部历史日志？",
            logLoading: "正在加载日志...",
            logEmpty: "暂无符合条件的日志",
            logLoadErr: "加载日志失败：{0}",
            logPager: "第 {0}/{1} 页（共 {2} 条）",
            thTime: "时间",
            thModule: "模块",
            thTarget: "剧集 / 单集",
            thContent: "内容",
            thResult: "结果",
            thDuration: "耗时",
            testPending: "正在测试连接...",
            testOk: "连接成功",
            testFail: "连接失败",
            testErrPrefix: "测试失败：",
            langJa: "日语 (ja)",
            langEn: "英语 (en)",
            langKo: "韩语 (ko)",
            langZhTw: "繁体中文 (zh-TW)",
            langZhCn: "简体中文 (zh-CN)",
            langFr: "法语 (fr)",
            langDe: "德语 (de)",
            langEs: "西班牙语 (es)"
        },
        "zh-TW": {
            menuTranslate: "翻譯字幕 (Lumina)",
            dashIntroTitle: "片頭片尾偵測",
            dashSubTitle: "AI 字幕翻譯",
            dashSearchTitle: "中文搜尋",
            dashReady: "就緒",
            dashIdle: "閒置",
            dashTranslating: "翻譯中",
            dashIndexing: "索引中",
            dashAutoCount: "自動 {0} 部",
            btnStartIntro: "開始偵測",
            btnStopIntro: "停止偵測",
            btnStarting: "啟動中...",
            btnStopping: "停止中...",
            btnAutoSub: "自動翻譯",
            btnRebuildSearch: "重建索引",
            btnRefresh: "重新整理",
            btnClose: "關閉",
            btnResetFilter: "清空篩選",
            dashAllLibs: "全部媒體庫",
            dashSearchPlaceholder: "篩選劇集名稱...",
            dashNoMatch: "未找到符合的劇集",
            perPageAuto: "自適應",
            perPageAutoVal: "自適應 ({0}/頁)",
            logSummaryCount: "共 {0} 筆 · 第 {1}/{2} 頁",
            logPerPage: "{0} 筆/頁",
            btnStartTranslate: "開始翻譯",
            btnSubmitting: "提交中...",
            btnTranslating: "翻譯中...",
            btnTranslateAll: "翻譯全劇",
            btnTranslateSub: "翻譯字幕",
            btnEpDetail: "單集詳情",
            btnPrev: "上一頁",
            btnNext: "下一頁",
            btnQuery: "查詢",
            btnClearLogs: "清空記錄",
            activeConnecting: "正在連線狀態...",
            activeIdle: "目前無正在處理的工作",
            activeRunning: "正在處理（{0} 項）",
            activeElapsed: "已用 {0}s",
            activeElapsedMin: "已用 {0}m{1}s",
            activeStateQueued: "排隊中",
            activeBatchProgress: "批次 {0}/{1} · {2}/{3} 筆",
            activeLinesProgress: "已譯 {0}/{1} 筆",
            subSettingsLiveTitle: "背景翻譯進度",
            loadingShelves: "正在載入媒體庫...",
            emptyShelves: "暫無劇集媒體庫",
            loadDashErr: "載入失敗：{0}",
            libStats: "{0} 部 · 已解析 {1}/{2} 集 · 片頭 {3} / 片尾 {4} · 已譯 {5}",
            pageLabel: "第 {0}/{1} 頁",
            perPage: "{0}/頁",
            pageSizeTitle: "每頁數量",
            cardIntroMeta: "已解析 {0}/{1} · 片頭 {2} / 片尾 {3}",
            cardSubBoth: "字幕 {0}（外掛 {1}/內嵌 {2}）· 已譯 {3}",
            cardSubEmb: "內嵌字幕 {0} · 已譯 {1}",
            cardSubExt: "外掛字幕 {0} · 已譯 {1}",
            autoOn: "自動翻譯：開",
            autoOff: "自動翻譯：關",
            toggleAutoErr: "切換失敗：{0}",
            opErr: "操作失敗：{0}",
            toastIntroStart: "已開始片頭片尾偵測",
            toastIntroStop: "已請求停止偵測",
            toastAutoSub: "已啟動自動翻譯掃描",
            toastRebuild: "已開始重建索引",
            toastSeriesQueued: "已加入 {0} 個單集翻譯工作",
            toastSeriesEmpty: "暫無可翻譯的文字字幕",
            toastSeriesErr: "啟動失敗：{0}",
            toastSubQueued: "已轉入背景翻譯：{0}，可在儀表板檢視進度",
            toastSubDone: "背景翻譯完成：{0}",
            toastSubFail: "背景翻譯失敗：{0}",
            toastSubSkipped: "背景翻譯已略過：{0}",
            toastSubCancelled: "背景翻譯已取消：{0}",
            activeSubSummary: "執行 {0} · 排隊 {1} · 已完成 {2} · 失敗 {3}",
            toastLogsCleared: "記錄已清空",
            toastLogsClearErr: "清空失敗：{0}",
            subModalTitle: "字幕翻譯",
            subModalLoading: "正在載入字幕軌道...",
            subModalBgRunning: "目前有背景翻譯工作進行中",
            subModalSelectTrack: "選擇來源字幕",
            subModalFilterLang: "來源語言篩選",
            subModalAllLangs: "全部語言 ({0})",
            subModalNoTracks: "未找到可翻譯的外掛或內嵌文字字幕。",
            subModalExisting: "已有自動翻譯字幕 ({0})",
            subModalTargetLang: "目標語言",
            subModalOutputMode: "輸出樣式",
            subModeBiTop: "雙語（譯文在上）",
            subModeBiBottom: "雙語（原文在上）",
            subModeOnly: "僅譯文",
            subModalExa: "啟用 Exa 術語搜尋",
            subModalOverwrite: "覆蓋已有譯文",
            subModalLoadErr: "載入失敗：{0}",
            subModalDone: "翻譯完成{0}，已重新整理字幕軌道。",
            subModalFail: "翻譯失敗{0}",
            subModalStartFail: "啟動失敗",
            subOriginExt: "外掛",
            subOriginEmb: "內嵌",
            subSteps: ["解析字幕", "術語搜尋", "AI 翻譯", "寫入字幕"],
            serModalTitle: "單集詳情",
            serModalLoading: "正在載入單集...",
            serModalSummary: "共 {0} 集 · 自動翻譯：{1}",
            serModalAutoOn: "已開啟",
            serModalAutoOff: "未開啟",
            serModalSrcAuto: "來源語言：自動",
            serModalEmpty: "暫無單集",
            serModalNoSubTip: "無可翻譯文字字幕",
            serModalLoadErr: "載入失敗：{0}",
            epSubBoth: "字幕 {0}（外掛 {1}/內嵌 {2}）",
            epSubEmb: "內嵌 {0}",
            epSubExt: "外掛 {0}",
            epTranslated: "已譯 {0}",
            logCatAll: "全部模組",
            logCatIntro: "片頭片尾",
            logCatSub: "字幕翻譯",
            logCatSearch: "中文搜尋",
            logResAll: "全部結果",
            logResSuccess: "成功",
            logResFailed: "失敗",
            logResSkipped: "略過",
            logResCancelled: "已取消",
            logSearchPlaceholder: "搜尋劇集、單集或內容...",
            logConfirmClear: "確認清空全部歷史記錄？",
            logLoading: "正在載入記錄...",
            logEmpty: "暫無符合條件的記錄",
            logLoadErr: "載入記錄失敗：{0}",
            logPager: "第 {0}/{1} 頁（共 {2} 筆）",
            thTime: "時間",
            thModule: "模組",
            thTarget: "劇集 / 單集",
            thContent: "內容",
            thResult: "結果",
            thDuration: "耗時",
            testPending: "正在測試連線...",
            testOk: "連線成功",
            testFail: "連線失敗",
            testErrPrefix: "測試失敗：",
            langJa: "日語 (ja)",
            langEn: "英語 (en)",
            langKo: "韓語 (ko)",
            langZhTw: "繁體中文 (zh-TW)",
            langZhCn: "簡體中文 (zh-CN)",
            langFr: "法語 (fr)",
            langDe: "德語 (de)",
            langEs: "西班牙語 (es)"
        }
    };

    // Exact bidirectional dictionary for Emby GenericUI tabs & settings forms
    const GENERIC_PAIRS = [
        ["仪表盘", "儀表板"],
        ["字幕翻译", "字幕翻譯"],
        ["处理日志", "處理記錄"],
        ["中文搜索", "中文搜尋"],
        ["片头片尾", "片頭片尾"],
        ["查看探测、翻译与搜索状态。", "檢視偵測、翻譯與搜尋狀態。"],
        ["配置大模型接口与字幕翻译规则。", "設定大模型介面與字幕翻譯規則。"],
        ["查看探测、翻译与搜索的执行记录。", "檢視偵測、翻譯與搜尋的執行記錄。"],
        ["增强中文分词、简繁、拼音、粤拼与双拼搜索。", "增強中文分詞、簡繁、拼音、粵拼與雙拼搜尋。"],
        ["接管 Emby 内置探测，多线程识别片头与片尾。", "接管 Emby 內建偵測，多執行緒辨識片頭與片尾。"],
        ["启用字幕翻译", "啟用字幕翻譯"],
        ["关闭后暂停所有自动翻译任务。", "關閉後暫停所有自動翻譯工作。"],
        ["翻译接口", "翻譯介面"],
        ["接口协议", "介面協定"],
        ["API 地址", "API 位址"],
        ["如 https://api.openai.com/v1，支持反代。", "如 https://api.openai.com/v1，支援反代。"],
        ["模型名称", "模型名稱"],
        ["如 gpt-4o-mini、gemini-2.5-flash。", "如 gpt-4o-mini、gemini-2.5-flash。"],
        ["思考强度", "思考強度"],
        ["推理模型深度，普通模型选自动。", "推理模型深度，一般模型選自動。"],
        ["自动", "自動"],
        ["关闭 (None)", "關閉 (None)"],
        ["极低 (Minimal)", "極低 (Minimal)"],
        ["极高 (XHigh)", "極高 (XHigh)"],
        ["0 为按上方强度自动映射。", "0 為依上方強度自動對應。"],
        ["单批条数", "單批條數"],
        ["每次发送的字幕行数，建议 25–40。", "每次傳送的字幕行數，建議 25–40。"],
        ["请求超时（秒）", "請求逾時（秒）"],
        ["并发任务数", "並行工作數"],
        ["测试翻译接口", "測試翻譯介面"],
        ["接口测试结果", "介面測試結果"],
        ["Exa 术语搜索", "Exa 術語搜尋"],
        ["启用 Exa 搜索", "啟用 Exa 搜尋"],
        ["翻译前检索剧集人物与专有名词。", "翻譯前檢索劇集人物與專有名詞。"],
        ["Exa 地址", "Exa 位址"],
        ["默认 https://api.exa.ai。", "預設 https://api.exa.ai。"],
        ["返回条数", "傳回條數"],
        ["测试 Exa 接口", "測試 Exa 介面"],
        ["Exa 测试结果", "Exa 測試結果"],
        ["字幕输出", "字幕輸出"],
        ["目标语言", "目標語言"],
        ["输出样式", "輸出樣式"],
        ["自动保留 ASS 特效与排版。", "自動保留 ASS 特效與排版。"],
        ["双语（译文在上）", "雙語（譯文在上）"],
        ["双语（原文在上）", "雙語（原文在上）"],
        ["仅译文", "僅譯文"],
        ["字幕来源", "字幕來源"],
        ["仅处理文本字幕，自动跳过图片字幕。", "僅處理文字字幕，自動略過圖片字幕。"],
        ["外挂优先（推荐）", "外掛優先（推薦）"],
        ["内嵌优先", "內嵌優先"],
        ["仅外挂字幕", "僅外掛字幕"],
        ["仅内嵌字幕", "僅內嵌字幕"],
        ["优先源语言", "優先來源語言"],
        ["逗号分隔，如 ja,en,ko。", "逗號分隔，如 ja,en,ko。"],
        ["覆盖已有译文", "覆蓋已有譯文"],
        ["关闭则跳过已翻译单集。", "關閉則略過已翻譯單集。"],
        ["翻译提示词", "翻譯提示詞"],
        ["支持 {{target_language}}、{{series_name}}、{{episode_title}}、{{exa_context}}。", "支援 {{target_language}}、{{series_name}}、{{episode_title}}、{{exa_context}}。"],
        ["自动翻译", "自動翻譯"],
        ["启用自动翻译", "啟用自動翻譯"],
        ["新剧集入库或计划任务时自动执行。", "新劇集入庫或排程工作時自動執行。"],
        ["自动范围", "自動範圍"],
        ["指定剧集（推荐）", "指定劇集（推薦）"],
        ["指定媒体库", "指定媒體庫"],
        ["全部剧集", "全部劇集"],
        ["指定剧集", "指定劇集"],
        ["范围为「指定剧集」时生效。", "範圍為「指定劇集」時生效。"],
        ["范围为「指定媒体库」时生效。", "範圍為「指定媒體庫」時生效。"],
        ["立即执行自动翻译", "立即執行自動翻譯"],
        ["入口权限", "入口權限"],
        ["允许使用字幕翻译的用户", "允許使用字幕翻譯的使用者"],
        ["管理员默认拥有权限，普通用户默认无权限；勾选后可在媒体菜单中看到字幕翻译入口。", "管理員預設擁有權限，一般使用者預設無權限；勾選後可在媒體選單中看到字幕翻譯入口。"],
        ["手动翻译", "手動翻譯"],
        ["选择剧集", "選擇劇集"],
        ["-- 请选择剧集 --", "-- 請選擇劇集 --"],
        ["选择单集", "選擇單集"],
        ["留空则翻译整部剧集。", "留空則翻譯整部劇集。"],
        ["全部单集", "全部單集"],
        ["源字幕语言", "來源字幕語言"],
        ["按优先语言自动选择", "依優先語言自動選擇"],
        ["字幕轨道", "字幕軌道"],
        ["自动选择外挂或内嵌字幕", "自動選擇外掛或內嵌字幕"],
        ["开始翻译", "開始翻譯"],
        ["运行状态", "執行狀態"],
        ["启用中文搜索", "啟用中文搜尋"],
        ["简繁互搜", "簡繁互搜"],
        ["简繁体可互相匹配。", "簡繁體可互相符合。"],
        ["搜索单集名", "搜尋單集名稱"],
        ["支持直接搜索单集标题。", "支援直接搜尋單集標題。"],
        ["拼音搜索", "拼音搜尋"],
        ["支持全拼与首字母。", "支援全拼與首字母。"],
        ["兼容平翘舌与前后鼻音。", "相容平翹舌與前後鼻音。"],
        ["粤拼搜索", "粵拼搜尋"],
        ["支持粤语拼音与首字母。", "支援粵語拼音與首字母。"],
        ["双拼搜索", "雙拼搜尋"],
        ["双拼方案", "雙拼方案"],
        ["小鹤双拼", "小鶴雙拼"],
        ["自然码", "自然碼"],
        ["微软双拼", "微軟雙拼"],
        ["搜狗双拼", "搜狗雙拼"],
        ["紫光双拼", "紫光雙拼"],
        ["新剧集或元数据刷新时（默认）", "新劇集或中繼資料重新整理時（預設）"],
        ["所有媒体库变更时", "所有媒體庫變更時"],
        ["仅手动或计划任务", "僅手動或排程工作"],
        ["批量入库时的合并等待时间。", "批次入庫時的合併等待時間。"],
        ["索引范围", "索引範圍"],
        ["电影", "電影"],
        ["剧集", "劇集"],
        ["单集", "單集"],
        ["视频", "影片"],
        ["演职员", "演職員"],
        ["音乐专辑", "音樂專輯"],
        ["音乐人", "音樂人"],
        ["索引状态", "索引狀態"],
        ["重建搜索索引", "重建搜尋索引"],
        ["接管内置探测", "接管內建偵測"],
        ["替代 Emby 原生片头片尾探测任务。", "替代 Emby 原生片頭片尾偵測工作。"],
        ["并发线程数", "並行執行緒數"],
        ["建议设为 CPU 核心数的一半。", "建議設為 CPU 核心數的一半。"],
        ["探测方式", "偵測方式"],
        ["智能混合（推荐）", "智慧混合（推薦）"],
        ["仅音频指纹", "僅音訊指紋"],
        ["仅章节与黑帧", "僅章節與黑幀"],
        ["探测片头", "偵測片頭"],
        ["探测片尾", "偵測片尾"],
        ["片头扫描时长（分）", "片頭掃描時長（分）"],
        ["仅分析开头前 N 分钟。", "僅分析開頭前 N 分鐘。"],
        ["片尾扫描时长（分）", "片尾掃描時長（分）"],
        ["仅分析末尾后 N 分钟。", "僅分析結尾後 N 分鐘。"],
        ["静音边界对齐", "靜音邊界對齊"],
        ["微调跳转点至自然静音处。", "微調跳轉點至自然靜音處。"],
        ["黑帧回退", "黑幀回退"],
        ["单集或无重复片尾时自动定位。", "單集或無重複片尾時自動定位。"],
        ["入库自动探测", "入庫自動偵測"],
        ["新剧集添加后自动分析。", "新劇集加入後自動分析。"],
        ["覆盖已有标记", "覆蓋已有標記"],
        ["关闭则跳过已标记单集。", "關閉則略過已標記單集。"],
        ["限定媒体库", "限定媒體庫"],
        ["留空表示全部剧集库。", "留空表示全部劇集庫。"],
        ["开始探测", "開始偵測"],
        ["清空指纹缓存", "清空指紋快取"],
        ["确认清空音频指纹缓存？", "確認清空音訊指紋快取？"],
        ["AI 字幕翻译", "AI 字幕翻譯"],
        ["就绪", "就緒"],
        ["空闲", "閒置"],
        ["外挂", "外掛"],
        ["内嵌", "內嵌"],
        ["日语 (ja)", "日語 (ja)"],
        ["英语 (en)", "英語 (en)"],
        ["韩语 (ko)", "韓語 (ko)"],
        ["繁体中文 (zh-TW)", "繁體中文 (zh-TW)"],
        ["简体中文 (zh-CN)", "簡體中文 (zh-CN)"],
        ["法语 (fr)", "法語 (fr)"],
        ["德语 (de)", "德語 (de)"],
        ["西班牙语 (es)", "西班牙語 (es)"],
        ["俄语 (ru)", "俄語 (ru)"]
    ];

    const CN_TO_TW = new Map();
    const TW_TO_CN = new Map();
    GENERIC_PAIRS.forEach(([cn, tw]) => {
        CN_TO_TW.set(cn, tw);
        TW_TO_CN.set(tw, cn);
    });

    let embyUserSettings = null;
    let embyGlobalize = null;
    let currentLang = "zh-CN";

    function normalizeLangTag(tag) {
        if (!tag || typeof tag !== "string") return "";
        const norm = tag.trim().toLowerCase().replace(/_/g, "-");
        if (!norm) return "";
        if (
            norm.startsWith("zh-tw") ||
            norm.startsWith("zh-hk") ||
            norm.startsWith("zh-mo") ||
            norm.startsWith("zh-hant") ||
            norm === "cht" ||
            norm === "tc"
        ) {
            return "zh-TW";
        }
        if (norm.startsWith("zh")) return "zh-CN";
        return "";
    }

    function readEmbyStoredLanguage() {
        try {
            if (embyUserSettings && typeof embyUserSettings.language === "function") {
                const u = normalizeLangTag(embyUserSettings.language());
                if (u) return u;
            }
        } catch (_) {}

        try {
            if (embyGlobalize && typeof embyGlobalize.getCurrentLocale === "function") {
                const gl = normalizeLangTag(embyGlobalize.getCurrentLocale());
                if (gl) return gl;
            }
        } catch (_) {}

        try {
            const client = cachedApiClient || window.ApiClient;
            const uid = client && typeof client.getCurrentUserId === "function" ? client.getCurrentUserId() : "";
            if (uid) {
                const v = localStorage.getItem(uid + "-language") || localStorage.getItem(uid + "-displayLanguage");
                const p = normalizeLangTag(v);
                if (p) return p;
            }
            const gLang = localStorage.getItem("language") || localStorage.getItem("displayLanguage");
            const gp = normalizeLangTag(gLang);
            if (gp) return gp;
        } catch (_) {}

        const htmlLang = normalizeLangTag(document.documentElement && document.documentElement.lang);
        if (htmlLang) return htmlLang;

        const navLang = normalizeLangTag(navigator.language || (navigator.languages && navigator.languages[0]));
        if (navLang) return navLang;

        return "zh-CN";
    }

    function refreshCurrentLang() {
        const next = readEmbyStoredLanguage();
        const changed = next !== currentLang;
        currentLang = next;
        return changed;
    }

    function t(key) {
        const dict = I18N[currentLang] || I18N["zh-CN"];
        const val = dict[key] !== undefined ? dict[key] : I18N["zh-CN"][key] || key;
        if (arguments.length <= 1 || typeof val !== "string") return val;
        const args = Array.prototype.slice.call(arguments, 1);
        return val.replace(/\{(\d+)\}/g, (_, idx) => (args[idx] !== undefined ? String(args[idx]) : ""));
    }

    function placeholderSvg() {
        return isLightTheme() ? PLACEHOLDER_LIGHT : PLACEHOLDER_DARK;
    }

    async function loadEmbyLanguageModules() {
        if (!window.Emby || typeof window.Emby.importModule !== "function") return;
        const jobs = [
            window.Emby.importModule("./modules/common/usersettings/usersettings.js")
                .then((m) => {
                    embyUserSettings = m && (m.default || m);
                })
                .catch(() => {}),
            window.Emby.importModule("./modules/common/globalize.js")
                .then((m) => {
                    embyGlobalize = m && (m.default || m);
                })
                .catch(() => {})
        ];
        await Promise.all(jobs);
        if (refreshCurrentLang()) {
            onLanguageChanged();
        }
    }

    function onLanguageChanged() {
        localizePluginTabs();
        if (dashState.mountedEl && isVisible(dashState.mountedEl)) {
            renderDashboardSkeleton(dashState.mountedEl);
            if (dashState.cachedData && dashState.cachedClient) {
                renderDashboardSummary(dashState.mountedEl, g(dashState.cachedData, "summary", {}));
                renderDashboardShelvesLocal(
                    dashState.mountedEl,
                    dashState.cachedClient,
                    g(dashState.cachedData, "libraries", []) || []
                );
            }
            refreshDashboardData(false);
            refreshDashboardActive();
            scheduleViewportResync();
        }
        if (logsState.mountedEl && isVisible(logsState.mountedEl)) {
            renderLogsSkeleton(logsState.mountedEl);
            refreshLogsData();
            scheduleViewportResync();
        }
        scheduleDetect();
    }

    function mapGenericText(text, targetLang) {
        const trimmed = (text || "").trim();
        if (!trimmed) return null;
        const map = targetLang === "zh-TW" ? CN_TO_TW : TW_TO_CN;
        return map.get(trimmed) || null;
    }

    function localizeElementText(el, targetLang) {
        if (!el) return;
        for (let i = 0; i < el.childNodes.length; i++) {
            const node = el.childNodes[i];
            if (node.nodeType === 3) {
                const raw = node.nodeValue || "";
                const mapped = mapGenericText(raw, targetLang);
                if (mapped && mapped !== raw.trim()) {
                    node.nodeValue = raw.replace(raw.trim(), mapped);
                } else if (targetLang === "zh-TW" && raw.indexOf(" (管理员)") >= 0) {
                    node.nodeValue = raw.replace(" (管理员)", " (管理員)");
                } else if (targetLang === "zh-CN" && raw.indexOf(" (管理員)") >= 0) {
                    node.nodeValue = raw.replace(" (管理員)", " (管理员)");
                }
            }
        }
    }

    function localizeGenericUiContainer(container) {
        if (!container || hasFocusedSettingsSelect(container)) return;
        const lang = currentLang;
        const selectors = [
            ".mainSubTitle",
            ".editorDescription",
            ".fieldDescription",
            ".sectionTitle",
            ".captionItem",
            "label",
            "option",
            "button",
            ".checkboxLabel",
            ".inputLabel",
            ".selectLabel",
            "h2",
            "h3",
            ".listItemBodyText"
        ];
        container.querySelectorAll(selectors.join(",")).forEach((el) => {
            if (el.closest("#lumina-dashboard-root, #lumina-logs-root, #lumina-subtitle-active")) return;
            localizeElementText(el, lang);
        });
    }

    function localizePluginTabs() {
        const lang = currentLang;
        document.querySelectorAll(".emby-tab-button, .navMenuOptionText, .headerTabs button").forEach((el) => {
            const txt = (el.textContent || "").trim();
            if (
                txt === "字幕翻译" || txt === "字幕翻譯" ||
                txt === "处理日志" || txt === "處理記錄" ||
                txt === "中文搜索" || txt === "中文搜尋" ||
                txt === "片头片尾" || txt === "片頭片尾" ||
                txt === "仪表盘" || txt === "儀表板"
            ) {
                const target = el.querySelector(".emby-button-foreground") || el;
                localizeElementText(target, lang);
            }
        });
    }

    // ==================== 3. Utilities & API ====================
    const g = (obj, key, fallback) => {
        if (!obj || typeof obj !== "object") return fallback;
        if (obj[key] !== undefined && obj[key] !== null) return obj[key];
        const pascal = key.charAt(0).toUpperCase() + key.slice(1);
        if (obj[pascal] !== undefined && obj[pascal] !== null) return obj[pascal];
        return fallback;
    };

    const esc = (s) =>
        String(s == null ? "" : s)
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#39;");

    function setHtmlIfChanged(el, html) {
        if (el && el.__luminaRenderedHtml !== html) {
            el.innerHTML = html;
            el.__luminaRenderedHtml = html;
        }
    }

    const fmtBytes = (n) => {
        const b = Number(n) || 0;
        if (b < 1024) return b + " B";
        if (b < 1024 * 1024) return (b / 1024).toFixed(1) + " KB";
        return (b / (1024 * 1024)).toFixed(2) + " MB";
    };

    const fmtDuration = (ms) => {
        const n = Number(ms) || 0;
        if (n <= 0) return "-";
        if (n < 1000) return n + "ms";
        const s = n / 1000;
        return s < 60 ? s.toFixed(1) + "s" : Math.floor(s / 60) + "m" + Math.round(s % 60) + "s";
    };

    let cachedApiClient = null;
    let cachedConnectionManager = null;

    async function getApiClient() {
        if (cachedConnectionManager && typeof cachedConnectionManager.currentApiClient === "function") {
            const c = cachedConnectionManager.currentApiClient();
            if (c) {
                cachedApiClient = c;
                return c;
            }
        }
        if (window.ConnectionManager && typeof window.ConnectionManager.currentApiClient === "function") {
            const c = window.ConnectionManager.currentApiClient();
            if (c) {
                cachedApiClient = c;
                return c;
            }
        }
        if (window.ApiClient && typeof window.ApiClient.getUrl === "function") {
            cachedApiClient = window.ApiClient;
            return cachedApiClient;
        }
        if (cachedApiClient && typeof cachedApiClient.getUrl === "function") return cachedApiClient;
        if (window.Emby && typeof window.Emby.importModule === "function") {
            try {
                if (!cachedConnectionManager) {
                    const mod = await window.Emby.importModule("./modules/emby-apiclient/connectionmanager.js");
                    cachedConnectionManager = mod && (mod.default || mod);
                }
                if (cachedConnectionManager && typeof cachedConnectionManager.currentApiClient === "function") {
                    const c = cachedConnectionManager.currentApiClient();
                    if (c) {
                        cachedApiClient = c;
                        return c;
                    }
                }
            } catch (_) {}
        }
        return null;
    }

    function getAccessToken(client) {
        if (!client) return "";
        if (typeof client.accessToken === "function") return client.accessToken() || "";
        if (typeof client.accessToken === "string") return client.accessToken;
        if (client._serverInfo && client._serverInfo.AccessToken) return client._serverInfo.AccessToken;
        return "";
    }

    // ==================== 3.5. Per-User Subtitle Entry Permission ====================
    const PERM_TTL_MS = 15000;
    const permState = {
        userId: "",
        token: "",
        loaded: false,
        canTranslate: false,
        fetchedAt: 0,
        inFlight: null
    };

    function getCurrentClientIdentitySync() {
        const client =
            (cachedConnectionManager && typeof cachedConnectionManager.currentApiClient === "function"
                ? cachedConnectionManager.currentApiClient()
                : null) ||
            (window.ConnectionManager && typeof window.ConnectionManager.currentApiClient === "function"
                ? window.ConnectionManager.currentApiClient()
                : null) ||
            window.ApiClient ||
            cachedApiClient;
        if (!client) return { client: null, userId: "", token: "" };
        const userId = typeof client.getCurrentUserId === "function" ? String(client.getCurrentUserId() || "") : "";
        const token = getAccessToken(client) || "";
        return { client, userId, token };
    }

    function resetSubtitlePermissionCache() {
        permState.userId = "";
        permState.token = "";
        permState.loaded = false;
        permState.canTranslate = false;
        permState.fetchedAt = 0;
    }

    async function refreshSubtitlePermissions(force) {
        const client = await getApiClient();
        const userId = client && typeof client.getCurrentUserId === "function" ? String(client.getCurrentUserId() || "") : "";
        const token = getAccessToken(client) || "";

        if (!client || !userId || !token) {
            resetSubtitlePermissionCache();
            return false;
        }

        const sameIdentity = permState.userId === userId && permState.token === token;
        const fresh = sameIdentity && permState.loaded && Date.now() - permState.fetchedAt < PERM_TTL_MS;
        if (!force && fresh) {
            return permState.canTranslate;
        }

        if (permState.inFlight && !force && sameIdentity) {
            return permState.inFlight;
        }

        if (!sameIdentity) {
            permState.userId = userId;
            permState.token = token;
            permState.loaded = false;
            permState.canTranslate = false;
            permState.fetchedAt = 0;
        }

        const reqUserId = userId;
        const reqToken = token;
        const promise = apiFetch("LuminaEmby/Subtitles/Permissions")
            .then((data) => {
                const cur = getCurrentClientIdentitySync();
                if (cur.userId === reqUserId && cur.token === reqToken) {
                    permState.userId = reqUserId;
                    permState.token = reqToken;
                    permState.loaded = true;
                    permState.canTranslate = !!g(data, "canTranslateSubtitles", false);
                    permState.fetchedAt = Date.now();
                }
                return permState.canTranslate;
            })
            .catch(() => {
                const cur = getCurrentClientIdentitySync();
                if (cur.userId === reqUserId && cur.token === reqToken) {
                    permState.loaded = false;
                    permState.canTranslate = false;
                    permState.fetchedAt = 0;
                }
                return false;
            })
            .finally(() => {
                if (permState.inFlight === promise) {
                    permState.inFlight = null;
                }
            });

        permState.inFlight = promise;
        return promise;
    }

    function canCurrentUserTranslateSubtitlesSync() {
        const { userId, token } = getCurrentClientIdentitySync();
        if (!userId || !token) {
            resetSubtitlePermissionCache();
            return false;
        }

        if (permState.userId !== userId || permState.token !== token) {
            resetSubtitlePermissionCache();
            refreshSubtitlePermissions(true);
            return false;
        }

        if (!permState.loaded) {
            refreshSubtitlePermissions(false);
            return false;
        }

        if (Date.now() - permState.fetchedAt >= PERM_TTL_MS) {
            refreshSubtitlePermissions(true);
        }

        return !!permState.canTranslate;
    }

    async function bindAuthEvents() {
        for (let i = 0; i < 40; i++) {
            if (window.Emby && typeof window.Emby.importModule === "function") {
                try {
                    const [eventsMod, cmMod] = await Promise.all([
                        window.Emby.importModule("./modules/emby-apiclient/events.js").catch(() => null),
                        cachedConnectionManager
                            ? Promise.resolve(cachedConnectionManager)
                            : window.Emby.importModule("./modules/emby-apiclient/connectionmanager.js").catch(() => null)
                    ]);
                    const events = eventsMod && (eventsMod.default || eventsMod);
                    const cm = cmMod && (cmMod.default || cmMod);
                    if (cm) cachedConnectionManager = cm;
                    if (events && typeof events.on === "function" && cm) {
                        events.on(cm, "localusersignedin", () => {
                            resetSubtitlePermissionCache();
                            refreshSubtitlePermissions(true);
                        });
                        events.on(cm, "localusersignedout", () => {
                            resetSubtitlePermissionCache();
                        });
                        return;
                    }
                } catch (_) {}
            }
            await new Promise((r) => setTimeout(r, 250));
        }
    }

    async function initPermissionWatcher() {
        bindAuthEvents();
        for (let i = 0; i < 60; i++) {
            const client = await getApiClient();
            const uid = client && typeof client.getCurrentUserId === "function" ? client.getCurrentUserId() : "";
            const tok = getAccessToken(client);
            if (client && uid && tok) {
                await refreshSubtitlePermissions(true);
                break;
            }
            await new Promise((r) => setTimeout(r, 150));
        }
    }

    function buildUrl(client, path, query) {
        const cleanPath = String(path || "").replace(/^\/+/, "");
        const params = Object.assign({}, query || {});
        const token = getAccessToken(client);
        if (token && !params.api_key) params.api_key = token;
        Object.keys(params).forEach((k) => {
            if (params[k] === undefined || params[k] === null || params[k] === "") delete params[k];
        });
        if (client && typeof client.getUrl === "function") return client.getUrl(cleanPath, params);
        const qs = new URLSearchParams(params).toString();
        return "/" + cleanPath + (qs ? "?" + qs : "");
    }

    async function apiFetch(path, options) {
        refreshCurrentLang();
        const opts = options || {};
        const client = await getApiClient();
        const token = getAccessToken(client);
        const url = buildUrl(client, path, opts.query);
        const headers = Object.assign(
            {
                Accept: "application/json",
                "X-Lumina-Lang": currentLang
            },
            opts.headers || {}
        );
        if (token) headers["X-Emby-Token"] = token;
        let body = opts.body;
        if (body !== undefined && body !== null && typeof body !== "string") {
            headers["Content-Type"] = "application/json";
            body = JSON.stringify(body);
        }
        const resp = await fetch(url, {
            method: opts.method || "GET",
            headers,
            body
        });
        const text = await resp.text();
        let data = null;
        if (text) {
            try {
                data = JSON.parse(text);
            } catch (_) {
                data = { message: text };
            }
        }
        if (!resp.ok) {
            const msg = (data && (g(data, "errorMessage") || g(data, "message"))) || "HTTP " + resp.status;
            throw new Error(msg);
        }
        return data;
    }

    function posterUrl(client, itemId, tag) {
        if (!itemId || !tag) return placeholderSvg();
        return buildUrl(client, "Items/" + encodeURIComponent(itemId) + "/Images/Primary", {
            maxHeight: 160,
            quality: 90,
            tag
        });
    }

    // ==================== 4. Theme Detection & Emby-Aligned 3-Color Styles ====================
    function isLightTheme() {
        try {
            const candidates = [
                document.querySelector(".backgroundContainer"),
                document.querySelector(".mainAnimatedPages"),
                document.body,
                document.documentElement
            ];
            for (const el of candidates) {
                if (!el) continue;
                const bg = window.getComputedStyle(el).backgroundColor;
                const m = bg && bg.match(/rgba?\(\s*(\d+),\s*(\d+),\s*(\d+)(?:,\s*([\d.]+))?\s*\)/);
                if (!m) continue;
                const alpha = m[4] !== undefined ? parseFloat(m[4]) : 1;
                if (alpha < 0.1) continue;
                const lum = 0.299 * parseInt(m[1], 10) + 0.587 * parseInt(m[2], 10) + 0.114 * parseInt(m[3], 10);
                return lum > 140;
            }
        } catch (_) {}
        return false;
    }

    function applyThemeClass(el) {
        if (!el) return;
        const light = isLightTheme();
        if (el.classList.contains("lumina-light") !== light) {
            el.classList.toggle("lumina-light", light);
        }
    }

    function syncAllThemeClasses() {
        const light = isLightTheme();
        document
            .querySelectorAll(".lumina-root, .lumina-modal-backdrop, .lumina-toast, .lumina-inline-test-res, .lumina-settings-shell")
            .forEach((el) => {
                if (el.classList.contains("lumina-light") !== light) {
                    el.classList.toggle("lumina-light", light);
                }
            });
    }

    function injectStyles() {
        if (document.getElementById("lumina-emby-styles")) return;
        const style = document.createElement("style");
        style.id = "lumina-emby-styles";
        style.textContent = `
:root{
  --lm-font:"Noto Sans SC","Noto Sans TC","PingFang SC","PingFang TC","Microsoft YaHei","Microsoft JhengHei",-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,sans-serif;
  --lm-wide-max:1360px;
  --lm-settings-max:1040px;
}
.lumina-genericui-hidden{display:none!important}

/* ==================== Frame-0 Zero-Flash Pre-Paint Rules (Active Before JS Runs) ==================== */
/* 1. Immediately hide fallback GenericUI forms on Dashboard & Logs so raw form never flashes */
form:has([data-data1="StopIntroDetection"]),
form:has([data-data1="DashboardNextPage"]),
form:has([data-data1="ClearLogs"]),
form:has([data-data1="FilterLogs"]),
form:has([data-data1="LogsNextPage"]){
  display:none!important;
}

/* 2. Immediately suppress outer Emby scroller on any Lumina tab to prevent scrollbar flash */
:where([is="emby-scroller"],.scrollFrameY):has([data-data1="StopIntroDetection"],[data-data1="DashboardNextPage"],[data-data1="ClearLogs"],[data-data1="FilterLogs"],[data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"],[id="lumina-dashboard-root"],[id="lumina-logs-root"]){
  overflow:hidden!important;
  overflow-y:hidden!important;
  overflow-x:hidden!important;
}

/* 3. Immediately unlock Emby's narrow intermediate wrappers inside scrollSlider at 0ms */
:where(.scrollSlider,.scrollSliderY):has([data-data1="StopIntroDetection"],[data-data1="DashboardNextPage"],[data-data1="ClearLogs"],[data-data1="FilterLogs"],[data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"],[id="lumina-dashboard-root"],[id="lumina-logs-root"]){
  max-width:none!important;
  width:100%!important;
  box-sizing:border-box!important;
  padding-bottom:0!important;
  margin-bottom:0!important;
  min-height:0!important;
  height:auto!important;
}
:where(.scrollSlider,.scrollSliderY):has([data-data1="StopIntroDetection"],[data-data1="DashboardNextPage"],[data-data1="ClearLogs"],[data-data1="FilterLogs"],[data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"],[id="lumina-dashboard-root"],[id="lumina-logs-root"]) > :not(.mainSubTitle):not(.editorDescription):not(form):not(.lumina-root):not(.lumina-settings-shell),
:where(.scrollSlider,.scrollSliderY):has([data-data1="StopIntroDetection"],[data-data1="DashboardNextPage"],[data-data1="ClearLogs"],[data-data1="FilterLogs"],[data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"],[id="lumina-dashboard-root"],[id="lumina-logs-root"]) :where(.readOnlyContent,.mainContentParent,.mainContent){
  max-width:none!important;
  width:100%!important;
  min-width:0!important;
  margin-left:0!important;
  margin-right:0!important;
  align-self:stretch!important;
  box-sizing:border-box!important;
}

/* 4. Immediately frame Dashboard & Logs at centered ergonomic width (1360px) from Frame 0 */
:where(.tabContent,.view,.page):has([data-data1="StopIntroDetection"],[data-data1="DashboardNextPage"],[data-data1="ClearLogs"],[data-data1="FilterLogs"],[id="lumina-dashboard-root"],[id="lumina-logs-root"]) :where(.mainSubTitle,.editorDescription){
  max-width:var(--lm-wide-max)!important;
  width:100%!important;
  margin-left:auto!important;
  margin-right:auto!important;
  box-sizing:border-box!important;
}

/* 5. Immediately frame Settings tabs at centered ergonomic width (1040px) from Frame 0 */
:where(.tabContent,.view,.page):has([data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"]) :where(.mainSubTitle,.editorDescription,form){
  max-width:var(--lm-settings-max)!important;
  width:100%!important;
  margin-left:auto!important;
  margin-right:auto!important;
  box-sizing:border-box!important;
}

/* Fluid Host Unlocking & Strict Scroll Containment (Scoped only to active Lumina tabs) */
.lumina-page-host{max-width:none!important;padding-bottom:0!important;box-sizing:border-box!important}
.lumina-fluid-ancestor{max-width:none!important;width:100%!important;min-width:0!important;flex-basis:auto!important;align-self:stretch!important;box-sizing:border-box!important}
.lumina-fluid-nomargin{margin-left:0!important;margin-right:0!important}
.lumina-scroll-locked{overflow:hidden!important;overflow-y:hidden!important;overflow-x:hidden!important;overscroll-behavior:none!important}
.lumina-slider-reset{padding-bottom:0!important;margin-bottom:0!important;min-height:0!important;height:auto!important}
.lumina-slider-pad-x{padding-left:clamp(14px,2.2vw,32px)!important;padding-right:clamp(14px,2.2vw,32px)!important}
.lumina-slider-pad-r{padding-right:clamp(14px,2.2vw,32px)!important}
.lumina-active-tab .mainSubTitle{margin-top:2px!important;margin-bottom:4px!important;width:100%!important;margin-left:auto!important;margin-right:auto!important;font-family:var(--lm-font)!important;box-sizing:border-box!important}
.lumina-active-tab .editorDescription{margin-top:0!important;margin-bottom:8px!important;width:100%!important;margin-left:auto!important;margin-right:auto!important;font-family:var(--lm-font)!important;box-sizing:border-box!important}
.lumina-active-tab.lumina-mode-wide .mainSubTitle,
.lumina-active-tab.lumina-mode-wide .editorDescription{max-width:var(--lm-wide-max)!important}
.lumina-active-tab.lumina-mode-settings .mainSubTitle,
.lumina-active-tab.lumina-mode-settings .editorDescription{max-width:var(--lm-settings-max)!important}

/* Strict 3-Color Palette: 1) Neutral Dark/Light Base  2) Emby Green Accent  3) Soft Coral Red */
.lumina-root,.lumina-modal-backdrop,.lumina-toast,.lumina-inline-test-res,.lumina-settings-shell{
  --lm-accent:var(--theme-primary-color,#52b54b);
  --lm-accent-text:#7ad374;
  --lm-accent-soft:rgba(82,181,75,.14);
  --lm-accent-border:rgba(82,181,75,.38);
  --lm-danger:#e06c65;
  --lm-danger-soft:rgba(224,108,101,.14);
  --lm-danger-border:rgba(224,108,101,.38);
  --lm-text:#eceff1;
  --lm-muted:#9aa3ae;
  --lm-surface:rgba(255,255,255,.04);
  --lm-card:#1e2126;
  --lm-card-hover:#262a30;
  --lm-modal-bg:#181b20;
  --lm-sticky-bg:rgba(24,27,32,.95);
  --lm-input-bg:#14171b;
  --lm-opt-bg:#1e2126;
  --lm-border:rgba(255,255,255,.10);
  --lm-btn-bg:rgba(255,255,255,.07);
  --lm-btn-hover:rgba(255,255,255,.13);
  --lm-bar-bg:rgba(255,255,255,.12);
  --lm-th-bg:rgba(255,255,255,.04);
  --lm-th-solid:#1b1e23;
  --lm-poster-bg:#23272e;
  --lm-scroll-thumb:rgba(255,255,255,.22);
  --lm-scroll-thumb-hover:rgba(255,255,255,.38);
  font-family:var(--lm-font);
  font-variant-numeric:tabular-nums;
}
.lumina-root.lumina-light,.lumina-modal-backdrop.lumina-light,.lumina-toast.lumina-light,.lumina-inline-test-res.lumina-light,.lumina-settings-shell.lumina-light{
  --lm-accent:var(--theme-primary-color,#52b54b);
  --lm-accent-text:#2e7d32;
  --lm-accent-soft:rgba(46,125,50,.10);
  --lm-accent-border:rgba(46,125,50,.32);
  --lm-danger:#c6453e;
  --lm-danger-soft:rgba(198,69,62,.10);
  --lm-danger-border:rgba(198,69,62,.32);
  --lm-text:#1f2328;
  --lm-muted:#5f6770;
  --lm-surface:#f5f7f9;
  --lm-card:#ffffff;
  --lm-card-hover:#eef1f4;
  --lm-modal-bg:#ffffff;
  --lm-sticky-bg:rgba(255,255,255,.95);
  --lm-input-bg:#ffffff;
  --lm-opt-bg:#ffffff;
  --lm-border:rgba(0,0,0,.10);
  --lm-btn-bg:#ffffff;
  --lm-btn-hover:#eceff2;
  --lm-bar-bg:rgba(0,0,0,.10);
  --lm-th-bg:#f5f7f9;
  --lm-th-solid:#f1f4f7;
  --lm-poster-bg:#e6eaef;
  --lm-scroll-thumb:rgba(0,0,0,.20);
  --lm-scroll-thumb-hover:rgba(0,0,0,.36);
}

/* Sleek Thin Scrollbars Strictly Contained Inside Plugin Surfaces */
.lumina-shell-body,.lumina-table-wrap,.lumina-settings-shell,.lumina-multiselect-grid,.lumina-modal-body,.lumina-root.lumina-shell[data-lm-h="short"]{
  scrollbar-width:thin;
  scrollbar-color:var(--lm-scroll-thumb) transparent;
}
.lumina-shell-body::-webkit-scrollbar,.lumina-table-wrap::-webkit-scrollbar,.lumina-settings-shell::-webkit-scrollbar,.lumina-multiselect-grid::-webkit-scrollbar,.lumina-modal-body::-webkit-scrollbar,.lumina-root.lumina-shell[data-lm-h="short"]::-webkit-scrollbar{width:7px;height:7px}
.lumina-shell-body::-webkit-scrollbar-track,.lumina-table-wrap::-webkit-scrollbar-track,.lumina-settings-shell::-webkit-scrollbar-track,.lumina-multiselect-grid::-webkit-scrollbar-track,.lumina-modal-body::-webkit-scrollbar-track,.lumina-root.lumina-shell[data-lm-h="short"]::-webkit-scrollbar-track{background:transparent}
.lumina-shell-body::-webkit-scrollbar-thumb,.lumina-table-wrap::-webkit-scrollbar-thumb,.lumina-settings-shell::-webkit-scrollbar-thumb,.lumina-multiselect-grid::-webkit-scrollbar-thumb,.lumina-modal-body::-webkit-scrollbar-thumb,.lumina-root.lumina-shell[data-lm-h="short"]::-webkit-scrollbar-thumb{background:var(--lm-scroll-thumb);border-radius:999px}
.lumina-shell-body::-webkit-scrollbar-thumb:hover,.lumina-table-wrap::-webkit-scrollbar-thumb:hover,.lumina-settings-shell::-webkit-scrollbar-thumb:hover,.lumina-multiselect-grid::-webkit-scrollbar-thumb:hover,.lumina-modal-body::-webkit-scrollbar-thumb:hover,.lumina-root.lumina-shell[data-lm-h="short"]::-webkit-scrollbar-thumb:hover{background:var(--lm-scroll-thumb-hover)}

/* Viewport-Bounded Plugin Shell (Ergonomic Centered Width + Exact Height + Internal Scroll Only) */
.lumina-root{color:var(--lm-text);font-size:13px;line-height:1.5;margin:calc(4px + var(--lm-top-offset,0px)) auto 0;padding:0;width:100%;max-width:var(--lm-wide-max);min-width:0;box-sizing:border-box}
.lumina-root.lumina-shell{
  height:var(--lm-shell-height,auto);
  max-height:var(--lm-shell-height,none);
  display:flex;
  flex-direction:column;
  overflow:hidden;
}
.lumina-shell-head{flex:0 0 auto;min-width:0}
.lumina-dash-shell:not([data-lm-h="short"]) .lumina-shell-head{padding-right:11px}
.lumina-shell-body{
  flex:1 1 auto;
  min-height:0;
  min-width:0;
  overflow-y:auto;
  overflow-x:hidden;
  overscroll-behavior:contain;
  scrollbar-gutter:stable;
  padding-right:4px;
  padding-bottom:8px;
}
.lumina-shell-foot{flex:0 0 auto;min-width:0}

/* Short Viewport Height Adaptation: Scroll Whole Shell Inside Plugin Bounds So Chrome Never Cramps Content */
.lumina-root.lumina-shell[data-lm-h="short"]{
  overflow-y:auto;
  overflow-x:hidden;
  overscroll-behavior:contain;
  scrollbar-gutter:stable;
  padding-right:4px;
}
.lumina-root.lumina-shell[data-lm-h="short"] .lumina-shell-body{
  overflow:visible;
  flex:0 0 auto;
  padding-right:0;
}
.lumina-root.lumina-shell[data-lm-h="short"] .lumina-table-wrap{
  overflow-y:visible;
  flex:0 0 auto;
}

.lumina-root *,.lumina-modal *{box-sizing:border-box;font-family:var(--lm-font)}
.lumina-ico{width:15px;height:15px;flex-shrink:0;display:inline-block;vertical-align:middle}

/* Inline API test result (Settings pages) */
.lumina-inline-test-wrap{display:flex!important;align-items:center;gap:10px;flex-wrap:wrap;vertical-align:middle;width:100%}
.lumina-inline-test-res{display:inline-flex;align-items:center;gap:6px;padding:6px 12px;border-radius:4px;font-size:12.5px;font-weight:500;line-height:1.4;flex:1 1 240px;max-width:none;min-width:0;word-break:break-word;border:1px solid var(--lm-border);background:var(--lm-surface);color:var(--lm-muted)}
.lumina-inline-test-res.lumina-tr-ok{background:var(--lm-accent-soft);border-color:var(--lm-accent-border);color:var(--lm-accent-text)}
.lumina-inline-test-res.lumina-tr-err{background:var(--lm-danger-soft);border-color:var(--lm-danger-border);color:var(--lm-danger)}

/* Toast */
.lumina-toast{position:fixed;right:20px;bottom:20px;z-index:100050;background:var(--lm-modal-bg);color:var(--lm-text);border:1px solid var(--lm-accent-border);border-left:3px solid var(--lm-accent);border-radius:6px;padding:10px 14px;font-size:13px;font-weight:500;box-shadow:0 8px 24px rgba(0,0,0,.28);max-width:min(380px,calc(100vw - 32px))}
.lumina-toast.lumina-err{border-color:var(--lm-danger-border);border-left-color:var(--lm-danger);color:var(--lm-danger)}

/* Summary Grid (Fluid Full-Width 3-Col -> Symmetric 2+1 -> 1-Col) */
.lumina-top-grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px;margin-bottom:10px;width:100%}
.lumina-stat-card{background:var(--lm-card);border:1px solid var(--lm-border);border-radius:6px;padding:10px 14px;min-width:0}
.lumina-stat-head{display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:4px;font-weight:600;font-size:13.5px;color:var(--lm-text)}
.lumina-stat-text{color:var(--lm-muted);font-size:12px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}

/* Adaptive Command Bar & Buttons (Emby-Aligned) */
.lumina-cmd-bar{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:8px 12px;margin-bottom:10px;width:100%}
.lumina-cmd-primary{display:flex;flex-wrap:wrap;align-items:center;gap:8px;min-width:0}
.lumina-cmd-util{display:flex;flex-wrap:wrap;align-items:center;gap:8px;margin-left:auto;min-width:0}
.lumina-dash-lib-select{min-width:128px;max-width:220px}
.lumina-dash-search{width:clamp(160px,18vw,280px);min-width:140px}

.lumina-btn{display:inline-flex;align-items:center;justify-content:center;gap:6px;min-height:34px;padding:6px 12px;border-radius:4px;border:1px solid var(--lm-border);background:var(--lm-btn-bg);color:var(--lm-text);font-size:12.5px;font-weight:500;cursor:pointer;transition:background .15s,border-color .15s,opacity .15s,filter .15s;white-space:nowrap;flex-shrink:0}
.lumina-btn:hover:not(:disabled){background:var(--lm-btn-hover);border-color:var(--lm-accent-border)}
.lumina-btn:focus-visible{outline:2px solid var(--lm-accent);outline-offset:1px}
.lumina-btn:disabled{opacity:.45;cursor:not-allowed}
.lumina-btn-primary{background:var(--lm-accent);border-color:var(--lm-accent);color:#fff}
.lumina-btn-primary:hover:not(:disabled){filter:brightness(1.06);background:var(--lm-accent);border-color:var(--lm-accent);color:#fff}
.lumina-btn-danger{background:var(--lm-danger-soft);border-color:var(--lm-danger-border);color:var(--lm-danger)}
.lumina-btn-danger:hover:not(:disabled){background:var(--lm-danger-soft);border-color:var(--lm-danger);color:var(--lm-danger)}
.lumina-btn-sm{min-height:29px;padding:4px 10px;font-size:12px}
.lumina-btn-icon{min-height:30px;width:30px;padding:0}
.lumina-toggle-on{background:var(--lm-accent-soft);border-color:var(--lm-accent-border);color:var(--lm-accent-text)}

/* Badges (Strict 3-color: accent / danger / muted) */
.lumina-badge{display:inline-flex;align-items:center;gap:4px;padding:2px 8px;border-radius:4px;font-size:11.5px;font-weight:500;white-space:nowrap;border:1px solid var(--lm-border);background:var(--lm-surface);color:var(--lm-muted)}
.lumina-b-accent{background:var(--lm-accent-soft);color:var(--lm-accent-text);border-color:var(--lm-accent-border)}
.lumina-b-danger{background:var(--lm-danger-soft);color:var(--lm-danger);border-color:var(--lm-danger-border)}

/* Active Tasks Panel */
.lumina-active-panel{background:var(--lm-card);border:1px solid var(--lm-border);border-radius:6px;padding:9px 14px;margin-bottom:12px;width:100%}
.lumina-active-head{display:flex;align-items:center;gap:8px;font-weight:600;font-size:13px;color:var(--lm-text)}
.lumina-active-idle{display:flex;align-items:center;gap:8px;color:var(--lm-muted);font-size:12.5px}
.lumina-dot{width:8px;height:8px;border-radius:50%;background:var(--lm-muted);opacity:.55;flex-shrink:0}
.lumina-dot-live{background:var(--lm-accent);opacity:1;box-shadow:0 0 0 0 rgba(82,181,75,.6);animation:luminaPulse 1.6s infinite}
.lumina-dot-danger{background:var(--lm-danger);opacity:1;box-shadow:0 0 0 0 rgba(224,108,101,.6);animation:luminaPulseDanger 1.6s infinite}
@keyframes luminaPulse{0%{box-shadow:0 0 0 0 rgba(82,181,75,.55)}70%{box-shadow:0 0 0 6px rgba(82,181,75,0)}100%{box-shadow:0 0 0 0 rgba(82,181,75,0)}}
@keyframes luminaPulseDanger{0%{box-shadow:0 0 0 0 rgba(224,108,101,.55)}70%{box-shadow:0 0 0 6px rgba(224,108,101,0)}100%{box-shadow:0 0 0 0 rgba(224,108,101,0)}}
.lumina-active-list{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(100%,310px),1fr));gap:10px;margin-top:10px;width:100%}
.lumina-active-item{display:flex;gap:10px;align-items:flex-start;background:var(--lm-surface);border:1px solid var(--lm-border);border-radius:6px;padding:9px 11px;min-width:0}
.lumina-mini-poster{width:38px;height:56px;border-radius:4px;object-fit:cover;flex-shrink:0;background:var(--lm-poster-bg)}
.lumina-active-info{flex:1;min-width:0}
.lumina-active-row{display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:2px}
.lumina-active-title-wrap{display:flex;align-items:center;gap:6px;min-width:0;flex:1}
.lumina-active-pct{font-size:12px;font-weight:600;color:var(--lm-accent-text);flex-shrink:0}
.lumina-active-sub{font-size:12px;color:var(--lm-muted)}
.lumina-active-stage{font-size:12px;color:var(--lm-text);margin-top:3px;line-height:1.4;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden;word-break:break-word}
.lumina-active-foot{display:flex;justify-content:space-between;align-items:center;gap:8px;font-size:11.5px;color:var(--lm-muted)}
.lumina-active-detail{min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.lumina-ellipsis{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}

/* Progress Bar */
.lumina-bar{height:4px;border-radius:999px;background:var(--lm-bar-bg);overflow:hidden;margin:6px 0}
.lumina-bar-fill{height:100%;border-radius:999px;background:var(--lm-accent);transition:width .3s ease}
.lumina-sub-settings-live{grid-column:1 / -1!important;width:100%!important;margin-top:8px!important}
.lumina-active-summary{font-size:12px;color:var(--lm-muted);margin-top:5px}

/* Library Shelf & Fluid Series Cards */
.lumina-shelf{background:var(--lm-card);border:1px solid var(--lm-border);border-radius:6px;padding:12px 14px;margin-bottom:12px;width:100%}
.lumina-shelf:last-child{margin-bottom:0}
.lumina-shelf-head{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:8px 12px;margin-bottom:12px;padding-bottom:10px;border-bottom:1px solid var(--lm-border)}
.lumina-shelf-title{font-size:14.5px;font-weight:600;display:flex;align-items:center;gap:8px;flex-wrap:wrap;color:var(--lm-text);flex:1 1 260px;min-width:0}
.lumina-shelf-stats{font-size:12px;font-weight:400;color:var(--lm-muted)}
.lumina-pager{display:flex;align-items:center;gap:6px;flex-wrap:wrap;font-size:12px;color:var(--lm-muted);flex-shrink:0}
.lumina-pager-label{padding:0 4px;white-space:nowrap}
.lumina-select,.lumina-input{min-height:34px;background:var(--lm-input-bg);color:var(--lm-text);border:1px solid var(--lm-border);border-radius:4px;padding:5px 10px;font-size:12.5px;outline:none;max-width:100%}
.lumina-select-sm{min-height:29px;padding:3px 8px;font-size:12px}
.lumina-select:focus,.lumina-input:focus{border-color:var(--lm-accent)}
.lumina-select option{background:var(--lm-opt-bg);color:var(--lm-text)}
.lumina-cards{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(100%,300px),1fr));gap:10px;width:100%}
.lumina-card{display:flex;gap:12px;background:var(--lm-surface);border:1px solid var(--lm-border);border-radius:6px;padding:10px;min-width:0;transition:border-color .15s,background .15s}
.lumina-card:hover{background:var(--lm-card-hover);border-color:var(--lm-accent-border)}
.lumina-card.lumina-card-active{border-color:var(--lm-accent)}
.lumina-poster{width:54px;height:80px;border-radius:4px;object-fit:cover;flex-shrink:0;background:var(--lm-poster-bg)}
.lumina-card-body{flex:1;min-width:0;display:flex;flex-direction:column;justify-content:space-between;gap:4px}
.lumina-card-title{font-weight:600;font-size:13.5px;color:var(--lm-text)}
.lumina-card-meta{font-size:12px;color:var(--lm-muted)}
.lumina-card-foot{display:flex;align-items:center;gap:6px;margin-top:6px;width:100%}
.lumina-card-foot .lumina-btn-toggle{flex:1 1 auto;min-width:0;overflow:hidden;text-overflow:ellipsis}
.lumina-card-foot .lumina-btn-detail{flex:0 0 auto}

/* Logs Workspace (Fixed Top Filter Bar + Bounded Sticky-Header Table + Fixed Bottom Pager) */
.lumina-logs-bar{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:8px 12px;margin-bottom:10px;width:100%}
.lumina-logs-filters{display:flex;flex-wrap:wrap;align-items:center;gap:8px;flex:1 1 500px;min-width:0}
.lumina-logs-actions{display:flex;align-items:center;gap:8px;flex-shrink:0}
.lumina-logs-search{flex:1 1 180px;min-width:140px;max-width:none}
.lumina-table-wrap{flex:1 1 auto;min-height:0;overflow:auto;overscroll-behavior:contain;scrollbar-gutter:stable;border:1px solid var(--lm-border);border-radius:6px;background:var(--lm-card);width:100%}
.lumina-table{width:100%;border-collapse:collapse;font-size:12.5px;color:var(--lm-text)}
.lumina-table th,.lumina-table td{padding:9px 12px;text-align:left;border-bottom:1px solid var(--lm-border);vertical-align:top}
.lumina-table th{position:sticky;top:0;z-index:2;font-size:12px;color:var(--lm-muted);background:var(--lm-th-solid);white-space:nowrap;font-weight:600;box-shadow:inset 0 -1px 0 var(--lm-border)}
.lumina-table tr:last-child td{border-bottom:none}
.lumina-table tr:hover td{background:var(--lm-card-hover)}
.lumina-td-muted{white-space:nowrap;color:var(--lm-muted);width:1%}
.lumina-td-nowrap{white-space:nowrap;width:1%}
.lumina-td-dur{white-space:nowrap;color:var(--lm-muted);text-align:right;width:1%}
.lumina-td-target{min-width:140px;width:22%;word-break:break-word;font-weight:600}
.lumina-td-content{width:auto;min-width:220px;word-break:break-word}
.lumina-logs-footer{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:8px 12px;padding-top:10px;width:100%}
.lumina-logs-summary{font-size:12px;color:var(--lm-muted)}
.lumina-empty{padding:28px 16px;text-align:center;color:var(--lm-muted);font-size:13px}
.lumina-empty-actions{margin-top:10px;display:flex;justify-content:center}

/* Modals (Viewport-Responsive & Bounded Internal Scroll) */
.lumina-modal-backdrop{position:fixed;inset:0;z-index:100020;background:rgba(0,0,0,.55);backdrop-filter:blur(3px);display:flex;align-items:center;justify-content:center;padding:16px}
.lumina-modal{background:var(--lm-modal-bg);color:var(--lm-text);border:1px solid var(--lm-border);border-radius:8px;width:min(94vw,680px);max-width:100%;max-height:min(88dvh,88vh);display:flex;flex-direction:column;box-shadow:0 16px 40px rgba(0,0,0,.35);overflow:hidden;font-size:13px;line-height:1.5}
.lumina-modal-lg{width:min(94vw,920px)}
.lumina-modal-head{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:14px 16px;border-bottom:1px solid var(--lm-border);flex-shrink:0}
.lumina-modal-head-main{flex:1;min-width:0}
.lumina-modal-head-actions{display:flex;gap:8px;align-items:center;flex-wrap:wrap;flex-shrink:0}
.lumina-modal-title{font-size:15.5px;font-weight:600;color:var(--lm-text);margin:0}
.lumina-modal-sub{font-size:12px;color:var(--lm-muted);margin-top:2px}
.lumina-modal-body{padding:14px 16px;overflow-y:auto;overflow-x:hidden;overscroll-behavior:contain;scrollbar-gutter:stable;flex:1 1 auto;min-height:0}
.lumina-modal-foot{display:flex;align-items:center;justify-content:flex-end;gap:8px;padding:12px 16px;border-top:1px solid var(--lm-border);flex-shrink:0}
.lumina-label{font-size:12px;color:var(--lm-muted);margin-bottom:6px;display:block}
.lumina-field-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px;margin:12px 0}
.lumina-field label{display:block;font-size:12px;color:var(--lm-muted);margin-bottom:4px}
.lumina-field select{width:100%}
.lumina-checks{display:flex;flex-wrap:wrap;gap:16px;margin:10px 0 12px}
.lumina-check{display:inline-flex;align-items:center;gap:6px;font-size:12.5px;color:var(--lm-text);cursor:pointer}
.lumina-track-list{display:flex;flex-direction:column;gap:6px;margin-bottom:12px}
.lumina-track-opt{display:flex;flex-wrap:wrap;align-items:center;gap:6px 8px;padding:8px 10px;border-radius:5px;border:1px solid var(--lm-border);background:var(--lm-surface);color:var(--lm-text);cursor:pointer;transition:background .15s,border-color .15s}
.lumina-track-opt:hover{background:var(--lm-card-hover)}
.lumina-track-opt.lumina-selected{border-color:var(--lm-accent);background:var(--lm-accent-soft)}
.lumina-track-name{flex:1 1 180px;min-width:0}
.lumina-track-size{font-size:11.5px;color:var(--lm-muted);flex-shrink:0}
.lumina-progress-box{margin-top:10px;padding:10px 12px;border-radius:6px;background:var(--lm-surface);border:1px solid var(--lm-border)}
.lumina-progress-head{display:flex;justify-content:space-between;align-items:center;font-size:12px;color:var(--lm-text);margin-bottom:4px}
.lumina-steps{display:flex;flex-wrap:wrap;gap:6px;margin-top:8px}
.lumina-step{padding:2px 8px;border-radius:4px;font-size:11.5px;background:var(--lm-btn-bg);color:var(--lm-muted);border:1px solid var(--lm-border)}
.lumina-step.lumina-step-on{background:var(--lm-accent-soft);color:var(--lm-accent-text);border-color:var(--lm-accent-border);font-weight:500}
.lumina-banner{padding:10px 12px;border-radius:6px;font-size:12.5px;margin-top:10px;border:1px solid var(--lm-border)}
.lumina-banner-ok{background:var(--lm-accent-soft);border-color:var(--lm-accent-border);color:var(--lm-accent-text)}
.lumina-banner-err{background:var(--lm-danger-soft);border-color:var(--lm-danger-border);color:var(--lm-danger)}
.lumina-ep-list{display:flex;flex-direction:column;gap:6px}
.lumina-ep-row{display:flex;align-items:center;justify-content:space-between;gap:10px;padding:9px 11px;border-radius:6px;background:var(--lm-surface);border:1px solid var(--lm-border)}
.lumina-ep-title{font-weight:600;font-size:13px;color:var(--lm-text)}
.lumina-ep-meta{font-size:12px;color:var(--lm-muted);margin-top:2px}

/* GenericUI Settings Pages (Centered Ergonomic 1-2 Col Grid + Bounded Internal Scroll + Sticky Save Bar) */
.lumina-settings-shell{
  width:100%!important;
  max-width:var(--lm-settings-max)!important;
  min-width:0!important;
  box-sizing:border-box!important;
  height:var(--lm-shell-height,auto)!important;
  max-height:var(--lm-shell-height,none)!important;
  overflow-y:auto!important;
  overflow-x:hidden!important;
  overscroll-behavior:contain;
  scrollbar-gutter:stable;
  padding:4px 8px 0 2px!important;
  margin:var(--lm-top-offset,0px) auto 0!important;
  font-family:var(--lm-font)!important;
}
.lumina-settings-shell *{font-family:var(--lm-font);box-sizing:border-box}
.lumina-settings-shell .readOnlyContent,
.lumina-settings-shell .genericEditContainer,
.lumina-settings-shell .genericEditForm,
.lumina-settings-shell .inputContainer,
.lumina-settings-shell .selectContainer,
.lumina-settings-shell .checkboxContainer,
.lumina-settings-shell .textareaContainer,
.lumina-settings-shell .paperList,
.lumina-settings-shell .listItem,
.lumina-settings-shell .emby-input,
.lumina-settings-shell .emby-select,
.lumina-settings-shell .emby-textarea,
.lumina-settings-shell .fieldDescription,
.lumina-settings-shell .editorDescription,
.lumina-settings-shell .fldContainer,
.lumina-settings-shell .editorField,
.lumina-settings-shell .fieldContainer{
  max-width:none!important;
  min-width:0!important;
}
.lumina-settings-shell input:not([type="checkbox"]):not([type="radio"]),
.lumina-settings-shell select,
.lumina-settings-shell textarea{
  width:100%!important;
  max-width:none!important;
}
.lumina-settings-grid{
  display:grid!important;
  grid-template-columns:minmax(0,1fr)!important;
  gap:10px 24px!important;
  align-items:start!important;
  width:100%!important;
}
.lumina-settings-grid:not(.lumina-settings-shell){
  max-width:none!important;
}
.lumina-settings-shell[data-lm-w="md"].lumina-settings-grid,
.lumina-settings-shell[data-lm-w="lg"].lumina-settings-grid,
.lumina-settings-shell[data-lm-w="xl"].lumina-settings-grid,
.lumina-settings-shell[data-lm-w="md"] .lumina-settings-grid,
.lumina-settings-shell[data-lm-w="lg"] .lumina-settings-grid,
.lumina-settings-shell[data-lm-w="xl"] .lumina-settings-grid{
  grid-template-columns:repeat(2,minmax(0,1fr))!important;
}
@media (min-width:1040px){
  .lumina-settings-shell:not([data-lm-w]).lumina-settings-grid,
  .lumina-settings-shell:not([data-lm-w]) .lumina-settings-grid{
    grid-template-columns:repeat(2,minmax(0,1fr))!important;
  }
}
.lumina-settings-grid > *{min-width:0!important;margin-top:0!important;margin-bottom:0!important}
.lumina-settings-grid > .lumina-span-full{grid-column:1 / -1!important;width:100%!important}
.lumina-settings-grid > .lumina-section-head{
  grid-column:1 / -1!important;
  width:100%!important;
  margin-top:10px!important;
  padding-top:12px!important;
  border-top:1px solid var(--lm-border)!important;
}
.lumina-settings-grid > .lumina-section-head.lumina-first-section{
  margin-top:2px!important;
  padding-top:2px!important;
  border-top:none!important;
}
.lumina-settings-grid > .lumina-spacer-compact{
  grid-column:1 / -1!important;
  height:0!important;
  min-height:0!important;
  margin:0!important;
  padding:0!important;
  overflow:hidden!important;
}
.lumina-multiselect-grid{
  display:grid!important;
  grid-template-columns:repeat(auto-fill,minmax(min(100%,220px),1fr))!important;
  gap:6px 14px!important;
  max-height:240px!important;
  overflow-y:auto!important;
  overflow-x:hidden!important;
  overscroll-behavior:contain;
  padding:10px 12px!important;
  border:1px solid var(--lm-border)!important;
  border-radius:6px!important;
  background:var(--lm-surface)!important;
  width:100%!important;
}
.lumina-settings-action-row{
  display:flex!important;
  flex-wrap:wrap!important;
  align-items:center!important;
  gap:10px!important;
  width:100%!important;
}
.lumina-settings-action-row button{
  width:auto!important;
  min-width:136px;
  margin:0!important;
}
.lumina-settings-sticky-save{
  grid-column:1 / -1!important;
  position:sticky!important;
  bottom:0!important;
  z-index:12!important;
  display:flex!important;
  flex-wrap:wrap!important;
  align-items:center!important;
  justify-content:flex-end!important;
  gap:10px!important;
  width:100%!important;
  padding:10px 14px!important;
  margin:14px 0 0!important;
  background:var(--lm-sticky-bg)!important;
  backdrop-filter:blur(8px);
  border-top:1px solid var(--lm-border)!important;
  border-radius:0 0 6px 6px!important;
}
.lumina-settings-sticky-save button{
  width:auto!important;
  min-width:140px!important;
  min-height:38px!important;
  margin:0!important;
}
.lumina-settings-shell[data-lm-h="short"] .lumina-settings-sticky-save{
  position:static!important;
}

/* ==================== Container-Width Adaptive Tiers (Actual Plugin Width, Sidebar-Aware!) ==================== */
/* Medium (780px - 1179px) */
.lumina-root[data-lm-w="md"] .lumina-cards{grid-template-columns:repeat(auto-fill,minmax(min(100%,275px),1fr))}
.lumina-root[data-lm-w="md"] .lumina-dash-search{width:clamp(150px,16vw,220px)}

/* Small Tablet / Narrow Window (560px - 779px) */
.lumina-root[data-lm-w="sm"] .lumina-top-grid{grid-template-columns:repeat(2,minmax(0,1fr));gap:8px}
.lumina-root[data-lm-w="sm"] .lumina-stat-card:nth-child(3){grid-column:1 / -1}
.lumina-root[data-lm-w="sm"] .lumina-cmd-primary{flex:1 1 100%}
.lumina-root[data-lm-w="sm"] .lumina-cmd-primary .lumina-btn{flex:1 1 0;min-height:36px}
.lumina-root[data-lm-w="sm"] .lumina-cmd-util{margin-left:0;flex:1 1 100%}
.lumina-root[data-lm-w="sm"] .lumina-dash-lib-select{flex:0 1 180px}
.lumina-root[data-lm-w="sm"] .lumina-dash-search{flex:1 1 180px;width:auto}
.lumina-root[data-lm-w="sm"] .lumina-cards{grid-template-columns:repeat(auto-fill,minmax(min(100%,260px),1fr))}
.lumina-root[data-lm-w="sm"] .lumina-card-foot .lumina-btn{flex:1 1 0;min-height:34px}
.lumina-root[data-lm-w="sm"] .lumina-logs-filters{flex:1 1 100%}
.lumina-root[data-lm-w="sm"] .lumina-logs-actions{width:100%;justify-content:flex-end}

/* Mobile / Extra-Small (< 560px) */
.lumina-root[data-lm-w="xs"] .lumina-top-grid{grid-template-columns:1fr;gap:8px}
.lumina-root[data-lm-w="xs"] .lumina-stat-card{padding:9px 12px}
.lumina-root[data-lm-w="xs"] .lumina-cmd-bar{flex-direction:column;align-items:stretch;gap:8px}
.lumina-root[data-lm-w="xs"] .lumina-cmd-primary{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px;width:100%}
.lumina-root[data-lm-w="xs"] .lumina-cmd-primary .lumina-btn{min-height:40px;width:100%}
.lumina-root[data-lm-w="xs"] .lumina-cmd-primary .lumina-btn-hero{grid-column:1 / -1}
.lumina-root[data-lm-w="xs"] .lumina-cmd-util{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:8px;margin-left:0;width:100%}
.lumina-root[data-lm-w="xs"] .lumina-dash-lib-select{grid-column:1 / -1;max-width:none;width:100%;min-height:38px}
.lumina-root[data-lm-w="xs"] .lumina-dash-search{width:100%;min-width:0;min-height:38px}
.lumina-root[data-lm-w="xs"] .lumina-cmd-util .lumina-btn{min-height:38px}
.lumina-root[data-lm-w="xs"] .lumina-shelf{padding:10px}
.lumina-root[data-lm-w="xs"] .lumina-shelf-head{flex-direction:column;align-items:stretch;gap:8px}
.lumina-root[data-lm-w="xs"] .lumina-pager{justify-content:space-between;width:100%}
.lumina-root[data-lm-w="xs"] .lumina-pager .lumina-btn,.lumina-root[data-lm-w="xs"] .lumina-pager .lumina-select{min-height:36px}
.lumina-root[data-lm-w="xs"] .lumina-cards,.lumina-root[data-lm-w="xs"] .lumina-active-list{grid-template-columns:1fr;gap:8px}
.lumina-root[data-lm-w="xs"] .lumina-poster{width:48px;height:72px}
.lumina-root[data-lm-w="xs"] .lumina-card-foot .lumina-btn{flex:1 1 0;min-height:36px}

.lumina-root[data-lm-w="xs"] .lumina-logs-bar{flex-direction:column;align-items:stretch;gap:8px}
.lumina-root[data-lm-w="xs"] .lumina-logs-filters{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px;flex:none;width:100%}
.lumina-root[data-lm-w="xs"] .lumina-logs-search{grid-column:1 / -1;width:100%;min-height:38px}
.lumina-root[data-lm-w="xs"] .lumina-logs-filters .lumina-select{width:100%;min-height:38px}
.lumina-root[data-lm-w="xs"] .lumina-logs-filters .lumina-btn{grid-column:1 / -1;width:100%;min-height:40px}
.lumina-root[data-lm-w="xs"] .lumina-logs-actions{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px;width:100%}
.lumina-root[data-lm-w="xs"] .lumina-logs-actions .lumina-btn{width:100%;min-height:38px}
.lumina-root[data-lm-w="xs"] .lumina-table-wrap{border:none;background:transparent}
.lumina-root[data-lm-w="xs"] .lumina-table,.lumina-root[data-lm-w="xs"] .lumina-table tbody,.lumina-root[data-lm-w="xs"] .lumina-table tr,.lumina-root[data-lm-w="xs"] .lumina-table td{display:block;width:100%}
.lumina-root[data-lm-w="xs"] .lumina-table thead{display:none}
.lumina-root[data-lm-w="xs"] .lumina-table tr{background:var(--lm-card);border:1px solid var(--lm-border);border-radius:6px;padding:10px 12px;margin-bottom:8px}
.lumina-root[data-lm-w="xs"] .lumina-table td{padding:3px 0;border:none;width:100%!important;min-width:0!important;max-width:none!important;white-space:normal!important;text-align:left!important;display:flex;justify-content:space-between;align-items:flex-start;gap:10px}
.lumina-root[data-lm-w="xs"] .lumina-table td::before{content:attr(data-label);color:var(--lm-muted);font-size:11.5px;flex-shrink:0}
.lumina-root[data-lm-w="xs"] .lumina-logs-footer{flex-direction:column;align-items:stretch;gap:8px}
.lumina-root[data-lm-w="xs"] .lumina-logs-footer .lumina-pager{justify-content:space-between;width:100%}

.lumina-settings-shell[data-lm-w="xs"] .lumina-settings-action-row{flex-direction:column;align-items:stretch}
.lumina-settings-shell[data-lm-w="xs"] .lumina-settings-action-row button,
.lumina-settings-shell[data-lm-w="xs"] .lumina-settings-sticky-save button{width:100%!important;min-height:42px!important}
.lumina-settings-shell[data-lm-w="xs"] .lumina-inline-test-wrap{flex-direction:column;align-items:stretch}
.lumina-settings-shell[data-lm-w="xs"] .lumina-inline-test-res{width:100%;flex:none}
.lumina-settings-shell[data-lm-w="xs"] .lumina-multiselect-grid{grid-template-columns:1fr!important}

/* Viewport-Level Modal & Toast Media Rules */
@media (max-width:640px){
  .lumina-modal-backdrop{padding:0;align-items:flex-end}
  .lumina-modal,.lumina-modal-lg{width:100%;max-height:min(92dvh,92vh);border-radius:12px 12px 0 0;border-left:none;border-right:none;border-bottom:none}
  .lumina-modal-head{flex-wrap:wrap;padding:12px 14px;gap:8px}
  .lumina-modal-head-main{order:1;flex:1 1 calc(100% - 44px)}
  .lumina-modal-close{order:2}
  .lumina-modal-head-actions{order:3;width:100%;justify-content:stretch}
  .lumina-modal-head-actions .lumina-select,.lumina-modal-head-actions .lumina-btn:not(.lumina-btn-icon){flex:1 1 0;min-height:38px}
  .lumina-modal-foot{padding:10px 14px}
  .lumina-modal-foot .lumina-btn{flex:1 1 0;min-height:40px}
  .lumina-field-grid{grid-template-columns:1fr}
  .lumina-ep-row{flex-direction:column;align-items:stretch}
  .lumina-ep-row .lumina-btn{min-height:38px;width:100%}
  .lumina-toast{left:12px;right:12px;bottom:12px;max-width:none}
}
@media (max-height:540px){
  .lumina-modal,.lumina-modal-lg{max-height:min(95dvh,95vh)}
  .lumina-modal-head,.lumina-modal-foot{padding:9px 14px}
  .lumina-modal-body{padding:10px 14px}
}
`;
        document.head.appendChild(style);
    }

    function showToast(msg, isError) {
        injectStyles();
        const el = document.createElement("div");
        el.className = "lumina-toast" + (isError ? " lumina-err" : "");
        applyThemeClass(el);
        el.textContent = msg;
        document.body.appendChild(el);
        setTimeout(() => el.remove(), 3200);
    }

    // ==================== 5. Subtitle Translation Modal & Context Menu ====================
    function isCurrentEmbyItemPage(itemId) {
        const hash = window.location.hash || "";
        if (!/\/item|item\?id=|details/i.test(hash + window.location.pathname)) return false;
        const query = hash.indexOf("?") >= 0 ? hash.slice(hash.indexOf("?") + 1) : window.location.search;
        const params = new URLSearchParams(query || "");
        const currentId = params.get("id") || params.get("itemId");
        return !!currentId && currentId === String(itemId);
    }

    async function refreshEmbyItemView(itemId) {
        try {
            if (!isCurrentEmbyItemPage(itemId)) return;
            const client = await getApiClient();
            if (client && typeof client.getCurrentUserId === "function" && typeof client.getItem === "function") {
                const uid = client.getCurrentUserId();
                if (uid && itemId) await client.getItem(uid, itemId).catch(() => {});
            }
            const visiblePage = document.querySelector(".page:not(.hide), .view:not(.hide)");
            if (isCurrentEmbyItemPage(itemId) && visiblePage) {
                visiblePage.dispatchEvent(new CustomEvent("viewshow", { bubbles: true, detail: { isRestored: false } }));
                if (window.Emby && typeof window.Emby.importModule === "function") {
                    const router = await window.Emby.importModule("./modules/approuter.js").catch(() => null);
                    const appRouter = router && (router.default || router);
                    if (appRouter && typeof appRouter.show === "function" && window.location.hash && isCurrentEmbyItemPage(itemId)) {
                        const target = window.location.hash.replace(/^#!/, "");
                        if (target) appRouter.show(target, { replace: true });
                    }
                }
            }
        } catch (_) {}
    }

    function fmtElapsed(sec) {
        const s = Math.max(0, Math.floor(Number(sec) || 0));
        if (s < 60) return t("activeElapsed", s);
        return t("activeElapsedMin", Math.floor(s / 60), s % 60);
    }

    function formatActiveDetailText(item) {
        const state = String(g(item, "state", "") || "");
        const totalBatches = Number(g(item, "totalBatches", 0)) || 0;
        const completedBatches = Number(g(item, "completedBatches", 0)) || 0;
        const totalLines = Number(g(item, "totalLines", 0)) || 0;
        const translatedLines = Number(g(item, "translatedLines", 0)) || 0;
        if (totalBatches > 0 && totalLines > 0) {
            return t("activeBatchProgress", completedBatches, totalBatches, translatedLines, totalLines);
        }
        if (totalLines > 0) {
            return t("activeLinesProgress", translatedLines, totalLines);
        }
        if (/^Queued$/i.test(state)) {
            return t("activeStateQueued");
        }
        return (Math.max(0, Math.min(100, Number(g(item, "percent", 0)) || 0))) + "%";
    }

    function renderActiveTaskItemHtml(it, client, ph) {
        const pct = Math.max(0, Math.min(100, Number(g(it, "percent", 0)) || 0));
        const img = posterUrl(client, g(it, "seriesId"), g(it, "posterTag"));
        const seriesName = g(it, "seriesName", "");
        const epLabel = g(it, "episodeLabel", "");
        const sourceFile = g(it, "sourceFile", "");
        const stage = g(it, "stage", "");
        const state = String(g(it, "state", "") || "");
        const isQueued = /^Queued$/i.test(state);
        const subParts = [];
        if (epLabel && epLabel !== seriesName) subParts.push(epLabel);
        if (sourceFile && sourceFile !== epLabel && sourceFile !== seriesName) subParts.push(sourceFile);
        const subLine = subParts.join(" · ");
        const detailText = formatActiveDetailText(it);
        const elapsedText = fmtElapsed(g(it, "elapsedSeconds", 0));

        return `<div class="lumina-active-item">
          <img class="lumina-mini-poster" src="${esc(img)}" onerror="this.src='${ph}'" alt=""/>
          <div class="lumina-active-info">
            <div class="lumina-active-row">
              <div class="lumina-active-title-wrap">
                <span class="lumina-badge ${isQueued ? "" : "lumina-b-accent"}">${esc(g(it, "taskTypeLabel", ""))}</span>
                <span class="lumina-ellipsis" style="font-weight:600" title="${esc(seriesName)}">${esc(seriesName)}</span>
              </div>
              <span class="lumina-active-pct">${pct}%</span>
            </div>
            ${subLine ? `<div class="lumina-active-sub lumina-ellipsis" title="${esc(subLine)}">${esc(subLine)}</div>` : ""}
            ${stage ? `<div class="lumina-active-stage" title="${esc(stage)}">${esc(stage)}</div>` : ""}
            <div class="lumina-bar"><div class="lumina-bar-fill" style="width:${pct}%"></div></div>
            <div class="lumina-active-foot">
              <span class="lumina-active-detail" title="${esc(detailText)}">${esc(detailText)}</span>
              <span style="flex-shrink:0">${esc(elapsedText)}</span>
            </div>
          </div>
        </div>`;
    }

    // Watching is independent of the modal; closing it or changing pages never cancels the server job.
    const bgSubJobs = new Map();
    let bgSubPollTimer = null;
    let bgSubPollInFlight = false;

    function notifySubtitleJobFinished(job, episodeId, displayTitle, onCompleted) {
        const state = String(g(job, "state", ""));
        if (/^(Completed|Succeeded)$/i.test(state)) {
            const output = g(job, "outputFile", "");
            showToast(t("toastSubDone", output ? `${displayTitle} (${output})` : displayTitle));
            refreshEmbyItemView(episodeId);
        } else if (/^Skipped$/i.test(state)) {
            showToast(t("toastSubSkipped", g(job, "stage") || displayTitle));
        } else if (/^Cancelled$/i.test(state)) {
            showToast(t("toastSubCancelled", displayTitle));
        } else if (/^(Failed|Error)$/i.test(state)) {
            const reason = g(job, "errorMessage") || g(job, "stage");
            showToast(t("toastSubFail", reason ? `${displayTitle} · ${reason}` : displayTitle), true);
        }
        if (/^(Completed|Succeeded|Skipped)$/i.test(state) && typeof onCompleted === "function") {
            try { onCompleted(job); } catch (_) {}
        }
    }

    function trackBackgroundSubtitleJob(jobId, episodeId, displayTitle, onCompleted) {
        if (!jobId) return;
        const identity = getCurrentClientIdentitySync();
        bgSubJobs.set(String(jobId), {
            jobId: String(jobId), episodeId, onCompleted,
            displayTitle: displayTitle || "#" + episodeId,
            client: identity.client, userId: identity.userId, token: identity.token
        });
        if (!bgSubPollTimer) bgSubPollTimer = setInterval(pollBackgroundSubtitleJobs, 2500);
    }

    function isBackgroundJobIdentityCurrent(entry) {
        const identity = getCurrentClientIdentitySync();
        return identity.client === entry.client && identity.userId === entry.userId && identity.token === entry.token;
    }

    async function pollBackgroundSubtitleJobs() {
        if (bgSubPollInFlight) return;
        bgSubPollInFlight = true;
        try {
            for (const entry of Array.from(bgSubJobs.values())) {
                if (!isBackgroundJobIdentityCurrent(entry)) {
                    bgSubJobs.delete(entry.jobId);
                    continue;
                }
                try {
                    const snap = await apiFetch("LuminaEmby/Subtitles/Job/" + encodeURIComponent(entry.jobId));
                    if (!isBackgroundJobIdentityCurrent(entry)) {
                        bgSubJobs.delete(entry.jobId);
                        continue;
                    }
                    const state = String(g(snap, "state", ""));
                    if (/^(Completed|Succeeded|Skipped|Failed|Error|Cancelled|NotFound)$/i.test(state)) {
                        bgSubJobs.delete(entry.jobId);
                        notifySubtitleJobFinished(snap, entry.episodeId, entry.displayTitle, entry.onCompleted);
                    }
                } catch (_) {
                    // A transient network error must not discard a still-running job.
                }
            }
        } finally {
            bgSubPollInFlight = false;
            if (bgSubJobs.size === 0 && bgSubPollTimer) {
                clearInterval(bgSubPollTimer);
                bgSubPollTimer = null;
            }
        }
    }

    function openSubtitleModal(episodeId, options) {
        injectStyles();
        refreshCurrentLang();
        const opts = options || {};
        const old = document.getElementById("lumina-sub-modal");
        if (old) old.dispatchEvent(new Event("lumina-close"));

        let selectedPath = "";
        let selectedSourceLangFilter = "ALL";
        let episodeData = null;
        let submitting = false;

        const backdrop = document.createElement("div");
        backdrop.id = "lumina-sub-modal";
        backdrop.className = "lumina-modal-backdrop";
        applyThemeClass(backdrop);
        backdrop.innerHTML = `
<div class="lumina-modal" role="dialog" aria-modal="true">
  <div class="lumina-modal-head">
    <div>
      <div class="lumina-modal-title">${esc(t("subModalTitle"))}</div>
      <div class="lumina-modal-sub" id="lumina-sub-title">${esc(opts.title || t("subModalLoading"))}</div>
    </div>
    <button type="button" class="lumina-btn lumina-btn-icon" data-close="1" aria-label="${esc(t("btnClose"))}">${ICONS.close}</button>
  </div>
  <div class="lumina-modal-body" id="lumina-sub-body">
    <div class="lumina-empty">${esc(t("subModalLoading"))}</div>
  </div>
  <div class="lumina-modal-foot">
    <button type="button" class="lumina-btn" data-close="1">${esc(t("btnClose"))}</button>
    <button type="button" class="lumina-btn lumina-btn-primary" id="lumina-sub-start" disabled>${esc(t("btnStartTranslate"))}</button>
  </div>
</div>`;

        const cleanup = () => {
            document.removeEventListener("keydown", onKey);
            backdrop.remove();
        };
        const onKey = (e) => {
            if (e.key === "Escape") cleanup();
        };
        backdrop.addEventListener("lumina-close", cleanup);
        backdrop.addEventListener("click", (e) => {
            if (e.target === backdrop || e.target.closest("[data-close]")) cleanup();
        });
        document.addEventListener("keydown", onKey);
        document.body.appendChild(backdrop);

        const bodyEl = backdrop.querySelector("#lumina-sub-body");
        const titleEl = backdrop.querySelector("#lumina-sub-title");
        const startBtn = backdrop.querySelector("#lumina-sub-start");

        function renderTracksForm(data, keepProgressHtml) {
            episodeData = data;
            const seriesName = g(data, "seriesName", "");
            const epLabel = g(data, "episodeLabel", opts.title || "#" + episodeId);
            titleEl.textContent = seriesName && epLabel.indexOf(seriesName) < 0 ? `${seriesName} · ${epLabel}` : epLabel;

            const tracks = g(data, "tracks", []) || [];
            const activeJobs = g(data, "activeJobs", []) || [];
            const allSources = tracks.filter((tr) => !g(tr, "isTranslatedByLumina", false));
            const translated = tracks.filter((tr) => !!g(tr, "isTranslatedByLumina", false));

            const langMap = new Map();
            allSources.forEach((tr) => {
                const code = String(g(tr, "language", "und") || "und").toLowerCase();
                const friendly = g(tr, "languageDisplayName", "") || code;
                if (!langMap.has(code)) langMap.set(code, `${friendly} (${code})`);
            });

            if (selectedSourceLangFilter !== "ALL" && !langMap.has(selectedSourceLangFilter)) {
                selectedSourceLangFilter = "ALL";
            }
            const sources =
                selectedSourceLangFilter === "ALL"
                    ? allSources
                    : allSources.filter((tr) => String(g(tr, "language", "und") || "und").toLowerCase() === selectedSourceLangFilter);

            if (!selectedPath || !sources.some((tr) => g(tr, "path", "") === selectedPath)) {
                selectedPath = sources.length > 0 ? g(sources[0], "path", "") : "";
            }
            startBtn.disabled = submitting || sources.length === 0;

            const defLang = g(data, "defaultTargetLanguage", "zh-CN");
            const defMode = g(data, "defaultOutputMode", "BilingualTranslatedTop");
            const defExa = !!g(data, "defaultUseExa", false);
            const defOverwrite = !!g(data, "defaultOverwrite", false);

            const activeBgHtml = activeJobs.length
                ? `<div class="lumina-progress-box" style="margin-top:0;margin-bottom:12px">
                     <div class="lumina-progress-head" style="margin-bottom:6px">
                       <span style="display:inline-flex;align-items:center;gap:6px;font-weight:600"><span class="lumina-dot lumina-dot-live"></span>${esc(t("subModalBgRunning"))}</span>
                     </div>
                     ${activeJobs
                         .map((job) => {
                             const pct = Math.max(0, Math.min(100, Number(g(job, "percent", 0)) || 0));
                             const stage = g(job, "stage", "");
                             const detail = formatActiveDetailText(job);
                             return `<div style="margin-top:6px">
                               <div class="lumina-progress-head">
                                 <span class="lumina-ellipsis" title="${esc(stage)}">${esc(stage)}</span>
                                 <strong>${pct}%</strong>
                               </div>
                               <div class="lumina-bar"><div class="lumina-bar-fill" style="width:${pct}%"></div></div>
                               <div class="lumina-active-foot"><span>${esc(detail)}</span><span>${esc(g(job, "sourceFile", ""))}</span></div>
                             </div>`;
                         })
                         .join("")}
                   </div>`
                : "";

            const langFilterHtml =
                langMap.size > 1
                    ? `<div style="display:flex;align-items:center;gap:8px;margin-bottom:8px;flex-wrap:wrap">
                         <span class="lumina-label" style="margin:0">${esc(t("subModalFilterLang"))}</span>
                         <select id="lumina-src-lang-filter" class="lumina-select lumina-select-sm">
                           <option value="ALL"${selectedSourceLangFilter === "ALL" ? " selected" : ""}>${esc(t("subModalAllLangs", allSources.length))}</option>
                           ${[...langMap.entries()]
                               .map(
                                   ([code, lbl]) =>
                                       `<option value="${esc(code)}"${selectedSourceLangFilter === code ? " selected" : ""}>${esc(lbl)}</option>`
                               )
                               .join("")}
                         </select>
                       </div>`
                    : "";

            const sourceHtml = sources.length
                ? `<div class="lumina-track-list">${sources
                      .map((tr) => {
                          const p = g(tr, "path", "");
                          const sel = p === selectedPath;
                          const isExt = g(tr, "isExternal", true) !== false;
                          const fmt = String(g(tr, "format", "SUB")).toUpperCase();
                          const lang = g(tr, "language", "");
                          const langName = g(tr, "languageDisplayName", "") || lang;
                          const name = g(tr, "displayName") || g(tr, "fileName", p);
                          const sizeBytes = Number(g(tr, "fileSizeBytes", 0)) || 0;
                          return `<label class="lumina-track-opt ${sel ? "lumina-selected" : ""}" data-path="${esc(p)}">
                            <input type="radio" name="luminaTrack" value="${esc(p)}" ${sel ? "checked" : ""}/>
                            <span class="lumina-badge ${isExt ? "lumina-b-accent" : ""}">${esc(isExt ? t("subOriginExt") : t("subOriginEmb"))}</span>
                            <span class="lumina-badge">${esc(fmt)}</span>
                            <span class="lumina-ellipsis lumina-track-name" title="${esc(g(tr, "fileName", name))}">${esc(name)}</span>
                            ${langName ? `<span class="lumina-badge">${esc(langName)}</span>` : ""}
                            ${sizeBytes > 0 ? `<span class="lumina-track-size">${esc(fmtBytes(sizeBytes))}</span>` : ""}
                          </label>`;
                      })
                      .join("")}</div>`
                : `<div class="lumina-banner lumina-banner-err">${esc(t("subModalNoTracks"))}</div>`;

            const translatedHtml = translated.length
                ? `<div style="margin-bottom:10px">
                     <span class="lumina-label">${esc(t("subModalExisting", translated.length))}</span>
                     <div style="display:flex;flex-wrap:wrap;gap:6px">${translated
                         .map(
                             (tr) =>
                                 `<span class="lumina-badge lumina-b-accent" title="${esc(g(tr, "fileName", ""))}">${ICONS.check} ${esc(
                                     g(tr, "fileName") || g(tr, "displayName", "")
                                 )}</span>`
                         )
                         .join("")}</div>
                   </div>`
                : "";

            bodyEl.innerHTML = `
${activeBgHtml}
<span class="lumina-label">${esc(t("subModalSelectTrack"))}</span>
${langFilterHtml}
${sourceHtml}
${translatedHtml}
<div class="lumina-field-grid">
  <div class="lumina-field">
    <label for="lumina-lang">${esc(t("subModalTargetLang"))}</label>
    <select id="lumina-lang" class="lumina-select">
      <option value="zh-CN"${defLang === "zh-CN" ? " selected" : ""}>简体中文 (zh-CN)</option>
      <option value="zh-TW"${defLang === "zh-TW" ? " selected" : ""}>繁體中文 (zh-TW)</option>
      <option value="en"${defLang === "en" ? " selected" : ""}>English (en)</option>
      <option value="ja"${defLang === "ja" ? " selected" : ""}>日本語 (ja)</option>
      <option value="ko"${defLang === "ko" ? " selected" : ""}>한국어 (ko)</option>
    </select>
  </div>
  <div class="lumina-field">
    <label for="lumina-mode">${esc(t("subModalOutputMode"))}</label>
    <select id="lumina-mode" class="lumina-select">
      <option value="BilingualTranslatedTop"${defMode === "BilingualTranslatedTop" ? " selected" : ""}>${esc(t("subModeBiTop"))}</option>
      <option value="BilingualOriginalTop"${defMode === "BilingualOriginalTop" ? " selected" : ""}>${esc(t("subModeBiBottom"))}</option>
      <option value="TranslatedOnly"${defMode === "TranslatedOnly" ? " selected" : ""}>${esc(t("subModeOnly"))}</option>
    </select>
  </div>
</div>
<div class="lumina-checks">
  <label class="lumina-check"><input type="checkbox" id="lumina-exa"${defExa ? " checked" : ""}/> ${esc(t("subModalExa"))}</label>
  <label class="lumina-check"><input type="checkbox" id="lumina-overwrite"${defOverwrite ? " checked" : ""}/> ${esc(t("subModalOverwrite"))}</label>
</div>
<div id="lumina-sub-progress">${keepProgressHtml || ""}</div>`;

            const langFilterEl = bodyEl.querySelector("#lumina-src-lang-filter");
            if (langFilterEl) {
                langFilterEl.addEventListener("change", () => {
                    selectedSourceLangFilter = langFilterEl.value;
                    renderTracksForm(episodeData);
                });
            }

            bodyEl.querySelectorAll(".lumina-track-opt").forEach((el) => {
                el.addEventListener("click", () => {
                    selectedPath = el.getAttribute("data-path") || "";
                    bodyEl.querySelectorAll(".lumina-track-opt").forEach((x) => {
                        x.classList.toggle("lumina-selected", x === el);
                        const r = x.querySelector("input[type=radio]");
                        if (r) r.checked = x === el;
                    });
                });
            });
        }

        function renderSubmitError(errMsg) {
            const box = backdrop.querySelector("#lumina-sub-progress");
            if (!box) return;
            box.innerHTML = `<div class="lumina-banner lumina-banner-err">${esc(t("subModalFail", errMsg ? "：" + errMsg : ""))}</div>`;
        }

        async function loadEpisode() {
            try {
                const data = await apiFetch("LuminaEmby/Subtitles/Episode/" + encodeURIComponent(episodeId));
                renderTracksForm(data);
            } catch (err) {
                bodyEl.innerHTML = `<div class="lumina-banner lumina-banner-err">${esc(t("subModalLoadErr", err.message))}</div>`;
                startBtn.disabled = true;
            }
        }

        startBtn.addEventListener("click", async () => {
            if (!selectedPath || submitting) return;
            submitting = true;
            const identity = getCurrentClientIdentitySync();
            startBtn.disabled = true;
            startBtn.textContent = t("btnSubmitting");
            const payload = {
                EpisodeId: Number(episodeId) || episodeId,
                SubtitlePath: selectedPath,
                TargetLanguage: (backdrop.querySelector("#lumina-lang") || {}).value || "zh-CN",
                OutputMode: (backdrop.querySelector("#lumina-mode") || {}).value || "BilingualTranslatedTop",
                UseExaSearch: !!((backdrop.querySelector("#lumina-exa") || {}).checked),
                OverwriteExisting: !!((backdrop.querySelector("#lumina-overwrite") || {}).checked),
                TriggeredBy: opts.triggeredBy || "Manual-EpisodeMenu"
            };
            try {
                const job = await apiFetch("LuminaEmby/Subtitles/Translate", { method: "POST", body: payload });
                if (!isBackgroundJobIdentityCurrent(identity)) {
                    cleanup();
                    return;
                }
                const jobId = g(job, "jobId");
                const initState = String(g(job, "state", ""));
                if (!jobId || !/^(Queued|Running|Completed|Succeeded|Skipped)$/i.test(initState)) {
                    submitting = false;
                    startBtn.disabled = false;
                    startBtn.textContent = t("btnStartTranslate");
                    renderSubmitError(g(job, "errorMessage") || g(job, "stage") || t("subModalStartFail"));
                    return;
                }

                const displayTitle = titleEl.textContent || opts.title || "#" + episodeId;
                cleanup();

                if (/^(Completed|Succeeded|Skipped)$/i.test(initState)) {
                    notifySubtitleJobFinished(job, episodeId, displayTitle, opts.onCompleted);
                    return;
                }

                trackBackgroundSubtitleJob(jobId, episodeId, displayTitle, opts.onCompleted);
                showToast(t("toastSubQueued", displayTitle));
                if (typeof opts.onSubmitted === "function") {
                    try { opts.onSubmitted(job); } catch (_) {}
                }
                if (dashState.mountedEl && isVisible(dashState.mountedEl)) refreshDashboardActive();
            } catch (err) {
                submitting = false;
                startBtn.disabled = false;
                startBtn.textContent = t("btnStartTranslate");
                renderSubmitError(err && err.message ? err.message : t("subModalStartFail"));
            }
        });

        loadEpisode();
    }

    function registerItemCommandSource() {
        let attempts = 0;
        const timer = setInterval(() => {
            attempts++;
            if (attempts > 60) {
                clearInterval(timer);
                return;
            }
            if (!window.Emby || typeof window.Emby.importModule !== "function") return;
            clearInterval(timer);
            window.Emby.importModule("./modules/common/itemmanager/itemmanager.js")
                .then((mod) => {
                    const mgr = mod && (mod.default || mod);
                    if (!mgr || typeof mgr.registerCommandSource !== "function") return;
                    mgr.registerCommandSource({
                        getCommands(options) {
                            refreshCurrentLang();
                            if (!canCurrentUserTranslateSubtitlesSync()) {
                                return [];
                            }
                            const items = Array.isArray(options && options.items)
                                ? options.items
                                : options && options.item
                                  ? [options.item]
                                  : [];
                            if (items.length === 1 && items[0]) {
                                const itemType = g(items[0], "type", "");
                                if (itemType === "Episode" || itemType === "Movie") {
                                    return [{ name: t("menuTranslate"), id: "luminaTranslateSubtitle", icon: "translate" }];
                                }
                            }
                            return [];
                        },
                        executeCommand(command, items, options) {
                            if (command !== "luminaTranslateSubtitle") return;
                            if (!canCurrentUserTranslateSubtitlesSync()) return;
                            const list = Array.isArray(items) ? items : items ? [items] : options && options.item ? [options.item] : [];
                            const item = list[0];
                            if (!item) return;
                            const id = g(item, "id");
                            if (!id) return;
                            const title = g(item, "seriesName") ? `${g(item, "seriesName")} · ${g(item, "name", "")}` : g(item, "name", "");
                            openSubtitleModal(id, { title, triggeredBy: "Manual-EpisodeMenu" });
                            return Promise.resolve();
                        }
                    });
                })
                .catch(() => {});
        }, 400);
    }

    // ==================== 6. Series Episodes Modal ====================
    function openSeriesEpisodesModal(seriesId, seriesName, onChanged) {
        injectStyles();
        refreshCurrentLang();
        const old = document.getElementById("lumina-series-modal");
        if (old) old.remove();

        const backdrop = document.createElement("div");
        backdrop.id = "lumina-series-modal";
        backdrop.className = "lumina-modal-backdrop";
        applyThemeClass(backdrop);
        backdrop.innerHTML = `
<div class="lumina-modal lumina-modal-lg" role="dialog" aria-modal="true">
  <div class="lumina-modal-head">
    <div class="lumina-modal-head-main">
      <div class="lumina-modal-title lumina-ellipsis">${esc(seriesName || t("serModalTitle"))}</div>
      <div class="lumina-modal-sub" id="lumina-ser-sub">${esc(t("serModalLoading"))}</div>
    </div>
    <div class="lumina-modal-head-actions">
      <select id="lumina-ser-src-lang" class="lumina-select lumina-select-sm">
        <option value="">${esc(t("serModalSrcAuto"))}</option>
        <option value="ja,jpn">${esc(t("langJa"))}</option>
        <option value="en,eng">${esc(t("langEn"))}</option>
        <option value="ko,kor">${esc(t("langKo"))}</option>
        <option value="zh-tw,cht">${esc(t("langZhTw"))}</option>
        <option value="zh-cn,chs">${esc(t("langZhCn"))}</option>
        <option value="fr,fra">${esc(t("langFr"))}</option>
        <option value="de,deu">${esc(t("langDe"))}</option>
        <option value="es,spa">${esc(t("langEs"))}</option>
      </select>
      <button type="button" class="lumina-btn lumina-btn-primary lumina-btn-sm" id="lumina-ser-translate-all">${ICONS.translate}<span>${esc(t("btnTranslateAll"))}</span></button>
    </div>
    <button type="button" class="lumina-btn lumina-btn-icon lumina-modal-close" data-close="1" aria-label="${esc(t("btnClose"))}">${ICONS.close}</button>
  </div>
  <div class="lumina-modal-body" id="lumina-ser-body">
    <div class="lumina-empty">${esc(t("serModalLoading"))}</div>
  </div>
  <div class="lumina-modal-foot">
    <button type="button" class="lumina-btn" data-close="1">${esc(t("btnClose"))}</button>
  </div>
</div>`;

        const cleanup = () => {
            document.removeEventListener("keydown", onKey);
            backdrop.remove();
        };
        const onKey = (e) => {
            if (e.key === "Escape") cleanup();
        };
        backdrop.addEventListener("click", (e) => {
            if (e.target === backdrop || e.target.closest("[data-close]")) cleanup();
        });
        document.addEventListener("keydown", onKey);
        document.body.appendChild(backdrop);

        const bodyEl = backdrop.querySelector("#lumina-ser-body");
        const subEl = backdrop.querySelector("#lumina-ser-sub");
        const allBtn = backdrop.querySelector("#lumina-ser-translate-all");

        async function load() {
            try {
                const data = await apiFetch("LuminaEmby/Series/" + encodeURIComponent(seriesId) + "/Episodes");
                const eps = g(data, "episodes", []) || [];
                subEl.textContent = t(
                    "serModalSummary",
                    eps.length,
                    g(data, "subtitleAutoEnabled", false) ? t("serModalAutoOn") : t("serModalAutoOff")
                );
                if (!eps.length) {
                    bodyEl.innerHTML = `<div class="lumina-empty">${esc(t("serModalEmpty"))}</div>`;
                    return;
                }
                bodyEl.innerHTML = `<div class="lumina-ep-list">${eps
                    .map((ep) => {
                        const epId = g(ep, "episodeId");
                        const label = g(ep, "label", "");
                        const marker = g(ep, "markerText", "");
                        const subs = g(ep, "externalSubtitles", []) || [];
                        const nonLumina = subs.filter((s) => !g(s, "isTranslatedByLumina", false));
                        const extCount = nonLumina.filter((s) => g(s, "isExternal", true) !== false).length;
                        const embCount = nonLumina.filter((s) => g(s, "isExternal", true) === false).length;
                        const srcCount = nonLumina.length;
                        const transCount = Number(g(ep, "translatedCount", 0)) || 0;
                        const subText =
                            extCount > 0 && embCount > 0
                                ? t("epSubBoth", srcCount, extCount, embCount)
                                : embCount > 0
                                  ? t("epSubEmb", embCount)
                                  : t("epSubExt", extCount);
                        return `<div class="lumina-ep-row">
                          <div style="min-width:0;flex:1">
                            <div class="lumina-ep-title lumina-ellipsis">${esc(label)}</div>
                            <div class="lumina-ep-meta">${esc(marker)} · ${esc(subText)} · ${esc(t("epTranslated", transCount))}</div>
                          </div>
                          <button type="button" class="lumina-btn lumina-btn-sm" data-ep-id="${esc(epId)}" data-ep-label="${esc(label)}" ${
                            srcCount === 0 ? `disabled title="${esc(t("serModalNoSubTip"))}"` : ""
                        }>${esc(t("btnTranslateSub"))}</button>
                        </div>`;
                    })
                    .join("")}</div>`;

                bodyEl.querySelectorAll("[data-ep-id]").forEach((btn) => {
                    btn.addEventListener("click", () => {
                        const epId = btn.getAttribute("data-ep-id");
                        const label = btn.getAttribute("data-ep-label");
                        openSubtitleModal(epId, {
                            title: `${seriesName} · ${label}`,
                            triggeredBy: "Manual-Dashboard",
                            onCompleted: () => {
                                load();
                                if (typeof onChanged === "function") onChanged();
                            }
                        });
                    });
                });
            } catch (err) {
                bodyEl.innerHTML = `<div class="lumina-banner lumina-banner-err">${esc(t("serModalLoadErr", err.message))}</div>`;
            }
        }

        allBtn.addEventListener("click", async () => {
            allBtn.disabled = true;
            try {
                const srcLangSel = backdrop.querySelector("#lumina-ser-src-lang");
                const srcLang = srcLangSel ? srcLangSel.value : "";
                const res = await apiFetch("LuminaEmby/Subtitles/TranslateSeries", {
                    method: "POST",
                    body: { SeriesId: Number(seriesId) || seriesId, SourceLanguage: srcLang || undefined }
                });
                const cnt = Number(g(res, "queuedCount", 0)) || 0;
                showToast(cnt > 0 ? t("toastSeriesQueued", cnt) : t("toastSeriesEmpty"));
                if (typeof onChanged === "function") onChanged();
            } catch (err) {
                showToast(t("toastSeriesErr", err.message), true);
            } finally {
                allBtn.disabled = false;
            }
        });

        load();
    }

    // ==================== 7. Dashboard ====================
    const dashState = {
        mountedEl: null,
        mountedContainer: null,
        hiddenHost: null,
        activeTimer: null,
        pageSizeMode: "auto",
        autoPageSize: 8,
        selectedLibrary: "ALL",
        searchQuery: "",
        libPages: {},
        introRunning: false,
        searchIndexing: false,
        wasRunning: false,
        cachedData: null,
        cachedClient: null,
        lastActiveData: null
    };

    function computeAutoDashPageSize(shellWidth, availHeight) {
        const w = Number(shellWidth) || 0;
        const h = Number(availHeight) || 700;
        if (w <= 0) return dashState.autoPageSize || 8;
        const cardsW = Math.max(240, w - 36);
        let cols = 1;
        if (w >= 560) {
            const minCardW = w < 780 ? 260 : w < 1180 ? 275 : 300;
            cols = Math.max(1, Math.floor((cardsW + 10) / (minCardW + 10)));
        }
        const rows = h >= 860 ? 3 : 2;
        return Math.max(6, Math.min(24, cols * rows));
    }

    function getEffectiveDashPageSize() {
        if (dashState.pageSizeMode === "auto") {
            return Math.max(6, Number(dashState.autoPageSize) || 8);
        }
        return Math.max(2, Number(dashState.pageSizeMode) || 8);
    }

    function unmountDashboard() {
        if (dashState.activeTimer) {
            clearInterval(dashState.activeTimer);
            dashState.activeTimer = null;
        }
        dashState.mountedEl = null;
        dashState.mountedContainer = null;
        dashState.hiddenHost = null;
        dashState.lastActiveData = null;
    }

    function syncDashboardActionButtons(root) {
        if (!root) return;
        const toggleBtn = root.querySelector('[data-act="toggleIntro"]');
        if (toggleBtn) {
            const running = !!dashState.introRunning;
            toggleBtn.dataset.mode = running ? "stop" : "start";
            toggleBtn.classList.toggle("lumina-btn-danger", running);
            toggleBtn.classList.toggle("lumina-btn-primary", !running);
            toggleBtn.innerHTML = running
                ? `<span class="lumina-dot lumina-dot-danger"></span>${ICONS.stop}<span>${esc(t("btnStopIntro"))}</span>`
                : `${ICONS.play}<span>${esc(t("btnStartIntro"))}</span>`;
            toggleBtn.disabled = false;
        }
        const rebuildBtn = root.querySelector('[data-act="rebuildSearch"]');
        if (rebuildBtn) {
            rebuildBtn.disabled = !!dashState.searchIndexing;
        }
    }

    function syncDashboardLibrarySelect(root, libs) {
        const sel = root && root.querySelector("#lumina-dash-lib-filter");
        if (!sel) return;
        if (!libs || libs.length <= 1) {
            sel.style.display = "none";
            dashState.selectedLibrary = "ALL";
            return;
        }
        const validIds = new Set(libs.map((l) => String(g(l, "libraryId", ""))));
        if (dashState.selectedLibrary !== "ALL" && !validIds.has(dashState.selectedLibrary)) {
            dashState.selectedLibrary = "ALL";
        }
        sel.style.display = "";
        const nextHtml =
            `<option value="ALL">${esc(t("dashAllLibs"))}</option>` +
            libs
                .map((l) => {
                    const id = String(g(l, "libraryId", ""));
                    const name = g(l, "libraryName", "");
                    const total = Number(g(l, "totalSeries", (g(l, "series", []) || []).length)) || 0;
                    return `<option value="${esc(id)}">${esc(name)} (${total})</option>`;
                })
                .join("");
        if (sel.innerHTML !== nextHtml) {
            sel.innerHTML = nextHtml;
        }
        sel.value = dashState.selectedLibrary;
    }

    function renderDashboardSkeleton(root) {
        root.innerHTML = `
<div class="lumina-shell-head">
  <div id="lumina-dash-top"></div>
  <div class="lumina-cmd-bar" id="lumina-dash-actions">
    <div class="lumina-cmd-primary">
      <button type="button" class="lumina-btn lumina-btn-primary lumina-btn-hero" data-act="toggleIntro" data-mode="start">${ICONS.play}<span>${esc(t("btnStartIntro"))}</span></button>
      <button type="button" class="lumina-btn" data-act="autoSub">${ICONS.translate}<span>${esc(t("btnAutoSub"))}</span></button>
      <button type="button" class="lumina-btn" data-act="rebuildSearch">${ICONS.search}<span>${esc(t("btnRebuildSearch"))}</span></button>
    </div>
    <div class="lumina-cmd-util">
      <select id="lumina-dash-lib-filter" class="lumina-select lumina-dash-lib-select" style="display:none" aria-label="${esc(t("dashAllLibs"))}">
        <option value="ALL">${esc(t("dashAllLibs"))}</option>
      </select>
      <input id="lumina-dash-search" class="lumina-input lumina-dash-search" type="search" placeholder="${esc(t("dashSearchPlaceholder"))}" value="${esc(dashState.searchQuery)}"/>
      <button type="button" class="lumina-btn" data-act="refresh">${ICONS.refresh}<span>${esc(t("btnRefresh"))}</span></button>
    </div>
  </div>
</div>
<div class="lumina-shell-body" id="lumina-dash-scroll">
  <div class="lumina-active-panel" id="lumina-dash-active">
    <div class="lumina-active-idle"><span class="lumina-dot"></span><span>${esc(t("activeConnecting"))}</span></div>
  </div>
  <div id="lumina-dash-shelves"><div class="lumina-empty">${esc(t("loadingShelves"))}</div></div>
</div>`;

        isolateWheelScroll(root);
        syncDashboardActionButtons(root);

        const libSel = root.querySelector("#lumina-dash-lib-filter");
        if (libSel) {
            libSel.addEventListener("change", () => {
                dashState.selectedLibrary = libSel.value || "ALL";
                dashState.libPages = {};
                if (dashState.cachedData && dashState.cachedClient) {
                    renderDashboardShelvesLocal(root, dashState.cachedClient, g(dashState.cachedData, "libraries", []) || []);
                }
            });
        }

        const searchEl = root.querySelector("#lumina-dash-search");
        if (searchEl) {
            searchEl.addEventListener("input", () => {
                dashState.searchQuery = searchEl.value || "";
                dashState.libPages = {};
                if (dashState.cachedData && dashState.cachedClient) {
                    renderDashboardShelvesLocal(root, dashState.cachedClient, g(dashState.cachedData, "libraries", []) || []);
                }
            });
        }

        root.querySelector("#lumina-dash-actions").addEventListener("click", async (e) => {
            const btn = e.target.closest("[data-act]");
            if (!btn || btn.disabled) return;
            const act = btn.getAttribute("data-act");
            btn.disabled = true;
            try {
                if (act === "toggleIntro") {
                    const isStop = btn.dataset.mode === "stop";
                    const labelEl = btn.querySelector("span:last-child");
                    if (labelEl) labelEl.textContent = isStop ? t("btnStopping") : t("btnStarting");
                    if (isStop) {
                        const r = await apiFetch("LuminaEmby/Intro/Stop", { method: "POST" });
                        showToast(g(r, "message", t("toastIntroStop")));
                    } else {
                        const r = await apiFetch("LuminaEmby/Intro/Start", { method: "POST" });
                        showToast(g(r, "message", t("toastIntroStart")));
                    }
                } else if (act === "autoSub") {
                    const r = await apiFetch("LuminaEmby/Subtitles/AutoScan", { method: "POST" });
                    showToast(g(r, "message", t("toastAutoSub")));
                } else if (act === "rebuildSearch") {
                    const r = await apiFetch("LuminaEmby/Search/Rebuild", { method: "POST" });
                    showToast(g(r, "message", t("toastRebuild")));
                }
                await Promise.all([refreshDashboardData(act === "refresh"), refreshDashboardActive()]);
            } catch (err) {
                showToast(t("opErr", err.message), true);
            } finally {
                if (act === "toggleIntro" || act === "rebuildSearch") {
                    syncDashboardActionButtons(root);
                } else {
                    btn.disabled = false;
                }
            }
        });
    }

    async function mountDashboard(pageEl) {
        injectStyles();
        refreshCurrentLang();
        const formHost =
            pageEl.querySelector("form.genericEditForm") ||
            pageEl.querySelector(".genericEditContainer") ||
            pageEl.querySelector(".genericEditForm") ||
            pageEl.querySelector("form");
        if (!formHost || !formHost.parentNode) return;

        let root = pageEl.querySelector("#lumina-dashboard-root");
        if (root && dashState.mountedEl === root) {
            applyThemeClass(root);
            syncViewportShell(pageEl, root, "dashboard");
            return;
        }

        unmountDashboard();
        formHost.classList.add("lumina-genericui-hidden");
        dashState.hiddenHost = formHost;

        if (!root) {
            root = document.createElement("div");
            root.id = "lumina-dashboard-root";
            root.className = "lumina-root lumina-shell lumina-dash-shell";
            formHost.parentNode.insertBefore(root, formHost);
        } else {
            root.classList.add("lumina-root", "lumina-shell", "lumina-dash-shell");
        }
        applyThemeClass(root);
        dashState.mountedEl = root;
        dashState.mountedContainer = pageEl;

        renderDashboardSkeleton(root);
        syncViewportShell(pageEl, root, "dashboard");
        scheduleViewportResync();

        if (dashState.cachedData && dashState.cachedClient) {
            renderDashboardSummary(root, g(dashState.cachedData, "summary", {}));
            renderDashboardShelvesLocal(root, dashState.cachedClient, g(dashState.cachedData, "libraries", []) || []);
        }

        await Promise.all([refreshDashboardData(false), refreshDashboardActive()]);
        scheduleViewportResync();
        dashState.activeTimer = setInterval(refreshDashboardActive, 1500);
    }

    function subtitleActiveSummary(data) {
        return t("activeSubSummary", g(data, "subtitleRunningCount", 0), g(data, "subtitleQueuedCount", 0),
            g(data, "subtitleCompletedCount", 0), g(data, "subtitleFailedCount", 0));
    }

    let activePollInFlight = false;
    async function refreshDashboardActive() {
        const root = dashState.mountedEl;
        if (!root || !isVisible(root)) {
            unmountDashboard();
            return;
        }
        applyThemeClass(root);
        if (activePollInFlight) return;
        activePollInFlight = true;
        try {
            const client = await getApiClient();
            const data = await apiFetch("LuminaEmby/ActiveTasks");
            if (dashState.mountedEl !== root || !isVisible(root)) return;
            const panel = root.querySelector("#lumina-dash-active");
            if (!panel) return;
            dashState.lastActiveData = data;
            renderDashboardSummary(root, g(dashState.cachedData, "summary", {}));
            const isAny = !!g(data, "isAnyRunning", false);
            const items = g(data, "items", []) || [];

            const html = !isAny && items.length === 0
                ? `<div class="lumina-active-idle"><span class="lumina-dot"></span><span>${esc(t("activeIdle"))}</span></div>`
                : `<div class="lumina-active-head">
                     <span class="lumina-dot lumina-dot-live"></span><span>${esc(t("activeRunning", items.length))}</span>
                   </div>
                   ${g(data, "subtitleActiveCount", 0) > 0 ? `<div class="lumina-active-summary">${esc(subtitleActiveSummary(data))}</div>` : ""}
                   <div class="lumina-active-list">${items.map((it) => renderActiveTaskItemHtml(it, client, placeholderSvg())).join("")}</div>`;
            setHtmlIfChanged(panel, html);

            if (dashState.wasRunning && !isAny) refreshDashboardData(true);
            dashState.wasRunning = isAny;
        } catch (_) {
        } finally {
            activePollInFlight = false;
        }
    }

    async function refreshDashboardData(forceRefresh) {
        const root = dashState.mountedEl;
        if (!root || !isVisible(root)) return;
        try {
            const client = await getApiClient();
            const data = await apiFetch("LuminaEmby/Overview", {
                query: { pageSize: 1000, forceRefresh: forceRefresh ? "true" : undefined }
            });
            dashState.cachedData = data;
            dashState.cachedClient = client;
            renderDashboardSummary(root, g(data, "summary", {}));
            renderDashboardShelvesLocal(root, client, g(data, "libraries", []) || []);
            scheduleViewportResync();
        } catch (err) {
            const sh = root.querySelector("#lumina-dash-shelves");
            if (sh && !dashState.cachedData) {
                sh.innerHTML = `<div class="lumina-banner lumina-banner-err">${esc(t("loadDashErr", err.message))}</div>`;
            }
        }
    }

    function renderDashboardSummary(root, sum) {
        sum = Object.assign({}, sum);
        const live = dashState.lastActiveData;
        if (live) {
            ["introRunning", "introPercent", "introStatusText", "subtitleRunning", "subtitlePercent", "subtitleStatusText", "subtitleAutoCount"].forEach((key) => {
                const value = g(live, key, undefined);
                if (value !== undefined) sum[key] = value;
            });
        }
        const introRunning = !!g(sum, "introRunning", false);
        const introPct = Math.max(0, Math.min(100, Number(g(sum, "introPercent", 0)) || 0));
        const subRunning = !!g(sum, "subtitleRunning", false);
        const subPct = Math.max(0, Math.min(100, Number(g(sum, "subtitlePercent", 0)) || 0));
        const subAuto = Number(g(sum, "subtitleAutoCount", 0)) || 0;
        const searchIdx = !!g(sum, "searchIndexing", false);

        dashState.introRunning = introRunning;
        dashState.searchIndexing = searchIdx;

        const top = root.querySelector("#lumina-dash-top");
        if (top) {
            setHtmlIfChanged(top, `<div class="lumina-top-grid">
  <div class="lumina-stat-card">
    <div class="lumina-stat-head">
      <span>${esc(t("dashIntroTitle"))}</span>
      <span class="lumina-badge ${introRunning ? "lumina-b-accent" : ""}">${esc(introRunning ? introPct + "%" : t("dashReady"))}</span>
    </div>
    <div class="lumina-stat-text" title="${esc(g(sum, "introStatusText", ""))}">${esc(g(sum, "introStatusText", t("dashIdle")))}</div>
  </div>
  <div class="lumina-stat-card">
    <div class="lumina-stat-head">
      <span>${esc(t("dashSubTitle"))}</span>
      <span class="lumina-badge ${subRunning || subAuto > 0 ? "lumina-b-accent" : ""}">${esc(subRunning ? subPct + "%" : t("dashAutoCount", subAuto))}</span>
    </div>
    <div class="lumina-stat-text" title="${esc(g(sum, "subtitleStatusText", ""))}">${esc(g(sum, "subtitleStatusText", t("dashIdle")))}</div>
  </div>
  <div class="lumina-stat-card">
    <div class="lumina-stat-head">
      <span>${esc(t("dashSearchTitle"))}</span>
      <span class="lumina-badge ${searchIdx ? "lumina-b-accent" : ""}">${esc(searchIdx ? t("dashIndexing") : t("dashReady"))}</span>
    </div>
    <div class="lumina-stat-text" title="${esc(g(sum, "searchStatusText", ""))}">${esc(g(sum, "searchStatusText", t("dashReady")))}</div>
  </div>
</div>`);
        }
        syncDashboardActionButtons(root);
    }

    function renderDashboardShelvesLocal(root, client, libs) {
        const container = root.querySelector("#lumina-dash-shelves");
        if (!container) return;
        syncDashboardLibrarySelect(root, libs);
        if (!libs.length) {
            container.innerHTML = `<div class="lumina-shelf"><div class="lumina-empty">${esc(t("emptyShelves"))}</div></div>`;
            return;
        }

        const ps = getEffectiveDashPageSize();
        const psMode = String(dashState.pageSizeMode || "auto");
        const autoN = Math.max(6, Number(dashState.autoPageSize) || 8);
        const ph = placeholderSvg();
        const q = (dashState.searchQuery || "").trim().toLowerCase();
        const selLib = dashState.selectedLibrary || "ALL";

        const filteredLibs = libs
            .filter((lib) => selLib === "ALL" || String(g(lib, "libraryId", "")) === selLib)
            .map((lib) => {
                const rawSeries = g(lib, "series", []) || [];
                const matched = q
                    ? rawSeries.filter((s) => String(g(s, "seriesName", "")).toLowerCase().indexOf(q) >= 0)
                    : rawSeries;
                return { lib, matched };
            })
            .filter((entry) => !q || entry.matched.length > 0);

        if (!filteredLibs.length) {
            container.innerHTML = `<div class="lumina-shelf"><div class="lumina-empty"><div>${esc(t("dashNoMatch"))}</div><div class="lumina-empty-actions"><button type="button" class="lumina-btn lumina-btn-sm" id="lumina-dash-reset-filter">${esc(t("btnResetFilter"))}</button></div></div></div>`;
            const resetBtn = container.querySelector("#lumina-dash-reset-filter");
            if (resetBtn) {
                resetBtn.addEventListener("click", () => {
                    dashState.searchQuery = "";
                    dashState.selectedLibrary = "ALL";
                    dashState.libPages = {};
                    const sEl = root.querySelector("#lumina-dash-search");
                    if (sEl) sEl.value = "";
                    const lEl = root.querySelector("#lumina-dash-lib-filter");
                    if (lEl) lEl.value = "ALL";
                    renderDashboardShelvesLocal(root, client, libs);
                });
            }
            return;
        }

        container.innerHTML = filteredLibs
            .map(({ lib, matched }) => {
                const libId = String(g(lib, "libraryId", ""));
                const allSeries = matched;
                const totalSeries = q ? allSeries.length : Number(g(lib, "totalSeries", allSeries.length)) || allSeries.length;
                const totalPages = Math.max(1, Math.ceil(allSeries.length / ps));
                const page = Math.max(1, Math.min(totalPages, Number(dashState.libPages[libId] || 1)));
                dashState.libPages[libId] = page;
                const series = allSeries.slice((page - 1) * ps, page * ps);

                const cardsHtml = series
                    .map((s) => {
                        const sid = g(s, "seriesId");
                        const sname = g(s, "seriesName", "");
                        const img = posterUrl(client, sid, g(s, "primaryImageTag"));
                        const pct = Math.max(0, Math.min(100, Number(g(s, "introPercent", 0)) || 0));
                        const autoOn = !!g(s, "subtitleAutoEnabled", false);
                        const active = !!g(s, "isActive", false);
                        const extCnt = Number(g(s, "subtitleExternalCount", 0)) || 0;
                        const embCnt = Number(g(s, "subtitleEmbeddedCount", 0)) || 0;
                        const srcCnt = Number(g(s, "subtitleSourceCount", extCnt + embCnt)) || 0;
                        const transCnt = Number(g(s, "subtitleTranslatedCount", 0)) || 0;
                        const subSummary =
                            extCnt > 0 && embCnt > 0
                                ? t("cardSubBoth", srcCnt, extCnt, embCnt, transCnt)
                                : embCnt > 0
                                  ? t("cardSubEmb", embCnt, transCnt)
                                  : t("cardSubExt", extCnt, transCnt);
                        return `<div class="lumina-card ${active ? "lumina-card-active" : ""}">
                          <img class="lumina-poster" src="${esc(img)}" loading="lazy" onerror="this.src='${ph}'" alt=""/>
                          <div class="lumina-card-body">
                            <div>
                              <div class="lumina-card-title lumina-ellipsis" title="${esc(sname)}">${esc(sname)}</div>
                              <div class="lumina-bar"><div class="lumina-bar-fill" style="width:${pct}%"></div></div>
                              <div class="lumina-card-meta">${esc(
                                  t("cardIntroMeta", g(s, "analyzedEpisodes", 0), g(s, "totalEpisodes", 0), g(s, "introCount", 0), g(s, "outroCount", 0))
                              )}</div>
                              <div class="lumina-card-meta lumina-ellipsis" title="${esc(subSummary)}">${esc(subSummary)}${
                            active && g(s, "activeText") ? " · " + esc(g(s, "activeText")) : ""
                        }</div>
                            </div>
                            <div class="lumina-card-foot">
                              <button type="button" class="lumina-btn lumina-btn-sm lumina-btn-toggle ${
                                  autoOn ? "lumina-toggle-on" : ""
                              }" data-toggle-auto="${esc(sid)}" data-enabled="${autoOn ? "1" : "0"}">${
                            autoOn ? ICONS.check : ""
                        }<span>${esc(autoOn ? t("autoOn") : t("autoOff"))}</span></button>
                              <button type="button" class="lumina-btn lumina-btn-sm lumina-btn-detail" data-ep-detail="${esc(
                                  sid
                              )}" data-ep-name="${esc(sname)}">${ICONS.list}<span>${esc(t("btnEpDetail"))}</span></button>
                            </div>
                          </div>
                        </div>`;
                    })
                    .join("");

                const showPager = totalPages > 1 || allSeries.length > 6;
                const pagerHtml = showPager
                    ? `<div class="lumina-pager">
      ${
          totalPages > 1
              ? `<button type="button" class="lumina-btn lumina-btn-sm" data-lib-prev="${esc(libId)}" ${page <= 1 ? "disabled" : ""}>${
                    ICONS.prev
                }<span>${esc(t("btnPrev"))}</span></button>
      <span class="lumina-pager-label">${esc(t("pageLabel", page, totalPages))}</span>
      <button type="button" class="lumina-btn lumina-btn-sm" data-lib-next="${esc(libId)}" ${page >= totalPages ? "disabled" : ""}><span>${esc(
                    t("btnNext")
                )}</span>${ICONS.next}</button>`
              : ""
      }
      <select class="lumina-select lumina-select-sm" data-page-size="1" title="${esc(t("pageSizeTitle"))}">
        <option value="auto"${psMode === "auto" ? " selected" : ""}>${esc(t("perPageAutoVal", autoN))}</option>
        <option value="6"${psMode === "6" ? " selected" : ""}>${esc(t("perPage", 6))}</option>
        <option value="8"${psMode === "8" ? " selected" : ""}>${esc(t("perPage", 8))}</option>
        <option value="12"${psMode === "12" ? " selected" : ""}>${esc(t("perPage", 12))}</option>
        <option value="16"${psMode === "16" ? " selected" : ""}>${esc(t("perPage", 16))}</option>
        <option value="24"${psMode === "24" ? " selected" : ""}>${esc(t("perPage", 24))}</option>
      </select>
    </div>`
                    : "";

                return `<div class="lumina-shelf" data-lib-id="${esc(libId)}">
  <div class="lumina-shelf-head">
    <div class="lumina-shelf-title">
      <span>${esc(g(lib, "libraryName", ""))}</span>
      <span class="lumina-badge lumina-b-accent">${g(lib, "percent", 0)}%</span>
      <span class="lumina-shelf-stats">${esc(
          t(
              "libStats",
              totalSeries,
              g(lib, "analyzedEpisodes", 0),
              g(lib, "totalEpisodes", 0),
              g(lib, "introCount", 0),
              g(lib, "outroCount", 0),
              g(lib, "translatedSubtitlesCount", 0)
          )
      )}</span>
    </div>
    ${pagerHtml}
  </div>
  <div class="lumina-cards">${cardsHtml}</div>
</div>`;
            })
            .join("");

        container.querySelectorAll("[data-lib-prev]").forEach((btn) => {
            btn.addEventListener("click", () => {
                const id = btn.getAttribute("data-lib-prev");
                dashState.libPages[id] = Math.max(1, (dashState.libPages[id] || 1) - 1);
                renderDashboardShelvesLocal(root, client, libs);
            });
        });
        container.querySelectorAll("[data-lib-next]").forEach((btn) => {
            btn.addEventListener("click", () => {
                const id = btn.getAttribute("data-lib-next");
                dashState.libPages[id] = (dashState.libPages[id] || 1) + 1;
                renderDashboardShelvesLocal(root, client, libs);
            });
        });
        container.querySelectorAll("[data-page-size]").forEach((sel) => {
            sel.addEventListener("change", () => {
                dashState.pageSizeMode = sel.value || "auto";
                dashState.libPages = {};
                renderDashboardShelvesLocal(root, client, libs);
            });
        });
        container.querySelectorAll("[data-toggle-auto]").forEach((btn) => {
            btn.addEventListener("click", async () => {
                const sid = Number(btn.getAttribute("data-toggle-auto"));
                const next = btn.getAttribute("data-enabled") !== "1";
                btn.disabled = true;
                try {
                    await apiFetch("LuminaEmby/Subtitles/ToggleAutoSeries", {
                        method: "POST",
                        body: { SeriesId: sid, Enabled: next }
                    });
                    libs.forEach((l) => {
                        (g(l, "series", []) || []).forEach((s) => {
                            if (Number(g(s, "seriesId")) === sid) {
                                s.SubtitleAutoEnabled = next;
                                s.subtitleAutoEnabled = next;
                            }
                        });
                    });
                    renderDashboardShelvesLocal(root, client, libs);
                    refreshDashboardData(false);
                } catch (err) {
                    showToast(t("toggleAutoErr", err.message), true);
                    btn.disabled = false;
                }
            });
        });
        container.querySelectorAll("[data-ep-detail]").forEach((btn) => {
            btn.addEventListener("click", () => {
                openSeriesEpisodesModal(
                    btn.getAttribute("data-ep-detail"),
                    btn.getAttribute("data-ep-name"),
                    () => refreshDashboardData(true)
                );
            });
        });
    }

    // ==================== 8. Logs ====================
    const logsState = {
        mountedEl: null,
        mountedContainer: null,
        category: "ALL",
        result: "ALL",
        search: "",
        page: 1,
        pageSize: 20
    };

    function renderLogsSkeleton(root) {
        root.innerHTML = `
<div class="lumina-shell-head">
  <div class="lumina-logs-bar">
    <div class="lumina-logs-filters">
      <select id="lumina-log-cat" class="lumina-select">
        <option value="ALL">${esc(t("logCatAll"))}</option>
        <option value="IntroSkip">${esc(t("logCatIntro"))}</option>
        <option value="Subtitle">${esc(t("logCatSub"))}</option>
        <option value="Search">${esc(t("logCatSearch"))}</option>
      </select>
      <select id="lumina-log-res" class="lumina-select">
        <option value="ALL">${esc(t("logResAll"))}</option>
        <option value="Success">${esc(t("logResSuccess"))}</option>
        <option value="Failed">${esc(t("logResFailed"))}</option>
        <option value="Skipped">${esc(t("logResSkipped"))}</option>
        <option value="Cancelled">${esc(t("logResCancelled"))}</option>
      </select>
      <input id="lumina-log-q" class="lumina-input lumina-logs-search" type="search" placeholder="${esc(t("logSearchPlaceholder"))}"/>
      <button type="button" class="lumina-btn lumina-btn-primary" id="lumina-log-search">${ICONS.search}<span>${esc(t("btnQuery"))}</span></button>
    </div>
    <div class="lumina-logs-actions">
      <button type="button" class="lumina-btn" id="lumina-log-refresh">${ICONS.refresh}<span>${esc(t("btnRefresh"))}</span></button>
      <button type="button" class="lumina-btn lumina-btn-danger" id="lumina-log-clear">${ICONS.trash}<span>${esc(t("btnClearLogs"))}</span></button>
    </div>
  </div>
</div>
<div class="lumina-table-wrap" id="lumina-logs-table"><div class="lumina-empty">${esc(t("logLoading"))}</div></div>
<div class="lumina-shell-foot lumina-logs-footer">
  <span class="lumina-logs-summary" id="lumina-logs-summary"></span>
  <div class="lumina-pager" id="lumina-logs-pager"></div>
</div>`;

        isolateWheelScroll(root);

        const catEl = root.querySelector("#lumina-log-cat");
        const resEl = root.querySelector("#lumina-log-res");
        const qEl = root.querySelector("#lumina-log-q");
        catEl.value = logsState.category;
        resEl.value = logsState.result;
        qEl.value = logsState.search;

        const doQuery = (resetPage) => {
            logsState.category = catEl.value;
            logsState.result = resEl.value;
            logsState.search = qEl.value.trim();
            if (resetPage) logsState.page = 1;
            refreshLogsData();
        };

        catEl.addEventListener("change", () => doQuery(true));
        resEl.addEventListener("change", () => doQuery(true));
        qEl.addEventListener("keydown", (e) => {
            if (e.key === "Enter") {
                e.preventDefault();
                doQuery(true);
            }
        });
        root.querySelector("#lumina-log-search").addEventListener("click", () => doQuery(true));
        root.querySelector("#lumina-log-refresh").addEventListener("click", () => doQuery(false));
        root.querySelector("#lumina-log-clear").addEventListener("click", async () => {
            if (!window.confirm(t("logConfirmClear"))) return;
            try {
                await apiFetch("LuminaEmby/Logs/Clear", { method: "POST" });
                showToast(t("toastLogsCleared"));
                logsState.page = 1;
                refreshLogsData();
            } catch (err) {
                showToast(t("toastLogsClearErr", err.message), true);
            }
        });
    }

    async function mountLogs(pageEl) {
        injectStyles();
        refreshCurrentLang();
        const formHost =
            pageEl.querySelector("form.genericEditForm") ||
            pageEl.querySelector(".genericEditContainer") ||
            pageEl.querySelector(".genericEditForm") ||
            pageEl.querySelector("form");
        if (!formHost || !formHost.parentNode) return;

        let root = pageEl.querySelector("#lumina-logs-root");
        if (root && logsState.mountedEl === root) {
            applyThemeClass(root);
            syncViewportShell(pageEl, root, "logs");
            return;
        }

        formHost.classList.add("lumina-genericui-hidden");
        if (!root) {
            root = document.createElement("div");
            root.id = "lumina-logs-root";
            root.className = "lumina-root lumina-shell lumina-logs-shell";
            formHost.parentNode.insertBefore(root, formHost);
        } else {
            root.classList.add("lumina-root", "lumina-shell", "lumina-logs-shell");
        }
        applyThemeClass(root);
        logsState.mountedEl = root;
        logsState.mountedContainer = pageEl;

        renderLogsSkeleton(root);
        syncViewportShell(pageEl, root, "logs");
        scheduleViewportResync();
        await refreshLogsData();
        scheduleViewportResync();
    }

    async function refreshLogsData() {
        const root = logsState.mountedEl;
        if (!root || !isVisible(root)) return;
        applyThemeClass(root);
        const wrap = root.querySelector("#lumina-logs-table");
        const pager = root.querySelector("#lumina-logs-pager");
        const summaryEl = root.querySelector("#lumina-logs-summary");
        try {
            const data = await apiFetch("LuminaEmby/Logs", {
                query: {
                    category: logsState.category,
                    result: logsState.result,
                    search: logsState.search,
                    page: logsState.page,
                    pageSize: logsState.pageSize
                }
            });
            const items = g(data, "items", []) || [];
            const page = Number(g(data, "page", 1)) || 1;
            const totalPages = Math.max(1, Number(g(data, "totalPages", 1)) || 1);
            const totalCount = Number(g(data, "totalCount", 0)) || 0;
            logsState.page = page;

            if (!items.length) {
                wrap.innerHTML = `<div class="lumina-empty">${esc(t("logEmpty"))}</div>`;
            } else {
                const thTime = esc(t("thTime"));
                const thModule = esc(t("thModule"));
                const thTarget = esc(t("thTarget"));
                const thContent = esc(t("thContent"));
                const thResult = esc(t("thResult"));
                const thDuration = esc(t("thDuration"));
                wrap.innerHTML = `<table class="lumina-table">
<thead><tr><th>${thTime}</th><th>${thModule}</th><th>${thTarget}</th><th>${thContent}</th><th>${thResult}</th><th style="text-align:right">${thDuration}</th></tr></thead>
<tbody>${items
                    .map((it) => {
                        const res = String(g(it, "result", ""));
                        const badgeCls =
                            res === "Success" ? "lumina-b-accent" : res === "Failed" ? "lumina-b-danger" : "";
                        const target = [g(it, "seriesName", ""), g(it, "episodeLabel", "")].filter(Boolean).join(" · ") || "-";
                        return `<tr>
                          <td class="lumina-td-muted" data-label="${thTime}">${esc(g(it, "createdAtText", ""))}</td>
                          <td class="lumina-td-nowrap" data-label="${thModule}"><span class="lumina-badge">${esc(
                              g(it, "categoryLabel") || g(it, "category", "")
                          )}</span></td>
                          <td class="lumina-td-target" data-label="${thTarget}">${esc(target)}</td>
                          <td class="lumina-td-content" data-label="${thContent}">${esc(g(it, "content", ""))}</td>
                          <td class="lumina-td-nowrap" data-label="${thResult}"><span class="lumina-badge ${badgeCls}">${esc(
                              g(it, "resultLabel") || res
                          )}</span></td>
                          <td class="lumina-td-dur" data-label="${thDuration}">${esc(fmtDuration(g(it, "durationMs", 0)))}</td>
                        </tr>`;
                    })
                    .join("")}</tbody></table>`;
                wrap.scrollTop = 0;
            }

            if (summaryEl) {
                summaryEl.textContent = t("logSummaryCount", totalCount, page, totalPages);
            }

            const lps = Number(logsState.pageSize) || 20;
            pager.innerHTML = `
<select id="lumina-log-pagesize" class="lumina-select lumina-select-sm" title="${esc(t("pageSizeTitle"))}">
  <option value="15"${lps === 15 ? " selected" : ""}>${esc(t("logPerPage", 15))}</option>
  <option value="20"${lps === 20 ? " selected" : ""}>${esc(t("logPerPage", 20))}</option>
  <option value="30"${lps === 30 ? " selected" : ""}>${esc(t("logPerPage", 30))}</option>
  <option value="50"${lps === 50 ? " selected" : ""}>${esc(t("logPerPage", 50))}</option>
</select>
<button type="button" class="lumina-btn lumina-btn-sm" id="lumina-log-prev" ${page <= 1 ? "disabled" : ""}>${ICONS.prev}<span>${esc(t("btnPrev"))}</span></button>
<button type="button" class="lumina-btn lumina-btn-sm" id="lumina-log-next" ${page >= totalPages ? "disabled" : ""}><span>${esc(t("btnNext"))}</span>${ICONS.next}</button>`;
            const psSel = pager.querySelector("#lumina-log-pagesize");
            if (psSel) {
                psSel.addEventListener("change", () => {
                    logsState.pageSize = Number(psSel.value) || 20;
                    logsState.page = 1;
                    refreshLogsData();
                });
            }
            pager.querySelector("#lumina-log-prev").addEventListener("click", () => {
                if (logsState.page > 1) {
                    logsState.page--;
                    refreshLogsData();
                }
            });
            pager.querySelector("#lumina-log-next").addEventListener("click", () => {
                if (logsState.page < totalPages) {
                    logsState.page++;
                    refreshLogsData();
                }
            });
        } catch (err) {
            wrap.innerHTML = `<div class="lumina-banner lumina-banner-err">${esc(t("logLoadErr", err.message))}</div>`;
        }
    }

    // ==================== 9. Fluid Viewport, Bounded Scroll & Settings Enhancer ====================
    const viewportState = {
        activeTab: null,
        activeShell: null,
        activeMode: null,
        resizeObserver: null,
        observedEls: new Set(),
        rafId: 0,
        resyncTimers: [],
        isApplying: false,
        managedFluid: new Set(),
        managedNoMargin: new Set(),
        managedPages: new Set(),
        managedLocked: new Set(),
        managedSliders: new Set(),
        managedPadX: new Set(),
        managedPadR: new Set(),
        managedTabs: new Set(),
        managedWideTabs: new Set(),
        managedSettingsTabs: new Set(),
        managedSettingsShells: new Set()
    };

    function hasFocusedSettingsSelect(container) {
        const focused = document.activeElement;
        return !!(container && focused && focused.tagName === "SELECT" && container.contains(focused));
    }

    function isolateWheelScroll(el) {
        if (!el || el.dataset.luminaWheelBound === "1") return;
        el.dataset.luminaWheelBound = "1";
        el.addEventListener(
            "wheel",
            (e) => {
                e.stopPropagation();
            },
            { passive: true }
        );
    }

    function setStylePropIfChanged(el, prop, val) {
        if (!el) return;
        const cur = el.style.getPropertyValue(prop);
        if (val === "" || val === null || val === undefined) {
            if (cur) el.style.removeProperty(prop);
        } else if (cur !== val) {
            el.style.setProperty(prop, val);
        }
    }

    function setAttrIfChanged(el, attr, val) {
        if (!el) return;
        if (el.getAttribute(attr) !== val) {
            el.setAttribute(attr, val);
        }
    }

    function syncClassSet(managedSet, nextSet, clsName) {
        managedSet.forEach((el) => {
            if (!nextSet.has(el)) {
                if (el && el.classList) el.classList.remove(clsName);
                managedSet.delete(el);
            }
        });
        nextSet.forEach((el) => {
            if (el && el.classList && !el.classList.contains(clsName)) {
                el.classList.add(clsName);
            }
            managedSet.add(el);
        });
    }

    function clearResyncTimers() {
        viewportState.resyncTimers.forEach((id) => clearTimeout(id));
        viewportState.resyncTimers = [];
        if (viewportState.rafId) {
            cancelAnimationFrame(viewportState.rafId);
            viewportState.rafId = 0;
        }
    }

    function disconnectResizeObserver() {
        if (viewportState.resizeObserver) {
            try {
                viewportState.resizeObserver.disconnect();
            } catch (_) {}
        }
        viewportState.observedEls.clear();
    }

    let domObserver = null;

    function withObserverPaused(fn) {
        const prev = viewportState.isApplying;
        viewportState.isApplying = true;
        try {
            return fn();
        } finally {
            if (!prev) {
                if (domObserver) {
                    try {
                        domObserver.takeRecords();
                    } catch (_) {}
                }
                viewportState.isApplying = false;
            }
        }
    }

    function releaseAllLayoutHosts() {
        clearResyncTimers();
        disconnectResizeObserver();
        withObserverPaused(() => {
            const empty = new Set();
            syncClassSet(viewportState.managedFluid, empty, "lumina-fluid-ancestor");
            syncClassSet(viewportState.managedNoMargin, empty, "lumina-fluid-nomargin");
            syncClassSet(viewportState.managedPages, empty, "lumina-page-host");
            syncClassSet(viewportState.managedLocked, empty, "lumina-scroll-locked");
            syncClassSet(viewportState.managedSliders, empty, "lumina-slider-reset");
            syncClassSet(viewportState.managedPadX, empty, "lumina-slider-pad-x");
            syncClassSet(viewportState.managedPadR, empty, "lumina-slider-pad-r");
            syncClassSet(viewportState.managedTabs, empty, "lumina-active-tab");
            syncClassSet(viewportState.managedWideTabs, empty, "lumina-mode-wide");
            syncClassSet(viewportState.managedSettingsTabs, empty, "lumina-mode-settings");

            viewportState.managedSettingsShells.forEach((el) => {
                if (el && el.classList) {
                    el.classList.remove("lumina-settings-shell", "lumina-light");
                    el.style.removeProperty("--lm-shell-height");
                    el.style.removeProperty("--lm-top-offset");
                    el.removeAttribute("data-lm-w");
                    el.removeAttribute("data-lm-h");
                }
            });
            viewportState.managedSettingsShells.clear();

            if (viewportState.activeShell) {
                viewportState.activeShell.style.removeProperty("--lm-top-offset");
            }

            viewportState.activeTab = null;
            viewportState.activeShell = null;
            viewportState.activeMode = null;
        });
    }

    function measureEmbyChromeBounds() {
        const vh = window.innerHeight || document.documentElement.clientHeight || 800;
        let headerBottom = 0;
        let bottomReserve = 0;

        document.querySelectorAll(".skinHeader, .headerTabs, .viewMenuBar, .sectionTabs").forEach((el) => {
            if (!isVisible(el)) return;
            const rect = el.getBoundingClientRect();
            if (rect.height <= 0 || rect.height > vh * 0.45) return;
            if (rect.top >= -8 && rect.top < 160) {
                const pos = window.getComputedStyle(el).position;
                if (
                    pos === "fixed" ||
                    pos === "sticky" ||
                    el.classList.contains("skinHeader") ||
                    el.classList.contains("headerTabs")
                ) {
                    headerBottom = Math.max(headerBottom, rect.bottom);
                }
            }
        });

        document.querySelectorAll(".nowPlayingBar, .footerBar, .videoOsdBottom").forEach((el) => {
            if (!isVisible(el)) return;
            const rect = el.getBoundingClientRect();
            if (rect.height <= 0 || rect.height > 140) return;
            if (rect.top > vh * 0.5 && rect.bottom >= vh - 6) {
                bottomReserve = Math.max(bottomReserve, vh - rect.top);
            }
        });

        return { headerBottom, bottomReserve };
    }

    function measureExternalFooterHeight(tabEl, shellEl) {
        if (!tabEl || !shellEl) return 0;
        let maxH = 0;
        const shellRect = shellEl.getBoundingClientRect();
        tabEl.querySelectorAll(".formDialogFooter, .pageBottom, .buttonBar").forEach((el) => {
            if (!isVisible(el) || shellEl.contains(el)) return;
            const r = el.getBoundingClientRect();
            if (r.height > 0 && r.height < 160 && r.top >= shellRect.top) {
                maxH += r.height;
            }
        });
        return maxH;
    }

    function ensureResizeObservers(shellEl) {
        if (typeof ResizeObserver !== "function" || !shellEl) return;
        if (!viewportState.resizeObserver) {
            viewportState.resizeObserver = new ResizeObserver(() => {
                if (viewportState.isApplying) return;
                scheduleViewportResync(true);
            });
        }
        const targets = [
            document.documentElement,
            shellEl.parentElement,
            document.querySelector(".mainDrawer"),
            document.querySelector(".skinHeader")
        ].filter(Boolean);

        const nextObserved = new Set(targets);
        viewportState.observedEls.forEach((el) => {
            if (!nextObserved.has(el)) {
                try {
                    viewportState.resizeObserver.unobserve(el);
                } catch (_) {}
                viewportState.observedEls.delete(el);
            }
        });
        targets.forEach((el) => {
            if (!viewportState.observedEls.has(el)) {
                try {
                    viewportState.resizeObserver.observe(el);
                    viewportState.observedEls.add(el);
                } catch (_) {}
            }
        });
    }

    function scheduleViewportResync(immediateRafOnly) {
        if (viewportState.rafId) cancelAnimationFrame(viewportState.rafId);
        viewportState.rafId = requestAnimationFrame(() => {
            viewportState.rafId = 0;
            if (viewportState.activeShell && isVisible(viewportState.activeShell)) {
                syncViewportShell(viewportState.activeTab, viewportState.activeShell, viewportState.activeMode);
            }
        });
        if (!immediateRafOnly) {
            viewportState.resyncTimers.forEach((id) => clearTimeout(id));
            viewportState.resyncTimers = [
                setTimeout(() => {
                    if (viewportState.activeShell && isVisible(viewportState.activeShell)) {
                        syncViewportShell(viewportState.activeTab, viewportState.activeShell, viewportState.activeMode);
                    }
                }, 180)
            ];
        }
    }

    function syncViewportShell(tabContainer, shellEl, mode) {
        if (!shellEl || !isVisible(shellEl)) return;
        // Moving a focused native select's ancestors dismisses/reopens its popup on Chromium.
        // Defer layout until focusout; never reset margins or repaint options while it is in use.
        if (mode === "settings" && viewportState.activeShell === shellEl && hasFocusedSettingsSelect(shellEl)) return;
        withObserverPaused(() => {
            viewportState.activeTab = tabContainer || shellEl.closest(".tabContent, .view, .page");
            viewportState.activeShell = shellEl;
            viewportState.activeMode = mode;

            const nextFluid = new Set();
            const nextNoMargin = new Set();
            const nextPages = new Set();
            const nextLocked = new Set();
            const nextSliders = new Set();
            const nextPadX = new Set();
            const nextPadR = new Set();
            const nextTabs = new Set();
            const nextWideTabs = new Set();
            const nextSettingsTabs = new Set();

            if (viewportState.activeTab) {
                nextTabs.add(viewportState.activeTab);
                if (mode === "settings") nextSettingsTabs.add(viewportState.activeTab);
                else nextWideTabs.add(viewportState.activeTab);
            }

            if (mode === "settings") {
                if (!shellEl.classList.contains("lumina-settings-shell")) {
                    shellEl.classList.add("lumina-settings-shell");
                }
                applyThemeClass(shellEl);
                isolateWheelScroll(shellEl);
                viewportState.managedSettingsShells.add(shellEl);
            }

            // Walk every ancestor inside Emby's view/page and dynamically unlock width & lock outer vertical scrollers
            const pageRoot = shellEl.closest(".view, .page");
            let cur = shellEl.parentElement;
            let depth = 0;
            while (cur && depth < 18) {
                if (
                    cur === document.body ||
                    cur === document.documentElement ||
                    cur.classList.contains("mainAnimatedPages") ||
                    cur.classList.contains("skinBody")
                ) {
                    break;
                }

                const cs = window.getComputedStyle(cur);
                const isPageNode = cur === pageRoot || cur.classList.contains("view") || cur.classList.contains("page");
                const padL = parseFloat(cs.paddingLeft) || 0;
                const marL = parseFloat(cs.marginLeft) || 0;
                const leftPx = cs.position !== "static" ? parseFloat(cs.left) || 0 : 0;
                const hasDrawerOffset = padL >= 140 || marL >= 140 || leftPx >= 140;

                if (isPageNode || hasDrawerOffset) {
                    // Never clobber Emby's docked sidebar drawer left offset
                    nextPages.add(cur);
                } else {
                    nextFluid.add(cur);
                    nextNoMargin.add(cur);
                }

                if (cur.classList.contains("scrollSlider") || cur.classList.contains("scrollSliderY")) {
                    nextSliders.add(cur);
                    if (hasDrawerOffset) nextPadR.add(cur);
                    else nextPadX.add(cur);
                }

                const isEmbyScroller =
                    cur.getAttribute("is") === "emby-scroller" ||
                    cur.classList.contains("scrollFrameY") ||
                    cur.classList.contains("scrollY") ||
                    cs.overflowY === "auto" ||
                    cs.overflowY === "scroll";

                if (isEmbyScroller) {
                    nextLocked.add(cur);
                    if (cur.scrollTop !== 0) cur.scrollTop = 0;
                }

                if (isPageNode) break;
                cur = cur.parentElement;
                depth++;
            }

            syncClassSet(viewportState.managedFluid, nextFluid, "lumina-fluid-ancestor");
            syncClassSet(viewportState.managedNoMargin, nextNoMargin, "lumina-fluid-nomargin");
            syncClassSet(viewportState.managedPages, nextPages, "lumina-page-host");
            syncClassSet(viewportState.managedLocked, nextLocked, "lumina-scroll-locked");
            syncClassSet(viewportState.managedSliders, nextSliders, "lumina-slider-reset");
            syncClassSet(viewportState.managedPadX, nextPadX, "lumina-slider-pad-x");
            syncClassSet(viewportState.managedPadR, nextPadR, "lumina-slider-pad-r");
            syncClassSet(viewportState.managedTabs, nextTabs, "lumina-active-tab");
            syncClassSet(viewportState.managedWideTabs, nextWideTabs, "lumina-mode-wide");
            syncClassSet(viewportState.managedSettingsTabs, nextSettingsTabs, "lumina-mode-settings");

            const { headerBottom, bottomReserve } = measureEmbyChromeBounds();
            let rect = shellEl.getBoundingClientRect();
            const previousOffset = parseFloat(shellEl.style.getPropertyValue("--lm-top-offset")) || 0;
            const naturalTop = rect.top - previousOffset;
            const nextOffset = headerBottom > 0 ? Math.max(0, Math.ceil(headerBottom + 6 - naturalTop)) : 0;
            if (nextOffset !== previousOffset) {
                setStylePropIfChanged(shellEl, "--lm-top-offset", nextOffset ? nextOffset + "px" : "");
                rect = shellEl.getBoundingClientRect();
            }

            const vh = window.innerHeight || document.documentElement.clientHeight || 800;
            const extFooterH = mode === "settings" ? measureExternalFooterHeight(viewportState.activeTab, shellEl) : 0;
            const bottomGap = window.innerWidth <= 640 ? 8 : 14;
            const effectiveTop = Math.max(rect.top, headerBottom > 0 ? headerBottom + 6 : 0);
            const availH = Math.max(180, Math.floor(vh - effectiveTop - extFooterH - bottomReserve - bottomGap));

            const prevH = parseFloat(shellEl.style.getPropertyValue("--lm-shell-height")) || 0;
            if (Math.abs(availH - prevH) >= 2) {
                setStylePropIfChanged(shellEl, "--lm-shell-height", availH + "px");
            }

            const shellW = Math.round(rect.width || shellEl.clientWidth || window.innerWidth || 1024);
            const wTier = shellW < 560 ? "xs" : shellW < 780 ? "sm" : shellW < 1180 ? "md" : shellW < 1480 ? "lg" : "xl";
            const hTier = availH < 540 ? "short" : availH < 820 ? "normal" : "tall";
            setAttrIfChanged(shellEl, "data-lm-w", wTier);
            setAttrIfChanged(shellEl, "data-lm-h", hTier);

            if (mode === "settings") {
                layoutSettingsForm(shellEl);
            } else if (mode === "dashboard" && dashState.pageSizeMode === "auto") {
                const nextAuto = computeAutoDashPageSize(shellW, availH);
                if (nextAuto !== dashState.autoPageSize) {
                    dashState.autoPageSize = nextAuto;
                    if (dashState.cachedData && dashState.cachedClient) {
                        renderDashboardShelvesLocal(
                            shellEl,
                            dashState.cachedClient,
                            g(dashState.cachedData, "libraries", []) || []
                        );
                    }
                }
            }

            ensureResizeObservers(shellEl);
        });
    }

    function findSettingsFieldContainer(formEl) {
        if (!formEl) return null;
        let candidate = formEl;
        for (let step = 0; step < 6; step++) {
            const elemChildren = Array.prototype.filter.call(candidate.children, (ch) => {
                if (ch.tagName === "SCRIPT" || ch.tagName === "STYLE") return false;
                if (ch.tagName === "INPUT" && ch.type === "hidden") return false;
                if (ch.matches(".formDialogFooter, .pageBottom, .buttonBar")) return false;
                const isSubmitOnly =
                    !!ch.querySelector('button[type="submit"], .btnSave, .button-submit') &&
                    !ch.querySelector('input:not([type="hidden"]), select, textarea');
                if (isSubmitOnly) return false;
                return true;
            });
            if (elemChildren.length === 1) {
                const only = elemChildren[0];
                if (
                    !only.matches(".inputContainer, .selectContainer, .checkboxContainer, .textareaContainer") &&
                    only.querySelectorAll("input, select, textarea, button").length >= 2
                ) {
                    candidate = only;
                    continue;
                }
            }
            break;
        }
        return candidate;
    }

    function enhanceMultiselectGrid(itemEl) {
        if (!itemEl) return;
        const explicitList = itemEl.querySelector(".checkboxList, .paperList, [role='listbox']");
        let gridHost = explicitList;
        if (!gridHost) {
            const boxes = itemEl.querySelectorAll('input[type="checkbox"]');
            if (boxes.length >= 2) {
                const firstRow = boxes[0].closest("label, .checkboxContainer, .emby-checkbox-label, div");
                const parent = firstRow && firstRow.parentElement;
                if (parent && parent !== itemEl && parent.querySelectorAll('input[type="checkbox"]').length >= 2) {
                    gridHost = parent;
                }
            }
        }
        if (gridHost && !gridHost.classList.contains("lumina-multiselect-grid")) {
            gridHost.classList.add("lumina-multiselect-grid");
        }
    }

    function layoutSettingsGridContainer(gridRoot, depth) {
        if (!gridRoot || depth > 2) return;
        const children = Array.prototype.filter.call(
            gridRoot.children,
            (ch) => ch.tagName !== "SCRIPT" && ch.tagName !== "STYLE" && !(ch.tagName === "INPUT" && ch.type === "hidden")
        );
        if (children.length < 2) return;

        if (!gridRoot.classList.contains("lumina-settings-grid")) {
            gridRoot.classList.add("lumina-settings-grid");
        }

        let firstSectionMarked = false;
        children.forEach((child, idx) => {
            const hasSubmit =
                child.matches('.formDialogFooter, .pageBottom, .buttonBar, button[type="submit"], .btnSave, .button-submit') ||
                (!!child.querySelector('button[type="submit"], .btnSave, .button-submit') &&
                    !child.querySelector('input:not([type="hidden"]), select, textarea'));

            if (hasSubmit) {
                child.classList.add("lumina-span-full", "lumina-settings-sticky-save");
                return;
            }

            const hasControl = !!child.querySelector("input, select, textarea, button");
            const txt = (child.textContent || "").trim();

            const isSpacer =
                child.classList.contains("spacer") ||
                child.classList.contains("spacerItem") ||
                (!hasControl && txt === "");
            if (isSpacer) {
                child.classList.add("lumina-span-full", "lumina-spacer-compact");
                return;
            }

            const isSectionHead =
                child.matches("h1, h2, h3, .sectionTitle, .captionItem, .mainSubTitle, .editorDescription") ||
                (!hasControl && !!child.querySelector("h1, h2, h3, .sectionTitle, .captionItem"));
            if (isSectionHead) {
                child.classList.add("lumina-span-full", "lumina-section-head");
                if (!firstSectionMarked && idx <= 2) {
                    child.classList.add("lumina-first-section");
                }
                firstSectionMarked = true;
                return;
            }

            // Nested section group (e.g., <fieldset> or .verticalSection holding >= 2 field blocks)
            const nestedFields = child.querySelectorAll(
                ":scope > .inputContainer, :scope > .selectContainer, :scope > .checkboxContainer, :scope > .textareaContainer, :scope > .fldContainer, :scope > .editorField"
            );
            if (nestedFields.length >= 2) {
                child.classList.add("lumina-span-full");
                layoutSettingsGridContainer(child, depth + 1);
                return;
            }

            if (child.querySelector("textarea")) {
                child.classList.add("lumina-span-full");
                return;
            }

            const checkboxCount = child.querySelectorAll('input[type="checkbox"]').length;
            const isMultiSelect =
                checkboxCount >= 2 || !!child.querySelector(".paperList, .checkboxList, .genericList, [role='listbox']");
            if (isMultiSelect) {
                child.classList.add("lumina-span-full");
                enhanceMultiselectGrid(child);
                return;
            }

            const hasInputOrSelect = !!child.querySelector("input, select, textarea");
            const hasButton = child.tagName === "BUTTON" || !!child.querySelector("button[data-data1], .emby-button, button");
            if (hasButton && !hasInputOrSelect) {
                child.classList.add("lumina-span-full", "lumina-settings-action-row");
                return;
            }

            const isStatusRow =
                child.matches(".statusItem, [data-id*='Status']") ||
                (!hasInputOrSelect && !hasButton && !!child.querySelector(".statusItem, .listItem, .listItemBody, .statusText"));
            if (isStatusRow) {
                child.classList.add("lumina-span-full");
            }
        });
    }

    function layoutSettingsForm(formEl) {
        if (!formEl) return;
        const gridRoot = findSettingsFieldContainer(formEl);
        if (gridRoot) {
            layoutSettingsGridContainer(gridRoot, 0);
        }
        // Also dock any submit footer sitting as a direct child of formEl (sibling to gridRoot)
        Array.prototype.forEach.call(formEl.children, (ch) => {
            if (
                ch.matches(".formDialogFooter, .pageBottom, .buttonBar") ||
                (!!ch.querySelector('button[type="submit"], .btnSave, .button-submit') &&
                    !ch.querySelector('input:not([type="hidden"]), select, textarea'))
            ) {
                ch.classList.add("lumina-span-full", "lumina-settings-sticky-save");
            }
        });
    }

    function readGenericEditField(container, propName) {
        if (!container) return undefined;
        const selectors = [
            `[data-id="${propName}"]`,
            `[name="${propName}"]`,
            `[id$="${propName}"]`,
            `[data-property="${propName}"]`
        ];
        for (const sel of selectors) {
            const el = container.querySelector(sel);
            if (!el) continue;
            if (el.tagName === "INPUT" || el.tagName === "SELECT" || el.tagName === "TEXTAREA") {
                return el.type === "checkbox" ? el.checked : el.value;
            }
            const inner = el.querySelector("input, select, textarea");
            if (inner) return inner.type === "checkbox" ? inner.checked : inner.value;
        }
        return undefined;
    }

    function attachInlineTestButton(container, commandId, endpoint, buildPayload) {
        const btn = container.querySelector(`button[data-data1="${commandId}"]`);
        if (!btn || !isVisible(btn)) return;

        const parent = btn.parentElement;
        if (parent) parent.classList.add("lumina-inline-test-wrap");
        let resEl = parent && parent.querySelector(`.lumina-inline-test-res[data-for="${commandId}"]`);
        if (!resEl && parent) {
            resEl = document.createElement("span");
            resEl.className = "lumina-inline-test-res";
            resEl.setAttribute("data-for", commandId);
            resEl.style.display = "none";
            applyThemeClass(resEl);
            if (btn.nextSibling) parent.insertBefore(resEl, btn.nextSibling);
            else parent.appendChild(resEl);
        }

        if (btn.dataset.luminaInlineBound === "1") return;
        btn.dataset.luminaInlineBound = "1";

        btn.addEventListener(
            "click",
            async (e) => {
                e.preventDefault();
                e.stopPropagation();
                e.stopImmediatePropagation();

                refreshCurrentLang();
                if (resEl) {
                    resEl.style.display = "inline-flex";
                    resEl.className = "lumina-inline-test-res";
                    applyThemeClass(resEl);
                    resEl.textContent = t("testPending");
                }
                btn.disabled = true;
                try {
                    const payload = buildPayload(container);
                    const r = await apiFetch(endpoint, { method: "POST", body: payload });
                    const ok = !!g(r, "accepted", false);
                    const msg = g(r, "message", ok ? t("testOk") : t("testFail"));
                    if (resEl) {
                        resEl.style.display = "inline-flex";
                        resEl.className = "lumina-inline-test-res " + (ok ? "lumina-tr-ok" : "lumina-tr-err");
                        applyThemeClass(resEl);
                        resEl.textContent = msg;
                    }
                } catch (err) {
                    if (resEl) {
                        resEl.style.display = "inline-flex";
                        resEl.className = "lumina-inline-test-res lumina-tr-err";
                        applyThemeClass(resEl);
                        resEl.textContent = t("testErrPrefix") + (err && err.message ? err.message : String(err));
                    }
                } finally {
                    btn.disabled = false;
                }
            },
            true
        );
    }

    const subtitleSettingsState = { root: null, container: null, timer: null, inFlight: false, data: null, client: null };

    function unmountSubtitleSettingsProgress() {
        if (subtitleSettingsState.timer) clearInterval(subtitleSettingsState.timer);
        subtitleSettingsState.root = null;
        subtitleSettingsState.container = null;
        subtitleSettingsState.timer = null;
        subtitleSettingsState.inFlight = false;
        subtitleSettingsState.data = null;
    }

    function renderSubtitleSettingsProgress() {
        const { root, container, data, client } = subtitleSettingsState;
        if (!root || !data || hasFocusedSettingsSelect(container)) return;
        const items = (g(data, "items", []) || []).filter((it) => g(it, "taskType", "") === "Subtitle");
        const pct = Math.max(0, Math.min(100, Number(g(data, "subtitlePercent", 0)) || 0));
        setHtmlIfChanged(root, `<div class="lumina-active-head">
          <span class="lumina-dot ${items.length ? "lumina-dot-live" : ""}"></span>
          <span>${esc(t("subSettingsLiveTitle"))}</span>${items.length ? `<span class="lumina-active-pct">${pct}%</span>` : ""}
        </div>
        <div class="lumina-active-summary">${esc(items.length ? subtitleActiveSummary(data) : t("activeIdle"))}</div>
        ${items.length ? `<div class="lumina-active-list">${items.map((it) => renderActiveTaskItemHtml(it, client, placeholderSvg())).join("")}</div>` : ""}`);
    }

    async function refreshSubtitleSettingsProgress() {
        const root = subtitleSettingsState.root;
        if (!root || !isVisible(root)) {
            unmountSubtitleSettingsProgress();
            return;
        }
        if (subtitleSettingsState.inFlight) return;
        subtitleSettingsState.inFlight = true;
        try {
            const client = await getApiClient();
            const data = await apiFetch("LuminaEmby/ActiveTasks");
            if (subtitleSettingsState.root !== root || !isVisible(root)) return;
            subtitleSettingsState.data = data;
            subtitleSettingsState.client = client;
            renderSubtitleSettingsProgress();
        } catch (_) {
        } finally {
            if (subtitleSettingsState.root === root) subtitleSettingsState.inFlight = false;
        }
    }

    function mountSubtitleSettingsProgress(container) {
        const form = container.querySelector("form");
        if (!form || hasFocusedSettingsSelect(container)) return;
        let root = form.querySelector("#lumina-subtitle-active");
        if (root && subtitleSettingsState.root === root) {
            renderSubtitleSettingsProgress();
            return;
        }
        unmountSubtitleSettingsProgress();
        if (!root) {
            root = document.createElement("div");
            root.id = "lumina-subtitle-active";
            root.className = "lumina-root lumina-active-panel lumina-sub-settings-live lumina-span-full";
            const host = findSettingsFieldContainer(form) || form;
            const footer = Array.from(host.children).find((el) => el.matches(".formDialogFooter, .pageBottom, .buttonBar, .lumina-settings-sticky-save"));
            host.insertBefore(root, footer || null);
        }
        applyThemeClass(root);
        setHtmlIfChanged(root, `<div class="lumina-active-idle"><span class="lumina-dot"></span>${esc(t("activeConnecting"))}</div>`);
        subtitleSettingsState.root = root;
        subtitleSettingsState.container = container;
        subtitleSettingsState.timer = setInterval(refreshSubtitleSettingsProgress, 1500);
        refreshSubtitleSettingsProgress();
    }

    function enhanceSubtitleSettings(container) {
        injectStyles();
        if (hasFocusedSettingsSelect(container)) return;
        mountSubtitleSettingsProgress(container);
        attachInlineTestButton(container, "TestSubtitleApi", "LuminaEmby/Subtitles/TestApi", (c) => {
            const budgetRaw = readGenericEditField(c, "SubtitleThinkingBudgetTokens");
            const timeoutRaw = readGenericEditField(c, "SubtitleTimeoutSeconds");
            return {
                SubtitleApiProvider: readGenericEditField(c, "SubtitleApiProvider"),
                SubtitleApiBaseUrl: readGenericEditField(c, "SubtitleApiBaseUrl"),
                SubtitleApiKey: readGenericEditField(c, "SubtitleApiKey"),
                SubtitleModelName: readGenericEditField(c, "SubtitleModelName"),
                SubtitleReasoningEffort: readGenericEditField(c, "SubtitleReasoningEffort"),
                SubtitleThinkingBudgetTokens: budgetRaw !== undefined && budgetRaw !== "" ? Number(budgetRaw) : undefined,
                SubtitleTimeoutSeconds: timeoutRaw !== undefined && timeoutRaw !== "" ? Number(timeoutRaw) : undefined
            };
        });
        attachInlineTestButton(container, "TestExaApi", "LuminaEmby/Subtitles/TestExa", (c) => {
            const maxRaw = readGenericEditField(c, "ExaMaxResults");
            return {
                ExaApiBaseUrl: readGenericEditField(c, "ExaApiBaseUrl"),
                ExaApiKey: readGenericEditField(c, "ExaApiKey"),
                ExaMaxResults: maxRaw !== undefined && maxRaw !== "" ? Number(maxRaw) : undefined
            };
        });
        const form = container.querySelector("form");
        if (form && form.dataset.luminaPermSaveBound !== "1") {
            form.dataset.luminaPermSaveBound = "1";
            const onPermSaved = () => {
                resetSubtitlePermissionCache();
                setTimeout(() => refreshSubtitlePermissions(true), 600);
            };
            form.addEventListener("submit", onPermSaved, true);
            form.addEventListener(
                "click",
                (e) => {
                    if (e.target && e.target.closest('button[type="submit"], .btnSave')) {
                        onPermSaved();
                    }
                },
                true
            );
        }
    }

    function cleanupCustomRootsIn(container) {
        if (!container) return;
        const dr = container.querySelector("#lumina-dashboard-root");
        if (dr) {
            if (dashState.mountedEl === dr) unmountDashboard();
            dr.remove();
        }
        const lr = container.querySelector("#lumina-logs-root");
        if (lr) {
            if (logsState.mountedEl === lr) {
                logsState.mountedEl = null;
                logsState.mountedContainer = null;
            }
            lr.remove();
        }
        container.querySelectorAll(".lumina-genericui-hidden").forEach((el) => {
            el.classList.remove("lumina-genericui-hidden");
        });
    }

    // ==================== 10. Language-Agnostic Page Watcher ====================
    function isVisible(el) {
        return !!(el && el.isConnected && !el.closest(".hide") && el.offsetParent !== null);
    }

    function detectPages() {
        if (viewportState.isApplying) return;
        withObserverPaused(() => {
            const langChanged = refreshCurrentLang();
            syncAllThemeClasses();
            localizePluginTabs();

            if (dashState.mountedEl && !isVisible(dashState.mountedEl)) unmountDashboard();
            if (subtitleSettingsState.root && !isVisible(subtitleSettingsState.root)) unmountSubtitleSettingsProgress();
            if (logsState.mountedEl && !isVisible(logsState.mountedEl)) {
                logsState.mountedEl = null;
                logsState.mountedContainer = null;
            }

            const containers = [];
            const seen = new Set();
            document.querySelectorAll(".tabContent:not(.hide)").forEach((el) => {
                if (isVisible(el) && !seen.has(el)) {
                    seen.add(el);
                    containers.push(el);
                }
            });
            if (containers.length === 0) {
                document.querySelectorAll(".page:not(.hide), .view:not(.hide)").forEach((el) => {
                    if (isVisible(el) && !seen.has(el)) {
                        seen.add(el);
                        containers.push(el);
                    }
                });
            }

            let matchedLuminaTab = false;

            for (let i = 0; i < containers.length; i++) {
                const c = containers[i];
                const subTitleEl = c.querySelector(".mainSubTitle");
                const subTitleText = subTitleEl ? (subTitleEl.textContent || "").trim() : "";

                // Identify tabs strictly by CommandIds / field data-id first (immune to language changes!)
                const isIntroTab =
                    !!c.querySelector('[data-data1="ClearIntroCache"], [data-id="EnableIntroOutroTakeover"]') ||
                    subTitleText === "片头片尾" ||
                    subTitleText === "片頭片尾";

                const isSubtitleTab =
                    !!c.querySelector('[data-data1="TestSubtitleApi"], [data-id="EnableSubtitleTranslation"]') ||
                    subTitleText === "字幕翻译" ||
                    subTitleText === "字幕翻譯";

                const isSearchTab =
                    !!c.querySelector('[data-id="EnableChineseSearch"]') ||
                    subTitleText === "中文搜索" ||
                    subTitleText === "中文搜尋";

                if (isIntroTab || isSubtitleTab || isSearchTab) {
                    matchedLuminaTab = true;
                    cleanupCustomRootsIn(c);
                    localizeGenericUiContainer(c);
                    if (isSubtitleTab) enhanceSubtitleSettings(c);
                    const formHost =
                        c.querySelector("form.genericEditForm") ||
                        c.querySelector("form") ||
                        c.querySelector(".genericEditContainer") ||
                        c.querySelector(".mainContentParent");
                    if (formHost) {
                        const isNewShell = viewportState.activeShell !== formHost || viewportState.activeMode !== "settings";
                        syncViewportShell(c, formHost, "settings");
                        if (isNewShell) scheduleViewportResync(true);
                    }
                    return;
                }

                const isDashboardTab =
                    !!c.querySelector('[data-data1="StopIntroDetection"], [data-data1="DashboardNextPage"]') ||
                    subTitleText === "仪表盘" ||
                    subTitleText === "儀表板";

                if (isDashboardTab) {
                    matchedLuminaTab = true;
                    if (langChanged && dashState.mountedEl) {
                        renderDashboardSkeleton(dashState.mountedEl);
                        syncViewportShell(c, dashState.mountedEl, "dashboard");
                        refreshDashboardData(false);
                        refreshDashboardActive();
                    } else {
                        mountDashboard(c);
                    }
                    return;
                }

                const isLogsTab =
                    !!c.querySelector('[data-data1="ClearLogs"], [data-id="SelectedCategory"]') ||
                    subTitleText === "处理日志" ||
                    subTitleText === "處理記錄";

                if (isLogsTab) {
                    matchedLuminaTab = true;
                    if (langChanged && logsState.mountedEl) {
                        renderLogsSkeleton(logsState.mountedEl);
                        syncViewportShell(c, logsState.mountedEl, "logs");
                        refreshLogsData();
                    } else {
                        mountLogs(c);
                    }
                    return;
                }
            }

            if (
                !matchedLuminaTab &&
                (viewportState.activeShell || viewportState.managedFluid.size > 0 || viewportState.managedLocked.size > 0)
            ) {
                releaseAllLayoutHosts();
            }
        });
    }

    let microScanQueued = false;
    let rafScanQueued = false;
    let deferredScanTimer = 0;
    let lastImmediateRunAt = 0;

    function scheduleDetectImmediate() {
        if (viewportState.isApplying || microScanQueued) return;
        const now = performance.now();
        // Run immediately in a pre-paint microtask on first change; coalesce rapid bursts within the same frame to rAF
        if (now - lastImmediateRunAt < 16) {
            if (!rafScanQueued) {
                rafScanQueued = true;
                requestAnimationFrame(() => {
                    rafScanQueued = false;
                    lastImmediateRunAt = performance.now();
                    if (!viewportState.isApplying) detectPages();
                });
            }
            return;
        }
        microScanQueued = true;
        const run = () => {
            microScanQueued = false;
            lastImmediateRunAt = performance.now();
            if (!viewportState.isApplying) detectPages();
        };
        if (typeof queueMicrotask === "function") queueMicrotask(run);
        else Promise.resolve().then(run);
    }

    function scheduleDetect(forceImmediate) {
        if (viewportState.isApplying) return;
        if (forceImmediate) {
            scheduleDetectImmediate();
            return;
        }
        if (deferredScanTimer) return;
        deferredScanTimer = setTimeout(() => {
            deferredScanTimer = 0;
            if (!viewportState.isApplying) detectPages();
        }, 60);
    }

    function init() {
        injectStyles();
        refreshCurrentLang();
        loadEmbyLanguageModules();
        initPermissionWatcher();
        registerItemCommandSource();
        domObserver = new MutationObserver((mutations) => {
            if (viewportState.isApplying) return;
            let urgent = false;
            let relevant = false;
            for (let i = 0; i < mutations.length; i++) {
                const m = mutations[i];
                const target = m.target.nodeType === 1 ? m.target : m.target.parentElement;
                if (target && target.closest(".lumina-root, .lumina-modal-backdrop, .lumina-toast, .lumina-inline-test-res")) continue;
                relevant = true;
                if (m.type === "childList" && m.addedNodes && m.addedNodes.length > 0) {
                    urgent = true;
                    break;
                }
                if (m.type === "attributes" && m.attributeName === "class") {
                    const tgt = m.target;
                    if (
                        tgt &&
                        tgt.classList &&
                        (tgt.classList.contains("tabContent") || tgt.classList.contains("view") || tgt.classList.contains("page"))
                    ) {
                        urgent = true;
                        break;
                    }
                }
            }
            if (relevant) scheduleDetect(urgent);
        });
        domObserver.observe(document.documentElement || document.body, {
            childList: true,
            subtree: true,
            attributes: true,
            attributeFilter: ["class", "style", "lang"]
        });
        window.addEventListener("resize", () => {
            if (viewportState.activeShell && isVisible(viewportState.activeShell)) {
                scheduleViewportResync(true);
            }
        });
        window.addEventListener("orientationchange", () => {
            scheduleViewportResync(false);
        });
        window.addEventListener("hashchange", () => {
            refreshSubtitlePermissions(false);
            scheduleDetect(true);
        });
        window.addEventListener("popstate", () => {
            refreshSubtitlePermissions(false);
            scheduleDetect(true);
        });
        window.addEventListener("storage", () => {
            if (refreshCurrentLang()) onLanguageChanged();
            refreshSubtitlePermissions(true);
        });
        document.addEventListener("focusout", (e) => {
            if (e.target && e.target.tagName === "SELECT" && e.target.closest(".lumina-settings-shell")) {
                scheduleDetect(true);
                scheduleViewportResync(true);
            }
        });
        document.addEventListener("viewshow", () => {
            if (refreshCurrentLang()) onLanguageChanged();
            refreshSubtitlePermissions(false);
            scheduleDetect(true);
        });
        detectPages();
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();
