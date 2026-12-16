using System;
using System.Collections.Generic;
using System.Globalization;

namespace Lumina.Emby.Common
{
    /// <summary>
    /// Dedicated bilingual (zh-CN / zh-TW) localization dictionary for native Emby PluginUI dialogs
    /// and the non-admin user-menu subtitle translation assistant.
    /// </summary>
    public static class NativeUiLocalization
    {
        private static readonly Dictionary<string, (string Cn, string Tw)> Strings = new(StringComparer.Ordinal)
        {
            // Series Episodes Dialog
            ["seriesDlg.title"] = ("剧集单集详情", "劇集單集詳情"),
            ["seriesDlg.titleNamed"] = ("{0} · 单集详情", "{0} · 單集詳情"),
            ["seriesDlg.desc"] = ("查看片头片尾标记、文本字幕轨道，并直接触发单集或全剧字幕翻译。", "檢視片頭片尾標記、文字字幕軌道，並直接觸發單集或全劇字幕翻譯。"),
            ["seriesDlg.summaryLabel"] = ("剧集概览", "劇集概覽"),
            ["seriesDlg.summaryText"] = ("共 {0} 集 · 已解析 {1}/{0} · 片头 {2} / 片尾 {3} · 外挂 {4} / 内嵌 {5} · 已译 {6} · 自动翻译：{7}", "共 {0} 集 · 已解析 {1}/{0} · 片頭 {2} / 片尾 {3} · 外掛 {4} / 內嵌 {5} · 已譯 {6} · 自動翻譯：{7}"),
            ["seriesDlg.autoOn"] = ("已开启", "已開啟"),
            ["seriesDlg.autoOff"] = ("未开启", "未開啟"),
            ["seriesDlg.feedbackLabel"] = ("操作结果", "操作結果"),
            ["seriesDlg.btn.translateSeries"] = ("翻译全剧", "翻譯全劇"),
            ["seriesDlg.btn.translateSeriesConfirm"] = ("确认将「{0}」全部可翻译单集加入 AI 字幕翻译队列？", "確認將「{0}」全部可翻譯單集加入 AI 字幕翻譯佇列？"),
            ["seriesDlg.btn.enableAuto"] = ("开启自动翻译", "開啟自動翻譯"),
            ["seriesDlg.btn.disableAuto"] = ("关闭自动翻译", "關閉自動翻譯"),
            ["seriesDlg.btn.refresh"] = ("刷新", "重新整理"),
            ["seriesDlg.episodesCaption"] = ("单集列表（第 {0}/{1} 页 · 共 {2} 集）", "單集清單（第 {0}/{1} 頁 · 共 {2} 集）"),
            ["seriesDlg.episodesCaptionSingle"] = ("单集列表（共 {0} 集）", "單集清單（共 {0} 集）"),
            ["seriesDlg.episodesListLabel"] = ("单集列表", "單集清單"),
            ["seriesDlg.btn.prevPage"] = ("上一页", "上一頁"),
            ["seriesDlg.btn.nextPage"] = ("下一页", "下一頁"),
            ["seriesDlg.btn.translateEpisode"] = ("翻译字幕", "翻譯字幕"),
            ["seriesDlg.btn.editMarkers"] = ("片头片尾", "片頭片尾"),
            ["seriesDlg.btn.glossary"] = ("术语表", "術語表"),
            ["seriesDlg.btn.glossaryCount"] = ("术语表 ({0})", "術語表 ({0})"),
            ["seriesDlg.glossarySummary"] = ("术语 {0} 条", "術語 {0} 條"),
            ["seriesDlg.epSubStats"] = ("外挂 {0} / 内嵌 {1} · 已译 {2}", "外掛 {0} / 內嵌 {1} · 已譯 {2}"),
            ["seriesDlg.epNoSubs"] = ("无可用文本字幕", "無可用文字字幕"),
            ["seriesDlg.epTranslating"] = ("翻译中 {0}% · {1}", "翻譯中 {0}% · {1}"),
            ["seriesDlg.emptyTitle"] = ("暂无单集", "暫無單集"),
            ["seriesDlg.emptyDesc"] = ("未在该剧集中找到可访问的单集。", "未在該劇集中找到可存取的單集。"),
            ["seriesDlg.autoToggledOn"] = ("已为「{0}」开启自动翻译。", "已為「{0}」開啟自動翻譯。"),
            ["seriesDlg.autoToggledOff"] = ("已为「{0}」关闭自动翻译。", "已為「{0}」關閉自動翻譯。"),
            ["seriesDlg.adminOnly"] = ("仅管理员可执行该操作。", "僅管理員可執行該操作。"),
            ["seriesDlg.folderDenied"] = ("当前账号无权访问该媒体库或剧集。", "目前帳號無權存取該媒體庫或劇集。"),
            ["seriesDlg.refreshed"] = ("已刷新单集列表。", "已重新整理單集清單。"),
            ["seriesDlg.noTranslatable"] = ("该剧集暂无可翻译的文本字幕。", "該劇集暫無可翻譯的文字字幕。"),
            ["seriesDlg.tag.translating"] = ("翻译中 {0}%", "翻譯中 {0}%"),
            ["seriesDlg.tag.translated"] = ("已译 {0}", "已譯 {0}"),
            ["seriesDlg.tag.subs"] = ("字幕 {0}", "字幕 {0}"),
            ["seriesDlg.tag.noSub"] = ("无字幕", "無字幕"),

            // Episode Translate Dialog
            ["epDlg.title"] = ("翻译字幕", "翻譯字幕"),
            ["epDlg.titleNamed"] = ("翻译字幕 · {0}", "翻譯字幕 · {0}"),
            ["epDlg.desc"] = ("选择要翻译的外挂或内嵌文本字幕轨道，并设置目标语言与输出样式。", "選擇要翻譯的外掛或內嵌文字字幕軌道，並設定目標語言與輸出樣式。"),
            ["epDlg.okCaption"] = ("开始翻译", "開始翻譯"),
            ["epDlg.itemSummaryLabel"] = ("媒体信息", "媒體資訊"),
            ["epDlg.itemSummaryText"] = ("外挂 {0} / 内嵌 {1} · 已译 {2}", "外掛 {0} / 內嵌 {1} · 已譯 {2}"),
            ["epDlg.itemSummaryWithLib"] = ("{0} · 外挂 {1} / 内嵌 {2} · 已译 {3}", "{0} · 外掛 {1} / 內嵌 {2} · 已譯 {3}"),
            ["epDlg.itemSummaryNoTracks"] = ("未发现可翻译的外挂或内嵌文本字幕（已自动跳过图片字幕）", "未發現可翻譯的外掛或內嵌文字字幕（已自動略過圖片字幕）"),
            ["epDlg.itemSummaryNoTracksWithLib"] = ("{0} · 未发现可翻译的外挂或内嵌文本字幕（已自动跳过图片字幕）", "{0} · 未發現可翻譯的外掛或內嵌文字字幕（已自動略過圖片字幕）"),
            ["epDlg.itemNotFound"] = ("未找到指定的剧集或影片（ID: {0}）。", "未找到指定的劇集或影片（ID: {0}）。"),
            ["epDlg.activeJobLabel"] = ("正在进行的任务", "正在進行的工作"),
            ["epDlg.activeJobText"] = ("{0} ({1}%) · {2}", "{0} ({1}%) · {2}"),
            ["epDlg.translatedLabel"] = ("已有译文字幕", "已有譯文字幕"),
            ["epDlg.translatedSummary"] = ("共 {0} 条：{1}", "共 {0} 條：{1}"),
            ["epDlg.sourceLang"] = ("筛选源字幕语言", "篩選來源字幕語言"),
            ["epDlg.sourceLang.desc"] = ("按语言筛选下方字幕轨道列表。", "依語言篩選下方字幕軌道清單。"),
            ["epDlg.sourceLang.all"] = ("全部源语言（共 {0} 条）", "全部來源語言（共 {0} 條）"),
            ["epDlg.sourceLang.item"] = ("{0}（{1} 条）", "{0}（{1} 條）"),
            ["epDlg.sourceTrack"] = ("源字幕轨道", "來源字幕軌道"),
            ["epDlg.sourceTrack.desc"] = ("支持外挂与内嵌文本字幕（ASS / SRT / VTT 等）。", "支援外掛與內嵌文字字幕（ASS / SRT / VTT 等）。"),
            ["epDlg.sourceTrack.none"] = ("-- 当前筛选下无可用文本字幕 --", "-- 目前篩選下無可用文字字幕 --"),
            ["epDlg.targetLang"] = ("目标语言", "目標語言"),
            ["epDlg.outputMode"] = ("输出样式", "輸出樣式"),
            ["epDlg.outputMode.desc"] = ("自动保留 ASS 特效与排版。", "自動保留 ASS 特效與排版。"),
            ["epDlg.useExa"] = ("启用 Exa 术语搜索", "啟用 Exa 術語搜尋"),
            ["epDlg.useExa.desc"] = ("翻译前检索剧集人物与专有名词，提升译名准确度。", "翻譯前檢索劇集人物與專有名詞，提升譯名準確度。"),
            ["epDlg.overwrite"] = ("覆盖已有译文字幕", "覆蓋已有譯文字幕"),
            ["epDlg.overwrite.desc"] = ("关闭时若同目标译文已存在将自动跳过。", "關閉時若同目標譯文已存在將自動略過。"),
            ["epDlg.err.noTrack"] = ("未找到可翻译的文本字幕轨道，请确认该媒体包含外挂或内嵌文本字幕。", "未找到可翻譯的文字字幕軌道，請確認該媒體包含外掛或內嵌文字字幕。"),
            ["epDlg.err.invalidTrack"] = ("所选字幕轨道已不可用，请重新选择。", "所選字幕軌道已不可用，請重新選擇。"),
            ["epDlg.err.submitFailed"] = ("提交翻译任务失败：{0}", "提交翻譯工作失敗：{0}"),
            ["epDlg.submitted"] = ("已提交后台字幕翻译：{0}", "已提交背景字幕翻譯：{0}"),
            ["epDlg.btn.preview"] = ("试翻前 15 行预览", "試翻前 15 行預覽"),
            ["epDlg.previewSummaryLabel"] = ("试翻预览", "試翻預覽"),
            ["epDlg.previewListLabel"] = ("译前预览对照", "譯前預覽對照"),
            ["epDlg.previewMeta"] = ("{0} · 预览 {1}/{2} 行 · 输出 {3} · 术语 {4} 条 · {5} Tokens · {6:F1}s", "{0} · 預覽 {1}/{2} 行 · 輸出 {3} · 術語 {4} 條 · {5} Tokens · {6:F1}s"),

            // Series Glossary Dialog
            ["glossaryDlg.title"] = ("剧集专属术语表", "劇集專屬術語表"),
            ["glossaryDlg.desc"] = ("维护本剧的角色人名、地名与专有名词译法，翻译全剧所有单集时会自动注入模型提示词，保持前后一致。", "維護本劇的角色人名、地名與專有名詞譯法，翻譯全劇所有單集時會自動注入模型提示詞，保持前後一致。"),
            ["glossaryDlg.okCaption"] = ("保存术语表", "儲存術語表"),
            ["glossaryDlg.summaryLabel"] = ("术语概览", "術語概覽"),
            ["glossaryDlg.summaryText"] = ("当前已配置 {0} 条术语（自动提取 {1} 条）· 支持「原文 = 译文」或「原文 = 译文 # 备注」格式", "目前已設定 {0} 條術語（自動提取 {1} 條）· 支援「原文 = 譯文」或「原文 = 譯文 # 備註」格式"),
            ["glossaryDlg.feedbackLabel"] = ("操作结果", "操作結果"),
            ["glossaryDlg.textLabel"] = ("术语对照列表（每行一条）", "術語對照清單（每行一條）"),
            ["glossaryDlg.textDesc"] = ("示例：Frieren = 芙莉莲 # 主角；也支持 =>、-> 或冒号分隔，# 后可加备注，// 开头为注释。", "範例：Frieren = 芙莉蓮 # 主角；也支援 =>、-> 或冒號分隔，# 後可加備註，// 開頭為註解。"),
            ["glossaryDlg.btn.extract"] = ("AI 从首集提取术语", "AI 從首集提取術語"),
            ["glossaryDlg.btn.clear"] = ("清空术语表", "清空術語表"),
            ["glossaryDlg.btn.clearConfirm"] = ("确认清空本剧全部术语对照表？", "確認清空本劇全部術語對照表？"),
            ["glossaryDlg.saved"] = ("已保存「{0}」术语表（共 {1} 条）。", "已儲存「{0}」術語表（共 {1} 條）。"),
            ["glossaryDlg.cleared"] = ("已清空术语表，点击「保存术语表」生效，或直接取消恢复。", "已清空術語表，點擊「儲存術語表」生效，或直接取消還原。"),

            // Episode Intro/Outro Marker Editor Dialog
            ["markerDlg.title"] = ("片头片尾手动标注", "片頭片尾手動標註"),
            ["markerDlg.desc"] = ("手动微调本集的片头开始/结束与片尾开始时间点，或重新探测 / 清除现有标记。", "手動微調本集的片頭開始/結束與片尾開始時間點，或重新偵測 / 清除現有標記。"),
            ["markerDlg.okCaption"] = ("保存标记", "儲存標記"),
            ["markerDlg.summaryLabel"] = ("当前标记状态", "目前標記狀態"),
            ["markerDlg.summaryDuration"] = ("视频时长 {0} · 来源：{1}", "影片時長 {0} · 來源：{1}"),
            ["markerDlg.sourceNone"] = ("未标记", "未標記"),
            ["markerDlg.sourceManual"] = ("手动标注", "手動標註"),
            ["markerDlg.feedbackLabel"] = ("操作结果", "操作結果"),
            ["markerDlg.introStart"] = ("片头开始时间", "片頭開始時間"),
            ["markerDlg.introStart.desc"] = ("格式 mm:ss、hh:mm:ss 或秒数（如 00:00 或 12.5）；留空表示无片头。", "格式 mm:ss、hh:mm:ss 或秒數（如 00:00 或 12.5）；留空表示無片頭。"),
            ["markerDlg.introEnd"] = ("片头结束时间", "片頭結束時間"),
            ["markerDlg.introEnd.desc"] = ("如 01:30 或 90；与片头开始同时填写或同时留空。", "如 01:30 或 90；與片頭開始同時填寫或同時留空。"),
            ["markerDlg.outroStart"] = ("片尾开始时间", "片尾開始時間"),
            ["markerDlg.outroStart.desc"] = ("如 22:40 或 1360；留空表示无片尾标记。", "如 22:40 或 1360；留空表示無片尾標記。"),
            ["markerDlg.btn.redetect"] = ("重新探测本集", "重新偵測本集"),
            ["markerDlg.btn.clear"] = ("清除本集标记", "清除本集標記"),
            ["markerDlg.btn.clearConfirm"] = ("确认清除本集的片头与片尾时间标记？", "確認清除本集的片頭與片尾時間標記？"),
            ["markerDlg.err.invalidIntroStart"] = ("片头开始时间格式无效，请使用 mm:ss、hh:mm:ss 或非负秒数。", "片頭開始時間格式無效，請使用 mm:ss、hh:mm:ss 或非負秒數。"),
            ["markerDlg.err.invalidIntroEnd"] = ("片头结束时间格式无效，请使用 mm:ss、hh:mm:ss 或非负秒数。", "片頭結束時間格式無效，請使用 mm:ss、hh:mm:ss 或非負秒數。"),
            ["markerDlg.err.invalidOutroStart"] = ("片尾开始时间格式无效，请使用 mm:ss、hh:mm:ss 或非负秒数。", "片尾開始時間格式無效，請使用 mm:ss、hh:mm:ss 或非負秒數。"),
            ["markerDlg.saved"] = ("已更新「{0}」片头片尾标记：{1}", "已更新「{0}」片頭片尾標記：{1}"),

            // User Subtitle Page (Non-Admin User Menu)
            ["userSub.menuTitle"] = ("字幕翻译助手", "字幕翻譯助手"),
            ["userSub.subCaption"] = ("AI 字幕翻译助手", "AI 字幕翻譯助手"),
            ["userSub.desc"] = ("搜索您有权限访问的剧集、单集或电影，在原生客户端中直接提交 AI 字幕翻译。", "搜尋您有權限存取的劇集、單集或電影，在原生用戶端中直接提交 AI 字幕翻譯。"),
            ["userSub.statusLabel"] = ("运行状态", "執行狀態"),
            ["userSub.statusReady"] = ("就绪 · 输入关键词搜索剧集/电影，或从下方列表直接选择。", "就緒 · 輸入關鍵字搜尋劇集/電影，或從下方清單直接選擇。"),
            ["userSub.statusRunning"] = ("后台正在翻译 {0} 项（运行 {1} / 排队 {2} · 进度 {3}%）", "背景正在翻譯 {0} 項（執行 {1} / 排隊 {2} · 進度 {3}%）"),
            ["userSub.statusDisabled"] = ("管理员尚未启用全局字幕翻译功能。", "管理員尚未啟用全域字幕翻譯功能。"),
            ["userSub.feedbackLabel"] = ("操作反馈", "操作回饋"),
            ["userSub.activeCaption"] = ("正在进行的翻译任务", "正在進行的翻譯工作"),
            ["userSub.activeListLabel"] = ("进行中任务", "進行中工作"),
            ["userSub.searchCaption"] = ("查找剧集与电影", "尋找劇集與電影"),
            ["userSub.searchKeyword"] = ("搜索关键词", "搜尋關鍵字"),
            ["userSub.searchKeyword.desc"] = ("支持中文分词、简繁、拼音、粤拼与英文标题；留空显示最近添加的媒体。", "支援中文分詞、簡繁、拼音、粵拼與英文標題；留空顯示最近加入的媒體。"),
            ["userSub.btn.search"] = ("搜索", "搜尋"),
            ["userSub.btn.clear"] = ("清空", "清空"),
            ["userSub.btn.refresh"] = ("刷新", "重新整理"),
            ["userSub.resultsCaptionRecent"] = ("最近可访问的媒体（共 {0} 项）", "最近可存取的媒體（共 {0} 項）"),
            ["userSub.resultsCaptionSearch"] = ("搜索「{0}」结果（共 {1} 项）", "搜尋「{0}」結果（共 {1} 項）"),
            ["userSub.resultsListLabel"] = ("媒体列表", "媒體清單"),
            ["userSub.btn.selectEpisodes"] = ("选择单集", "選擇單集"),
            ["userSub.btn.translateSubtitle"] = ("翻译字幕", "翻譯字幕"),
            ["userSub.emptyRecentTitle"] = ("暂无可浏览媒体", "暫無可瀏覽媒體"),
            ["userSub.emptyRecentDesc"] = ("当前账号暂无可访问的剧集或电影。", "目前帳號暫無可存取的劇集或電影。"),
            ["userSub.emptySearchTitle"] = ("未找到匹配媒体", "未找到符合的媒體"),
            ["userSub.emptySearchDesc"] = ("请尝试更换关键词，或点击「清空」浏览最近添加的媒体。", "請嘗試更換關鍵字，或點擊「清空」瀏覽最近加入的媒體。"),
            ["userSub.itemSubStats"] = ("文本字幕 {0} · 已译 {1}", "文字字幕 {0} · 已譯 {1}"),
            ["userSub.itemSeriesHint"] = ("点击「选择单集」查看各集字幕并翻译", "點擊「選擇單集」檢視各集字幕並翻譯"),
            ["userSub.itemSeriesStats"] = ("文本字幕 {0} · 已译 {1} · 点击「选择单集」", "文字字幕 {0} · 已譯 {1} · 點擊「選擇單集」"),
            ["userSub.itemActiveTag"] = ("翻译中", "翻譯中"),
            ["userSub.batchDetail"] = (" · {0}/{1} 批 · {2}/{3} 条", " · {0}/{1} 批 · {2}/{3} 條"),

            // Plugin Update Dialog
            ["updDlg.title"] = ("版本更新与设置", "版本更新與設定"),
            ["updDlg.desc"] = ("检查并安装 GitHub Releases 插件更新，配置自动监测与加速代理。", "檢查並安裝 GitHub Releases 外掛更新，設定自動監測與加速代理。"),
            ["updDlg.okCaption"] = ("保存设置", "儲存設定"),
            ["updDlg.statusLabel"] = ("更新状态", "更新狀態"),
            ["updDlg.downloadProgress"] = ("下载进度", "下載進度"),
            ["updDlg.feedbackLabel"] = ("操作结果", "操作結果"),
            ["updDlg.repoLink"] = ("GitHub 仓库：dibin666/Lumina.Emby（打开发布页）", "GitHub 倉庫：dibin666/Lumina.Emby（開啟發佈頁）"),
            ["updDlg.releaseNotesHeader"] = ("更新说明（{0}）：", "更新說明（{0}）："),
            ["updDlg.btn.check"] = ("立即检查更新", "立即檢查更新"),
            ["updDlg.btn.install"] = ("下载并安装更新", "下載並安裝更新"),
            ["updDlg.btn.restart"] = ("立即重启 Emby", "立即重啟 Emby"),
            ["updDlg.settingsCaption"] = ("更新设置", "更新設定"),
            ["updDlg.enableAutoCheck"] = ("自动监测 GitHub 更新", "自動監測 GitHub 更新"),
            ["updDlg.enableAutoCheck.desc"] = ("启动后及每 12 小时自动检查 dibin666/Lumina.Emby 新版本。", "啟動後及每 12 小時自動檢查 dibin666/Lumina.Emby 新版本。"),
            ["updDlg.autoInstall"] = ("发现新版本后自动下载安装", "發現新版本後自動下載安裝"),
            ["updDlg.autoInstall.desc"] = ("后台校验并替换插件文件，仍需重启 Emby 生效。", "背景校驗並替換外掛檔案，仍需重啟 Emby 生效。"),
            ["updDlg.proxyUrl"] = ("GitHub 加速代理（可选）", "GitHub 加速代理（可選）"),
            ["updDlg.proxyUrl.desc"] = ("留空直连；如网络受限可填写 https://gh-proxy.com/ 等前缀或含 {url} 模板。", "留空直連；如網路受限可填寫 https://gh-proxy.com/ 等前綴或含 {url} 範本。"),
            ["updDlg.progressDownloading"] = ("正在下载 Lumina v{0} ({1}%)", "正在下載 Lumina v{0} ({1}%)"),
            ["updDlg.progressInstalling"] = ("正在校验并替换插件文件（v{0}）…", "正在校驗並替換外掛檔案（v{0}）…"),
            ["updDlg.statusCurrent"] = ("当前版本 v{0}", "目前版本 v{0}"),
            ["updDlg.statusLatest"] = ("最新版本 v{0}", "最新版本 v{0}"),
            ["updDlg.saved"] = ("更新设置已保存。", "更新設定已儲存。"),
            ["updDlg.err.invalidProxy"] = ("GitHub 加速代理地址无效，请填写有效的 http:// 或 https:// 地址，或留空直连。", "GitHub 加速代理位址無效，請填寫有效的 http:// 或 https:// 位址，或留空直連。")
        };

        public static string T(string key) => T(key, LuminaLocalization.GetCurrentLanguage());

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

            return LuminaLocalization.T(key, lang);
        }

        public static string Format(string key, params object[] args)
        {
            return Format(LuminaLocalization.GetCurrentLanguage(), key, args);
        }

        public static string Format(LuminaLanguage lang, string key, params object[] args)
        {
            var tpl = T(key, lang);
            return args != null && args.Length > 0
                ? string.Format(CultureInfo.InvariantCulture, tpl, args)
                : tpl;
        }

        public static string ToLocaleText(string text, LuminaLanguage lang)
        {
            return LuminaLocalization.ToLocaleText(text, lang);
        }
    }

    /// <summary>
    /// Dynamic resource provider for Emby GenericUI DisplayNameL / DescriptionL attributes on
    /// native modal dialogs and the user-menu subtitle translation page.
    /// </summary>
    public static class NativeUiStrings
    {
        // Series Episodes Dialog
        public static string SeriesSummaryLabel => NativeUiLocalization.T("seriesDlg.summaryLabel");
        public static string SeriesFeedbackLabel => NativeUiLocalization.T("seriesDlg.feedbackLabel");
        public static string SeriesEpisodesListLabel => NativeUiLocalization.T("seriesDlg.episodesListLabel");

        // Episode Translate Dialog
        public static string EpItemSummaryLabel => NativeUiLocalization.T("epDlg.itemSummaryLabel");
        public static string EpActiveJobLabel => NativeUiLocalization.T("epDlg.activeJobLabel");
        public static string EpTranslatedLabel => NativeUiLocalization.T("epDlg.translatedLabel");
        public static string EpSourceLang => NativeUiLocalization.T("epDlg.sourceLang");
        public static string EpSourceLangDesc => NativeUiLocalization.T("epDlg.sourceLang.desc");
        public static string EpSourceTrack => NativeUiLocalization.T("epDlg.sourceTrack");
        public static string EpSourceTrackDesc => NativeUiLocalization.T("epDlg.sourceTrack.desc");
        public static string EpTargetLang => NativeUiLocalization.T("epDlg.targetLang");
        public static string EpOutputMode => NativeUiLocalization.T("epDlg.outputMode");
        public static string EpOutputModeDesc => NativeUiLocalization.T("epDlg.outputMode.desc");
        public static string EpUseExa => NativeUiLocalization.T("epDlg.useExa");
        public static string EpUseExaDesc => NativeUiLocalization.T("epDlg.useExa.desc");
        public static string EpOverwrite => NativeUiLocalization.T("epDlg.overwrite");
        public static string EpOverwriteDesc => NativeUiLocalization.T("epDlg.overwrite.desc");
        public static string EpPreviewSummaryLabel => NativeUiLocalization.T("epDlg.previewSummaryLabel");
        public static string EpPreviewListLabel => NativeUiLocalization.T("epDlg.previewListLabel");

        // Series Glossary Dialog
        public static string GlossarySummaryLabel => NativeUiLocalization.T("glossaryDlg.summaryLabel");
        public static string GlossaryFeedbackLabel => NativeUiLocalization.T("glossaryDlg.feedbackLabel");
        public static string GlossaryTextLabel => NativeUiLocalization.T("glossaryDlg.textLabel");
        public static string GlossaryTextDesc => NativeUiLocalization.T("glossaryDlg.textDesc");

        // Episode Marker Edit Dialog
        public static string MarkerSummaryLabel => NativeUiLocalization.T("markerDlg.summaryLabel");
        public static string MarkerFeedbackLabel => NativeUiLocalization.T("markerDlg.feedbackLabel");
        public static string MarkerIntroStart => NativeUiLocalization.T("markerDlg.introStart");
        public static string MarkerIntroStartDesc => NativeUiLocalization.T("markerDlg.introStart.desc");
        public static string MarkerIntroEnd => NativeUiLocalization.T("markerDlg.introEnd");
        public static string MarkerIntroEndDesc => NativeUiLocalization.T("markerDlg.introEnd.desc");
        public static string MarkerOutroStart => NativeUiLocalization.T("markerDlg.outroStart");
        public static string MarkerOutroStartDesc => NativeUiLocalization.T("markerDlg.outroStart.desc");

        // User Subtitle Page
        public static string UserSubStatusLabel => NativeUiLocalization.T("userSub.statusLabel");
        public static string UserSubFeedbackLabel => NativeUiLocalization.T("userSub.feedbackLabel");
        public static string UserSubActiveListLabel => NativeUiLocalization.T("userSub.activeListLabel");
        public static string UserSubSearchKeyword => NativeUiLocalization.T("userSub.searchKeyword");
        public static string UserSubSearchKeywordDesc => NativeUiLocalization.T("userSub.searchKeyword.desc");
        public static string UserSubResultsListLabel => NativeUiLocalization.T("userSub.resultsListLabel");

        // Plugin Update Dialog
        public static string UpdStatusLabel => NativeUiLocalization.T("updDlg.statusLabel");
        public static string UpdDownloadProgress => NativeUiLocalization.T("updDlg.downloadProgress");
        public static string UpdFeedbackLabel => NativeUiLocalization.T("updDlg.feedbackLabel");
        public static string UpdEnableAutoCheck => NativeUiLocalization.T("updDlg.enableAutoCheck");
        public static string UpdEnableAutoCheckDesc => NativeUiLocalization.T("updDlg.enableAutoCheck.desc");
        public static string UpdAutoInstall => NativeUiLocalization.T("updDlg.autoInstall");
        public static string UpdAutoInstallDesc => NativeUiLocalization.T("updDlg.autoInstall.desc");
        public static string UpdProxyUrl => NativeUiLocalization.T("updDlg.proxyUrl");
        public static string UpdProxyUrlDesc => NativeUiLocalization.T("updDlg.proxyUrl.desc");
    }
}
