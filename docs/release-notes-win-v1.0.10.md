# 漫画库 Windows v1.0.10

这次更新继续把界面交给可复用的 WinUI 组件，并修掉了搜索框和封面显示的问题。

## 更新内容

- **搜索框改用标准 `AutoSuggestBox`**：去掉手写的输入框外壳，搜索图标、清除按钮和焦点样式都使用系统控件，外观更统一。
- **封面显示修复**：PDF 封面提取支持更大的首页图像，并修正 JPEG 结束标记误判；ZIP 封面支持 WebP / GIF / BMP。已有作品会生成并缓存封面，不再只显示 PDF 图标。
- **最近添加改用 `ItemsRepeater` + `UniformGridLayout`**：最近作品自动换行排列，不再横向截断。
- **筛选更顺手**：时间筛选使用 Windows Community Toolkit 的 `Segmented`，和设置页的 `SettingsCard` 保持同一套组件风格。
- 保留作品库、阅读记录、本地阅读器、分组下载队列、收藏和设置功能。

## 安装

1. 运行 `WnacgDownloader-Setup-1.0.10.exe`。
2. 或解压 `WnacgDownloader-win-x64.zip` 后直接运行 `WnacgDownloader.exe`。

要求 Windows 10 19041 或更高版本，x64。
