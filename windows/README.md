# Yomio Windows 桌面版（WinUI 3）

Windows 端原生客户端，.NET 8 + Windows App SDK 1.8（WinUI 3），围绕 **下载、阅读、作品库** 一体设计，采用白色主界面；设置页使用 Windows Community Toolkit `SettingsCard` 组件。

## 功能

- **作品库**：自动扫描下载目录，文件夹作品与根目录直接保存的 PDF/ZIP 都会收录；按作品显示封面/格式占位、大小和最近阅读进度；支持分类/时间/排序筛选与全局搜索。
- **链接下载**：粘贴作品页 / 阅读页链接，解析标题、页数、分类、标签、封面，可先预览再下载。
- **分组下载队列**：按「正在下载 / 等待中 / 已完成 / 失败 / 已取消」分组，显示实时进度、速度与保存位置，支持取消、打开文件夹和清空已结束记录。
- **阅读**：内置本地图片阅读器，支持点击左右两侧或方向键翻页，自动记录每部作品最后阅读页；下载时也会保存 `cover.jpg` 作为书架封面。
- **收藏**：导入 Chrome / Edge / Firefox 导出的书签 HTML（也支持 `.txt` 链接列表，或粘贴多个链接），勾选后批量下载；本地已存在的作品会自动跳过，不再重复下载；结束后生成 TXT + CSV 下载报告，列出已下载 / 已跳过 / 下载失败 / 未下载及原因，并在界面保留失败明细和报告入口。
- **下载目录**：设置里用文件夹选择器指定；每部作品一个同名文件夹，可选额外打包 ZIP、生成 PDF。
- **网络模式**（设置里切换）：
  - **系统代理**：使用 Windows 系统代理；
  - **自定义代理端口**：勾选后使用 `127.0.0.1:<端口>`（默认 7890）；
  - **DoH 直连**：通过 DoH（默认 DoH.pub，并行备用 AliDNS / Cloudflare）解析真实 IP 并做 TLS 证书校验，用原域名做 TLS SNI 直连；单个 DoH 不可用不会拖满请求超时。

## 运行

### 安装版（推荐）

1. 运行 `Yomio-Setup-1.0.27.exe`；
 2. 按向导安装（按用户安装，不需要管理员权限），会创建开始菜单快捷方式，可选桌面图标；
 3. 从开始菜单启动 `Yomio`；在「设置 → 应用」里可卸载。

批量下载（收藏页）的结果会直接保存到「设置 → 下载目录」：每部作品一个文件夹，按需同时生成同名 `.zip` 和 `.pdf`。本地已存在的作品会自动跳过（按 aid 或标题识别），不再创建重复文件夹。每轮批量结束会生成下载报告（TXT + CSV），列明已下载、已跳过、下载失败、未下载及失败原因；作品库会在下载成功后自动刷新。

### 便携版

1. 解压 `Yomio-win-x64.zip`；
2. 运行 `WnacgDownloader.exe`；
3. 首次启动若出现 SmartScreen，点「更多信息」→「仍要运行」（未签名）。

系统要求：Windows 10 1809+ / Windows 11，x64。

## 构建

需要 **.NET 8 SDK**（Windows）：

```powershell
# 调试构建
dotnet build windows/WnacgDownloader/WnacgDownloader.csproj -c Debug -p:Platform=x64

# 发布自包含 exe（目标机器无需安装 .NET / Windows App Runtime）
dotnet publish windows/WnacgDownloader/WnacgDownloader.csproj `
  -c Release -r win-x64 --self-contained true -p:Platform=x64 `
  -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true `
  -p:PublishTrimmed=false `
  -o windows/dist/WnacgDownloader-win-x64
```

或直接运行 `windows/build.ps1 -Publish`。

### 安装包（Inno Setup 6）

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" windows/installer/wnacg.iss
```

安装包与 exe 图标来自 `windows/WnacgDownloader/Assets/app.ico`（书本 + 猫的 Yomio 图标，多尺寸 256/128/64/48/32/16）。

## 目录结构

```
windows/
  WnacgDownloader/
    App.xaml(.cs)            应用入口
    MainWindow.cs            自定义侧栏 + 标题栏 + 页面切换
    Ui.cs                    白色主题、卡片、按钮、空状态等视觉组件
    LibraryPage.cs           作品库（最近阅读 / 全部作品 / 筛选）
    ReadingPage.cs           阅读记录与继续阅读
    ReaderPage.cs            本地漫画阅读器
    DownloadsPage.cs         链接解析 / 预览入口 / 分组下载队列
    BookmarksPage.cs         收藏导入与批量下载
    PreviewPage.cs           在线漫画预览
    SettingsPage.cs          目录 / 网络 / 并发设置
    QueueRow.cs              下载任务行（状态/进度/取消/打开目录）
    ReportPanel.cs           批量下载报告与失败明细面板
    Core/
      LibraryStore.cs        作品库扫描与阅读进度
      CoverCache.cs          PDF/ZIP 首页封面提取与缓存
      DownloadReport.cs      批量下载报告（TXT/CSV/latest.json）与错误归类
      WnacgClient.cs         HTTP（系统代理/自定义端口/DoH 直连）
      DohResolver.cs         DoH 解析 + TLS 校验
      HtmlParser.cs          正则/编码/文件名工具
      BookmarkParser.cs      书签 HTML / 链接列表解析
      DownloadService.cs     图片下载 + info.txt + 封面 + 可选 ZIP/PDF
      PdfBuilder.cs          极简 PDF 1.4 写入器（JPEG DCTDecode）
      SettingsStore.cs       %LOCALAPPDATA%\WnacgDownloader\settings.json
      Models.cs / AppServices.cs
  SmokeTest/                 核心逻辑控制台冒烟测试（不依赖 UI）
  PdfCheck/                  PDF 渲染验证工具（Windows.Data.Pdf）
  build.ps1
```

## 冒烟测试

```powershell
# 通过本地代理 7890 测试解析 + 197 张图片地址 + 第一张图片
dotnet run --project windows/SmokeTest/SmokeTest.csproj -c Release -- proxy 7890

# DoH 直连模式
dotnet run --project windows/SmokeTest/SmokeTest.csproj -c Release -- doh 0

# 再追加 download 参数会真实下载整部作品并打包 ZIP
dotnet run --project windows/SmokeTest/SmokeTest.csproj -c Release -- proxy 7890 download
```

## 已知限制

- PDF 只嵌入 JPEG 原图（不重编码）；阅读页目前都是 JPEG，非 JPEG 页面会跳过并在状态里说明；
- 部分需要登录的合集/单话内容无法解析（与 Python/iOS 端一致）；
- Windows App SDK 的 `Frame.Navigate` 在本机 Windows 10 上会崩溃，因此 UI 用直接页面切换，未使用 `Frame`；
- 无自动更新，升级请替换整个目录。
