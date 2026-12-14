# StrmAssistant

Emby 插件（支持 4.10/4.11），放入 `plugins/` 即用，不改服务端。

## 功能
- **中文搜索增强**：独立 FTS5（Jieba+Bigram），支持简繁、单集名、拼音/模糊音、粤拼、7 种双拼；默认新剧集/单集元数据刷新时索引。
- **片头片尾探测**：接管内置探测，章节+多线程 Chromaprint+静音/黑帧精修，原生主题仪表盘分库、分剧集实时展示进度。

## 安装
`dotnet build -c Release`，将 `StrmAssistant.dll` 放入 `plugins/` 重启。
