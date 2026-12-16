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
        close: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M19 6.41L17.59 5 12 10.59 6.41 5 5 6.41 10.59 12 5 17.59 6.41 19 12 13.41 17.59 19 19 17.59 13.41 12z"/></svg>',
        check: '<svg class="lumina-ico" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M9 16.17L4.83 12l-1.42 1.41L9 19 21 7l-1.41-1.41z"/></svg>'
    };

    // ==================== 2. Localization (zh-CN / zh-TW, Auto from Emby) ====================
    const I18N = {
        "zh-CN": {
            menuTranslate: "翻译字幕 (Lumina)",
            btnClose: "关闭",
            btnPreview: "试翻预览",
            btnPreviewing: "试翻中...",
            btnStartTranslate: "开始翻译",
            btnSubmitting: "提交中...",
            subPreviewMeta: "预览 {0}/{1} 行 · {2} · 术语 {3} 条 · {4} Tokens · {5}s",
            subPreviewFail: "试翻失败：{0}",
            subPreviewEmpty: "试翻未返回可显示行",
            activeConnecting: "正在连接状态...",
            activeIdle: "当前无正在处理的任务",
            activeElapsed: "已用 {0}s",
            activeElapsedMin: "已用 {0}m{1}s",
            activeStateQueued: "排队中",
            activeBatchProgress: "批次 {0}/{1} · {2}/{3} 条",
            activeLinesProgress: "已译 {0}/{1} 条",
            subSettingsLiveTitle: "后台翻译进度",
            activeSubSummary: "运行 {0} · 排队 {1} · 已完成 {2} · 失败 {3}",
            toastSubQueued: "已转入后台翻译：{0}，可在仪表盘查看进度",
            toastSubDone: "后台翻译完成：{0}",
            toastSubFail: "后台翻译失败：{0}",
            toastSubSkipped: "后台翻译已跳过：{0}",
            toastSubCancelled: "后台翻译已取消：{0}",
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
            subModalFail: "翻译失败{0}",
            subModalStartFail: "启动失败",
            subOriginExt: "外挂",
            subOriginEmb: "内嵌",
            testPending: "正在测试连接...",
            testOk: "连接成功",
            testFail: "连接失败",
            testErrPrefix: "测试失败："
        },
        "zh-TW": {
            menuTranslate: "翻譯字幕 (Lumina)",
            btnClose: "關閉",
            btnPreview: "試翻預覽",
            btnPreviewing: "試翻中...",
            btnStartTranslate: "開始翻譯",
            btnSubmitting: "提交中...",
            subPreviewMeta: "預覽 {0}/{1} 行 · {2} · 術語 {3} 條 · {4} Tokens · {5}s",
            subPreviewFail: "試翻失敗：{0}",
            subPreviewEmpty: "試翻未傳回可顯示行",
            activeConnecting: "正在連線狀態...",
            activeIdle: "目前無正在處理的工作",
            activeElapsed: "已用 {0}s",
            activeElapsedMin: "已用 {0}m{1}s",
            activeStateQueued: "排隊中",
            activeBatchProgress: "批次 {0}/{1} · {2}/{3} 筆",
            activeLinesProgress: "已譯 {0}/{1} 筆",
            subSettingsLiveTitle: "背景翻譯進度",
            activeSubSummary: "執行 {0} · 排隊 {1} · 已完成 {2} · 失敗 {3}",
            toastSubQueued: "已轉入背景翻譯：{0}，可在儀表板檢視進度",
            toastSubDone: "背景翻譯完成：{0}",
            toastSubFail: "背景翻譯失敗：{0}",
            toastSubSkipped: "背景翻譯已略過：{0}",
            toastSubCancelled: "背景翻譯已取消：{0}",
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
            subModalFail: "翻譯失敗{0}",
            subModalStartFail: "啟動失敗",
            subOriginExt: "外掛",
            subOriginEmb: "內嵌",
            testPending: "正在測試連線...",
            testOk: "連線成功",
            testFail: "連線失敗",
            testErrPrefix: "測試失敗："
        }
    };

    // Exact bidirectional dictionary for Emby GenericUI tabs, pages, dialogs & settings forms
    const GENERIC_PAIRS = [
        // Tabs & Menu Entries
        ["中文搜索增强、片头片尾探测与 AI 字幕翻译。", "中文搜尋增強、片頭片尾偵測與 AI 字幕翻譯。"],
        ["仪表盘", "儀表板"],
        ["字幕翻译", "字幕翻譯"],
        ["处理日志", "處理記錄"],
        ["中文搜索", "中文搜尋"],
        ["片头片尾", "片頭片尾"],
        ["字幕翻译助手", "字幕翻譯助手"],
        ["AI 字幕翻译助手", "AI 字幕翻譯助手"],
        ["AI 字幕自动翻译", "AI 字幕自動翻譯"],
        ["重建中文搜索索引", "重建中文搜尋索引"],
        ["查看探测、翻译与搜索状态。", "檢視偵測、翻譯與搜尋狀態。"],
        ["配置大模型接口与字幕翻译规则。", "設定大模型介面與字幕翻譯規則。"],
        ["查看探测、翻译与搜索的执行记录。", "檢視偵測、翻譯與搜尋的執行記錄。"],
        ["增强中文分词、简繁、拼音、粤拼与双拼搜索。", "增強中文分詞、簡繁、拼音、粵拼與雙拼搜尋。"],
        ["接管 Emby 内置探测，多线程识别片头与片尾。", "接管 Emby 內建偵測，多執行緒辨識片頭與片尾。"],

        // Dashboard
        ["片头片尾探测", "片頭片尾偵測"],
        ["AI 字幕翻译", "AI 字幕翻譯"],
        ["中文搜索索引", "中文搜尋索引"],
        ["探测进度", "偵測進度"],
        ["正在处理", "正在處理"],
        ["当前任务", "目前工作"],
        ["停止探测", "停止偵測"],
        ["刷新", "重新整理"],
        ["媒体库概览", "媒體庫概覽"],
        ["媒体库概览 · 后台更新中...", "媒體庫概覽 · 背景更新中..."],
        ["媒体库进度", "媒體庫進度"],
        ["剧集进度", "劇集進度"],
        ["媒体库", "媒體庫"],
        ["全部媒体库", "全部媒體庫"],
        ["搜索剧集", "搜尋劇集"],
        ["按剧集名称或媒体库筛选（支持简繁匹配）。", "依劇集名稱或媒體庫篩選（支援簡繁符合）。"],
        ["筛选剧集", "篩選劇集"],
        ["清空搜索", "清空搜尋"],
        ["每页剧集数", "每頁劇集數"],
        ["6 部/页", "6 部/頁"],
        ["12 部/页", "12 部/頁"],
        ["20 部/页", "20 部/頁"],
        ["30 部/页", "30 部/頁"],
        ["上一页", "上一頁"],
        ["下一页", "下一頁"],
        ["剧集列表", "劇集清單"],
        ["展开单集", "展開單集"],
        ["收起单集", "收合單集"],
        ["单集详情", "單集詳情"],
        ["翻译全剧", "翻譯全劇"],
        ["自动翻译：开", "自動翻譯：開"],
        ["自动翻译：关", "自動翻譯：關"],
        ["未启用", "未啟用"],
        ["未构建", "未建置"],
        ["自动翻译已开", "自動翻譯已開啟"],
        ["手动模式", "手動模式"],
        ["正在加载媒体库概览...", "正在載入媒體庫概覽..."],
        ["正在后台统计剧集、片头片尾与字幕数据，完成后将自动刷新。", "正在背景統計劇集、片頭片尾與字幕資料，完成後將自動重新整理。"],
        ["正在加载剧集列表...", "正在載入劇集清單..."],
        ["媒体库统计完成后将自动展示剧集进度。", "媒體庫統計完成後將自動顯示劇集進度。"],
        ["暂无剧集媒体库", "暫無劇集媒體庫"],
        ["当前未检测到包含剧集的媒体库，请点击刷新重试。", "目前未偵測到包含劇集的媒體庫，請點擊重新整理重試。"],
        ["未找到匹配的剧集", "未找到符合的劇集"],
        ["请尝试切换媒体库或清空搜索关键词。", "請嘗試切換媒體庫或清空搜尋關鍵字。"],
        ["未找到该剧集的单集信息。", "未找到該劇集的單集資訊。"],
        ["已触发媒体库概览后台刷新，完成后将自动更新。", "已觸發媒體庫概覽背景重新整理，完成後將自動更新。"],
        ["媒体库概览正在后台刷新中，请稍候。", "媒體庫概覽正在背景重新整理中，請稍候。"],
        ["媒体库概览已刷新。", "媒體庫概覽已重新整理。"],
        ["中文搜索索引正在重建中。", "中文搜尋索引正在重建中。"],
        ["操作已完成，已刷新仪表盘数据。", "操作已完成，已重新整理儀表板資料。"],
        ["媒体库已就绪", "媒體庫已就緒"],
        ["Web 端会自动加载实时仪表盘。", "Web 端會自動載入即時儀表板。"],
        ["剧集进度已就绪", "劇集進度已就緒"],
        ["点击刷新可载入最新状态。", "點擊重新整理可載入最新狀態。"],
        ["正在分析音频指纹...", "正在分析音訊指紋..."],
        ["默认媒体库", "預設媒體庫"],
        ["未知剧集", "未知劇集"],
        ["片头", "片頭"],
        ["已解析（无片头片尾）", "已解析（無片頭片尾）"],
        ["空闲待命", "閒置待命"],
        ["处理中", "處理中"],
        ["排队等待翻译...", "排隊等待翻譯..."],
        ["自动翻译排队中...", "自動翻譯排隊中..."],
        ["扫描外挂与内嵌文本字幕...", "掃描外掛與內嵌文字字幕..."],
        ["调用 Exa 搜索剧集背景与专有名词...", "呼叫 Exa 搜尋劇集背景與專有名詞..."],
        ["刷新 Emby 媒体流信息以载入新字幕...", "重新整理 Emby 媒體串流資訊以載入新字幕..."],
        ["无文本字幕", "無文字字幕"],
        ["排队中", "排隊中"],

        // Dashboard & Plugin Update
        ["插件更新提示", "外掛更新提示"],
        ["版本与更新", "版本與更新"],
        ["版本信息", "版本資訊"],
        ["插件更新", "外掛更新"],
        ["待重启生效", "待重啟生效"],
        ["检查更新", "檢查更新"],
        ["更新详情与设置", "更新詳情與設定"],
        ["重启 Emby", "重啟 Emby"],
        ["尚未检查更新", "尚未檢查更新"],
        ["正在检查更新…", "正在檢查更新…"],
        ["插件更新服务未就绪。", "外掛更新服務未就緒。"],
        ["插件更新操作正在进行中，请稍候。", "外掛更新操作正在進行中，請稍候。"],
        ["已开始检查 GitHub Releases 更新，请稍候。", "已開始檢查 GitHub Releases 更新，請稍候。"],
        ["当前已是最新版本，无需更新。", "目前已是最新版本，無需更新。"],
        ["已请求重启 Emby 服务器，请稍候重新连接。", "已請求重啟 Emby 伺服器，請稍候重新連線。"],
        ["当前 Emby 运行环境不支持自动重启，请手动重启 Emby 服务以应用更新。", "目前 Emby 執行環境不支援自動重啟，請手動重啟 Emby 服務以套用更新。"],
        ["版本更新与设置", "版本更新與設定"],
        ["检查并安装 GitHub Releases 插件更新，配置自动监测与加速代理。", "檢查並安裝 GitHub Releases 外掛更新，設定自動監測與加速代理。"],
        ["保存设置", "儲存設定"],
        ["更新状态", "更新狀態"],
        ["下载进度", "下載進度"],
        ["GitHub 仓库：dibin666/Lumina.Emby（打开发布页）", "GitHub 倉庫：dibin666/Lumina.Emby（開啟發佈頁）"],
        ["立即检查更新", "立即檢查更新"],
        ["下载并安装更新", "下載並安裝更新"],
        ["立即重启 Emby", "立即重啟 Emby"],
        ["更新设置", "更新設定"],
        ["自动监测 GitHub 更新", "自動監測 GitHub 更新"],
        ["启动后及每 12 小时自动检查 dibin666/Lumina.Emby 新版本。", "啟動後及每 12 小時自動檢查 dibin666/Lumina.Emby 新版本。"],
        ["发现新版本后自动下载安装", "發現新版本後自動下載安裝"],
        ["后台校验并替换插件文件，仍需重启 Emby 生效。", "背景校驗並替換外掛檔案，仍需重啟 Emby 生效。"],
        ["GitHub 加速代理（可选）", "GitHub 加速代理（可選）"],
        ["留空直连；如网络受限可填写 https://gh-proxy.com/ 等前缀或含 {url} 模板。", "留空直連；如網路受限可填寫 https://gh-proxy.com/ 等前綴或含 {url} 範本。"],
        ["更新设置已保存。", "更新設定已儲存。"],
        ["GitHub 加速代理地址无效，请填写有效的 http:// 或 https:// 地址，或留空直连。", "GitHub 加速代理位址無效，請填寫有效的 http:// 或 https:// 位址，或留空直連。"],
        ["确认下载并安装最新版本的 Lumina 插件？安装完成后需重启 Emby 生效。", "確認下載並安裝最新版本的 Lumina 外掛？安裝完成後需重啟 Emby 生效。"],
        ["确认立即重启 Emby 服务器以应用新版本 Lumina 插件？当前正在播放的会话将会中断。", "確認立即重啟 Emby 伺服器以套用新版本 Lumina 外掛？目前正在播放的工作階段將會中斷。"],

        // Logs
        ["日志概览", "記錄概覽"],
        ["暂无记录", "暫無記錄"],
        ["日志服务未就绪", "記錄服務未就緒"],
        ["历史日志已清空", "歷史記錄已清空"],
        ["模块", "模組"],
        ["全部模块", "全部模組"],
        ["系统", "系統"],
        ["结果", "結果"],
        ["全部结果", "全部結果"],
        ["失败", "失敗"],
        ["跳过", "略過"],
        ["关键词", "關鍵字"],
        ["搜索剧集名、单集、媒体库或日志详情。", "搜尋劇集名、單集、媒體庫或記錄詳情。"],
        ["每页条数", "每頁筆數"],
        ["15 条/页", "15 筆/頁"],
        ["30 条/页", "30 筆/頁"],
        ["50 条/页", "50 筆/頁"],
        ["查询", "查詢"],
        ["清空筛选", "清空篩選"],
        ["清空日志", "清空記錄"],
        ["确认清空全部历史日志？", "確認清空全部歷史記錄？"],
        ["记录列表", "記錄清單"],
        ["任务执行后将自动记录在此。", "工作執行後將自動記錄在此。"],
        ["暂无符合条件的日志", "暫無符合條件的記錄"],
        ["请尝试调整模块、结果或关键词筛选条件。", "請嘗試調整模組、結果或關鍵字篩選條件。"],

        // User Subtitle Helper & Native Dialogs
        ["搜索您有权限访问的剧集、单集或电影，在原生客户端中直接提交 AI 字幕翻译。", "搜尋您有權限存取的劇集、單集或電影，在原生用戶端中直接提交 AI 字幕翻譯。"],
        ["就绪 · 输入关键词搜索剧集/电影，或从下方列表直接选择。", "就緒 · 輸入關鍵字搜尋劇集/電影，或從下方清單直接選擇。"],
        ["管理员尚未启用全局字幕翻译功能。", "管理員尚未啟用全域字幕翻譯功能。"],
        ["操作反馈", "操作回饋"],
        ["操作结果", "操作結果"],
        ["正在进行的翻译任务", "正在進行的翻譯工作"],
        ["进行中任务", "進行中工作"],
        ["查找剧集与电影", "尋找劇集與電影"],
        ["搜索关键词", "搜尋關鍵字"],
        ["支持中文分词、简繁、拼音、粤拼与英文标题；留空显示最近添加的媒体。", "支援中文分詞、簡繁、拼音、粵拼與英文標題；留空顯示最近加入的媒體。"],
        ["搜索", "搜尋"],
        ["媒体列表", "媒體清單"],
        ["选择单集", "選擇單集"],
        ["翻译字幕", "翻譯字幕"],
        ["暂无可浏览媒体", "暫無可瀏覽媒體"],
        ["当前账号暂无可访问的剧集或电影。", "目前帳號暫無可存取的劇集或電影。"],
        ["未找到匹配媒体", "未找到符合的媒體"],
        ["请尝试更换关键词，或点击「清空」浏览最近添加的媒体。", "請嘗試更換關鍵字，或點擊「清空」瀏覽最近加入的媒體。"],
        ["点击「选择单集」查看各集字幕并翻译", "點擊「選擇單集」檢視各集字幕並翻譯"],
        ["翻译中", "翻譯中"],
        ["剧集单集详情", "劇集單集詳情"],
        ["查看片头片尾标记、文本字幕轨道，并直接触发单集或全剧字幕翻译。", "檢視片頭片尾標記、文字字幕軌道，並直接觸發單集或全劇字幕翻譯。"],
        ["剧集概览", "劇集概覽"],
        ["已开启", "已開啟"],
        ["未开启", "未開啟"],
        ["开启自动翻译", "開啟自動翻譯"],
        ["关闭自动翻译", "關閉自動翻譯"],
        ["单集列表", "單集清單"],
        ["无可用文本字幕", "無可用文字字幕"],
        ["暂无单集", "暫無單集"],
        ["未在该剧集中找到可访问的单集。", "未在該劇集中找到可存取的單集。"],
        ["仅管理员可执行该操作。", "僅管理員可執行該操作。"],
        ["已刷新单集列表。", "已重新整理單集清單。"],
        ["该剧集暂无可翻译的文本字幕。", "該劇集暫無可翻譯的文字字幕。"],
        ["无字幕", "無字幕"],
        ["选择要翻译的外挂或内嵌文本字幕轨道，并设置目标语言与输出样式。", "選擇要翻譯的外掛或內嵌文字字幕軌道，並設定目標語言與輸出樣式。"],
        ["媒体信息", "媒體資訊"],
        ["未发现可翻译的外挂或内嵌文本字幕（已自动跳过图片字幕）", "未發現可翻譯的外掛或內嵌文字字幕（已自動略過圖片字幕）"],
        ["正在进行的任务", "正在進行的工作"],
        ["已有译文字幕", "已有譯文字幕"],
        ["筛选源字幕语言", "篩選來源字幕語言"],
        ["按语言筛选下方字幕轨道列表。", "依語言篩選下方字幕軌道清單。"],
        ["源字幕轨道", "來源字幕軌道"],
        ["支持外挂与内嵌文本字幕（ASS / SRT / VTT 等）。", "支援外掛與內嵌文字字幕（ASS / SRT / VTT 等）。"],
        ["-- 当前筛选下无可用文本字幕 --", "-- 目前篩選下無可用文字字幕 --"],
        ["启用 Exa 术语搜索", "啟用 Exa 術語搜尋"],
        ["翻译前检索剧集人物与专有名词，提升译名准确度。", "翻譯前檢索劇集人物與專有名詞，提升譯名準確度。"],
        ["覆盖已有译文字幕", "覆蓋已有譯文字幕"],
        ["关闭时若同目标译文已存在将自动跳过。", "關閉時若同目標譯文已存在將自動略過。"],
        ["未找到可翻译的文本字幕轨道，请确认该媒体包含外挂或内嵌文本字幕。", "未找到可翻譯的文字字幕軌道，請確認該媒體包含外掛或內嵌文字字幕。"],
        ["所选字幕轨道已不可用，请重新选择。", "所選字幕軌道已不可用，請重新選擇。"],

        // Subtitle Settings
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
        ["支持 {{target_language}}、{{series_name}}、{{episode_title}}、{{exa_context}}、{{glossary}}。", "支援 {{target_language}}、{{series_name}}、{{episode_title}}、{{exa_context}}、{{glossary}}。"],
        ["双语 ASS 样式模板", "雙語 ASS 樣式範本"],
        ["为 ASS 字幕应用美观的双语配色与描边，自动保护特效与定位招牌字幕。", "為 ASS 字幕套用美觀的雙語配色與描邊，自動保護特效與定位招牌字幕。"],
        ["保持原样（仅副字幕缩放 82%）", "保持原樣（僅副字幕縮放 82%）"],
        ["影院经典（亮白主字幕 + 淡灰小号原文）", "影院經典（亮白主字幕 + 淡灰小號原文）"],
        ["暖金主字幕（暖黄描边 + 淡白小号原文）", "暖金主字幕（暖黃描邊 + 淡白小號原文）"],
        ["极简暗底（柔和阴影 + 半透明背景框）", "極簡暗底（柔和陰影 + 半透明背景框）"],
        ["自定义样式", "自訂樣式"],
        ["SRT/VTT 自动转 ASS 应用样式", "SRT/VTT 自動轉 ASS 套用樣式"],
        ["选择样式模板时，将 SRT/VTT 输出为 1080p ASS 文件以呈现双语配色。", "選擇樣式範本時，將 SRT/VTT 輸出為 1080p ASS 檔案以呈現雙語配色。"],
        ["主字幕字体", "主字幕字型"],
        ["如 Microsoft YaHei、Noto Sans CJK SC，留空沿用原字体。", "如 Microsoft YaHei、Noto Sans CJK SC，留空沿用原字型。"],
        ["主字幕字号", "主字幕字號"],
        ["0 表示沿用原字号或自动适配（1080p 默认 64）。", "0 表示沿用原字號或自動適配（1080p 預設 64）。"],
        ["主字幕颜色 (#RRGGBB)", "主字幕顏色 (#RRGGBB)"],
        ["副字幕颜色 (#RRGGBB)", "副字幕顏色 (#RRGGBB)"],
        ["描边颜色 (#RRGGBB)", "描邊顏色 (#RRGGBB)"],
        ["副字幕缩放 (%)", "副字幕縮放 (%)"],
        ["描边宽度 (px)", "描邊寬度 (px)"],
        ["自动提取剧集术语表", "自動提取劇集術語表"],
        ["翻译前几集后自动提取角色与专有名词译名，供后续集数复用保持一致。", "翻譯前幾集後自動提取角色與專有名詞譯名，供後續集數複用保持一致。"],
        ["API 用量统计", "API 用量統計"],
        ["API 用量与耗时统计", "API 用量與耗時統計"],
        ["近 7 天统计", "近 7 天統計"],
        ["累计统计与模型", "累計統計與模型"],
        ["暂无翻译调用记录", "暫無翻譯呼叫記錄"],
        ["清空用量统计", "清空用量統計"],
        ["API 用量统计已清空。", "API 用量統計已清空。"],
        ["试翻前 15 行预览", "試翻前 15 行預覽"],
        ["试翻预览结果", "試翻預覽結果"],
        ["预览对照（前 15 行）", "預覽對照（前 15 行）"],
        ["请先选择具体单集后再试翻预览。", "請先選擇具體單集後再試翻預覽。"],
        ["试翻预览", "試翻預覽"],
        ["译前预览对照", "譯前預覽對照"],
        ["术语表", "術語表"],
        ["剧集专属术语表", "劇集專屬術語表"],
        ["维护本剧的角色人名、地名与专有名词译法，翻译全剧所有单集时会自动注入模型提示词，保持前后一致。", "維護本劇的角色人名、地名與專有名詞譯法，翻譯全劇所有單集時會自動注入模型提示詞，保持前後一致。"],
        ["保存术语表", "儲存術語表"],
        ["术语概览", "術語概覽"],
        ["术语对照列表（每行一条）", "術語對照清單（每行一條）"],
        ["AI 从首集提取术语", "AI 從首集提取術語"],
        ["清空术语表", "清空術語表"],
        ["片头片尾手动标注", "片頭片尾手動標註"],
        ["手动微调本集的片头开始/结束与片尾开始时间点，或重新探测 / 清除现有标记。", "手動微調本集的片頭開始/結束與片尾開始時間點，或重新偵測 / 清除現有標記。"],
        ["保存标记", "儲存標記"],
        ["当前标记状态", "目前標記狀態"],
        ["片头开始时间", "片頭開始時間"],
        ["片头结束时间", "片頭結束時間"],
        ["片尾开始时间", "片尾開始時間"],
        ["重新探测本集", "重新偵測本集"],
        ["清除本集标记", "清除本集標記"],
        ["未标记", "未標記"],
        ["手动标注", "手動標註"],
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
        ["配置已保存", "設定已儲存"],
        ["已启动自动翻译扫描", "已啟動自動翻譯掃描"],
        ["字幕翻译服务未就绪", "字幕翻譯服務未就緒"],
        ["未找到可翻译的文本字幕", "未找到可翻譯的文字字幕"],
        ["请先选择剧集或单集", "請先選擇劇集或單集"],
        ["管理员", "管理員"],
        ["日志已清空", "記錄已清空"],
        ["搜索服务未就绪", "搜尋服務未就緒"],
        ["已开始重建索引", "已開始重建索引"],
        ["探测引擎未就绪", "偵測引擎未就緒"],
        ["已开始片头片尾探测", "已開始片頭片尾偵測"],
        ["已请求停止探测", "已請求停止偵測"],
        ["字幕服务未就绪", "字幕服務未就緒"],
        ["当前用户没有字幕翻译权限，请联系管理员授权。", "目前使用者沒有字幕翻譯權限，請聯絡管理員授權。"],

        // Search Settings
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

        // IntroSkip Settings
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

        // Common Tokens & Languages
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

    // Language display labels used inside dynamic <option> strings (source-language filter & track picker)
    const LANG_LABEL_PAIRS = [
        ["简体中文", "簡體中文"],
        ["繁体中文", "繁體中文"],
        ["西班牙语", "西班牙語"],
        ["日语", "日語"],
        ["英语", "英語"],
        ["韩语", "韓語"],
        ["韩文", "韓文"],
        ["法语", "法語"],
        ["德语", "德語"],
        ["俄语", "俄語"]
    ];

    // Bidirectional dynamic rules for parameterized server-emitted captions, headings, feedback & options
    // Format: [cnRegex, cnToTwReplacement, twRegex, twToCnReplacement]
    const DYNAMIC_WHOLE_RULES = [
        [/^正在处理（(\d+) 项）$/, "正在處理（$1 項）", /^正在處理（(\d+) 項）$/, "正在处理（$1 项）"],
        [/^媒体库概览 · 更新于 (.+)$/, "媒體庫概覽 · 更新於 $1", /^媒體庫概覽 · 更新於 (.+)$/, "媒体库概览 · 更新于 $1"],
        [/^剧集进度（第 (\d+\/\d+) 页 · 共 (\d+) 部）$/, "劇集進度（第 $1 頁 · 共 $2 部）", /^劇集進度（第 (\d+\/\d+) 頁 · 共 (\d+) 部）$/, "剧集进度（第 $1 页 · 共 $2 部）"],
        [/^单集列表（第 (\d+\/\d+) 页 · 共 (\d+) 集）$/, "單集清單（第 $1 頁 · 共 $2 集）", /^單集清單（第 (\d+\/\d+) 頁 · 共 (\d+) 集）$/, "单集列表（第 $1 页 · 共 $2 集）"],
        [/^单集列表（共 (\d+) 集）$/, "單集清單（共 $1 集）", /^單集清單（共 (\d+) 集）$/, "单集列表（共 $1 集）"],
        [/^最近可访问的媒体（共 (\d+) 项）$/, "最近可存取的媒體（共 $1 項）", /^最近可存取的媒體（共 (\d+) 項）$/, "最近可访问的媒体（共 $1 项）"],
        [/^搜索「(.*)」结果（共 (\d+) 项）$/, "搜尋「$1」結果（共 $2 項）", /^搜尋「(.*)」結果（共 (\d+) 項）$/, "搜索「$1」结果（共 $2 项）"],
        [/^(.+) · 单集详情$/, "$1 · 單集詳情", /^(.+) · 單集詳情$/, "$1 · 单集详情"],
        [/^翻译字幕 · (.+)$/, "翻譯字幕 · $1", /^翻譯字幕 · (.+)$/, "翻译字幕 · $1"],
        [/^后台正在翻译 (\d+) 项（运行 (\d+) \/ 排队 (\d+) · 进度 (\d+)%）$/, "背景正在翻譯 $1 項（執行 $2 / 排隊 $3 · 進度 $4%）", /^背景正在翻譯 (\d+) 項（執行 (\d+) \/ 排隊 (\d+) · 進度 (\d+)%）$/, "后台正在翻译 $1 项（运行 $2 / 排队 $3 · 进度 $4%）"],
        [/^已为「(.+)」开启自动字幕翻译$/, "已為「$1」開啟自動字幕翻譯", /^已為「(.+)」開啟自動字幕翻譯$/, "已为「$1」开启自动字幕翻译"],
        [/^已为「(.+)」关闭自动字幕翻译$/, "已為「$1」關閉自動字幕翻譯", /^已為「(.+)」關閉自動字幕翻譯$/, "已为「$1」关闭自动字幕翻译"],
        [/^已展开「(.+)」单集详情。$/, "已展開「$1」單集詳情。", /^已展開「(.+)」單集詳情。$/, "已展开「$1」单集详情。"],
        [/^已为「(.+)」开启自动翻译。$/, "已為「$1」開啟自動翻譯。", /^已為「(.+)」開啟自動翻譯。$/, "已为「$1」开启自动翻译。"],
        [/^已为「(.+)」关闭自动翻译。$/, "已為「$1」關閉自動翻譯。", /^已為「(.+)」關閉自動翻譯。$/, "已为「$1」关闭自动翻译。"],
        [/^已转入后台翻译：(.+)$/, "已轉入背景翻譯：$1", /^已轉入背景翻譯：(.+)$/, "已转入后台翻译：$1"],
        [/^已加入 (\d+) 个后台翻译任务$/, "已加入 $1 個背景翻譯工作", /^已加入 (\d+) 個背景翻譯工作$/, "已加入 $1 个后台翻译任务"],
        [/^已提交后台字幕翻译：(.+)$/, "已提交背景字幕翻譯：$1", /^已提交背景字幕翻譯：(.+)$/, "已提交后台字幕翻译：$1"],
        [/^提交翻译任务失败：(.+)$/, "提交翻譯工作失敗：$1", /^提交翻譯工作失敗：(.+)$/, "提交翻译任务失败：$1"],
        [/^未找到指定的剧集或影片（ID: (\d+)）。$/, "未找到指定的劇集或影片（ID: $1）。", /^未找到指定的劇集或影片（ID: (\d+)）。$/, "未找到指定的剧集或影片（ID: $1）。"],
        [/^共 (\d+) 条：(.+)$/, "共 $1 條：$2", /^共 (\d+) 條：(.+)$/, "共 $1 条：$2"],
        [/^(\d+) 部\/页$/, "$1 部/頁", /^(\d+) 部\/頁$/, "$1 部/页"],
        [/^(\d+) 条\/页$/, "$1 筆/頁", /^(\d+) 筆\/頁$/, "$1 条/页"],
        [/^全部源语言（共 (\d+) 条）$/, "全部來源語言（共 $1 條）", /^全部來源語言（共 (\d+) 條）$/, "全部源语言（共 $1 条）"],
        [/^发现新版本 v([^（]+)（当前 v([^）]+)），请点击「立即更新」或「更新详情与设置」升级。$/, "發現新版本 v$1（目前 v$2），請點擊「立即更新」或「更新詳情與設定」升級。", /^發現新版本 v([^（]+)（目前 v([^）]+)），請點擊「立即更新」或「更新詳情與設定」升級。$/, "发现新版本 v$1（当前 v$2），请点击「立即更新」或「更新详情与设置」升级。"],
        [/^正在下载 Lumina v([^（]+)（(\d+)%）…$/, "正在下載 Lumina v$1（$2%）…", /^正在下載 Lumina v([^（]+)（(\d+)%）…$/, "正在下载 Lumina v$1（$2%）…"],
        [/^正在下载 Lumina v([^(]+) \((\d+)%\)$/, "正在下載 Lumina v$1 ($2%)", /^正在下載 Lumina v([^(]+) \((\d+)%\)$/, "正在下载 Lumina v$1 ($2%)"],
        [/^正在校验并安装 Lumina v(.+)…$/, "正在校驗並安裝 Lumina v$1…", /^正在校驗並安裝 Lumina v(.+)…$/, "正在校验并安装 Lumina v$1…"],
        [/^正在校验并替换插件文件（v(.+)）…$/, "正在校驗並替換外掛檔案（v$1）…", /^正在校驗並替換外掛檔案（v(.+)）…$/, "正在校验并替换插件文件（v$1）…"],
        [/^已安装 Lumina v([^（]+)（当前运行 v([^）]+)），请重启 Emby 生效。$/, "已安裝 Lumina v$1（目前執行 v$2），請重啟 Emby 生效。", /^已安裝 Lumina v([^（]+)（目前執行 v([^）]+)），請重啟 Emby 生效。$/, "已安装 Lumina v$1（当前运行 v$2），请重启 Emby 生效。"],
        [/^已安装 Lumina v([^，]+)，请重启 Emby 生效。$/, "已安裝 Lumina v$1，請重啟 Emby 生效。", /^已安裝 Lumina v([^，]+)，請重啟 Emby 生效。$/, "已安装 Lumina v$1，请重启 Emby 生效。"],
        [/^已开始后台下载并安装 Lumina v(.+)。$/, "已開始背景下載並安裝 Lumina v$1。", /^已開始背景下載並安裝 Lumina v(.+)。$/, "已开始后台下载并安装 Lumina v$1。"],
        [/^插件更新失败：(.+)$/, "外掛更新失敗：$1", /^外掛更新失敗：(.+)$/, "插件更新失败：$1"],
        [/^更新说明（([^）]+)）：([\s\S]*)$/, "更新說明（$1）：$2", /^更新說明（([^）]+)）：([\s\S]*)$/, "更新说明（$1）：$2"]
    ];

    // Bidirectional dynamic rules for ·-separated metadata segments, tags, status lines & progress lines
    const DYNAMIC_SEGMENT_RULES = [
        [/^共 (\d+) 条$/, "共 $1 筆", /^共 (\d+) 筆$/, "共 $1 条"],
        [/^第 (\d+\/\d+) 页$/, "第 $1 頁", /^第 (\d+\/\d+) 頁$/, "第 $1 页"],
        [/^每页 (\d+) 条$/, "每頁 $1 筆", /^每頁 (\d+) 筆$/, "每页 $1 条"],
        [/^耗时 ([\d.]+s)( — .*)?$/, "耗時 $1$2", /^耗時 ([\d.]+s)( — .*)?$/, "耗时 $1$2"],
        [/^片头 (\d+) \/ 片尾 (\d+)$/, "片頭 $1 / 片尾 $2", /^片頭 (\d+) \/ 片尾 (\d+)$/, "片头 $1 / 片尾 $2"],
        [/^片头 ([\d:]+(?:-[\d:]+)?)( \| 片尾 [\d:]+)?$/, "片頭 $1$2", /^片頭 ([\d:]+(?:-[\d:]+)?)( \| 片尾 [\d:]+)?$/, "片头 $1$2"],
        [/^剧集 (\d+\/\d+)$/, "劇集 $1", /^劇集 (\d+\/\d+)$/, "剧集 $1"],
        [/^单集 (\d+\/\d+)$/, "單集 $1", /^單集 (\d+\/\d+)$/, "单集 $1"],
        [/^字幕 (\d+)（外挂 (\d+)\/内嵌 (\d+)）$/, "字幕 $1（外掛 $2/內嵌 $3）", /^字幕 (\d+)（外掛 (\d+)\/內嵌 (\d+)）$/, "字幕 $1（外挂 $2/内嵌 $3）"],
        [/^外挂字幕 (\d+)$/, "外掛字幕 $1", /^外掛字幕 (\d+)$/, "外挂字幕 $1"],
        [/^内嵌字幕 (\d+)$/, "內嵌字幕 $1", /^內嵌字幕 (\d+)$/, "内嵌字幕 $1"],
        [/^外挂 (\d+) \/ 内嵌 (\d+)$/, "外掛 $1 / 內嵌 $2", /^外掛 (\d+) \/ 內嵌 (\d+)$/, "外挂 $1 / 内嵌 $2"],
        [/^外挂 (\d+)$/, "外掛 $1", /^外掛 (\d+)$/, "外挂 $1"],
        [/^内嵌 (\d+)$/, "內嵌 $1", /^內嵌 (\d+)$/, "内嵌 $1"],
        [/^文本字幕 (\d+)$/, "文字字幕 $1", /^文字字幕 (\d+)$/, "文本字幕 $1"],
        [/^已译 (\d+\/\d+) 条$/, "已譯 $1 筆", /^已譯 (\d+\/\d+) 筆$/, "已译 $1 条"],
        [/^已译 (\d+)$/, "已譯 $1", /^已譯 (\d+)$/, "已译 $1"],
        [/^点击「选择单集」$/, "點擊「選擇單集」", /^點擊「選擇單集」$/, "点击「选择单集」"],
        [/^自动翻译：已开启$/, "自動翻譯：已開啟", /^自動翻譯：已開啟$/, "自动翻译：已开启"],
        [/^自动翻译：未开启$/, "自動翻譯：未開啟", /^自動翻譯：未開啟$/, "自动翻译：未开启"],
        [/^并发 (\d+) 线程$/, "並行 $1 執行緒", /^並行 (\d+) 執行緒$/, "并发 $1 线程"],
        [/^线程 (\d+\/\d+)$/, "執行緒 $1", /^執行緒 (\d+\/\d+)$/, "线程 $1"],
        [/^进行中 (\d+)$/, "進行中 $1", /^進行中 (\d+)$/, "进行中 $1"],
        [/^自动 (\d+) 部$/, "自動 $1 部", /^自動 (\d+) 部$/, "自动 $1 部"],
        [/^运行 (\d+)$/, "執行 $1", /^執行 (\d+)$/, "运行 $1"],
        [/^排队 (\d+)$/, "排隊 $1", /^排隊 (\d+)$/, "排队 $1"],
        [/^失败 (\d+)$/, "失敗 $1", /^失敗 (\d+)$/, "失败 $1"],
        [/^已索引 (\d+) 项（剧集 (\d+) \/ 单集 (\d+) \/ 电影 (\d+)）$/, "已索引 $1 項（劇集 $2 / 單集 $3 / 電影 $4）", /^已索引 (\d+) 項（劇集 (\d+) \/ 單集 (\d+) \/ 電影 (\d+)）$/, "已索引 $1 项（剧集 $2 / 单集 $3 / 电影 $4）"],
        [/^已索引 (\d+) 项（剧集 (\d+) \/ 单集 (\d+)）$/, "已索引 $1 項（劇集 $2 / 單集 $3）", /^已索引 (\d+) 項（劇集 (\d+) \/ 單集 (\d+)）$/, "已索引 $1 项（剧集 $2 / 单集 $3）"],
        [/^翻译中 (\d+)%$/, "翻譯中 $1%", /^翻譯中 (\d+)%$/, "翻译中 $1%"],
        [/^多线程解析中（并发 (\d+) 线程）$/, "多執行緒解析中（並行 $1 執行緒）", /^多執行緒解析中（並行 (\d+) 執行緒）$/, "多线程解析中（并发 $1 线程）"],
        [/^空闲待命（累计完成 (\d+)，失败 (\d+)）$/, "閒置待命（累計完成 $1，失敗 $2）", /^閒置待命（累計完成 (\d+)，失敗 (\d+)）$/, "空闲待命（累计完成 $1，失败 $2）"],
        [/^后台翻译 (\d+)%：运行 (\d+) \/ 排队 (\d+)（累计完成 (\d+)，失败 (\d+)）$/, "背景翻譯 $1%：執行 $2 / 排隊 $3（累計完成 $4，失敗 $5）", /^背景翻譯 (\d+)%：執行 (\d+) \/ 排隊 (\d+)（累計完成 (\d+)，失敗 (\d+)）$/, "后台翻译 $1%：运行 $2 / 排队 $3（累计完成 $4，失败 $5）"],
        [/^后台翻译 (\d+)%：运行 (\d+) 项（累计完成 (\d+)，失败 (\d+)）$/, "背景翻譯 $1%：執行 $2 項（累計完成 $3，失敗 $4）", /^背景翻譯 (\d+)%：執行 (\d+) 項（累計完成 (\d+)，失敗 (\d+)）$/, "后台翻译 $1%：运行 $2 项（累计完成 $3，失败 $4）"],
        [/^准备 AI 翻译（(.+)，共 (\d+) 批 \/ (\d+) 条）(.*)$/, "準備 AI 翻譯（$1，共 $2 批 / $3 條）$4", /^準備 AI 翻譯（(.+)，共 (\d+) 批 \/ (\d+) 條）(.*)$/, "准备 AI 翻译（$1，共 $2 批 / $3 条）$4"],
        [/^AI 翻译第 (\d+\/\d+) 批（已译 (\d+\/\d+) 条）(.*)$/, "AI 翻譯第 $1 批（已譯 $2 條）$3", /^AI 翻譯第 (\d+\/\d+) 批（已譯 (\d+\/\d+) 條）(.*)$/, "AI 翻译第 $1 批（已译 $2 条）$3"],
        [/^AI 翻译第 (\d+\/\d+) 批(.*)$/, "AI 翻譯第 $1 批$2", /^AI 翻譯第 (\d+\/\d+) 批(.*)$/, "AI 翻译第 $1 批$2"],
        [/^写入译文字幕(.*)$/, "寫入譯文字幕$1", /^寫入譯文字幕(.*)$/, "写入译文字幕$1"],
        [/^(\d+\/\d+) 条(\s*\(\d+%)$/, "$1 條$2", /^(\d+\/\d+) 條(\s*\(\d+%)$/, "$1 条$2"],
        [/^(\d+\/\d+) 条$/, "$1 筆", /^(\d+\/\d+) 筆$/, "$1 条"],
        [/^当前 v(.+)$/, "目前 v$1", /^目前 v(.+)$/, "当前 v$1"],
        [/^当前版本 v(.+)$/, "目前版本 v$1", /^目前版本 v(.+)$/, "当前版本 v$1"],
        [/^发现新版本 v(.+)$/, "發現新版本 v$1", /^發現新版本 v(.+)$/, "发现新版本 v$1"],
        [/^正在下载 v([^(]+) \((\d+)%\)$/, "正在下載 v$1 ($2%)", /^正在下載 v([^(]+) \((\d+)%\)$/, "正在下载 v$1 ($2%)"],
        [/^正在安装 v(.+)…$/, "正在安裝 v$1…", /^正在安裝 v(.+)…$/, "正在安装 v$1…"],
        [/^已安装 v([^，]+)，待重启 Emby 生效$/, "已安裝 v$1，待重啟 Emby 生效", /^已安裝 v([^，]+)，待重啟 Emby 生效$/, "已安装 v$1，待重启 Emby 生效"],
        [/^检查于 (.+)$/, "檢查於 $1", /^檢查於 (.+)$/, "检查于 $1"],
        [/^检查或安装失败：(.+)$/, "檢查或安裝失敗：$1", /^檢查或安裝失敗：(.+)$/, "检查或安装失败：$1"]
    ];

    const TAB_LOCALIZE_NAMES = new Set([
        "仪表盘", "儀表板",
        "字幕翻译", "字幕翻譯",
        "处理日志", "處理記錄",
        "中文搜索", "中文搜尋",
        "片头片尾", "片頭片尾",
        "字幕翻译助手", "字幕翻譯助手",
        "AI 字幕翻译助手", "AI 字幕翻譯助手"
    ]);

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
        if (subtitleSettingsState.root && isVisible(subtitleSettingsState.root)) {
            renderSubtitleSettingsProgress();
        }
        scheduleDetect(true);
    }

    function mapGenericText(text, targetLang) {
        const trimmed = (text || "").trim();
        if (!trimmed) return null;
        const map = targetLang === "zh-TW" ? CN_TO_TW : TW_TO_CN;
        return map.get(trimmed) || null;
    }

    function applyRuleList(text, rules, targetLang) {
        const toTw = targetLang === "zh-TW";
        for (let i = 0; i < rules.length; i++) {
            const rule = rules[i];
            const re = toTw ? rule[0] : rule[2];
            if (re.test(text)) {
                return text.replace(re, toTw ? rule[1] : rule[3]);
            }
        }
        return null;
    }

    function mapLanguageDisplayPrefix(text, targetLang) {
        const toTw = targetLang === "zh-TW";
        for (let i = 0; i < LANG_LABEL_PAIRS.length; i++) {
            const from = toTw ? LANG_LABEL_PAIRS[i][0] : LANG_LABEL_PAIRS[i][1];
            const to = toTw ? LANG_LABEL_PAIRS[i][1] : LANG_LABEL_PAIRS[i][0];
            if (text.startsWith(from)) {
                return to + text.slice(from.length);
            }
        }
        return text;
    }

    function mapDynamicSegment(seg, targetLang) {
        const exact = mapGenericText(seg, targetLang);
        if (exact) return exact;

        const ruled = applyRuleList(seg, DYNAMIC_SEGMENT_RULES, targetLang);
        if (ruled) return ruled;

        // Prefixed live-status segments (e.g., "翻译中：AI 翻译第 4/8 批 (49%)", "字幕翻译: ...", "片头片尾: ...")
        const toTw = targetLang === "zh-TW";
        const prefixPairs = [
            ["翻译中：", "翻譯中："],
            ["字幕翻译: ", "字幕翻譯: "],
            ["片头片尾: ", "片頭片尾: "]
        ];
        for (let i = 0; i < prefixPairs.length; i++) {
            const from = toTw ? prefixPairs[i][0] : prefixPairs[i][1];
            const to = toTw ? prefixPairs[i][1] : prefixPairs[i][0];
            if (seg.startsWith(from)) {
                const rest = seg.slice(from.length);
                const mappedRest = applyRuleList(rest, DYNAMIC_SEGMENT_RULES, targetLang) || mapGenericText(rest, targetLang) || rest;
                return to + mappedRest;
            }
        }
        return seg;
    }

    function mapDynamicGenericText(trimmed, targetLang, mode) {
        if (!trimmed) return null;
        const toTw = targetLang === "zh-TW";

        if (mode === "primary-list") {
            // Preserve user series/episode/movie titles; only localize known active-task category prefix badges
            const m = trimmed.match(/^\[(片头片尾|字幕翻译|中文搜索|系统|片頭片尾|字幕翻譯|中文搜尋|系統)\]( .+)$/);
            if (m) {
                const mappedCat = mapGenericText(m[1], targetLang);
                if (mappedCat && mappedCat !== m[1]) {
                    return `[${mappedCat}]${m[2]}`;
                }
            }
            return null;
        }

        const whole = applyRuleList(trimmed, DYNAMIC_WHOLE_RULES, targetLang);
        if (whole && whole !== trimmed) return whole;

        if (mode === "option") {
            const langCntRe = toTw ? /^(.+?)（(\d+) 条）$/ : /^(.+?)（(\d+) 條）$/;
            const lm = trimmed.match(langCntRe);
            if (lm) {
                const mappedLang = mapLanguageDisplayPrefix(lm[1], targetLang);
                return `${mappedLang}（${lm[2]} ${toTw ? "條" : "条"}）`;
            }

            const trackRe = toTw
                ? /^\[(外挂|内嵌)( #\d+)?\] ([^·]+)(.*)$/
                : /^\[(外掛|內嵌)( #\d+)?\] ([^·]+)(.*)$/;
            const tm = trimmed.match(trackRe);
            if (tm) {
                const origin = mapGenericText(tm[1], targetLang) || tm[1];
                const langPart = mapLanguageDisplayPrefix(tm[3], targetLang);
                return `[${origin}${tm[2] || ""}] ${langPart}${tm[4] || ""}`;
            }

            return null;
        }

        if (mode === "meta") {
            const parts = trimmed.split(/(\s*·\s*)/);
            let changed = false;
            for (let i = 0; i < parts.length; i += 2) {
                const seg = parts[i];
                if (!seg) continue;
                const mappedSeg = mapDynamicSegment(seg, targetLang);
                if (mappedSeg !== seg) {
                    parts[i] = mappedSeg;
                    changed = true;
                }
            }
            if (changed) return parts.join("");
        }

        return null;
    }

    function getLocalizationMode(el) {
        if (!el || !el.matches) return "exact";
        if (el.tagName === "OPTION") return "option";
        if (el.matches(".mainSubTitle, .captionItem, .sectionTitle, .formDialogHeaderTitle, .dialogHeaderTitle, h2, h3")) {
            return "heading";
        }
        if (
            el.matches(".itemTag, .tagItem, .listItemTag, .statusText, .editorDescription, .fieldDescription, .listItemBodyText.secondary, .listItemBodyText-secondary, .progressText, .progressDescription, .labelItem") ||
            !!el.closest('.lumina-native-status, .statusItem, [data-id*="Status"], [data-id="StatusCard"], .lumina-native-progress, .progressItem, [data-id*="Progress"], [data-id="ReleaseNotesLabel"]')
        ) {
            return "meta";
        }
        if (el.classList.contains("listItemBodyText")) {
            return "primary-list";
        }
        return "exact";
    }

    function localizeElementText(el, targetLang) {
        if (!el) return;
        const mode = getLocalizationMode(el);
        for (let i = 0; i < el.childNodes.length; i++) {
            const node = el.childNodes[i];
            if (node.nodeType === 3) {
                const raw = node.nodeValue || "";
                const trimmed = raw.trim();
                if (!trimmed) continue;
                let mapped = mapGenericText(trimmed, targetLang);
                if (!mapped && mode !== "exact") {
                    mapped = mapDynamicGenericText(trimmed, targetLang, mode);
                }
                if (mapped && mapped !== trimmed) {
                    node.nodeValue = raw.replace(trimmed, mapped);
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
            ".formDialogHeaderTitle",
            ".dialogHeaderTitle",
            ".editorDescription",
            ".fieldDescription",
            ".sectionTitle",
            ".captionItem",
            ".listLabel",
            ".labelItem",
            "a",
            "label",
            "option",
            "button",
            ".emby-button-foreground",
            ".button-text",
            ".checkboxLabel",
            ".inputLabel",
            ".selectLabel",
            ".statusText",
            ".progressText",
            ".progressDescription",
            ".itemTag",
            ".tagItem",
            ".listItemTag",
            "h2",
            "h3",
            ".listItemBodyText",
            ".listItemBodyText-secondary"
        ];
        container.querySelectorAll(selectors.join(",")).forEach((el) => {
            if (el.closest("#lumina-subtitle-active")) return;
            localizeElementText(el, lang);
        });
    }

    function localizePluginTabs() {
        const lang = currentLang;
        document.querySelectorAll(".emby-tab-button, .navMenuOptionText, .headerTabs button").forEach((el) => {
            const txt = (el.textContent || "").trim();
            if (TAB_LOCALIZE_NAMES.has(txt)) {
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

    // ==================== 4. Theme Detection & Scoped Emby-Aligned Styles ====================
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
            .querySelectorAll(".lumina-root, .lumina-modal-backdrop, .lumina-toast, .lumina-inline-test-res, .lumina-settings-shell, .lumina-native-shell")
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
  --lm-wide-max:1240px;
  --lm-settings-max:1040px;
}

/* ==================== Frame-0 Zero-Flash Layout Framing (Strictly Scoped to Lumina) ==================== */
/* 1. Wide shared native pages (Dashboard, Logs, User Subtitle Helper): keep native scrolling & visible form, unlock wide centered width from Frame 0 */
:where(.scrollSlider,.scrollSliderY):has(.tabContent:not(.hide) :is([data-data1="StopIntroDetection"],[data-data1="DashboardNextPage"],[data-data1="StartIntroDetection"],[data-data1="ClearLogs"],[data-data1="FilterLogs"],[data-data1="LogsNextPage"],[data-data1="ResetLogsFilter"],[data-data1="UserSubSearch"],[data-data1="UserSubClear"],[data-data1="UserSubRefresh"])),
:where(.page,.view):not(.hide):not(:has(.tabContent)) :where(.scrollSlider,.scrollSliderY):has(:is([data-data1="StopIntroDetection"],[data-data1="DashboardNextPage"],[data-data1="StartIntroDetection"],[data-data1="ClearLogs"],[data-data1="FilterLogs"],[data-data1="LogsNextPage"],[data-data1="ResetLogsFilter"],[data-data1="UserSubSearch"],[data-data1="UserSubClear"],[data-data1="UserSubRefresh"])){
  max-width:none!important;
  width:100%!important;
  box-sizing:border-box!important;
}
:where(.tabContent,.view,.page):not(.hide):not(.dialog):not(.formDialog):has([data-data1="StopIntroDetection"],[data-data1="DashboardNextPage"],[data-data1="StartIntroDetection"],[data-data1="ClearLogs"],[data-data1="FilterLogs"],[data-data1="LogsNextPage"],[data-data1="ResetLogsFilter"],[data-data1="UserSubSearch"],[data-data1="UserSubClear"],[data-data1="UserSubRefresh"]) :where(.readOnlyContent,.mainContentParent,.mainContent){
  max-width:none!important;
  width:100%!important;
  min-width:0!important;
  margin-left:0!important;
  margin-right:0!important;
  box-sizing:border-box!important;
}
:where(.tabContent,.view,.page):not(.hide):not(.dialog):not(.formDialog):has([data-data1="StopIntroDetection"],[data-data1="DashboardNextPage"],[data-data1="StartIntroDetection"],[data-data1="ClearLogs"],[data-data1="FilterLogs"],[data-data1="LogsNextPage"],[data-data1="ResetLogsFilter"],[data-data1="UserSubSearch"],[data-data1="UserSubClear"],[data-data1="UserSubRefresh"]) :where(.mainSubTitle,.editorDescription,form){
  max-width:var(--lm-wide-max)!important;
  width:100%!important;
  margin-left:0!important;
  margin-right:auto!important;
  margin-inline-start:0!important;
  margin-inline-end:auto!important;
  text-align:left!important;
  box-sizing:border-box!important;
}

/* 2. Settings tabs (Subtitle, Search, IntroSkip): bounded internal scroll + left-aligned 1040px width from Frame 0 (never matches .hide tabs) */
:where([is="emby-scroller"],.scrollFrameY):has(.tabContent:not(.hide) :is([data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"])),
.tabContent:not(.hide) :where([is="emby-scroller"],.scrollFrameY):has(:is([data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"])),
:where(.page,.view):not(.hide):not(:has(.tabContent)) :where([is="emby-scroller"],.scrollFrameY):has(:is([data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"])){
  overflow:hidden!important;
  overflow-y:hidden!important;
  overflow-x:hidden!important;
}
:where(.scrollSlider,.scrollSliderY):has(.tabContent:not(.hide) :is([data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"])),
.tabContent:not(.hide) :where(.scrollSlider,.scrollSliderY):has(:is([data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"])){
  max-width:none!important;
  width:100%!important;
  box-sizing:border-box!important;
  padding-bottom:0!important;
  margin-bottom:0!important;
  min-height:0!important;
  height:auto!important;
}
:where(.scrollSlider,.scrollSliderY):has(.tabContent:not(.hide) :is([data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"])) > .tabContent:not(.hide),
:where(.tabContent,.view,.page):not(.hide):not(.dialog):not(.formDialog):has([data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"]) :where(.readOnlyContent,.mainContentParent,.mainContent){
  max-width:none!important;
  width:100%!important;
  min-width:0!important;
  margin-left:0!important;
  margin-right:0!important;
  margin-inline-start:0!important;
  margin-inline-end:0!important;
  align-self:stretch!important;
  box-sizing:border-box!important;
}
:where(.tabContent,.view,.page):not(.hide):not(.dialog):not(.formDialog):has([data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"]) :where(.mainSubTitle,.editorDescription){
  max-width:var(--lm-settings-max)!important;
  width:100%!important;
  margin-left:0!important;
  margin-right:auto!important;
  margin-inline-start:0!important;
  margin-inline-end:auto!important;
  text-align:left!important;
  box-sizing:border-box!important;
}
:where(.tabContent,.view,.page):not(.hide):not(.dialog):not(.formDialog):has([data-data1="TestSubtitleApi"],[data-id="EnableSubtitleTranslation"],[data-id="EnableChineseSearch"],[data-data1="ClearIntroCache"],[data-id="EnableIntroOutroTakeover"]) form{
  max-width:none!important;
  width:100%!important;
  margin-left:0!important;
  margin-right:0!important;
  margin-inline-start:0!important;
  margin-inline-end:0!important;
  text-align:left!important;
  box-sizing:border-box!important;
}

/* Fluid Host Unlocking (Scoped only to active Lumina tabs/pages) */
.lumina-page-host{max-width:none!important;box-sizing:border-box!important}
.lumina-fluid-ancestor{max-width:none!important;width:100%!important;min-width:0!important;flex-basis:auto!important;align-self:stretch!important;box-sizing:border-box!important}
.lumina-fluid-nomargin{margin-left:0!important;margin-right:0!important;margin-inline-start:0!important;margin-inline-end:0!important}
.lumina-scroll-locked{overflow:hidden!important;overflow-y:hidden!important;overflow-x:hidden!important;overscroll-behavior:none!important}
.lumina-slider-reset{padding-bottom:0!important;margin-bottom:0!important;min-height:0!important;height:auto!important}
.lumina-slider-pad-x{padding-left:clamp(14px,2.2vw,32px)!important;padding-right:clamp(14px,2.2vw,32px)!important}
.lumina-slider-pad-r{padding-right:clamp(14px,2.2vw,32px)!important}
.lumina-active-tab{text-align:left!important}
.lumina-active-tab .auto-center{margin-left:0!important;margin-right:auto!important;margin-inline-start:0!important;margin-inline-end:auto!important}
.lumina-active-tab .mainSubTitle{margin-top:2px!important;margin-bottom:4px!important;width:100%!important;margin-left:0!important;margin-right:auto!important;margin-inline-start:0!important;margin-inline-end:auto!important;text-align:left!important;font-family:var(--lm-font)!important;box-sizing:border-box!important}
.lumina-active-tab .editorDescription{margin-top:0!important;margin-bottom:10px!important;width:100%!important;margin-left:0!important;margin-right:auto!important;margin-inline-start:0!important;margin-inline-end:auto!important;text-align:left!important;font-family:var(--lm-font)!important;box-sizing:border-box!important}
.lumina-active-tab.lumina-mode-wide .mainSubTitle,
.lumina-active-tab.lumina-mode-wide .editorDescription{max-width:var(--lm-wide-max)!important}
.lumina-active-tab.lumina-mode-settings .mainSubTitle,
.lumina-active-tab.lumina-mode-settings .editorDescription{max-width:var(--lm-settings-max)!important}

/* Strict 3-Color Palette: 1) Neutral Dark/Light Base  2) Emby Green Accent  3) Soft Coral Red */
.lumina-root,.lumina-modal-backdrop,.lumina-toast,.lumina-inline-test-res,.lumina-settings-shell,.lumina-native-shell{
  --lm-accent:var(--theme-primary-color,#52b54b);
  --lm-accent-text:#7ad374;
  --lm-accent-soft:rgba(82,181,75,.14);
  --lm-accent-border:rgba(82,181,75,.38);
  --lm-danger:#e06c65;
  --lm-danger-soft:rgba(224,108,101,.14);
  --lm-danger-border:rgba(224,108,101,.38);
  --lm-text:#eceff1;
  --lm-muted:#9aa3ae;
  --lm-surface:rgba(255,255,255,.038);
  --lm-card:#1e2126;
  --lm-card-hover:rgba(255,255,255,.065);
  --lm-modal-bg:#181b20;
  --lm-sticky-bg:rgba(24,27,32,.95);
  --lm-input-bg:#14171b;
  --lm-opt-bg:#1e2126;
  --lm-border:rgba(255,255,255,.10);
  --lm-btn-bg:rgba(255,255,255,.07);
  --lm-btn-hover:rgba(255,255,255,.13);
  --lm-bar-bg:rgba(255,255,255,.12);
  --lm-poster-bg:#23272e;
  --lm-scroll-thumb:rgba(255,255,255,.22);
  --lm-scroll-thumb-hover:rgba(255,255,255,.38);
  font-family:var(--lm-font);
  font-variant-numeric:tabular-nums;
}
.lumina-root.lumina-light,.lumina-modal-backdrop.lumina-light,.lumina-toast.lumina-light,.lumina-inline-test-res.lumina-light,.lumina-settings-shell.lumina-light,.lumina-native-shell.lumina-light{
  --lm-accent:var(--theme-primary-color,#52b54b);
  --lm-accent-text:#2e7d32;
  --lm-accent-soft:rgba(46,125,50,.10);
  --lm-accent-border:rgba(46,125,50,.32);
  --lm-danger:#c6453e;
  --lm-danger-soft:rgba(198,69,62,.10);
  --lm-danger-border:rgba(198,69,62,.32);
  --lm-text:#1f2328;
  --lm-muted:#5f6770;
  --lm-surface:rgba(0,0,0,.028);
  --lm-card:#ffffff;
  --lm-card-hover:rgba(0,0,0,.045);
  --lm-modal-bg:#ffffff;
  --lm-sticky-bg:rgba(255,255,255,.95);
  --lm-input-bg:#ffffff;
  --lm-opt-bg:#ffffff;
  --lm-border:rgba(0,0,0,.10);
  --lm-btn-bg:#ffffff;
  --lm-btn-hover:#eceff2;
  --lm-bar-bg:rgba(0,0,0,.10);
  --lm-poster-bg:#e6eaef;
  --lm-scroll-thumb:rgba(0,0,0,.20);
  --lm-scroll-thumb-hover:rgba(0,0,0,.36);
}

/* Sleek Thin Scrollbars Inside Settings & Modal Surfaces */
.lumina-settings-shell,.lumina-multiselect-grid,.lumina-modal-body{
  scrollbar-width:thin;
  scrollbar-color:var(--lm-scroll-thumb) transparent;
}
.lumina-settings-shell::-webkit-scrollbar,.lumina-multiselect-grid::-webkit-scrollbar,.lumina-modal-body::-webkit-scrollbar{width:7px;height:7px}
.lumina-settings-shell::-webkit-scrollbar-track,.lumina-multiselect-grid::-webkit-scrollbar-track,.lumina-modal-body::-webkit-scrollbar-track{background:transparent}
.lumina-settings-shell::-webkit-scrollbar-thumb,.lumina-multiselect-grid::-webkit-scrollbar-thumb,.lumina-modal-body::-webkit-scrollbar-thumb{background:var(--lm-scroll-thumb);border-radius:999px}
.lumina-settings-shell::-webkit-scrollbar-thumb:hover,.lumina-multiselect-grid::-webkit-scrollbar-thumb:hover,.lumina-modal-body::-webkit-scrollbar-thumb:hover{background:var(--lm-scroll-thumb-hover)}

/* Shared Utility Primitives (Subtitle Modal, Toasts & Subtitle Settings Live Progress Strip) */
.lumina-root{color:var(--lm-text);font-size:13px;line-height:1.5;min-width:0;box-sizing:border-box}
.lumina-root *,.lumina-modal *{box-sizing:border-box;font-family:var(--lm-font)}
.lumina-ico{width:15px;height:15px;flex-shrink:0;display:inline-block;vertical-align:middle}
.lumina-ellipsis{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}

/* Inline API Test Result (Subtitle Settings Page) */
.lumina-inline-test-wrap{display:flex!important;align-items:center;gap:10px;flex-wrap:wrap;vertical-align:middle;width:100%}
.lumina-inline-test-res{display:inline-flex;align-items:center;gap:6px;padding:6px 12px;border-radius:4px;font-size:12.5px;font-weight:500;line-height:1.4;flex:1 1 240px;max-width:none;min-width:0;word-break:break-word;border:1px solid var(--lm-border);background:var(--lm-surface);color:var(--lm-muted)}
.lumina-inline-test-res.lumina-tr-ok{background:var(--lm-accent-soft);border-color:var(--lm-accent-border);color:var(--lm-accent-text)}
.lumina-inline-test-res.lumina-tr-err{background:var(--lm-danger-soft);border-color:var(--lm-danger-border);color:var(--lm-danger)}

/* Toast Notifications */
.lumina-toast{position:fixed;right:20px;bottom:20px;z-index:100050;background:var(--lm-modal-bg);color:var(--lm-text);border:1px solid var(--lm-accent-border);border-left:3px solid var(--lm-accent);border-radius:6px;padding:10px 14px;font-size:13px;font-weight:500;box-shadow:0 8px 24px rgba(0,0,0,.28);max-width:min(380px,calc(100vw - 32px))}
.lumina-toast.lumina-err{border-color:var(--lm-danger-border);border-left-color:var(--lm-danger);color:var(--lm-danger)}

/* Buttons, Selects & Badges (Used by Subtitle Modal & Progress Cards) */
.lumina-btn{display:inline-flex;align-items:center;justify-content:center;gap:6px;min-height:34px;padding:6px 12px;border-radius:4px;border:1px solid var(--lm-border);background:var(--lm-btn-bg);color:var(--lm-text);font-size:12.5px;font-weight:500;cursor:pointer;transition:background .15s,border-color .15s,opacity .15s,filter .15s;white-space:nowrap;flex-shrink:0}
.lumina-btn:hover:not(:disabled){background:var(--lm-btn-hover);border-color:var(--lm-accent-border)}
.lumina-btn:focus-visible{outline:2px solid var(--lm-accent);outline-offset:1px}
.lumina-btn:disabled{opacity:.45;cursor:not-allowed}
.lumina-btn-primary{background:var(--lm-accent);border-color:var(--lm-accent);color:#fff}
.lumina-btn-primary:hover:not(:disabled){filter:brightness(1.06);background:var(--lm-accent);border-color:var(--lm-accent);color:#fff}
.lumina-btn-icon{min-height:30px;width:30px;padding:0}
.lumina-select{min-height:34px;background:var(--lm-input-bg);color:var(--lm-text);border:1px solid var(--lm-border);border-radius:4px;padding:5px 10px;font-size:12.5px;outline:none;max-width:100%}
.lumina-select-sm{min-height:29px;padding:3px 8px;font-size:12px}
.lumina-select:focus{border-color:var(--lm-accent)}
.lumina-select option{background:var(--lm-opt-bg);color:var(--lm-text)}
.lumina-badge{display:inline-flex;align-items:center;gap:4px;padding:2px 8px;border-radius:4px;font-size:11.5px;font-weight:500;white-space:nowrap;border:1px solid var(--lm-border);background:var(--lm-surface);color:var(--lm-muted)}
.lumina-b-accent{background:var(--lm-accent-soft);color:var(--lm-accent-text);border-color:var(--lm-accent-border)}
.lumina-b-danger{background:var(--lm-danger-soft);color:var(--lm-danger);border-color:var(--lm-danger-border)}
.lumina-empty{padding:28px 16px;text-align:center;color:var(--lm-muted);font-size:13px}

/* Active Progress Strip (Subtitle Settings Page) */
.lumina-active-panel{background:var(--lm-card);border:1px solid var(--lm-border);border-radius:6px;padding:9px 14px;margin-bottom:12px;width:100%}
.lumina-active-head{display:flex;align-items:center;gap:8px;font-weight:600;font-size:13px;color:var(--lm-text)}
.lumina-active-idle{display:flex;align-items:center;gap:8px;color:var(--lm-muted);font-size:12.5px}
.lumina-dot{width:8px;height:8px;border-radius:50%;background:var(--lm-muted);opacity:.55;flex-shrink:0}
.lumina-dot-live{background:var(--lm-accent);opacity:1;box-shadow:0 0 0 0 rgba(82,181,75,.6);animation:luminaPulse 1.6s infinite}
@keyframes luminaPulse{0%{box-shadow:0 0 0 0 rgba(82,181,75,.55)}70%{box-shadow:0 0 0 6px rgba(82,181,75,0)}100%{box-shadow:0 0 0 0 rgba(82,181,75,0)}}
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
.lumina-bar{height:4px;border-radius:999px;background:var(--lm-bar-bg);overflow:hidden;margin:6px 0}
.lumina-bar-fill{height:100%;border-radius:999px;background:var(--lm-accent);transition:width .3s ease}
.lumina-sub-settings-live{grid-column:1 / -1!important;width:100%!important;margin-top:8px!important}
.lumina-active-summary{font-size:12px;color:var(--lm-muted);margin-top:5px}

/* Subtitle Translation Modal */
.lumina-modal-backdrop{position:fixed;inset:0;z-index:100020;background:rgba(0,0,0,.55);backdrop-filter:blur(3px);display:flex;align-items:center;justify-content:center;padding:16px}
.lumina-modal{background:var(--lm-modal-bg);color:var(--lm-text);border:1px solid var(--lm-border);border-radius:8px;width:min(94vw,680px);max-width:100%;max-height:min(88dvh,88vh);display:flex;flex-direction:column;box-shadow:0 16px 40px rgba(0,0,0,.35);overflow:hidden;font-size:13px;line-height:1.5}
.lumina-modal-head{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:14px 16px;border-bottom:1px solid var(--lm-border);flex-shrink:0}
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
.lumina-banner{padding:10px 12px;border-radius:6px;font-size:12.5px;margin-top:10px;border:1px solid var(--lm-border)}
.lumina-banner-ok{background:var(--lm-accent-soft);border-color:var(--lm-accent-border);color:var(--lm-accent-text)}
.lumina-banner-err{background:var(--lm-danger-soft);border-color:var(--lm-danger-border);color:var(--lm-danger)}

/* ==================== Shared Native GenericEdit Wide Polish (Dashboard, Logs, User Subtitle) ==================== */
.lumina-native-shell{
  width:100%!important;
  max-width:var(--lm-wide-max)!important;
  min-width:0!important;
  margin:0 auto 0 0!important;
  margin-inline-start:0!important;
  margin-inline-end:auto!important;
  padding:4px 0 28px!important;
  box-sizing:border-box!important;
  text-align:left!important;
  font-family:var(--lm-font)!important;
  font-variant-numeric:tabular-nums;
}
.lumina-native-shell *{font-family:var(--lm-font);box-sizing:border-box}
.lumina-native-shell :where(.mainContentParent,.mainContent,.readOnlyContent,.genericEditContainer,.genericEditForm,.verticalSection,.fieldsets,.fieldsets-item,fieldset,.fieldset-fields,.fieldset-fields-nested,.fieldset-field,.auto-center){
  max-width:none!important;
  min-width:0!important;
  width:100%!important;
  margin-left:0!important;
  margin-right:0!important;
  margin-inline-start:0!important;
  margin-inline-end:0!important;
  text-align:left!important;
}
.lumina-native-shell :where(.horizontalSection,.allSection,.buttonGroup,.fieldset-actions,.lumina-native-actions){
  justify-content:flex-start!important;
  text-align:left!important;
  margin-left:0!important;
  margin-inline-start:0!important;
}
.lumina-native-shell .readOnlyContent,
.lumina-native-shell .genericEditContainer,
.lumina-native-shell .genericEditForm,
.lumina-native-shell .inputContainer,
.lumina-native-shell .selectContainer,
.lumina-native-shell .checkboxContainer,
.lumina-native-shell .textareaContainer,
.lumina-native-shell .paperList,
.lumina-native-shell .genericList,
.lumina-native-shell .emby-input,
.lumina-native-shell .emby-select,
.lumina-native-shell .emby-textarea,
.lumina-native-shell .fieldDescription,
.lumina-native-shell .editorDescription,
.lumina-native-shell .fldContainer,
.lumina-native-shell .editorField,
.lumina-native-shell .fieldContainer{
  max-width:none!important;
  min-width:0!important;
}
.lumina-native-shell input:not([type="checkbox"]):not([type="radio"]):not([type="button"]):not([type="submit"]),
.lumina-native-shell select,
.lumina-native-shell textarea{
  width:100%!important;
  max-width:none!important;
}

/* 12-Column Non-Invasive Responsive Layout Grid */
.lumina-native-shell .lumina-native-grid{
  display:grid!important;
  grid-template-columns:repeat(12,minmax(0,1fr))!important;
  gap:10px 14px!important;
  align-items:start!important;
  width:100%!important;
}
.lumina-native-shell .lumina-native-grid > *{
  grid-column:1 / -1!important;
  min-width:0!important;
  margin-top:0!important;
  margin-bottom:0!important;
}
.lumina-native-shell .lumina-native-grid > .lumina-col-6{grid-column:span 6!important}
.lumina-native-shell .lumina-native-grid > .lumina-col-4{grid-column:span 4!important}
.lumina-native-shell .lumina-native-grid > .lumina-col-3{grid-column:span 3!important}

.lumina-native-shell[data-lm-w="sm"] .lumina-native-grid > .lumina-col-3,
.lumina-native-shell[data-lm-w="sm"] .lumina-native-grid > .lumina-col-4{
  grid-column:span 6!important;
}
.lumina-native-shell[data-lm-w="xs"] .lumina-native-grid > .lumina-col-6,
.lumina-native-shell[data-lm-w="xs"] .lumina-native-grid > .lumina-col-4,
.lumina-native-shell[data-lm-w="xs"] .lumina-native-grid > .lumina-col-3{
  grid-column:1 / -1!important;
}
@media (max-width:760px){
  .lumina-native-shell:not([data-lm-w]) .lumina-native-grid > .lumina-col-6,
  .lumina-native-shell:not([data-lm-w]) .lumina-native-grid > .lumina-col-4,
  .lumina-native-shell:not([data-lm-w]) .lumina-native-grid > .lumina-col-3{
    grid-column:1 / -1!important;
  }
}

/* Crisp Section Captions & Compact Spacers */
.lumina-native-shell .lumina-native-caption{
  margin-top:8px!important;
  padding-top:12px!important;
  border-top:1px solid var(--lm-border)!important;
  display:flex!important;
  align-items:center!important;
  gap:8px!important;
}
.lumina-native-shell .lumina-native-caption.lumina-first-section{
  margin-top:2px!important;
  padding-top:2px!important;
  border-top:none!important;
}
.lumina-native-shell .lumina-native-spacer{
  height:2px!important;
  min-height:0!important;
  padding:0!important;
  overflow:hidden!important;
}

/* Crisp EditorButtonGroup & Action Rows */
.lumina-native-shell .lumina-native-actions,
.lumina-native-shell .lumina-native-actions :where(.buttonGroup,.editorButtonGroup,.fldButtonGroup,.emby-button-group,.buttonItems),
.lumina-native-shell .lumina-native-actions :has(> button[data-data1]){
  display:flex!important;
  flex-wrap:wrap!important;
  align-items:center!important;
  gap:8px 10px!important;
  width:100%!important;
}
.lumina-native-shell .lumina-native-actions button{
  margin:0!important;
  min-height:36px;
  border-radius:6px;
  display:inline-flex;
  align-items:center;
  justify-content:center;
  gap:6px;
  white-space:nowrap;
  flex-shrink:0;
}

/* Crisp Progress Bars */
.lumina-native-shell .lumina-native-progress{
  background:var(--lm-surface);
  border:1px solid var(--lm-border);
  border-radius:8px;
  padding:10px 14px!important;
}
.lumina-native-shell :where(.itemProgressBar,.listItemProgressBar,.progressBar,progress){
  border-radius:999px;
  overflow:hidden;
}
.lumina-native-shell .itemProgressBarForeground{
  border-radius:999px;
}

/* Crisp GenericItemList Rows (Roomy Toggle + Button1 + Button2 Alignment) */
.lumina-native-shell .paperList,
.lumina-native-shell .genericList{
  background:var(--lm-surface);
  border:1px solid var(--lm-border);
  border-radius:8px;
  overflow:hidden;
  padding:2px 0!important;
}
.lumina-native-shell .paperList .listItem,
.lumina-native-shell .genericList .listItem{
  display:flex!important;
  align-items:center!important;
  gap:8px 12px!important;
  padding:10px 14px!important;
  min-height:54px;
  border-bottom:1px solid var(--lm-border);
  transition:background .15s ease;
}
.lumina-native-shell .paperList .listItem.listItem-withContentWrapper,
.lumina-native-shell .genericList .listItem.listItem-withContentWrapper,
.lumina-native-shell .paperList .listItem.ge-itemlist-listitem,
.lumina-native-shell .genericList .listItem.ge-itemlist-listitem,
.lumina-native-shell .paperList .listItem:has(> .listItem-content),
.lumina-native-shell .genericList .listItem:has(> .listItem-content),
.lumina-native-shell .paperList .listItem:has(> .listItem-inner),
.lumina-native-shell .genericList .listItem:has(> .listItem-inner),
.lumina-native-shell .paperList .listItem:has(> .ge-itemlist-listitem-listitemcontent),
.lumina-native-shell .genericList .listItem:has(> .ge-itemlist-listitem-listitemcontent){
  flex-direction:column!important;
  align-items:stretch!important;
  gap:6px!important;
}
.lumina-native-shell .paperList .listItem:last-child,
.lumina-native-shell .genericList .listItem:last-child{
  border-bottom:none;
}
.lumina-native-shell .paperList .listItem:hover,
.lumina-native-shell .genericList .listItem:hover{
  background:var(--lm-card-hover);
}

/* Crisp Status Cards (Higher specificity & after generic list rules so Emby StatusItem rows never double-pad) */
.lumina-native-shell .lumina-native-status{
  background:var(--lm-surface);
  border:1px solid var(--lm-border);
  border-radius:8px;
  padding:10px 14px!important;
  align-self:stretch!important;
}
.lumina-native-shell .lumina-native-status .paperList,
.lumina-native-shell .lumina-native-status .genericList{
  background:transparent!important;
  border:none!important;
  border-radius:0!important;
  box-shadow:none!important;
  padding:0!important;
}
.lumina-native-shell .lumina-native-status .listItem,
.lumina-native-shell .lumina-native-status .paperList .listItem,
.lumina-native-shell .lumina-native-status .genericList .listItem,
.lumina-native-shell .lumina-native-status .paperList .listItem:hover,
.lumina-native-shell .lumina-native-status .genericList .listItem:hover{
  padding:0!important;
  min-height:0!important;
  border-bottom:none!important;
  background:transparent!important;
}
.lumina-native-shell .listItem-content,
.lumina-native-shell .listItem-inner,
.lumina-native-shell .ge-itemlist-listitem-listitemcontent{
  display:flex!important;
  align-items:center!important;
  gap:10px 12px!important;
  width:100%!important;
  min-width:0!important;
  box-sizing:border-box!important;
  overflow:visible!important;
}
.lumina-native-shell .ge-itemlist-listitem-imagecontainer{
  align-self:flex-start!important;
  margin-top:2px!important;
  margin-inline:0!important;
  flex-shrink:0!important;
}
.lumina-native-shell .listItemBody{
  flex:1 1 280px!important;
  min-width:0!important;
  padding:0!important;
}
.lumina-native-shell .ge-progress{
  width:100%;
  margin-top:4px;
  gap:8px;
}
.lumina-native-shell .listItemBodyText{
  line-height:1.42!important;
}
.lumina-native-shell .listItemBodyText.secondary,
.lumina-native-shell .listItemBodyText-secondary{
  font-size:12.5px!important;
  line-height:1.45!important;
  white-space:normal!important;
  overflow:visible!important;
  text-overflow:clip!important;
  margin-top:2px!important;
  opacity:.82;
  font-variant-numeric:tabular-nums;
}
.lumina-native-shell :where(.itemTag,.tagItem,.listItemTag){
  display:inline-flex!important;
  align-items:center!important;
  gap:4px!important;
  padding:2px 9px!important;
  border-radius:999px!important;
  font-size:12px!important;
  font-weight:600!important;
  line-height:1.35!important;
  white-space:nowrap!important;
  flex-shrink:0!important;
  font-variant-numeric:tabular-nums!important;
}
.lumina-native-shell .ge-listitem-tag{
  display:inline-flex!important;
  align-items:center!important;
  padding:1px 7px!important;
  border-radius:999px!important;
  font-size:11.5px!important;
  font-weight:600!important;
  line-height:1.35!important;
  white-space:nowrap!important;
  vertical-align:middle!important;
  font-variant-numeric:tabular-nums!important;
}
.lumina-native-shell .listItem :where(button,.listItemButton,.emby-toggle-label,.toggleContainer){
  flex-shrink:0!important;
  white-space:nowrap!important;
  margin:0!important;
  align-self:center!important;
}
.lumina-native-shell .listItem .checkboxContainer,
.lumina-native-shell .listItem .ge-itemlist-listitem-togglecontainer{
  width:auto!important;
  flex:0 0 auto!important;
  margin:0 0 0 2px!important;
  align-self:center!important;
  display:inline-flex!important;
  align-items:center!important;
  white-space:nowrap!important;
}
.lumina-native-shell .listItem .ge-itemlist-listitem-togglecontainer label{
  display:inline-flex!important;
  align-items:center!important;
  gap:4px;
  margin:0!important;
  width:auto!important;
}
.lumina-native-shell .listItem button:not(.paper-icon-button-light){
  height:auto!important;
  min-height:32px!important;
  padding:5px 12px!important;
  border-radius:999px!important;
  font-size:12.5px!important;
  line-height:1.25!important;
  display:inline-flex!important;
  align-items:center!important;
  justify-content:center!important;
  gap:5px!important;
  align-self:center!important;
}
.lumina-native-shell .listItem :where(.listItemAside,.listItemActions,.listItemButtons){
  display:inline-flex!important;
  align-items:center!important;
  gap:8px!important;
  flex-shrink:0!important;
  flex-wrap:nowrap!important;
}

/* Narrow / Mobile Wrapping for Native List Rows & Actions */
.lumina-native-shell[data-lm-w="sm"] .paperList .listItem,
.lumina-native-shell[data-lm-w="sm"] .genericList .listItem,
.lumina-native-shell[data-lm-w="sm"] .listItem-content,
.lumina-native-shell[data-lm-w="sm"] .listItem-inner,
.lumina-native-shell[data-lm-w="sm"] .ge-itemlist-listitem-listitemcontent,
.lumina-native-shell[data-lm-w="xs"] .paperList .listItem,
.lumina-native-shell[data-lm-w="xs"] .genericList .listItem,
.lumina-native-shell[data-lm-w="xs"] .listItem-content,
.lumina-native-shell[data-lm-w="xs"] .listItem-inner,
.lumina-native-shell[data-lm-w="xs"] .ge-itemlist-listitem-listitemcontent{
  flex-wrap:wrap!important;
}
.lumina-native-shell[data-lm-w="sm"] .listItemBody,
.lumina-native-shell[data-lm-w="xs"] .listItemBody{
  flex:1 1 200px!important;
}
.lumina-native-shell[data-lm-w="xs"] .listItem :where(.listItemAside,.listItemActions,.listItemButtons){
  flex-wrap:wrap!important;
  gap:6px!important;
  width:100%!important;
}
.lumina-native-shell[data-lm-w="xs"] .lumina-native-actions button{
  flex:1 1 auto;
}

/* Subtle Scoped Polish for Lumina Native Modal Dialogs (SeriesEpisodesDialogView, EpisodeTranslateDialogView & PluginUpdateDialogView) */
:where(.dialog,.formDialog):has([data-data1="TranslateSeriesFromDialog"],[data-data1="RefreshSeriesDialog"],[data-id="SelectedSourceLanguage"],[data-id="SelectedTrackKey"],[data-id="EnableAutoUpdateCheck"],[data-data1="CheckUpdateInDialog"]){
  font-family:var(--lm-font);
  font-variant-numeric:tabular-nums;
}
:where(.dialog,.formDialog):has([data-data1="TranslateSeriesFromDialog"],[data-data1="RefreshSeriesDialog"],[data-id="SelectedSourceLanguage"],[data-id="SelectedTrackKey"],[data-id="EnableAutoUpdateCheck"],[data-data1="CheckUpdateInDialog"]) .listItem{
  gap:8px 10px;
}
:where(.dialog,.formDialog):has([data-data1="TranslateSeriesFromDialog"],[data-data1="RefreshSeriesDialog"],[data-id="SelectedSourceLanguage"],[data-id="SelectedTrackKey"],[data-id="EnableAutoUpdateCheck"],[data-data1="CheckUpdateInDialog"]) .listItemBodyText.secondary,
:where(.dialog,.formDialog):has([data-data1="TranslateSeriesFromDialog"],[data-data1="RefreshSeriesDialog"],[data-id="SelectedSourceLanguage"],[data-id="SelectedTrackKey"],[data-id="EnableAutoUpdateCheck"],[data-data1="CheckUpdateInDialog"]) .listItemBodyText-secondary{
  white-space:normal;
  line-height:1.45;
}
:where(.dialog,.formDialog):has([data-data1="TranslateSeriesFromDialog"],[data-data1="RefreshSeriesDialog"],[data-id="SelectedSourceLanguage"],[data-id="SelectedTrackKey"],[data-id="EnableAutoUpdateCheck"],[data-data1="CheckUpdateInDialog"]) :where(.itemTag,.tagItem,.listItemTag){
  border-radius:999px;
  white-space:nowrap;
  flex-shrink:0;
}
:where(.dialog,.formDialog):has([data-id="EnableAutoUpdateCheck"],[data-data1="CheckUpdateInDialog"]) :where([data-id="ReleaseNotesLabel"],.labelItem){
  white-space:pre-line;
  line-height:1.5;
}

/* ==================== GenericUI Settings Pages (Left-Aligned 1040px + Edge Scroll + Sticky Save Bar) ==================== */
.lumina-settings-shell{
  width:100%!important;
  max-width:none!important;
  min-width:0!important;
  box-sizing:border-box!important;
  height:var(--lm-shell-height,auto)!important;
  max-height:var(--lm-shell-height,none)!important;
  overflow-y:auto!important;
  overflow-x:hidden!important;
  overscroll-behavior:contain;
  scrollbar-gutter:stable;
  padding:4px 12px 0 0!important;
  margin:var(--lm-top-offset,0px) 0 0 0!important;
  margin-inline-start:0!important;
  margin-inline-end:0!important;
  text-align:left!important;
  font-family:var(--lm-font)!important;
}
.lumina-settings-shell.lumina-settings-grid{
  max-width:var(--lm-settings-max)!important;
  margin:var(--lm-top-offset,0px) auto 0 0!important;
  margin-inline-start:0!important;
  margin-inline-end:auto!important;
}
.lumina-settings-shell:not(.lumina-settings-grid) > .mainContentParent,
.lumina-settings-shell:not(.lumina-settings-grid) > .genericEditContainer,
.lumina-settings-shell:not(.lumina-settings-grid) > .lumina-settings-grid{
  width:100%!important;
  max-width:var(--lm-settings-max)!important;
  margin-left:0!important;
  margin-right:auto!important;
  margin-inline-start:0!important;
  margin-inline-end:auto!important;
}
.lumina-settings-shell *{font-family:var(--lm-font);box-sizing:border-box}
.lumina-settings-shell :where(.mainContent,.readOnlyContent,.genericEditContainer,.genericEditForm,.verticalSection,.fieldsets,.fieldsets-item,fieldset,legend,.fieldset-fields,.fieldset-fields-nested,.fieldset-field,.auto-center,.infoBanner,.statusItem,.fldContainer,.editorField,.fieldContainer,.inputContainer,.selectContainer,.checkboxContainer,.toggleContainer,.textareaContainer,.paperList,.genericList,.listItem){
  max-width:none!important;
  min-width:0!important;
  margin-left:0!important;
  margin-right:0!important;
  margin-inline-start:0!important;
  margin-inline-end:0!important;
  text-align:left!important;
}
.lumina-settings-shell :where(.mainContent,.verticalSection,.fieldsets,.fieldsets-item,fieldset,.fieldset-fields,.fieldset-fields-nested){
  width:100%!important;
  align-items:stretch!important;
  justify-items:stretch!important;
}
.lumina-settings-shell :where(.horizontalSection,.allSection,.buttonGroup,.fieldset-actions,.lumina-settings-action-row,.lumina-inline-test-wrap){
  display:flex!important;
  flex-wrap:wrap!important;
  justify-content:flex-start!important;
  align-items:center!important;
  gap:10px!important;
  width:100%!important;
  margin-left:0!important;
  margin-right:0!important;
  margin-inline-start:0!important;
  margin-inline-end:0!important;
}
.lumina-settings-shell :where(.horizontalSection,.allSection,.buttonGroup,.fieldset-actions,.lumina-settings-action-row,.lumina-inline-test-wrap) > button,
.lumina-settings-shell .btnButtonItem{
  margin-left:0!important;
  margin-right:0!important;
  margin-inline-start:0!important;
  margin-inline-end:0!important;
}
.lumina-settings-shell .emby-input,
.lumina-settings-shell .emby-select,
.lumina-settings-shell .emby-textarea,
.lumina-settings-shell .fieldDescription,
.lumina-settings-shell .editorDescription{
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
  justify-content:flex-start!important;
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
.lumina-settings-shell[data-lm-w="xs"] .lumina-settings-action-row{flex-direction:column;align-items:stretch}
.lumina-settings-shell[data-lm-w="xs"] .lumina-settings-action-row button,
.lumina-settings-shell[data-lm-w="xs"] .lumina-settings-sticky-save button{width:100%!important;min-height:42px!important}
.lumina-settings-shell[data-lm-w="xs"] .lumina-inline-test-wrap{flex-direction:column;align-items:stretch}
.lumina-settings-shell[data-lm-w="xs"] .lumina-inline-test-res{width:100%;flex:none}
.lumina-settings-shell[data-lm-w="xs"] .lumina-multiselect-grid{grid-template-columns:1fr!important}

/* Viewport-Level Modal & Toast Media Rules */
@media (max-width:640px){
  .lumina-modal-backdrop{padding:0;align-items:flex-end}
  .lumina-modal{width:100%;max-height:min(92dvh,92vh);border-radius:12px 12px 0 0;border-left:none;border-right:none;border-bottom:none}
  .lumina-modal-head{flex-wrap:wrap;padding:12px 14px;gap:8px}
  .lumina-modal-foot{padding:10px 14px}
  .lumina-modal-foot .lumina-btn{flex:1 1 0;min-height:40px}
  .lumina-field-grid{grid-template-columns:1fr}
  .lumina-toast{left:12px;right:12px;bottom:12px;max-width:none}
}
@media (max-height:540px){
  .lumina-modal{max-height:min(95dvh,95vh)}
  .lumina-modal-head,.lumina-modal-foot{padding:9px 14px}
  .lumina-modal-body{padding:10px 14px}
}
.lumina-preview-box{
  margin-top:12px;
  border:1px solid var(--lm-border);
  border-radius:8px;
  background:var(--lm-surface);
  overflow:hidden;
}
.lumina-preview-head{
  display:flex;
  align-items:center;
  justify-content:space-between;
  gap:8px;
  flex-wrap:wrap;
  padding:8px 12px;
  border-bottom:1px solid var(--lm-border);
  font-size:12px;
  color:var(--lm-sub);
}
.lumina-preview-swatches{display:inline-flex;align-items:center;gap:5px}
.lumina-swatch{
  display:inline-block;
  width:12px;
  height:12px;
  border-radius:3px;
  border:1px solid var(--lm-border);
}
.lumina-preview-list{
  max-height:220px;
  overflow-y:auto;
  padding:6px 12px;
  display:flex;
  flex-direction:column;
  gap:8px;
}
.lumina-preview-row{
  border-bottom:1px dashed var(--lm-border);
  padding-bottom:6px;
}
.lumina-preview-row:last-child{border-bottom:none;padding-bottom:0}
.lumina-preview-tr{font-size:13px;font-weight:600;color:var(--lm-text);line-height:1.4}
.lumina-preview-orig{font-size:12px;color:var(--lm-sub);line-height:1.35;margin-top:2px}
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

    // ==================== 5. Subtitle Translation Modal, Progress Cards & Context Menu ====================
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

    function subtitleActiveSummary(data) {
        return t(
            "activeSubSummary",
            g(data, "subtitleRunningCount", 0),
            g(data, "subtitleQueuedCount", 0),
            g(data, "subtitleCompletedCount", 0),
            g(data, "subtitleFailedCount", 0)
        );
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
    <button type="button" class="lumina-btn" id="lumina-sub-preview" disabled>${esc(t("btnPreview"))}</button>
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
        const previewBtn = backdrop.querySelector("#lumina-sub-preview");
        const startBtn = backdrop.querySelector("#lumina-sub-start");
        let previewing = false;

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
            if (previewBtn) previewBtn.disabled = submitting || previewing || sources.length === 0;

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
                if (previewBtn) previewBtn.disabled = true;
            }
        }

        function renderPreviewBox(res) {
            const box = backdrop.querySelector("#lumina-sub-progress");
            if (!box) return;
            if (!res || !g(res, "ok", false)) {
                box.innerHTML = `<div class="lumina-banner lumina-banner-err">${esc(t("subPreviewFail", g(res, "message", t("subModalStartFail"))))}</div>`;
                return;
            }
            const lines = g(res, "lines", []) || [];
            if (!lines.length) {
                box.innerHTML = `<div class="lumina-banner lumina-banner-err">${esc(t("subPreviewEmpty"))}</div>`;
                return;
            }
            const priHex = g(res, "primaryColorHex", "#FFFFFF");
            const secHex = g(res, "secondaryColorHex", "#D0D0D0");
            const outFmt = g(res, "outputFormat", g(res, "format", "SRT"));
            const tokens = Number(g(res, "totalTokens", 0)) || 0;
            const est = !!g(res, "usageEstimated", false);
            const tokStr = (est && tokens > 0 ? "~" : "") + (tokens >= 1000 ? (tokens / 1000).toFixed(1) + "K" : String(tokens));
            const secStr = ((Number(g(res, "elapsedMs", 0)) || 0) / 1000).toFixed(1);
            const metaText = t(
                "subPreviewMeta",
                g(res, "previewedLines", lines.length),
                g(res, "totalSourceLines", lines.length),
                outFmt,
                g(res, "glossaryCount", 0),
                tokStr,
                secStr
            );
            box.innerHTML = `
<div class="lumina-preview-box" id="lumina-sub-preview-box">
  <div class="lumina-preview-head">
    <span>${esc(metaText)}</span>
    <span class="lumina-preview-swatches" title="${esc(g(res, "stylePreset", "KeepOriginal"))}">
      <span class="lumina-swatch" style="background:${esc(priHex)}"></span>
      <span class="lumina-swatch" style="background:${esc(secHex)}"></span>
    </span>
  </div>
  <div class="lumina-preview-list">
    ${lines
        .map(
            (ln) => `<div class="lumina-preview-row">
      <div class="lumina-preview-tr">#${esc(g(ln, "index", ""))} ${esc(g(ln, "translated", ""))}</div>
      <div class="lumina-preview-orig">${esc(g(ln, "original", ""))}</div>
    </div>`
        )
        .join("")}
  </div>
</div>`;
        }

        if (previewBtn) {
            previewBtn.addEventListener("click", async () => {
                if (!selectedPath || submitting || previewing) return;
                previewing = true;
                previewBtn.disabled = true;
                previewBtn.textContent = t("btnPreviewing");
                const payload = {
                    EpisodeId: Number(episodeId) || episodeId,
                    SubtitlePath: selectedPath,
                    TargetLanguage: (backdrop.querySelector("#lumina-lang") || {}).value || "zh-CN",
                    OutputMode: (backdrop.querySelector("#lumina-mode") || {}).value || "BilingualTranslatedTop",
                    UseExaSearch: !!((backdrop.querySelector("#lumina-exa") || {}).checked),
                    PreviewLineCount: 15
                };
                try {
                    const res = await apiFetch("LuminaEmby/Subtitles/Preview", { method: "POST", body: payload });
                    renderPreviewBox(res);
                } catch (err) {
                    renderPreviewBox({ ok: false, message: err && err.message ? err.message : t("subModalStartFail") });
                } finally {
                    previewing = false;
                    previewBtn.disabled = submitting || !selectedPath;
                    previewBtn.textContent = t("btnPreview");
                }
            });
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
            } catch (err) {
                submitting = false;
                startBtn.disabled = false;
                startBtn.textContent = t("btnStartTranslate");
                renderSubmitError(err && err.message ? err.message : t("subModalStartFail"));
            }
        });

        loadEpisode();
    }

    function createItemCommandSource() {
        return {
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
        };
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
                    mgr.registerCommandSource(createItemCommandSource());
                })
                .catch(() => {});
        }, 400);
    }

    // ==================== 6. Viewport Layout Polish & Subtitle Settings Enhancer ====================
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
        managedSettingsShells: new Set(),
        managedNativeShells: new Set()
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
        if (val === "" || val === null || val === undefined) {
            if (el.hasAttribute(attr)) el.removeAttribute(attr);
        } else if (el.getAttribute(attr) !== val) {
            el.setAttribute(attr, val);
        }
    }

    function toggleClassIfChanged(el, cls, on) {
        if (!el || !el.classList) return;
        const has = el.classList.contains(cls);
        if (on && !has) el.classList.add(cls);
        else if (!on && has) el.classList.remove(cls);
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

    function cleanupSettingsShell(el) {
        if (!el || !el.classList) return;
        el.classList.remove("lumina-settings-shell", "lumina-light");
        el.style.removeProperty("--lm-shell-height");
        el.style.removeProperty("--lm-top-offset");
        el.removeAttribute("data-lm-w");
        el.removeAttribute("data-lm-h");
    }

    function cleanupNativeShell(el) {
        if (!el || !el.classList) return;
        el.classList.remove("lumina-native-shell", "lumina-light");
        el.removeAttribute("data-lm-w");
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

            viewportState.managedSettingsShells.forEach(cleanupSettingsShell);
            viewportState.managedSettingsShells.clear();

            viewportState.managedNativeShells.forEach(cleanupNativeShell);
            viewportState.managedNativeShells.clear();

            if (viewportState.activeShell) {
                viewportState.activeShell.style.removeProperty("--lm-top-offset");
                viewportState.activeShell.style.removeProperty("--lm-shell-height");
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
        if ((mode === "settings" || mode === "wide") && viewportState.activeShell === shellEl && hasFocusedSettingsSelect(shellEl)) {
            return;
        }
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
                viewportState.managedNativeShells.forEach((el) => {
                    cleanupNativeShell(el);
                    viewportState.managedNativeShells.delete(el);
                });
                viewportState.managedSettingsShells.forEach((el) => {
                    if (el !== shellEl) {
                        cleanupSettingsShell(el);
                        viewportState.managedSettingsShells.delete(el);
                    }
                });
                toggleClassIfChanged(shellEl, "lumina-settings-shell", true);
                applyThemeClass(shellEl);
                isolateWheelScroll(shellEl);
                viewportState.managedSettingsShells.add(shellEl);
            } else {
                viewportState.managedSettingsShells.forEach((el) => {
                    cleanupSettingsShell(el);
                    viewportState.managedSettingsShells.delete(el);
                });
                viewportState.managedNativeShells.forEach((el) => {
                    if (el !== shellEl) {
                        cleanupNativeShell(el);
                        viewportState.managedNativeShells.delete(el);
                    }
                });
                toggleClassIfChanged(shellEl, "lumina-native-shell", true);
                applyThemeClass(shellEl);
                viewportState.managedNativeShells.add(shellEl);
            }

            // Walk ancestors inside Emby's view/page to unlock narrow width wrappers;
            // only lock outer vertical scrollers on Settings tabs (shared native Dashboard/Logs/UserSub keep native scrolling!)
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
                    if (mode === "settings") nextSliders.add(cur);
                    if (hasDrawerOffset) nextPadR.add(cur);
                    else nextPadX.add(cur);
                }

                if (mode === "settings") {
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

            let rect = shellEl.getBoundingClientRect();

            if (mode === "settings") {
                const { headerBottom, bottomReserve } = measureEmbyChromeBounds();
                const previousOffset = parseFloat(shellEl.style.getPropertyValue("--lm-top-offset")) || 0;
                const naturalTop = rect.top - previousOffset;
                const nextOffset = headerBottom > 0 ? Math.max(0, Math.ceil(headerBottom + 6 - naturalTop)) : 0;
                if (nextOffset !== previousOffset) {
                    setStylePropIfChanged(shellEl, "--lm-top-offset", nextOffset ? nextOffset + "px" : "");
                    rect = shellEl.getBoundingClientRect();
                }

                const vh = window.innerHeight || document.documentElement.clientHeight || 800;
                const extFooterH = measureExternalFooterHeight(viewportState.activeTab, shellEl);
                const bottomGap = window.innerWidth <= 640 ? 8 : 14;
                const effectiveTop = Math.max(rect.top, headerBottom > 0 ? headerBottom + 6 : 0);
                const availH = Math.max(180, Math.floor(vh - effectiveTop - extFooterH - bottomReserve - bottomGap));

                const prevH = parseFloat(shellEl.style.getPropertyValue("--lm-shell-height")) || 0;
                if (Math.abs(availH - prevH) >= 2) {
                    setStylePropIfChanged(shellEl, "--lm-shell-height", availH + "px");
                }

                const hTier = availH < 540 ? "short" : availH < 820 ? "normal" : "tall";
                setAttrIfChanged(shellEl, "data-lm-h", hTier);
            } else {
                setStylePropIfChanged(shellEl, "--lm-top-offset", "");
                setStylePropIfChanged(shellEl, "--lm-shell-height", "");
                setAttrIfChanged(shellEl, "data-lm-h", "");
            }

            const shellW = Math.round(rect.width || shellEl.clientWidth || window.innerWidth || 1024);
            const wTier = shellW < 560 ? "xs" : shellW < 780 ? "sm" : shellW < 1180 ? "md" : shellW < 1480 ? "lg" : "xl";
            setAttrIfChanged(shellEl, "data-lm-w", wTier);

            if (mode === "settings") {
                layoutSettingsForm(shellEl);
            } else {
                layoutNativeForm(shellEl);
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
                    !only.matches(".inputContainer, .selectContainer, .checkboxContainer, .textareaContainer, .paperList, .genericList") &&
                    only.querySelectorAll("input, select, textarea, button, .listItem, .statusItem, .paperList").length >= 2
                ) {
                    candidate = only;
                    continue;
                }
            }
            break;
        }
        return candidate;
    }

    function isElementHidden(el) {
        if (!el) return true;
        if (el.hidden || (el.classList && el.classList.contains("hide"))) return true;
        if (el.style && el.style.display === "none") return true;
        return false;
    }

    function classifyNativeChild(child) {
        const hasAnyControl = !!child.querySelector("input:not([type='hidden']), select, textarea, button");
        const isExplicitList =
            child.matches("[data-id*='List']") || !!child.querySelector("[data-id*='List']");
        const isExplicitStatus =
            !isExplicitList &&
            (child.matches(".statusItem, [data-id*='Status'], [data-id='StatusCard']") ||
                !!child.querySelector(".statusItem, [data-id*='Status'], [data-id='StatusCard']"));
        if (isExplicitStatus && !hasAnyControl) return "status";

        const hasList =
            isExplicitList ||
            child.matches(".paperList, .genericList") ||
            !!child.querySelector(".paperList, .genericList");
        if (hasList) return "list";

        const hasProgress =
            child.matches(".progressItem, [data-id*='Progress']") ||
            !!child.querySelector("progress, .itemProgressBar, .progressBar, [role='progressbar']");
        if (hasProgress && !hasAnyControl) return "progress";

        const txt = (child.textContent || "").trim();
        const isSpacer =
            child.classList.contains("spacer") ||
            child.classList.contains("spacerItem") ||
            (!hasAnyControl && !child.querySelector(".statusItem, .listItem, .statusText") && txt === "");
        if (isSpacer) return "spacer";

        const isCaption =
            child.matches("h1, h2, h3, .sectionTitle, .captionItem, .mainSubTitle, .editorDescription") ||
            (!hasAnyControl &&
                !child.querySelector(".statusItem, .listItem, .statusText") &&
                !!child.querySelector("h1, h2, h3, .sectionTitle, .captionItem"));
        if (isCaption) return "caption";

        const hasFilterControl =
            !child.querySelector("textarea") &&
            !!child.querySelector('select, input:not([type="hidden"]):not([type="checkbox"]):not([type="radio"]):not([type="button"]):not([type="submit"])');
        if (hasFilterControl) return "field";

        const hasButton = child.tagName === "BUTTON" || !!child.querySelector("button[data-data1], .emby-button, button");
        if (hasButton && !child.querySelector("input:not([type='hidden']), select, textarea")) return "actions";

        const isStatus = !hasAnyControl && !!child.querySelector(".statusText, .listItemBody");
        if (isStatus) return "status";

        return "other";
    }

    function applyNativeColSpan(items, spanClass) {
        items.forEach((el) => {
            toggleClassIfChanged(el, "lumina-col-6", spanClass === "lumina-col-6");
            toggleClassIfChanged(el, "lumina-col-4", spanClass === "lumina-col-4");
            toggleClassIfChanged(el, "lumina-col-3", spanClass === "lumina-col-3");
        });
    }

    function layoutNativeGridContainer(gridRoot) {
        if (!gridRoot) return;
        const children = Array.prototype.filter.call(
            gridRoot.children,
            (ch) => ch.tagName !== "SCRIPT" && ch.tagName !== "STYLE" && !(ch.tagName === "INPUT" && ch.type === "hidden")
        );
        if (children.length < 2) return;

        toggleClassIfChanged(gridRoot, "lumina-native-grid", true);

        const bannerStatusSelector =
            '[data-id="UpdateNoticeStatus"], [id$="UpdateNoticeStatus"], [data-property="UpdateNoticeStatus"], ' +
            '[data-id="OperationFeedbackStatus"], [id$="OperationFeedbackStatus"], [data-property="OperationFeedbackStatus"]';
        const visibleEntries = [];
        let firstCaptionMarked = false;

        children.forEach((child, idx) => {
            if (isElementHidden(child)) {
                applyNativeColSpan([child], "");
                return;
            }
            const kind = classifyNativeChild(child);
            toggleClassIfChanged(child, "lumina-native-list", kind === "list");
            toggleClassIfChanged(child, "lumina-native-progress", kind === "progress");
            toggleClassIfChanged(child, "lumina-native-spacer", kind === "spacer");
            toggleClassIfChanged(child, "lumina-native-caption", kind === "caption");
            toggleClassIfChanged(child, "lumina-native-field", kind === "field");
            toggleClassIfChanged(child, "lumina-native-actions", kind === "actions");
            toggleClassIfChanged(child, "lumina-native-status", kind === "status");
            const isBannerStatus =
                kind === "status" &&
                (child.matches(bannerStatusSelector) || !!child.querySelector(bannerStatusSelector));
            const isFirstCap = kind === "caption" && !firstCaptionMarked && idx <= 2;
            toggleClassIfChanged(child, "lumina-first-section", isFirstCap);
            if (kind === "caption") firstCaptionMarked = true;
            visibleEntries.push({ el: child, kind, fullWidth: isBannerStatus });
        });

        // Group adjacent visible status cards (2-up or 3-up) and adjacent visible filter fields (2/3/4-up);
        // full-width banner notices (UpdateNoticeStatus / OperationFeedbackStatus) never split or merge into multi-col rows.
        let i = 0;
        while (i < visibleEntries.length) {
            const entry = visibleEntries[i];
            if ((entry.kind === "status" || entry.kind === "field") && !entry.fullWidth) {
                let j = i + 1;
                while (j < visibleEntries.length && visibleEntries[j].kind === entry.kind && !visibleEntries[j].fullWidth) {
                    j++;
                }
                const run = visibleEntries.slice(i, j).map((x) => x.el);
                if (run.length === 2) {
                    applyNativeColSpan(run, "lumina-col-6");
                } else if (run.length === 3) {
                    applyNativeColSpan(run, "lumina-col-4");
                } else if (entry.kind === "field" && run.length === 4) {
                    applyNativeColSpan(run, "lumina-col-3");
                } else {
                    applyNativeColSpan(run, "");
                }
                i = j;
            } else {
                applyNativeColSpan([entry.el], "");
                i++;
            }
        }
    }

    function layoutNativeForm(formEl) {
        if (!formEl) return;
        const gridRoot = findSettingsFieldContainer(formEl);
        if (gridRoot) {
            layoutNativeGridContainer(gridRoot);
        }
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

            // Emby 4.11 fieldset cards should always span full left-aligned width rather than splitting into half-columns
            if (
                child.matches("fieldset, .fieldsets, .fieldset-fields") ||
                !!child.querySelector("fieldset, .fieldsets, .fieldset-fields")
            ) {
                child.classList.add("lumina-span-full");
                return;
            }

            // Nested section group (e.g., .verticalSection holding >= 2 flat field blocks)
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
            const isCheckboxMultiSelect =
                checkboxCount >= 2 || !!child.querySelector(".checkboxList, [role='listbox']");
            const isPaperOrGenericList = !!child.querySelector(".paperList, .genericList");
            if (isCheckboxMultiSelect || isPaperOrGenericList) {
                child.classList.add("lumina-span-full");
                if (isCheckboxMultiSelect) {
                    enhanceMultiselectGrid(child);
                }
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

    // ==================== 7. Language-Agnostic Page Watcher ====================
    function isVisible(el) {
        return !!(el && el.isConnected && !el.closest(".hide") && el.offsetParent !== null);
    }

    function findPrimaryFormHost(c) {
        return (
            c.querySelector("form.genericEditForm") ||
            c.querySelector("form") ||
            c.querySelector(".genericEditContainer") ||
            c.querySelector(".mainContentParent")
        );
    }

    function localizeOpenLuminaDialogs() {
        document.querySelectorAll(".dialog:not(.hide), .formDialog:not(.hide)").forEach((dlg) => {
            if (!isVisible(dlg)) return;
            const isLuminaDialog = !!dlg.querySelector(
                '[data-data1="TranslateSeriesFromDialog"], [data-data1="RefreshSeriesDialog"], [data-id="SelectedSourceLanguage"], [data-id="SelectedTrackKey"], [data-id="EnableAutoUpdateCheck"], [data-data1="CheckUpdateInDialog"]'
            );
            if (isLuminaDialog) {
                localizeGenericUiContainer(dlg);
            }
        });
    }

    function detectPages() {
        if (viewportState.isApplying) return;
        withObserverPaused(() => {
            refreshCurrentLang();
            syncAllThemeClasses();
            localizePluginTabs();

            if (subtitleSettingsState.root && !isVisible(subtitleSettingsState.root)) {
                unmountSubtitleSettingsProgress();
            }

            const containers = [];
            const seen = new Set();
            document.querySelectorAll(".tabContent:not(.hide)").forEach((el) => {
                if (isVisible(el) && !el.closest(".dialog, .formDialog") && !seen.has(el)) {
                    seen.add(el);
                    containers.push(el);
                }
            });
            document.querySelectorAll(".page:not(.hide), .view:not(.hide)").forEach((el) => {
                if (
                    isVisible(el) &&
                    !el.closest(".dialog, .formDialog") &&
                    !el.querySelector(".tabContent") &&
                    !seen.has(el)
                ) {
                    seen.add(el);
                    containers.push(el);
                }
            });

            let matchedLuminaTab = false;

            for (let i = 0; i < containers.length; i++) {
                const c = containers[i];
                const subTitleEl = c.querySelector(".mainSubTitle");
                const subTitleText = subTitleEl ? (subTitleEl.textContent || "").trim() : "";

                // Identify pages strictly by unique CommandIds / field data-ids first (immune to language changes)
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
                    localizeGenericUiContainer(c);
                    if (isSubtitleTab) {
                        enhanceSubtitleSettings(c);
                    } else if (subtitleSettingsState.container === c) {
                        unmountSubtitleSettingsProgress();
                    }
                    const formHost = findPrimaryFormHost(c);
                    if (formHost) {
                        const isNewShell = viewportState.activeShell !== formHost || viewportState.activeMode !== "settings";
                        syncViewportShell(c, formHost, "settings");
                        if (isNewShell) scheduleViewportResync(true);
                    }
                    break;
                }

                // Shared native wide pages: Dashboard, Logs, and non-admin User Subtitle Helper
                const isUserSubtitlePage =
                    !isSubtitleTab &&
                    (!!c.querySelector('[data-data1="UserSubSearch"], [data-data1="UserSubClear"], [data-data1="UserSubRefresh"]') ||
                        subTitleText === "AI 字幕翻译助手" ||
                        subTitleText === "AI 字幕翻譯助手");

                const isDashboardTab =
                    !!c.querySelector(
                        '[data-data1="StopIntroDetection"], [data-data1="DashboardNextPage"], [data-data1="StartIntroDetection"], [data-data1="SearchSeries"]'
                    ) ||
                    subTitleText === "仪表盘" ||
                    subTitleText === "儀表板";

                const isLogsTab =
                    !!c.querySelector(
                        '[data-data1="ClearLogs"], [data-data1="FilterLogs"], [data-data1="LogsNextPage"], [data-data1="ResetLogsFilter"]'
                    ) ||
                    (!!c.querySelector('[data-id="SelectedCategory"]') && !!c.querySelector('[data-id="SelectedResult"]')) ||
                    subTitleText === "处理日志" ||
                    subTitleText === "處理記錄";

                if (isDashboardTab || isLogsTab || isUserSubtitlePage) {
                    matchedLuminaTab = true;
                    if (subtitleSettingsState.container === c) {
                        unmountSubtitleSettingsProgress();
                    }
                    localizeGenericUiContainer(c);
                    const formHost = findPrimaryFormHost(c);
                    if (formHost) {
                        const isNewShell = viewportState.activeShell !== formHost || viewportState.activeMode !== "wide";
                        syncViewportShell(c, formHost, "wide");
                        if (isNewShell) scheduleViewportResync(true);
                    }
                    break;
                }
            }

            localizeOpenLuminaDialogs();

            if (
                !matchedLuminaTab &&
                (viewportState.activeShell ||
                    viewportState.managedFluid.size > 0 ||
                    viewportState.managedLocked.size > 0 ||
                    viewportState.managedNativeShells.size > 0 ||
                    viewportState.managedSettingsShells.size > 0)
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
            if (e.target && e.target.tagName === "SELECT" && e.target.closest(".lumina-settings-shell, .lumina-native-shell")) {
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
