using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using MediaBrowser.Model.Services;
using ToolGood.Words;

namespace Lumina.Emby.Common
{
    public enum LuminaLanguage
    {
        ZhCn = 0,
        ZhTw = 1
    }

    public static class LuminaLocalization
    {
        private static readonly AsyncLocal<LuminaLanguage?> ScopedLanguage = new();

        private static readonly Dictionary<string, (string Cn, string Tw)> Strings = new(StringComparer.Ordinal)
        {
            // Plugin & Tabs
            ["plugin.description"] = ("中文搜索增强、片头片尾探测与 AI 字幕翻译。", "中文搜尋增強、片頭片尾偵測與 AI 字幕翻譯。"),
            ["tab.dashboard"] = ("仪表盘", "儀表板"),
            ["tab.subtitle"] = ("字幕翻译", "字幕翻譯"),
            ["tab.logs"] = ("处理日志", "處理記錄"),
            ["tab.search"] = ("中文搜索", "中文搜尋"),
            ["tab.intro"] = ("片头片尾", "片頭片尾"),

            // Scheduled Tasks
            ["task.intro.name"] = ("片头片尾探测", "片頭片尾偵測"),
            ["task.intro.desc"] = ("多线程识别并写入剧集片头与片尾标记。", "多執行緒辨識並寫入劇集片頭與片尾標記。"),
            ["task.search.name"] = ("重建中文搜索索引", "重建中文搜尋索引"),
            ["task.search.desc"] = ("全量重建中文分词、简繁、拼音、粤拼与双拼索引。", "全量重建中文分詞、簡繁、拼音、粵拼與雙拼索引。"),
            ["task.subtitle.name"] = ("AI 字幕自动翻译", "AI 字幕自動翻譯"),
            ["task.subtitle.desc"] = ("自动扫描并翻译已配置剧集的文本字幕。", "自動掃描並翻譯已設定劇集的文字字幕。"),

            // Dashboard
            ["dash.title"] = ("仪表盘", "儀表板"),
            ["dash.desc"] = ("查看探测、翻译与搜索状态。", "檢視偵測、翻譯與搜尋狀態。"),
            ["dash.introStatus"] = ("片头片尾探测", "片頭片尾偵測"),
            ["dash.subtitleStatus"] = ("AI 字幕翻译", "AI 字幕翻譯"),
            ["dash.searchStatus"] = ("中文搜索索引", "中文搜尋索引"),
            ["dash.overallProgress"] = ("探测进度", "偵測進度"),
            ["dash.activeCaption"] = ("正在处理", "正在處理"),
            ["dash.activeCaptionCount"] = ("正在处理（{0} 项）", "正在處理（{0} 項）"),
            ["dash.activeList"] = ("当前任务", "目前工作"),
            ["dash.opFeedback"] = ("操作提示", "操作提示"),
            ["dash.btn.startIntro"] = ("开始探测", "開始偵測"),
            ["dash.btn.stopIntro"] = ("停止探测", "停止偵測"),
            ["dash.btn.autoSub"] = ("自动翻译", "自動翻譯"),
            ["dash.btn.rebuildSearch"] = ("重建索引", "重建索引"),
            ["dash.btn.refresh"] = ("刷新", "重新整理"),
            ["dash.libCaption"] = ("媒体库概览", "媒體庫概覽"),
            ["dash.libCaptionRefreshing"] = ("媒体库概览 · 后台更新中...", "媒體庫概覽 · 背景更新中..."),
            ["dash.libCaptionUpdated"] = ("媒体库概览 · 更新于 {0}", "媒體庫概覽 · 更新於 {0}"),
            ["dash.libList"] = ("媒体库进度", "媒體庫進度"),
            ["dash.seriesCaption"] = ("剧集进度", "劇集進度"),
            ["dash.seriesCaptionPaged"] = ("剧集进度（第 {0}/{1} 页 · 共 {2} 部）", "劇集進度（第 {0}/{1} 頁 · 共 {2} 部）"),
            ["dash.filterLib"] = ("媒体库", "媒體庫"),
            ["dash.allLibs"] = ("全部媒体库", "全部媒體庫"),
            ["dash.seriesSearch"] = ("搜索剧集", "搜尋劇集"),
            ["dash.seriesSearch.desc"] = ("按剧集名称或媒体库筛选（支持简繁匹配）。", "依劇集名稱或媒體庫篩選（支援簡繁符合）。"),
            ["dash.btn.searchSeries"] = ("筛选剧集", "篩選劇集"),
            ["dash.btn.clearSearch"] = ("清空搜索", "清空搜尋"),
            ["dash.pageSize"] = ("每页剧集数", "每頁劇集數"),
            ["dash.perPage"] = ("{0} 部/页", "{0} 部/頁"),
            ["dash.prevPage"] = ("上一页", "上一頁"),
            ["dash.nextPage"] = ("下一页", "下一頁"),
            ["dash.seriesList"] = ("剧集列表", "劇集清單"),
            ["dash.expandEps"] = ("展开单集", "展開單集"),
            ["dash.collapseEps"] = ("收起单集", "收合單集"),
            ["dash.btn.epDetails"] = ("单集详情", "單集詳情"),
            ["dash.btn.translateSeries"] = ("翻译全剧", "翻譯全劇"),
            ["dash.btn.translateSeriesConfirm"] = ("确认为「{0}」全部可翻译单集提交后台字幕翻译任务？", "確認為「{0}」全部可翻譯單集提交背景字幕翻譯工作？"),
            ["dash.autoOn"] = ("自动翻译：开", "自動翻譯：開"),
            ["dash.autoOff"] = ("自动翻译：关", "自動翻譯：關"),
            ["dash.idle"] = ("空闲", "閒置"),
            ["dash.ready"] = ("就绪", "就緒"),
            ["dash.notEnabled"] = ("未启用", "未啟用"),
            ["dash.notBuilt"] = ("未构建", "未建置"),
            ["dash.indexing"] = ("正在重建索引...", "正在重建索引..."),
            ["dash.introRunningLine"] = ("{0} · 线程 {1}/{2}", "{0} · 執行緒 {1}/{2}"),
            ["dash.introIdleTakeover"] = ("{0} · 并发 {1} 线程", "{0} · 並行 {1} 執行緒"),
            ["dash.introIdleOff"] = ("{0} · 未接管", "{0} · 未接管"),
            ["dash.introProgressText"] = ("{0}/{1} 集 ({2}%) · 片头 {3} / 片尾 {4}", "{0}/{1} 集 ({2}%) · 片頭 {3} / 片尾 {4}"),
            ["dash.subRunningLine"] = ("{0} · 进行中 {1} · 已完成 {2}", "{0} · 進行中 {1} · 已完成 {2}"),
            ["dash.subReadyLine"] = ("{0} / {1} · {2}", "{0} / {1} · {2}"),
            ["dash.subModeAuto"] = ("自动翻译已开", "自動翻譯已開啟"),
            ["dash.subModeManual"] = ("手动模式", "手動模式"),
            ["dash.subSummaryAutoCount"] = ("自动 {0} 部", "自動 {0} 部"),
            ["dash.subSummaryActiveCounts"] = ("运行 {0} · 排队 {1} · 已完成 {2} · 失败 {3}", "執行 {0} · 排隊 {1} · 已完成 {2} · 失敗 {3}"),
            ["dash.activeStateQueued"] = ("排队中", "排隊中"),
            ["dash.activeBatchProgress"] = ("批次 {0}/{1} · {2}/{3} 条", "批次 {0}/{1} · {2}/{3} 筆"),
            ["dash.activeLinesProgress"] = ("已译 {0}/{1} 条", "已譯 {0}/{1} 筆"),
            ["dash.searchStatsLine"] = ("已索引 {0} 项（剧集 {1} / 单集 {2} / 电影 {3}）· {4:F1} KB · {5}", "已索引 {0} 項（劇集 {1} / 單集 {2} / 電影 {3}）· {4:F1} KB · {5}"),
            ["dash.searchStatsCompact"] = ("已索引 {0} 项（剧集 {1} / 单集 {2}）", "已索引 {0} 項（劇集 {1} / 單集 {2}）"),
            ["dash.libRowDesc"] = ("剧集 {0}/{1} · 单集 {2}/{3} · 片头 {4} / 片尾 {5}", "劇集 {0}/{1} · 單集 {2}/{3} · 片頭 {4} / 片尾 {5}"),
            ["dash.libStatsRich"] = ("{0} 部 · 已解析 {1}/{2} 集 · 片头 {3} / 片尾 {4} · 字幕 {5} · 已译 {6}", "{0} 部 · 已解析 {1}/{2} 集 · 片頭 {3} / 片尾 {4} · 字幕 {5} · 已譯 {6}"),
            ["dash.seriesRowDesc"] = ("{0} · 单集 {1}/{2} · 片头 {3} / 片尾 {4}", "{0} · 單集 {1}/{2} · 片頭 {3} / 片尾 {4}"),
            ["dash.seriesIntroMeta"] = ("已解析 {0}/{1} · 片头 {2} / 片尾 {3}", "已解析 {0}/{1} · 片頭 {2} / 片尾 {3}"),
            ["dash.seriesSubBoth"] = ("字幕 {0}（外挂 {1}/内嵌 {2}）· 已译 {3}", "字幕 {0}（外掛 {1}/內嵌 {2}）· 已譯 {3}"),
            ["dash.seriesSubExt"] = ("外挂字幕 {0} · 已译 {1}", "外掛字幕 {0} · 已譯 {1}"),
            ["dash.seriesSubEmb"] = ("内嵌字幕 {0} · 已译 {1}", "內嵌字幕 {0} · 已譯 {1}"),
            ["dash.seriesSubTranslatedOnly"] = ("字幕 0 · 已译 {0}", "字幕 0 · 已譯 {0}"),
            ["dash.seriesSubNone"] = ("无文本字幕", "無文字字幕"),
            ["dash.epSubBoth"] = ("字幕 {0}（外挂 {1}/内嵌 {2}）", "字幕 {0}（外掛 {1}/內嵌 {2}）"),
            ["dash.epSubExt"] = ("外挂 {0}", "外掛 {0}"),
            ["dash.epSubEmb"] = ("内嵌 {0}", "內嵌 {0}"),
            ["dash.epSubNone"] = ("无文本字幕", "無文字字幕"),
            ["dash.epTranslated"] = ("已译 {0}", "已譯 {0}"),
            ["dash.epTranslating"] = ("翻译中：{0} ({1}%)", "翻譯中：{0} ({1}%)"),
            ["dash.epEmpty"] = ("暂无单集", "暫無單集"),
            ["dash.epEmptyDesc"] = ("未找到该剧集的单集信息。", "未找到該劇集的單集資訊。"),
            ["dash.loadingLibTitle"] = ("正在加载媒体库概览...", "正在載入媒體庫概覽..."),
            ["dash.loadingLibDesc"] = ("正在后台统计剧集、片头片尾与字幕数据，完成后将自动刷新。", "正在背景統計劇集、片頭片尾與字幕資料，完成後將自動重新整理。"),
            ["dash.loadingSeriesTitle"] = ("正在加载剧集列表...", "正在載入劇集清單..."),
            ["dash.loadingSeriesDesc"] = ("媒体库统计完成后将自动展示剧集进度。", "媒體庫統計完成後將自動顯示劇集進度。"),
            ["dash.emptyLibTitle"] = ("暂无剧集媒体库", "暫無劇集媒體庫"),
            ["dash.emptyLibDesc"] = ("当前未检测到包含剧集的媒体库，请点击刷新重试。", "目前未偵測到包含劇集的媒體庫，請點擊重新整理重試。"),
            ["dash.emptySeriesTitle"] = ("未找到匹配的剧集", "未找到符合的劇集"),
            ["dash.emptySeriesDesc"] = ("请尝试切换媒体库或清空搜索关键词。", "請嘗試切換媒體庫或清空搜尋關鍵字。"),
            ["dash.fb.autoEnabled"] = ("已为「{0}」开启自动字幕翻译", "已為「{0}」開啟自動字幕翻譯"),
            ["dash.fb.autoDisabled"] = ("已为「{0}」关闭自动字幕翻译", "已為「{0}」關閉自動字幕翻譯"),
            ["dash.fb.refreshStarted"] = ("已触发媒体库概览后台刷新，完成后将自动更新。", "已觸發媒體庫概覽背景重新整理，完成後將自動更新。"),
            ["dash.fb.refreshInFlight"] = ("媒体库概览正在后台刷新中，请稍候。", "媒體庫概覽正在背景重新整理中，請稍候。"),
            ["dash.fb.refreshCompleted"] = ("媒体库概览已刷新。", "媒體庫概覽已重新整理。"),
            ["dash.fb.searchAlreadyRunning"] = ("中文搜索索引正在重建中。", "中文搜尋索引正在重建中。"),
            ["dash.fb.dialogCompleted"] = ("操作已完成，已刷新仪表盘数据。", "操作已完成，已重新整理儀表板資料。"),
            ["dash.fb.seriesDetailsExpanded"] = ("已展开「{0}」单集详情。", "已展開「{0}」單集詳情。"),
            ["dash.libReadyTitle"] = ("媒体库已就绪", "媒體庫已就緒"),
            ["dash.libReadyDesc"] = ("Web 端会自动加载实时仪表盘。", "Web 端會自動載入即時儀表板。"),
            ["dash.seriesReadyTitle"] = ("剧集进度已就绪", "劇集進度已就緒"),
            ["dash.seriesReadyDesc"] = ("点击刷新可载入最新状态。", "點擊重新整理可載入最新狀態。"),
            ["dash.analyzingSeason"] = ("正在分析音频指纹...", "正在分析音訊指紋..."),
            ["dash.elapsed"] = ("已用 {0}s", "已用 {0}s"),
            ["dash.elapsedMin"] = ("已用 {0}m{1}s", "已用 {0}m{1}s"),
            ["dash.defaultLib"] = ("默认媒体库", "預設媒體庫"),
            ["dash.unknownSeries"] = ("未知剧集", "未知劇集"),
            ["dash.introTag"] = ("片头", "片頭"),
            ["dash.outroTag"] = ("片尾", "片尾"),
            ["dash.analyzedNoMarker"] = ("已解析（无片头片尾）", "已解析（無片頭片尾）"),
            ["dash.notAnalyzed"] = ("未解析", "未解析"),

            // Dashboard & Plugin Update
            ["dash.updateNotice"] = ("插件更新提示", "外掛更新提示"),
            ["dash.updateCaption"] = ("版本与更新", "版本與更新"),
            ["dash.pluginVersion"] = ("版本信息", "版本資訊"),
            ["dash.btn.update"] = ("插件更新", "外掛更新"),
            ["dash.btn.updateVersion"] = ("更新 v{0}", "更新 v{0}"),
            ["dash.btn.updating"] = ("更新中…", "更新中…"),
            ["dash.btn.pendingRestart"] = ("待重启生效", "待重啟生效"),
            ["dash.btn.checkUpdate"] = ("检查更新", "檢查更新"),
            ["dash.btn.installUpdate"] = ("立即更新", "立即更新"),
            ["dash.btn.installUpdateConfirm"] = ("确认下载并安装最新版本的 Lumina 插件？安装完成后需重启 Emby 生效。", "確認下載並安裝最新版本的 Lumina 外掛？安裝完成後需重啟 Emby 生效。"),
            ["dash.btn.installUpdateConfirmVer"] = ("确认下载并安装 Lumina v{0}？安装完成后需重启 Emby 生效。", "確認下載並安裝 Lumina v{0}？安裝完成後需重啟 Emby 生效。"),
            ["dash.btn.updateSettings"] = ("更新详情与设置", "更新詳情與設定"),
            ["dash.btn.restartEmby"] = ("重启 Emby", "重啟 Emby"),
            ["dash.btn.restartEmbyConfirm"] = ("确认立即重启 Emby 服务器以应用新版本 Lumina 插件？当前正在播放的会话将会中断。", "確認立即重啟 Emby 伺服器以套用新版本 Lumina 外掛？目前正在播放的工作階段將會中斷。"),
            ["dash.update.noticeAvailable"] = ("发现新版本 v{0}（当前 v{1}），请点击「立即更新」或「更新详情与设置」升级。", "發現新版本 v{0}（目前 v{1}），請點擊「立即更新」或「更新詳情與設定」升級。"),
            ["dash.update.noticeDownloading"] = ("正在下载 Lumina v{0}（{1}%）…", "正在下載 Lumina v{0}（{1}%）…"),
            ["dash.update.noticeInstalling"] = ("正在校验并安装 Lumina v{0}…", "正在校驗並安裝 Lumina v{0}…"),
            ["dash.update.noticePendingRestart"] = ("已安装 Lumina v{0}（当前运行 v{1}），请重启 Emby 生效。", "已安裝 Lumina v{0}（目前執行 v{1}），請重啟 Emby 生效。"),
            ["dash.update.noticeFailed"] = ("插件更新失败：{0}", "外掛更新失敗：{0}"),
            ["dash.update.verPrefix"] = ("当前 v{0} · GitHub：dibin666/Lumina.Emby", "目前 v{0} · GitHub：dibin666/Lumina.Emby"),
            ["dash.update.stateIdle"] = ("尚未检查更新", "尚未檢查更新"),
            ["dash.update.stateChecking"] = ("正在检查更新…", "正在檢查更新…"),
            ["dash.update.stateUpToDate"] = ("已是最新版本", "已是最新版本"),
            ["dash.update.stateAvailable"] = ("发现新版本 v{0}", "發現新版本 v{0}"),
            ["dash.update.stateDownloading"] = ("正在下载 v{0} ({1}%)", "正在下載 v{0} ({1}%)"),
            ["dash.update.stateInstalling"] = ("正在安装 v{0}…", "正在安裝 v{0}…"),
            ["dash.update.statePendingRestart"] = ("已安装 v{0}，待重启 Emby 生效", "已安裝 v{0}，待重啟 Emby 生效"),
            ["dash.update.stateFailed"] = ("检查或安装失败：{0}", "檢查或安裝失敗：{0}"),
            ["dash.update.checkedAt"] = ("检查于 {0}", "檢查於 {0}"),
            ["dash.fb.updateNotReady"] = ("插件更新服务未就绪。", "外掛更新服務未就緒。"),
            ["dash.fb.updateBusy"] = ("插件更新操作正在进行中，请稍候。", "外掛更新操作正在進行中，請稍候。"),
            ["dash.fb.updateCheckStarted"] = ("已开始检查 GitHub Releases 更新，请稍候。", "已開始檢查 GitHub Releases 更新，請稍候。"),
            ["dash.fb.updateInstallStarted"] = ("已开始后台下载并安装 Lumina v{0}。", "已開始背景下載並安裝 Lumina v{0}。"),
            ["dash.fb.updateUpToDate"] = ("当前已是最新版本，无需更新。", "目前已是最新版本，無需更新。"),
            ["dash.fb.updatePendingRestart"] = ("已安装 Lumina v{0}，请重启 Emby 生效。", "已安裝 Lumina v{0}，請重啟 Emby 生效。"),
            ["dash.fb.restartRequested"] = ("已请求重启 Emby 服务器，请稍候重新连接。", "已請求重啟 Emby 伺服器，請稍候重新連線。"),
            ["dash.fb.restartUnsupported"] = ("当前 Emby 运行环境不支持自动重启，请手动重启 Emby 服务以应用更新。", "目前 Emby 執行環境不支援自動重啟，請手動重啟 Emby 服務以套用更新。"),

            // Dashboard API Usage Analytics
            ["dash.usageCaption"] = ("API 用量与耗时统计", "API 用量與耗時統計"),
            ["dash.usageRecentLabel"] = ("近 7 天统计", "近 7 天統計"),
            ["dash.usageTotalLabel"] = ("累计统计与模型", "累計統計與模型"),
            ["dash.usageEmpty"] = ("暂无翻译调用记录", "暫無翻譯呼叫記錄"),
            ["dash.usageRecentLine"] = ("{0} 集（成功 {1} / 失败 {2}，失败率 {3:F1}%）· {4} Tokens · 平均 {5}/集", "{0} 集（成功 {1} / 失敗 {2}，失敗率 {3:F1}%）· {4} Tokens · 平均 {5}/集"),
            ["dash.usageTotalLine"] = ("累计 {0} 集 · {1} 行 · {2} Tokens · 平均 {3}/集 · 失败率 {4:F1}%", "累計 {0} 集 · {1} 行 · {2} Tokens · 平均 {3}/集 · 失敗率 {4:F1}%"),
            ["dash.usagePreviewSuffix"] = (" · 试翻 {0} 次", " · 試翻 {0} 次"),
            ["dash.usageModelsSuffix"] = (" · 常用模型：{0}", " · 常用模型：{0}"),
            ["dash.btn.resetUsage"] = ("清空用量统计", "清空用量統計"),
            ["dash.btn.resetUsageConfirm"] = ("确认清空全部 AI 翻译 API 用量与耗时统计记录？", "確認清空全部 AI 翻譯 API 用量與耗時統計記錄？"),
            ["dash.fb.usageCleared"] = ("API 用量统计已清空。", "API 用量統計已清空。"),

            // Subtitle Settings
            ["sub.title"] = ("字幕翻译", "字幕翻譯"),
            ["sub.desc"] = ("配置大模型接口与字幕翻译规则。", "設定大模型介面與字幕翻譯規則。"),
            ["sub.enable"] = ("启用字幕翻译", "啟用字幕翻譯"),
            ["sub.enable.desc"] = ("关闭后暂停所有自动翻译任务。", "關閉後暫停所有自動翻譯工作。"),
            ["sub.sec.api"] = ("翻译接口", "翻譯介面"),
            ["sub.provider"] = ("接口协议", "介面協定"),
            ["sub.provider.openaiChat"] = ("OpenAI Chat", "OpenAI Chat"),
            ["sub.provider.openaiResp"] = ("OpenAI Responses", "OpenAI Responses"),
            ["sub.provider.anthropic"] = ("Anthropic Messages", "Anthropic Messages"),
            ["sub.provider.gemini"] = ("Google Gemini", "Google Gemini"),
            ["sub.baseUrl"] = ("API 地址", "API 位址"),
            ["sub.baseUrl.desc"] = ("如 https://api.openai.com/v1，支持反代。", "如 https://api.openai.com/v1，支援反代。"),
            ["sub.apiKey"] = ("API Key", "API Key"),
            ["sub.model"] = ("模型名称", "模型名稱"),
            ["sub.model.desc"] = ("如 gpt-4o-mini、gemini-2.5-flash。", "如 gpt-4o-mini、gemini-2.5-flash。"),
            ["sub.reasoning"] = ("思考强度", "思考強度"),
            ["sub.reasoning.desc"] = ("推理模型深度，普通模型选自动。", "推理模型深度，一般模型選自動。"),
            ["sub.reasoning.auto"] = ("自动", "自動"),
            ["sub.reasoning.none"] = ("关闭 (None)", "關閉 (None)"),
            ["sub.reasoning.minimal"] = ("极低 (Minimal)", "極低 (Minimal)"),
            ["sub.reasoning.low"] = ("低 (Low)", "低 (Low)"),
            ["sub.reasoning.medium"] = ("中 (Medium)", "中 (Medium)"),
            ["sub.reasoning.high"] = ("高 (High)", "高 (High)"),
            ["sub.reasoning.xhigh"] = ("极高 (XHigh)", "極高 (XHigh)"),
            ["sub.thinkingBudget"] = ("思考 Token 上限", "思考 Token 上限"),
            ["sub.thinkingBudget.desc"] = ("0 为按上方强度自动映射。", "0 為依上方強度自動對應。"),
            ["sub.batchSize"] = ("单批条数", "單批條數"),
            ["sub.batchSize.desc"] = ("每次发送的字幕行数，建议 25–40。", "每次傳送的字幕行數，建議 25–40。"),
            ["sub.timeout"] = ("请求超时（秒）", "請求逾時（秒）"),
            ["sub.concurrency"] = ("并发任务数", "並行工作數"),
            ["sub.btn.testApi"] = ("测试翻译接口", "測試翻譯介面"),
            ["sub.testApiResult"] = ("接口测试结果", "介面測試結果"),
            ["sub.sec.exa"] = ("Exa 术语搜索", "Exa 術語搜尋"),
            ["sub.exaEnable"] = ("启用 Exa 搜索", "啟用 Exa 搜尋"),
            ["sub.exaEnable.desc"] = ("翻译前检索剧集人物与专有名词。", "翻譯前檢索劇集人物與專有名詞。"),
            ["sub.exaUrl"] = ("Exa 地址", "Exa 位址"),
            ["sub.exaUrl.desc"] = ("默认 https://api.exa.ai。", "預設 https://api.exa.ai。"),
            ["sub.exaKey"] = ("Exa API Key", "Exa API Key"),
            ["sub.exaMax"] = ("返回条数", "傳回條數"),
            ["sub.btn.testExa"] = ("测试 Exa 接口", "測試 Exa 介面"),
            ["sub.testExaResult"] = ("Exa 测试结果", "Exa 測試結果"),
            ["sub.sec.output"] = ("字幕输出", "字幕輸出"),
            ["sub.targetLang"] = ("目标语言", "目標語言"),
            ["sub.outputMode"] = ("输出样式", "輸出樣式"),
            ["sub.outputMode.desc"] = ("自动保留 ASS 特效与排版。", "自動保留 ASS 特效與排版。"),
            ["sub.outputMode.biTop"] = ("双语（译文在上）", "雙語（譯文在上）"),
            ["sub.outputMode.biBottom"] = ("双语（原文在上）", "雙語（原文在上）"),
            ["sub.outputMode.only"] = ("仅译文", "僅譯文"),
            ["sub.sourcePref"] = ("字幕来源", "字幕來源"),
            ["sub.sourcePref.desc"] = ("仅处理文本字幕，自动跳过图片字幕。", "僅處理文字字幕，自動略過圖片字幕。"),
            ["sub.sourcePref.extFirst"] = ("外挂优先（推荐）", "外掛優先（推薦）"),
            ["sub.sourcePref.embFirst"] = ("内嵌优先", "內嵌優先"),
            ["sub.sourcePref.extOnly"] = ("仅外挂字幕", "僅外掛字幕"),
            ["sub.sourcePref.embOnly"] = ("仅内嵌字幕", "僅內嵌字幕"),
            ["sub.prefLangs"] = ("优先源语言", "優先來源語言"),
            ["sub.prefLangs.desc"] = ("逗号分隔，如 ja,en,ko。", "逗號分隔，如 ja,en,ko。"),
            ["sub.overwrite"] = ("覆盖已有译文", "覆蓋已有譯文"),
            ["sub.overwrite.desc"] = ("关闭则跳过已翻译单集。", "關閉則略過已翻譯單集。"),
            ["sub.prompt"] = ("翻译提示词", "翻譯提示詞"),
            ["sub.prompt.desc"] = ("支持 {{target_language}}、{{series_name}}、{{episode_title}}、{{exa_context}}、{{glossary}}。", "支援 {{target_language}}、{{series_name}}、{{episode_title}}、{{exa_context}}、{{glossary}}。"),
            ["sub.assStylePreset"] = ("双语 ASS 样式模板", "雙語 ASS 樣式範本"),
            ["sub.assStylePreset.desc"] = ("为 ASS 字幕应用美观的双语配色与描边，自动保护特效与定位招牌字幕。", "為 ASS 字幕套用美觀的雙語配色與描邊，自動保護特效與定位招牌字幕。"),
            ["sub.assPreset.keep"] = ("保持原样（仅副字幕缩放 82%）", "保持原樣（僅副字幕縮放 82%）"),
            ["sub.assPreset.cinema"] = ("影院经典（亮白主字幕 + 淡灰小号原文）", "影院經典（亮白主字幕 + 淡灰小號原文）"),
            ["sub.assPreset.amber"] = ("暖金主字幕（暖黄描边 + 淡白小号原文）", "暖金主字幕（暖黃描邊 + 淡白小號原文）"),
            ["sub.assPreset.netflix"] = ("极简暗底（柔和阴影 + 半透明背景框）", "極簡暗底（柔和陰影 + 半透明背景框）"),
            ["sub.assPreset.custom"] = ("自定义样式", "自訂樣式"),
            ["sub.assConvertSrt"] = ("SRT/VTT 自动转 ASS 应用样式", "SRT/VTT 自動轉 ASS 套用樣式"),
            ["sub.assConvertSrt.desc"] = ("选择样式模板时，将 SRT/VTT 输出为 1080p ASS 文件以呈现双语配色。", "選擇樣式範本時，將 SRT/VTT 輸出為 1080p ASS 檔案以呈現雙語配色。"),
            ["sub.assFont"] = ("主字幕字体", "主字幕字型"),
            ["sub.assFont.desc"] = ("如 Microsoft YaHei、Noto Sans CJK SC，留空沿用原字体。", "如 Microsoft YaHei、Noto Sans CJK SC，留空沿用原字型。"),
            ["sub.assFontSize"] = ("主字幕字号", "主字幕字號"),
            ["sub.assFontSize.desc"] = ("0 表示沿用原字号或自动适配（1080p 默认 64）。", "0 表示沿用原字號或自動適配（1080p 預設 64）。"),
            ["sub.assPrimaryColor"] = ("主字幕颜色 (#RRGGBB)", "主字幕顏色 (#RRGGBB)"),
            ["sub.assSecondaryColor"] = ("副字幕颜色 (#RRGGBB)", "副字幕顏色 (#RRGGBB)"),
            ["sub.assOutlineColor"] = ("描边颜色 (#RRGGBB)", "描邊顏色 (#RRGGBB)"),
            ["sub.assSecondaryScale"] = ("副字幕缩放 (%)", "副字幕縮放 (%)"),
            ["sub.assOutlineWidth"] = ("描边宽度 (px)", "描邊寬度 (px)"),
            ["sub.autoGlossary"] = ("自动提取剧集术语表", "自動提取劇集術語表"),
            ["sub.autoGlossary.desc"] = ("翻译前几集后自动提取角色与专有名词译名，供后续集数复用保持一致。", "翻譯前幾集後自動提取角色與專有名詞譯名，供後續集數複用保持一致。"),
            ["sub.usageSummary"] = ("API 用量统计", "API 用量統計"),
            ["sub.btn.previewManual"] = ("试翻前 15 行预览", "試翻前 15 行預覽"),
            ["sub.previewSummary"] = ("试翻预览结果", "試翻預覽結果"),
            ["sub.previewList"] = ("预览对照（前 15 行）", "預覽對照（前 15 行）"),
            ["sub.msg.previewSelectEp"] = ("请先选择具体单集后再试翻预览。", "請先選擇具體單集後再試翻預覽。"),
            ["sub.sec.auto"] = ("自动翻译", "自動翻譯"),
            ["sub.autoEnable"] = ("启用自动翻译", "啟用自動翻譯"),
            ["sub.autoEnable.desc"] = ("新剧集入库或计划任务时自动执行。", "新劇集入庫或排程工作時自動執行。"),
            ["sub.autoScope"] = ("自动范围", "自動範圍"),
            ["sub.autoScope.series"] = ("指定剧集（推荐）", "指定劇集（推薦）"),
            ["sub.autoScope.libs"] = ("指定媒体库", "指定媒體庫"),
            ["sub.autoScope.all"] = ("全部剧集", "全部劇集"),
            ["sub.autoSeries"] = ("指定剧集", "指定劇集"),
            ["sub.autoSeries.desc"] = ("范围为「指定剧集」时生效。", "範圍為「指定劇集」時生效。"),
            ["sub.autoLibs"] = ("指定媒体库", "指定媒體庫"),
            ["sub.autoLibs.desc"] = ("范围为「指定媒体库」时生效。", "範圍為「指定媒體庫」時生效。"),
            ["sub.btn.runAuto"] = ("立即执行自动翻译", "立即執行自動翻譯"),
            ["sub.sec.perm"] = ("入口权限", "入口權限"),
            ["sub.allowedUsers"] = ("允许使用字幕翻译的用户", "允許使用字幕翻譯的使用者"),
            ["sub.allowedUsers.desc"] = ("管理员默认拥有权限，普通用户默认无权限；勾选后可在媒体菜单中看到字幕翻译入口。", "管理員預設擁有權限，一般使用者預設無權限；勾選後可在媒體選單中看到字幕翻譯入口。"),
            ["sub.perm.adminTag"] = ("管理员", "管理員"),
            ["sub.sec.manual"] = ("手动翻译", "手動翻譯"),
            ["sub.manualSeries"] = ("选择剧集", "選擇劇集"),
            ["sub.manualSeries.placeholder"] = ("-- 请选择剧集 --", "-- 請選擇劇集 --"),
            ["sub.manualEpisode"] = ("选择单集", "選擇單集"),
            ["sub.manualEpisode.desc"] = ("留空则翻译整部剧集。", "留空則翻譯整部劇集。"),
            ["sub.manualEpisode.all"] = ("全部单集", "全部單集"),
            ["sub.manualSrcLang"] = ("源字幕语言", "來源字幕語言"),
            ["sub.manualSrcLang.auto"] = ("按优先语言自动选择", "依優先語言自動選擇"),
            ["sub.manualTrack"] = ("字幕轨道", "字幕軌道"),
            ["sub.manualTrack.auto"] = ("自动选择外挂或内嵌字幕", "自動選擇外掛或內嵌字幕"),
            ["sub.btn.manualStart"] = ("开始翻译", "開始翻譯"),
            ["sub.status"] = ("运行状态", "執行狀態"),
            ["sub.msg.saved"] = ("配置已保存", "設定已儲存"),
            ["sub.msg.autoStarted"] = ("已启动自动翻译扫描", "已啟動自動翻譯掃描"),
            ["sub.msg.notReady"] = ("字幕翻译服务未就绪", "字幕翻譯服務未就緒"),
            ["sub.msg.epSubmitted"] = ("已转入后台翻译：{0}", "已轉入背景翻譯：{0}"),
            ["sub.msg.seriesSubmitted"] = ("已加入 {0} 个后台翻译任务", "已加入 {0} 個背景翻譯工作"),
            ["sub.msg.noSubFound"] = ("未找到可翻译的文本字幕", "未找到可翻譯的文字字幕"),
            ["sub.msg.selectFirst"] = ("请先选择剧集或单集", "請先選擇劇集或單集"),
            ["sub.origin.external"] = ("外挂", "外掛"),
            ["sub.origin.embedded"] = ("内嵌", "內嵌"),

            // Language Names
            ["lang.ja"] = ("日语 (ja)", "日語 (ja)"),
            ["lang.en"] = ("英语 (en)", "英語 (en)"),
            ["lang.ko"] = ("韩语 (ko)", "韓語 (ko)"),
            ["lang.zhTw"] = ("繁体中文 (zh-TW)", "繁體中文 (zh-TW)"),
            ["lang.zhCn"] = ("简体中文 (zh-CN)", "簡體中文 (zh-CN)"),
            ["lang.fr"] = ("法语 (fr)", "法語 (fr)"),
            ["lang.de"] = ("德语 (de)", "德語 (de)"),
            ["lang.es"] = ("西班牙语 (es)", "西班牙語 (es)"),
            ["lang.ru"] = ("俄语 (ru)", "俄語 (ru)"),

            // Logs
            ["logs.title"] = ("处理日志", "處理記錄"),
            ["logs.desc"] = ("查看探测、翻译与搜索的执行记录。", "檢視偵測、翻譯與搜尋的執行記錄。"),
            ["logs.summary"] = ("日志概览", "記錄概覽"),
            ["logs.empty"] = ("暂无记录", "暫無記錄"),
            ["logs.notInit"] = ("日志服务未就绪", "記錄服務未就緒"),
            ["logs.summaryCount"] = ("共 {0} 条 · 第 {1}/{2} 页", "共 {0} 筆 · 第 {1}/{2} 頁"),
            ["logs.summaryPaged"] = ("共 {0} 条 · 第 {1}/{2} 页 · 每页 {3} 条", "共 {0} 筆 · 第 {1}/{2} 頁 · 每頁 {3} 筆"),
            ["logs.summaryCleared"] = ("历史日志已清空", "歷史記錄已清空"),
            ["logs.filterCat"] = ("模块", "模組"),
            ["logs.catAll"] = ("全部模块", "全部模組"),
            ["logs.catIntro"] = ("片头片尾", "片頭片尾"),
            ["logs.catSubtitle"] = ("字幕翻译", "字幕翻譯"),
            ["logs.catSearch"] = ("中文搜索", "中文搜尋"),
            ["logs.catSystem"] = ("系统", "系統"),
            ["logs.filterRes"] = ("结果", "結果"),
            ["logs.resAll"] = ("全部结果", "全部結果"),
            ["logs.resSuccess"] = ("成功", "成功"),
            ["logs.resFailed"] = ("失败", "失敗"),
            ["logs.resSkipped"] = ("跳过", "略過"),
            ["logs.resCancelled"] = ("已取消", "已取消"),
            ["logs.keyword"] = ("关键词", "關鍵字"),
            ["logs.keyword.desc"] = ("搜索剧集名、单集、媒体库或日志详情。", "搜尋劇集名、單集、媒體庫或記錄詳情。"),
            ["logs.pageSize"] = ("每页条数", "每頁筆數"),
            ["logs.perPage"] = ("{0} 条/页", "{0} 筆/頁"),
            ["logs.btn.search"] = ("查询", "查詢"),
            ["logs.btn.resetFilter"] = ("清空筛选", "清空篩選"),
            ["logs.btn.refresh"] = ("刷新", "重新整理"),
            ["logs.btn.clear"] = ("清空日志", "清空記錄"),
            ["logs.btn.clearConfirm"] = ("确认清空全部历史日志？", "確認清空全部歷史記錄？"),
            ["logs.list"] = ("记录列表", "記錄清單"),
            ["logs.emptyDesc"] = ("任务执行后将自动记录在此。", "工作執行後將自動記錄在此。"),
            ["logs.emptyFiltered"] = ("暂无符合条件的日志", "暫無符合條件的記錄"),
            ["logs.emptyFilteredDesc"] = ("请尝试调整模块、结果或关键词筛选条件。", "請嘗試調整模組、結果或關鍵字篩選條件。"),
            ["logs.duration"] = ("耗时 {0:F1}s", "耗時 {0:F1}s"),

            // Search Settings
            ["search.title"] = ("中文搜索", "中文搜尋"),
            ["search.desc"] = ("增强中文分词、简繁、拼音、粤拼与双拼搜索。", "增強中文分詞、簡繁、拼音、粵拼與雙拼搜尋。"),
            ["search.enable"] = ("启用中文搜索", "啟用中文搜尋"),
            ["search.ts"] = ("简繁互搜", "簡繁互搜"),
            ["search.ts.desc"] = ("简繁体可互相匹配。", "簡繁體可互相符合。"),
            ["search.episode"] = ("搜索单集名", "搜尋單集名稱"),
            ["search.episode.desc"] = ("支持直接搜索单集标题。", "支援直接搜尋單集標題。"),
            ["search.pinyin"] = ("拼音搜索", "拼音搜尋"),
            ["search.pinyin.desc"] = ("支持全拼与首字母。", "支援全拼與首字母。"),
            ["search.fuzzy"] = ("模糊拼音", "模糊拼音"),
            ["search.fuzzy.desc"] = ("兼容平翘舌与前后鼻音。", "相容平翹舌與前後鼻音。"),
            ["search.jyutping"] = ("粤拼搜索", "粵拼搜尋"),
            ["search.jyutping.desc"] = ("支持粤语拼音与首字母。", "支援粵語拼音與首字母。"),
            ["search.shuangpin"] = ("双拼搜索", "雙拼搜尋"),
            ["search.scheme"] = ("双拼方案", "雙拼方案"),
            ["search.scheme.xiaohe"] = ("小鹤双拼", "小鶴雙拼"),
            ["search.scheme.ziranma"] = ("自然码", "自然碼"),
            ["search.scheme.ms"] = ("微软双拼", "微軟雙拼"),
            ["search.scheme.sogou"] = ("搜狗双拼", "搜狗雙拼"),
            ["search.scheme.abc"] = ("智能ABC", "智能ABC"),
            ["search.scheme.ziguang"] = ("紫光双拼", "紫光雙拼"),
            ["search.scheme.pp"] = ("拼音加加", "拼音加加"),
            ["search.scheme.all"] = ("全部主流方案", "全部主流方案"),
            ["search.trigger"] = ("索引更新方式", "索引更新方式"),
            ["search.trigger.newEp"] = ("新剧集或元数据刷新时（默认）", "新劇集或中繼資料重新整理時（預設）"),
            ["search.trigger.all"] = ("所有媒体库变更时", "所有媒體庫變更時"),
            ["search.trigger.manual"] = ("仅手动或计划任务", "僅手動或排程工作"),
            ["search.debounce"] = ("更新防抖（秒）", "更新防抖（秒）"),
            ["search.debounce.desc"] = ("批量入库时的合并等待时间。", "批次入庫時的合併等待時間。"),
            ["search.scope"] = ("索引范围", "索引範圍"),
            ["search.type.movie"] = ("电影", "電影"),
            ["search.type.series"] = ("剧集", "劇集"),
            ["search.type.episode"] = ("单集", "單集"),
            ["search.type.boxset"] = ("合集", "合集"),
            ["search.type.video"] = ("视频", "影片"),
            ["search.type.person"] = ("演职员", "演職員"),
            ["search.type.album"] = ("音乐专辑", "音樂專輯"),
            ["search.type.artist"] = ("音乐人", "音樂人"),
            ["search.status"] = ("索引状态", "索引狀態"),
            ["search.btn.rebuild"] = ("重建搜索索引", "重建搜尋索引"),

            // IntroSkip Settings
            ["intro.title"] = ("片头片尾", "片頭片尾"),
            ["intro.desc"] = ("接管 Emby 内置探测，多线程识别片头与片尾。", "接管 Emby 內建偵測，多執行緒辨識片頭與片尾。"),
            ["intro.enable"] = ("接管内置探测", "接管內建偵測"),
            ["intro.enable.desc"] = ("替代 Emby 原生片头片尾探测任务。", "替代 Emby 原生片頭片尾偵測工作。"),
            ["intro.concurrency"] = ("并发线程数", "並行執行緒數"),
            ["intro.concurrency.desc"] = ("建议设为 CPU 核心数的一半。", "建議設為 CPU 核心數的一半。"),
            ["intro.strategy"] = ("探测方式", "偵測方式"),
            ["intro.strategy.hybrid"] = ("智能混合（推荐）", "智慧混合（推薦）"),
            ["intro.strategy.fp"] = ("仅音频指纹", "僅音訊指紋"),
            ["intro.strategy.chapter"] = ("仅章节与黑帧", "僅章節與黑幀"),
            ["intro.detectIntro"] = ("探测片头", "偵測片頭"),
            ["intro.detectOutro"] = ("探测片尾", "偵測片尾"),
            ["intro.introMin"] = ("片头扫描时长（分）", "片頭掃描時長（分）"),
            ["intro.introMin.desc"] = ("仅分析开头前 N 分钟。", "僅分析開頭前 N 分鐘。"),
            ["intro.outroMin"] = ("片尾扫描时长（分）", "片尾掃描時長（分）"),
            ["intro.outroMin.desc"] = ("仅分析末尾后 N 分钟。", "僅分析結尾後 N 分鐘。"),
            ["intro.refine"] = ("静音边界对齐", "靜音邊界對齊"),
            ["intro.refine.desc"] = ("微调跳转点至自然静音处。", "微調跳轉點至自然靜音處。"),
            ["intro.blackframe"] = ("黑帧回退", "黑幀回退"),
            ["intro.blackframe.desc"] = ("单集或无重复片尾时自动定位。", "單集或無重複片尾時自動定位。"),
            ["intro.autoDetect"] = ("入库自动探测", "入庫自動偵測"),
            ["intro.autoDetect.desc"] = ("新剧集添加后自动分析。", "新劇集加入後自動分析。"),
            ["intro.overwrite"] = ("覆盖已有标记", "覆蓋已有標記"),
            ["intro.overwrite.desc"] = ("关闭则跳过已标记单集。", "關閉則略過已標記單集。"),
            ["intro.libs"] = ("限定媒体库", "限定媒體庫"),
            ["intro.libs.desc"] = ("留空表示全部剧集库。", "留空表示全部劇集庫。"),
            ["intro.btn.start"] = ("开始探测", "開始偵測"),
            ["intro.btn.clearCache"] = ("清空指纹缓存", "清空指紋快取"),
            ["intro.btn.clearConfirm"] = ("确认清空音频指纹缓存？", "確認清空音訊指紋快取？"),

            // API Ack messages
            ["api.logsCleared"] = ("日志已清空", "記錄已清空"),
            ["api.searchNotReady"] = ("搜索服务未就绪", "搜尋服務未就緒"),
            ["api.searchStarted"] = ("已开始重建索引", "已開始重建索引"),
            ["api.introNotReady"] = ("探测引擎未就绪", "偵測引擎未就緒"),
            ["api.introStarted"] = ("已开始片头片尾探测", "已開始片頭片尾偵測"),
            ["api.introStopped"] = ("已请求停止探测", "已請求停止偵測"),
            ["api.subNotReady"] = ("字幕服务未就绪", "字幕服務未就緒"),
            ["api.subAutoStarted"] = ("已启动自动翻译扫描", "已啟動自動翻譯掃描"),
            ["api.subPermDenied"] = ("当前用户没有字幕翻译权限，请联系管理员授权。", "目前使用者沒有字幕翻譯權限，請聯絡管理員授權。")
        };

        public static IDisposable UseLanguage(LuminaLanguage language)
        {
            var prev = ScopedLanguage.Value;
            ScopedLanguage.Value = language;
            return new ScopeGuard(prev);
        }

        public static LuminaLanguage GetCurrentLanguage()
        {
            if (ScopedLanguage.Value.HasValue)
            {
                return ScopedLanguage.Value.Value;
            }

            try
            {
                var uiCulture = Plugin.Instance?.ServerConfigurationManager?.Configuration?.UICulture;
                if (!string.IsNullOrWhiteSpace(uiCulture))
                {
                    return ParseLanguageTag(uiCulture);
                }
            }
            catch
            {
                // fallback below
            }

            try
            {
                var threadCulture = CultureInfo.CurrentUICulture?.Name;
                if (!string.IsNullOrWhiteSpace(threadCulture))
                {
                    return ParseLanguageTag(threadCulture);
                }
            }
            catch
            {
                // fallback below
            }

            return LuminaLanguage.ZhCn;
        }

        public static LuminaLanguage ResolveLanguage(IRequest request)
        {
            if (request != null)
            {
                try
                {
                    var qLang = request.QueryString?["lang"];
                    if (!string.IsNullOrWhiteSpace(qLang))
                    {
                        return ParseLanguageTag(qLang);
                    }

                    var hLang = request.Headers?["X-Lumina-Lang"];
                    if (!string.IsNullOrWhiteSpace(hLang))
                    {
                        return ParseLanguageTag(hLang);
                    }

                    var accept = request.Headers?["Accept-Language"];
                    if (!string.IsNullOrWhiteSpace(accept))
                    {
                        var primary = accept.Split(',')[0].Split(';')[0].Trim();
                        if (primary.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                        {
                            return ParseLanguageTag(primary);
                        }
                    }
                }
                catch
                {
                    // fallback to server language
                }
            }

            return GetCurrentLanguage();
        }

        public static LuminaLanguage ParseLanguageTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                return LuminaLanguage.ZhCn;
            }

            var norm = tag.Trim().Replace('_', '-').ToLowerInvariant();
            if (norm.StartsWith("zh-tw", StringComparison.Ordinal) ||
                norm.StartsWith("zh-hk", StringComparison.Ordinal) ||
                norm.StartsWith("zh-mo", StringComparison.Ordinal) ||
                norm.StartsWith("zh-hant", StringComparison.Ordinal) ||
                norm == "cht" ||
                norm == "tc")
            {
                return LuminaLanguage.ZhTw;
            }

            return LuminaLanguage.ZhCn;
        }

        public static bool IsTraditional(LuminaLanguage? lang = null)
        {
            return (lang ?? GetCurrentLanguage()) == LuminaLanguage.ZhTw;
        }

        public static string T(string key) => T(key, GetCurrentLanguage());

        public static string T(string key, LuminaLanguage lang)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            if (Strings.TryGetValue(key, out var pair))
            {
                return lang == LuminaLanguage.ZhTw ? pair.Tw : pair.Cn;
            }

            return key;
        }

        public static string Format(string key, params object[] args)
        {
            return Format(GetCurrentLanguage(), key, args);
        }

        public static string Format(LuminaLanguage lang, string key, params object[] args)
        {
            var tpl = T(key, lang);
            return args != null && args.Length > 0 ? string.Format(CultureInfo.InvariantCulture, tpl, args) : tpl;
        }

        public static string ToLocaleText(string text, LuminaLanguage lang)
        {
            if (string.IsNullOrEmpty(text) || lang != LuminaLanguage.ZhTw)
            {
                return text ?? string.Empty;
            }

            try
            {
                return WordsHelper.ToTraditionalChinese(text);
            }
            catch
            {
                return text;
            }
        }

        public static string CategoryLabel(string category, LuminaLanguage lang)
        {
            return category switch
            {
                nameof(LogCategory.IntroSkip) => T("logs.catIntro", lang),
                nameof(LogCategory.Subtitle) => T("logs.catSubtitle", lang),
                nameof(LogCategory.Search) => T("logs.catSearch", lang),
                _ => T("logs.catSystem", lang)
            };
        }

        public static string ResultLabel(string result, LuminaLanguage lang)
        {
            return result switch
            {
                nameof(LogResult.Success) => T("logs.resSuccess", lang),
                nameof(LogResult.Failed) => T("logs.resFailed", lang),
                nameof(LogResult.Skipped) => T("logs.resSkipped", lang),
                nameof(LogResult.Cancelled) => T("logs.resCancelled", lang),
                _ => result ?? string.Empty
            };
        }

        private sealed class ScopeGuard : IDisposable
        {
            private readonly LuminaLanguage? _previous;
            private bool _disposed;

            public ScopeGuard(LuminaLanguage? previous)
            {
                _previous = previous;
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                ScopedLanguage.Value = _previous;
            }
        }
    }

    /// <summary>
    /// Dynamic resource provider for Emby GenericUI DisplayNameL / DescriptionL attributes.
    /// </summary>
    public static class LuminaStrings
    {
        // Dashboard
        public static string DashIntroStatus => LuminaLocalization.T("dash.introStatus");
        public static string DashSubtitleStatus => LuminaLocalization.T("dash.subtitleStatus");
        public static string DashOverallProgress => LuminaLocalization.T("dash.overallProgress");
        public static string DashActiveList => LuminaLocalization.T("dash.activeList");
        public static string DashSearchStatus => LuminaLocalization.T("dash.searchStatus");
        public static string DashOpFeedback => LuminaLocalization.T("dash.opFeedback");
        public static string DashLibList => LuminaLocalization.T("dash.libList");
        public static string DashFilterLib => LuminaLocalization.T("dash.filterLib");
        public static string DashSeriesSearch => LuminaLocalization.T("dash.seriesSearch");
        public static string DashSeriesSearchDesc => LuminaLocalization.T("dash.seriesSearch.desc");
        public static string DashPageSize => LuminaLocalization.T("dash.pageSize");
        public static string DashSeriesList => LuminaLocalization.T("dash.seriesList");
        public static string DashUpdateNotice => LuminaLocalization.T("dash.updateNotice");
        public static string DashPluginVersion => LuminaLocalization.T("dash.pluginVersion");
        public static string DashUsageRecent => LuminaLocalization.T("dash.usageRecentLabel");
        public static string DashUsageTotal => LuminaLocalization.T("dash.usageTotalLabel");

        // Subtitle
        public static string SubEnable => LuminaLocalization.T("sub.enable");
        public static string SubEnableDesc => LuminaLocalization.T("sub.enable.desc");
        public static string SubProvider => LuminaLocalization.T("sub.provider");
        public static string SubBaseUrl => LuminaLocalization.T("sub.baseUrl");
        public static string SubBaseUrlDesc => LuminaLocalization.T("sub.baseUrl.desc");
        public static string SubApiKey => LuminaLocalization.T("sub.apiKey");
        public static string SubModel => LuminaLocalization.T("sub.model");
        public static string SubModelDesc => LuminaLocalization.T("sub.model.desc");
        public static string SubReasoning => LuminaLocalization.T("sub.reasoning");
        public static string SubReasoningDesc => LuminaLocalization.T("sub.reasoning.desc");
        public static string SubThinkingBudget => LuminaLocalization.T("sub.thinkingBudget");
        public static string SubThinkingBudgetDesc => LuminaLocalization.T("sub.thinkingBudget.desc");
        public static string SubBatchSize => LuminaLocalization.T("sub.batchSize");
        public static string SubBatchSizeDesc => LuminaLocalization.T("sub.batchSize.desc");
        public static string SubTimeout => LuminaLocalization.T("sub.timeout");
        public static string SubConcurrency => LuminaLocalization.T("sub.concurrency");
        public static string SubTestApiResult => LuminaLocalization.T("sub.testApiResult");
        public static string SubExaEnable => LuminaLocalization.T("sub.exaEnable");
        public static string SubExaEnableDesc => LuminaLocalization.T("sub.exaEnable.desc");
        public static string SubExaUrl => LuminaLocalization.T("sub.exaUrl");
        public static string SubExaUrlDesc => LuminaLocalization.T("sub.exaUrl.desc");
        public static string SubExaKey => LuminaLocalization.T("sub.exaKey");
        public static string SubExaMax => LuminaLocalization.T("sub.exaMax");
        public static string SubTestExaResult => LuminaLocalization.T("sub.testExaResult");
        public static string SubTargetLang => LuminaLocalization.T("sub.targetLang");
        public static string SubOutputMode => LuminaLocalization.T("sub.outputMode");
        public static string SubOutputModeDesc => LuminaLocalization.T("sub.outputMode.desc");
        public static string SubSourcePref => LuminaLocalization.T("sub.sourcePref");
        public static string SubSourcePrefDesc => LuminaLocalization.T("sub.sourcePref.desc");
        public static string SubPrefLangs => LuminaLocalization.T("sub.prefLangs");
        public static string SubPrefLangsDesc => LuminaLocalization.T("sub.prefLangs.desc");
        public static string SubOverwrite => LuminaLocalization.T("sub.overwrite");
        public static string SubOverwriteDesc => LuminaLocalization.T("sub.overwrite.desc");
        public static string SubPrompt => LuminaLocalization.T("sub.prompt");
        public static string SubPromptDesc => LuminaLocalization.T("sub.prompt.desc");
        public static string SubAssStylePreset => LuminaLocalization.T("sub.assStylePreset");
        public static string SubAssStylePresetDesc => LuminaLocalization.T("sub.assStylePreset.desc");
        public static string SubAssConvertSrt => LuminaLocalization.T("sub.assConvertSrt");
        public static string SubAssConvertSrtDesc => LuminaLocalization.T("sub.assConvertSrt.desc");
        public static string SubAssFont => LuminaLocalization.T("sub.assFont");
        public static string SubAssFontDesc => LuminaLocalization.T("sub.assFont.desc");
        public static string SubAssFontSize => LuminaLocalization.T("sub.assFontSize");
        public static string SubAssFontSizeDesc => LuminaLocalization.T("sub.assFontSize.desc");
        public static string SubAssPrimaryColor => LuminaLocalization.T("sub.assPrimaryColor");
        public static string SubAssSecondaryColor => LuminaLocalization.T("sub.assSecondaryColor");
        public static string SubAssOutlineColor => LuminaLocalization.T("sub.assOutlineColor");
        public static string SubAssSecondaryScale => LuminaLocalization.T("sub.assSecondaryScale");
        public static string SubAssOutlineWidth => LuminaLocalization.T("sub.assOutlineWidth");
        public static string SubAutoGlossary => LuminaLocalization.T("sub.autoGlossary");
        public static string SubAutoGlossaryDesc => LuminaLocalization.T("sub.autoGlossary.desc");
        public static string SubUsageSummary => LuminaLocalization.T("sub.usageSummary");
        public static string SubPreviewSummary => LuminaLocalization.T("sub.previewSummary");
        public static string SubPreviewList => LuminaLocalization.T("sub.previewList");
        public static string SubAutoEnable => LuminaLocalization.T("sub.autoEnable");
        public static string SubAutoEnableDesc => LuminaLocalization.T("sub.autoEnable.desc");
        public static string SubAutoScope => LuminaLocalization.T("sub.autoScope");
        public static string SubAutoSeries => LuminaLocalization.T("sub.autoSeries");
        public static string SubAutoSeriesDesc => LuminaLocalization.T("sub.autoSeries.desc");
        public static string SubAutoLibs => LuminaLocalization.T("sub.autoLibs");
        public static string SubAutoLibsDesc => LuminaLocalization.T("sub.autoLibs.desc");
        public static string SubAllowedUsers => LuminaLocalization.T("sub.allowedUsers");
        public static string SubAllowedUsersDesc => LuminaLocalization.T("sub.allowedUsers.desc");
        public static string SubManualSeries => LuminaLocalization.T("sub.manualSeries");
        public static string SubManualEpisode => LuminaLocalization.T("sub.manualEpisode");
        public static string SubManualEpisodeDesc => LuminaLocalization.T("sub.manualEpisode.desc");
        public static string SubManualSrcLang => LuminaLocalization.T("sub.manualSrcLang");
        public static string SubManualTrack => LuminaLocalization.T("sub.manualTrack");
        public static string SubStatus => LuminaLocalization.T("sub.status");

        // Logs
        public static string LogsSummary => LuminaLocalization.T("logs.summary");
        public static string LogsFilterCat => LuminaLocalization.T("logs.filterCat");
        public static string LogsFilterRes => LuminaLocalization.T("logs.filterRes");
        public static string LogsKeyword => LuminaLocalization.T("logs.keyword");
        public static string LogsKeywordDesc => LuminaLocalization.T("logs.keyword.desc");
        public static string LogsPageSize => LuminaLocalization.T("logs.pageSize");
        public static string LogsList => LuminaLocalization.T("logs.list");

        // Search
        public static string SearchEnable => LuminaLocalization.T("search.enable");
        public static string SearchTs => LuminaLocalization.T("search.ts");
        public static string SearchTsDesc => LuminaLocalization.T("search.ts.desc");
        public static string SearchEpisode => LuminaLocalization.T("search.episode");
        public static string SearchEpisodeDesc => LuminaLocalization.T("search.episode.desc");
        public static string SearchPinyin => LuminaLocalization.T("search.pinyin");
        public static string SearchPinyinDesc => LuminaLocalization.T("search.pinyin.desc");
        public static string SearchFuzzy => LuminaLocalization.T("search.fuzzy");
        public static string SearchFuzzyDesc => LuminaLocalization.T("search.fuzzy.desc");
        public static string SearchJyutping => LuminaLocalization.T("search.jyutping");
        public static string SearchJyutpingDesc => LuminaLocalization.T("search.jyutping.desc");
        public static string SearchShuangpin => LuminaLocalization.T("search.shuangpin");
        public static string SearchScheme => LuminaLocalization.T("search.scheme");
        public static string SearchTrigger => LuminaLocalization.T("search.trigger");
        public static string SearchDebounce => LuminaLocalization.T("search.debounce");
        public static string SearchDebounceDesc => LuminaLocalization.T("search.debounce.desc");
        public static string SearchScope => LuminaLocalization.T("search.scope");
        public static string SearchStatus => LuminaLocalization.T("search.status");

        // IntroSkip
        public static string IntroEnable => LuminaLocalization.T("intro.enable");
        public static string IntroEnableDesc => LuminaLocalization.T("intro.enable.desc");
        public static string IntroConcurrency => LuminaLocalization.T("intro.concurrency");
        public static string IntroConcurrencyDesc => LuminaLocalization.T("intro.concurrency.desc");
        public static string IntroStrategy => LuminaLocalization.T("intro.strategy");
        public static string IntroDetectIntro => LuminaLocalization.T("intro.detectIntro");
        public static string IntroDetectOutro => LuminaLocalization.T("intro.detectOutro");
        public static string IntroIntroMin => LuminaLocalization.T("intro.introMin");
        public static string IntroIntroMinDesc => LuminaLocalization.T("intro.introMin.desc");
        public static string IntroOutroMin => LuminaLocalization.T("intro.outroMin");
        public static string IntroOutroMinDesc => LuminaLocalization.T("intro.outroMin.desc");
        public static string IntroRefine => LuminaLocalization.T("intro.refine");
        public static string IntroRefineDesc => LuminaLocalization.T("intro.refine.desc");
        public static string IntroBlackframe => LuminaLocalization.T("intro.blackframe");
        public static string IntroBlackframeDesc => LuminaLocalization.T("intro.blackframe.desc");
        public static string IntroAutoDetect => LuminaLocalization.T("intro.autoDetect");
        public static string IntroAutoDetectDesc => LuminaLocalization.T("intro.autoDetect.desc");
        public static string IntroOverwrite => LuminaLocalization.T("intro.overwrite");
        public static string IntroOverwriteDesc => LuminaLocalization.T("intro.overwrite.desc");
        public static string IntroLibs => LuminaLocalization.T("intro.libs");
        public static string IntroLibsDesc => LuminaLocalization.T("intro.libs.desc");
    }
}
