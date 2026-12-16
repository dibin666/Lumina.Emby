# Lumina

Emby 4.10/4.11 增强插件，无需修改服务端文件。

## 功能
- **搜索**：简繁中文、拼音、粤拼、双拼及单集名。
- **片头片尾**：多线程自动探测并写入跳过标记，支持单集手动微调与重测。
- **字幕翻译**：多模型接口，双语 ASS 样式模板、译前预览、剧集术语表与 API 用量统计，自动/手动任务与用户授权，可选 Exa 增强。
- **管理**：实时仪表盘、处理日志、简繁界面、自动检测与一键更新。

## 安装
从 [Releases](https://github.com/dibin666/Lumina.Emby/releases/latest) 下载 `Lumina.Emby.dll`，放入 Emby `plugins/` 后重启。

源码编译：`dotnet build -c Release`（需 .NET 8 SDK）。
