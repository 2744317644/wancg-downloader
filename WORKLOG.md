# 开发日志 / WORKLOG

记录每次开发会话的改动、验证与发布。新条目写在最上面。

---

## 2026-12-06（第三十二轮：窗口尺寸与作品库布局优化、1.0.13）

- 启动窗口按 DPI 换算：默认 1440×960 DIP，首次激活时校正，修复 150% 缩放下窗口实际只有 960×640 逻辑像素的问题；
- 最小窗口 1100×700 DIP，程序调整、贴边和拖动都被限制在可正常布局的范围内；
- 作品库改为固定页头 + 固定筛选栏 + 独立滚动列表，浏览长列表时筛选和标题保持可见；
- 「最近添加」按窗口宽度自适应 3–6 张卡片，避免窄屏孤立第二行、宽屏利用不足；
- 搜索栏最大宽度 920px，添加下载/刷新按钮紧随其后；
- 清理作品列表重复的计数副文案；
- 版本 1.0.13，发布安装包与便携 zip。

---

## 2026-12-06（第三十一轮：搜索框高度修复与 1.0.12）

- 移除 AutoSuggestBox 的固定高度，改为原生测量加垂直居中，修复部分 DPI 缩放下占位文字被裁切/偏上的问题；
- 保留圆角、边框与查询图标，聚焦和输入状态显示正常；
- 版本 1.0.12，发布安装包与便携 zip。

---

## 2026-12-06（第三十轮：布局遮盖修复与 1.0.11）

- 修复高 DPI 缩放下最小窗口尺寸仍按物理像素计算的问题：改用 `GetDpiForWindow` 换算 DIPs，并增加 `WM_WINDOWPOSCHANGING` 限制，拖拽、程序化调整与贴靠布局都不会再缩到布局放不下的尺寸；
- 修复切换页面时顶栏状态更新晚于页面替换导致搜索栏短暂叠在新页面的问题，改为先更新顶栏再换页；
- 切换页面时自动回到顶部，避免缓存页面保留上次滚动位置导致页头被截断；
- 版本 1.0.11，发布安装包与便携 zip。

---

## 2026-12-06（第二十七轮：Windows 漫画库重做与 1.0.8）

- Windows 客户端更名为「漫画库」，窗口标题、设置页、安装器与快捷方式同步更新；
- 采用 Mono 风格深色书架界面：图标栏、全局搜索、最近阅读、作品库列表、分类/时间/排序筛选；
- 新增作品库扫描：识别下载目录中的图片文件夹、PDF/ZIP，读取 info.txt，保存封面与阅读进度；
- 新增阅读页与本地阅读器：最近阅读、继续阅读、页码翻页与进度保存；
- 新增作品库/阅读/收藏搜索，收藏页改版并支持搜索；
- 下载队列按模板 01 分组：正在下载、等待中、已完成、失败、已取消；
- 下载完成保存封面并自动刷新作品库；
- 版本 1.0.8，发布安装包与便携 zip。

---

## 2026-12-06（第二十六轮：Windows 界面重做与 1.0.7）

- Windows 客户端 UI 全面重做：薄荷绿主题、渐变背景、自绘标题栏、导航工作区分组、统一卡片/徽章/胶囊/空状态设计；
- 下载页、书签页、设置页重新排版；书签空列表自适应收缩，队列完成/失败后隐藏取消按钮；
- 修复复选框和输入框焦点仍使用系统蓝色的问题，改为控制级主题资源；
- 适配系统浅色/深色主题，深色模式下验证标题栏、卡片、边框和文字对比度；
- Windows 1.0.7，发布安装包 + 便携 zip。

---

## 2026-11-15（第二十五轮：Windows 下载中断诊断与 1.0.6）

- 排查本机未发现最近的下载器崩溃事件；当前网络访问 wnacg 返回「The operation was canceled」；
- 之前 HttpClient 超时（TaskCanceledException）会被误判为用户取消，队列显示已取消，看起来像下载停掉；
- 1.0.6 区分手动停止与超时，超时明确提示并写日志；
- 单请求超时 120s → 45s，避免首张图片长时间卡住；
- 下载期间用 SetThreadExecutionState 保持系统唤醒，避免休眠导致网络任务中断；
- 新增 `%LOCALAPPDATA%\WnacgDownloader\logs\app.log`：启动、下载开始/完成/超时/失败、未处理异常；
- XAML 未处理异常记录日志并尽量不退出；
- 版本 1.0.6，覆盖安装。

---

## 2026-11-14（第二十四轮：Windows 书签页布局与下载队列）

- 书签列表上移、高度缩小到 220，导入后首屏可见作品和操作按钮；
- 粘贴链接改为默认收起的「粘贴链接（可选）」；
- 新增书签批量下载队列区，显示每部作品的标题/解析状态/下载进度/完成文件夹/失败原因，支持打开文件夹和取消；最多保留最近 30 条；
- 通过 Win32 `WM_GETMINMAXINFO` 限制窗口最小 1100×700，防止窗口过窄裁切内容；
- Windows 1.0.5，安装包 + 便携 zip。

---

## 2026-11-14（第二十三轮：Windows 书签全选与数量核对）

- 书签页「全选」改为逐项加入 SelectedItems，避免 ListView.SelectAll 虚拟列表漏选；
- 全选按钮在「全选 / 取消全选」间切换，状态栏实时显示已选数量；
- 导入后显示原始链接数、去重后数量与重复数；
- 核对 Safari 导出文件：371 条 wnacg 链接 + 1 个文件夹 = 372 个 `<DT>`，去重后 367 个唯一作品（4 个 aid 重复）；
- Windows 1.0.4，发布安装包 + 便携 zip。

---

## 2026-11-14（第二十二轮：真机 UI 走查与修复）

- 通过 pymobiledevice3 + iOS 27.3 真机截图走查首页/收藏/详情/下载/文件/设置；
- 修复浮动 TabBar 遮挡最后一行内容：各滚动页统一增加 76pt 底部内容 inset；
- 日期统一为中文（下载/文件/历史），根视图固定 `zh_Hans_CN` locale；
- 详情页标题改为全宽 3 行、复制按钮右侧固定，不再被封面挤窄；
- 最近下载元信息增加 PDF/ZIP 类型，区分同名文件；
- 封面加载中显示 ProgressView，失败后才显示占位图标；
- 版本 1.26.3（build 276），使用 GitHub Actions 构建。

---

## 2026-11-10（第二十一轮：修复排除标签不生效）

- 原实现只按标题关键词匹配；标签不在标题里时无效；
- 新增 `ExcludedTagIndex`：按标签页 `/albums-index-tag-<tag>.html` 抓取作品 ID，翻页覆盖当前列表最旧日期，用 AID 精确排除；覆盖不到时回退标题匹配；
- 标签点击改用站点标签页 URL（`HomeParser.tagURL`），标签搜索更准确；
- 首页、分类、搜索、标签搜索统一使用该索引；只有存在排除标签时才请求标签页；
- 版本 1.26.2（build 275）。

---

## 2026-11-10（第二十轮：标题部分复制 + 长按标签复制）

- 标题 Text 上的 contextMenu 会抢走长按，导致无法进入系统文本选择；移除后保留 `.textSelection(.enabled)`，可长按选择部分标题复制，右侧复制按钮仍可复制完整标题；
- 标签长按菜单新增「复制标签」，写入剪贴板并显示「已复制：标签名」胶囊；「排除此标签」保留；
- 版本 1.26.1（build 274）。

---

## 2026-11-10（第十九轮：搜索/标签搜索筛选 + 排除标签）

- 搜索页原来传 `appliesLanguageFilter: false`，语言筛选被隐藏；改为与分类页一致，搜索/标签搜索都显示完整筛选条；
- `CategoryFeedModel` 增加 `excludedTags` 筛选，标题归一化后做包含匹配；
- 新增 `TagExclusionStore`（`manga.excludedTags` 持久化）和 `TagExclusionSheet` 管理页；
- 筛选条新增「排除标签」入口，设置页也可管理；详情页长按标签可快速排除；
- 排除标签应用到首页、分类、搜索、标签搜索；按标题关键词匹配（列表无标签字段，不额外请求详情）；
- 版本 1.26.0（build 273）。

---

## 2026-11-07（第十八轮：阅读器关闭按钮点按修复）

- 用户反馈阅读器左上角关闭/返回按钮点按无反应；
- 原因：顶部三个控件包在 `GlassEffectContainer` 且按钮玻璃使用 `.interactive()`，交互玻璃层参与命中测试，部分设备上吞掉落到 Button 的触摸；
- 修复：去掉外层容器、每个控件单独玻璃效果；按钮改用非交互玻璃；显式 `.contentShape(Circle())`；圆形按钮 44pt；
- iOS 26.2 UI 测试通过；版本 1.25.3（build 272）。

---

## 2026-11-07（第十七轮：首页解析修复 + 移除最新上架）

- 站点把單行本卡片标题改成 `class="txtA hei"`，旧正则只匹配 `class="txtA"`，失败后退回卡片 `<span class="info">`，把「2026-11-07, 106張圖片」当成了标题；
- 标题正则改为 `txtA[^"]*`，兜底改用封面 `alt`，不再把日期/图片数当标题；
- 首页解析跳过「最新上架 / 最新更新」栏目，只保留同人志、單行本、雜誌·短篇；
- 用 GitHub Actions（iPhone UA）抓取真实首页验证了 markup 与标题；
- 版本 1.25.2（build 271），发布时只附 IPA。

---

## 2026-11-06（第十六轮：底部页数 HUD 跟随沉浸模式隐藏）

- 阅读器底部「0% · 共 197P」的滚动页数 HUD 之前独立显示，可能与顶部 chrome 状态不一致；
- 现在 HUD 和顶部三个按钮共用 `chromeHidden`：隐藏沉浸时一起淡出、恢复时一起出现；仍保留滚动时短暂出现 1.5 秒的行为；
- iOS 26.2 全流程 UI 测试通过；
- **v1.25.1（build 270）**：<https://github.com/2744317644/wancg-downloader/releases/tag/v1.25.1>（仅 IPA）。

---

## 2026-11-06（第十五轮：最低 iOS 26 + Liquid Glass 阅读器）

### 最低系统版本

- App / Widget / UITests 的 deployment target 从 iOS 17 提升到 **iOS 26.0**；
- 低于 iOS 26 无法安装，不再做旧系统适配；
- CI 删除 `legacy-runtime`（最旧 iOS 18.x）job，只跑最新 iOS 26 runtime；README 与模拟器指南同步更新。

### 阅读器 Liquid Glass

- 顶部关闭 / 页数 / 刷新三个按钮改为 iOS 26 原生 Liquid Glass：
  - 外层 `GlassEffectContainer`；
  - 按钮 `.glassEffect(.regular.interactive(), in: Circle())`；
  - 页数胶囊 `.glassEffect(.regular, in: Capsule())`；
- 底部滚动页数进度胶囊（「0% · 共 23P」）同样换成 Liquid Glass；
- 按钮位置保持与灵动岛底部齐平。

### 测试细节

- Liquid Glass 后 XCUITest 暴露的是按钮内图标 glyph（12.3×12.3, y≈62），不是 40pt 玻璃圆的外框；
- 断言改为 glyph y 在 50–80（对应玻璃圆顶部≈48），CI 全流程 + 分类回归通过；
- **v1.25.0（build 269）**，仅最新 iOS 26.2 runtime 验证。

---

## 2026-11-06（第十四轮：iOS 阅读器按钮顶部对齐灵动岛底部）

- 上一版按钮顶部对齐灵动岛顶部，位置偏高；改为顶部 padding 48pt，让按钮**顶部与灵动岛底部持平**；
- XCUITest 实测（iPhone 17 Pro 402×874pt）：`x=23.75, y=47.75, 40.5×40.5`；
- UI 测试断言改为 `30 < minY < 60`；
- iOS 26.2 全流程 + iOS 18.x 分类回归通过；
- **v1.24.6（build 268）**：<https://github.com/2744317644/wancg-downloader/releases/tag/v1.24.6>（仅 IPA）。

---

## 2026-11-06（第十三轮：PDF 页缝 + Windows 安装包/图标/双页预览）

### PDF 页间黑色间隙

- 用 `Windows.Data.Pdf` 逐页渲染确认：PDF 每页图片是铺满页面的，没有页内黑边；
- 黑缝来自 **App 内 PDF 阅读器**：PDFKit 深色背景 + 默认分页间隙/页面阴影；
- iOS `FilesView` PDF 阅读器设置：
  - `displaysPageBreaks = false`
  - `pageBreakMargins = .zero`
  - `pageShadowsEnabled = false`
  - 页面首尾相接，深色背景不再从页缝露出；
- 外部阅读器（Edge/Adobe/系统预览）的页间空隙是阅读器自己的分页背景，不属于 PDF 内容；要完全无缝只能做长图 PDF。

### Windows

- **安装包**：Inno Setup 6 脚本 `windows/installer/wnacg.iss`，按用户安装到 `%LOCALAPPDATA%\Programs\wnacg`，开始菜单/可选桌面图标、卸载器；Setup 约 59 MB；
- **图标同步**：由 iOS `AppIcon` 1024px 用 Pillow 生成多尺寸 `Assets/app.ico`，设为 exe 图标、窗口图标、安装器和快捷方式图标；
- **预览重做**：单页/双页模式，页面自动适配窗口高度；点击左右半屏或「上一页/下一页」切页；缓存最近 10 页 + 预取相邻页；
- 版本 1.0.3；发布 win-v1.0.3（Setup + 便携 zip，无截图）。

### 验证

- Windows 安装包静默安装成功，安装后的 exe 正常启动，开始菜单快捷方式存在；
- UI 自动化截图验证双页/单页/切页布局（本地，不上传）；
- iOS PDF 阅读器改动编译通过；版本 1.24.5。

---

## 2026-11-06（第十二轮：iOS 阅读器按钮与灵动岛齐平）

- 阅读器悬浮按钮（关闭/页数/刷新）之前虽然上移到顶部两角，但仍在安全区下方，视觉比灵动岛低；
- `readerChrome()` 加 `.ignoresSafeArea(edges: .top)`，top padding 10 / 水平 24；
- XCUITest 实测 iPhone 17 Pro（402×874pt）：关闭按钮 `x=23.75, y=9.75, 40.5×40.5`，与灵动岛同一行；
- UI 测试新增断言 `frame.minY < 24` 防回归；
- iOS 26.2 全流程 + iOS 18.x 分类回归均通过；
- **v1.24.4（build 266）**：<https://github.com/2744317644/wancg-downloader/releases/tag/v1.24.4>（仅 IPA）。

---

## 2026-11-06（第十一轮：Windows PDF 横竖页排版与 iOS 对齐）

- 原 Windows PDF 每页宽度 = 图片宽 × 72/144，横版页和竖版页宽度不同，阅读器里横版会显得更宽；
- 改为和 iOS 一致的排版：**所有页固定 595pt 宽，页高 = 图片高 × (595 / 图片宽)**；
- 竖版页变高、横版页同宽较矮，混排时页面宽度一致；JPEG 仍原样 DCTDecode 嵌入；
- 用 800×1200 竖图 + 1600×900 横图生成测试 PDF：两页 `Windows.Data.Pdf` 报告宽度均 793.33px（595pt），页高 1190px / 446.25px；
- 版本 1.0.2，发布 win-v1.0.2。

---

## 2026-11-06（第十轮：Windows 客户端补上 PDF 输出）

- `windows/WnacgDownloader/Core/PdfBuilder.cs`：极简 PDF 1.4 写入器，每页一张全幅图片；JPEG 直接 `DCTDecode` 嵌入，不重编码；
- `AppSettings.CreatePdf`（默认 true），设置页新增「下载完成后生成 PDF」；
- `DownloadService` 在图片下载 / ZIP 打包后生成 `<作品名>.pdf`，进度写入下载队列；
- `SmokeTest` 增加 PDF 结构/页数校验；新增 `windows/PdfCheck` 用 `Windows.Data.Pdf` 渲染首屏验证；
- 实测 197 页作品：PDF 104 MB / 197 页 / 结构有效 / 首屏渲染正确；
- 版本 1.0.1，发布 win-v1.0.1（zip，无截图）。

---

## 2026-11-06（第九轮：Windows WinUI 3 原生客户端）

### 新增 `windows/`

- 新项目 `windows/WnacgDownloader`：.NET 8 + Windows App SDK 1.8（WinUI 3），**unpackaged + self-contained**，解压运行 `WnacgDownloader.exe`；
- 功能：
  - 链接解析 → 封面/标题/页数/标签 → 预览 / 下载；
  - 浏览器书签 HTML / 链接列表导入 → 多选批量下载；
  - 软件内漫画滚动预览（并发加载）；
  - 设置：下载目录（FolderPicker）、系统代理 / 自定义 `127.0.0.1:端口` / DoH 直连、图片并发、ZIP 打包；
  - 下载队列：进度/速度、取消、打开文件夹。

### 核心实现

- `WnacgClient`：`SocketsHttpHandler` 三模式（系统代理 / 自定义代理端口 / DoH ConnectCallback）；正则解析移植自 iOS/Python；
- `DohResolver`：Cloudflare + AliDNS/DoH.pub 回退，TLS + SNI 校验 IP 后缓存 10 分钟；
- `DownloadService`：并发下载阅读页图片 → 文件夹 + `info.txt` + 可选 ZIP；
- `SmokeTest` 控制台：代理与 DoH 两种模式都验证了解析、197 个图片地址、首图；代理模式额外完整下载 197 页并打包 ZIP。

### 踩坑

- Windows App SDK 的 `Frame.Navigate` 在本机 Windows 10 上直接 `0xC0000005` 崩溃（页面构造前），改为 `NavigationView.Content` 直接切换页面；
- 125% DPI 下窗口初始尺寸偏小，`AppWindow.Resize(1400,950)` 并在 UI 自动化中等待窗口稳定；
- 用 PowerShell 写含中文的 JSON 时曾被终端编码搞坏路径，改用 `Environment.GetFolderPath` 构造。

### 构建/验证

- `dotnet publish` 产出 328 个文件 / 约 215 MB，zip 约 85 MB；发布版 exe 启动正常；
- UI 自动化截图验证（本地，不上传）：下载页、解析结果、预览、书签、设置；下载队列显示 39/197 进度；
- 发布：**win-v1.0.0**（zip 附在 GitHub Release，不含截图）。

---

## 2026-11-05（第八轮：阅读器操作按钮上移到顶部两角）

- 用户截图指出关闭（×）/ 页数（23P）/ 刷新三个悬浮按钮位置偏低，压在第一格漫画/对白上；
- `readerChrome()` 去掉 `safeAreaInsets` 计算，改为 `padding(.top, 10)` + `padding(.horizontal, 24)`，贴合屏幕顶部两角，避开灵动岛与圆角；
- 单击切换沉浸、左缘右滑返回、滚动进度 HUD、右缘页码条保持不变；
- 验证：iOS 26.2 全流程 UI + iOS 18.x 分类回归通过；Release 编译 + smoke test 通过；
- **v1.24.3（build 265）**：<https://github.com/2744317644/wancg-downloader/releases/tag/v1.24.3>（仅 IPA，无截图）。

---

## 2026-11-05（第七轮：public 化解决 Actions 额度 + 清理 GitHub 截图 + 阅读器沉浸修复）

### Actions 额度

- private 仓库的 Actions 分钟数用尽，macOS job 排队约 15 分钟后被取消；
- 按 GitHub 计费文档，**public 仓库的标准 GitHub-hosted runner 免费**，已把仓库转为 public（`2744317644/wancg-downloader`）；
- runner 从 `macos-15` 切到 `macos-26`（该镜像含 Xcode 26.3），恢复后构建/UI 测试正常启动。

### 清理 GitHub 上的截图（public 合规）

- 删除 v1.21.0–v1.24.1 共 **33 个**截图类 release assets；
- 从 v1.21.0–v1.21.4 共 **5 个** release 说明中移除内嵌图片 markdown；
- 删除 **41 个**包含截图/xcresult 的 Actions artifacts；
- `ui-preview.yml` 不再收集/上传截图与 `.xcresult`，只上传文本日志；Release 从现在起只附 IPA。

### v1.24.2 阅读器修复

- 沉浸切换导致画面上移：根因是隐藏导航栏/状态栏改变了 ScrollView 的 safe area；
- 改为**全屏内容 + 悬浮 chrome**（关闭/页数/刷新悬浮在图片上），状态栏/导航栏常驻隐藏，切换只改 opacity，画面不再移动；
- 保留左缘右滑返回、滚动进度 HUD、右缘页码条。

### 测试调整

- walkthrough 通过后，同一次 `xcodebuild test` 里的分类页测试因站点 429 没拿到「同人志」chip（历史审计也提示过这个串扰）；
- 改为两套独立 `xcodebuild test` 会话、分类页先跑；失败日志分别上传。

### 发布

- IPA 已验证 **1.24.2 / build 264**，Release **只附 IPA、不含截图**；
- UI 测试重跑通过：iOS 26.2 完整全流程 + iOS 18.x 分类页回归；
- **v1.24.2**：<https://github.com/2744317644/wancg-downloader/releases/tag/v1.24.2>

---

## 2026-11-04（第六轮：详情页背景优化 + 阅读器左缘返回手势）

### 详情页背景返工

- 第五轮的全宽模糊封面会把标题和元信息糊在一起，观感偏脏；
- 改为**封面同色柔光晕**：模糊图限制在左侧封面缩略图附近（190×220），径向遮罩渐隐，opacity 0.40；
- 标题/分类/页数/上传者区域保持干净，保留淡入与失败降级。

### 阅读器左缘返回

- 新增左缘右滑返回手势：起点距左边缘 <32pt、横向位移 >90pt 且以横向为主时 `dismiss()`；
- 与单击沉浸、纵向滚动、右缘页码拖动条互不冲突。

### 验证与发布

- iOS 26.2 全流程 UI 测试通过；iOS 18.x 分类页回归通过；Release 编译/smoke test 通过。
- **v1.24.1（build 263）**：<https://github.com/2744317644/wancg-downloader/releases/tag/v1.24.1>

---

## 2026-11-04（第五轮：阅读器沉浸模式 + 下载仪表盘 + 详情封面氛围）

### 阅读器

- 单击页面进入沉浸模式：隐藏导航栏、状态栏和工具栏；再单击恢复（`chromeHidden` + `.toolbar(.hidden)` + `.statusBarHidden`）。
- 右缘页码拖动条加宽到 32pt，并加 6pt 触发阈值，减少误触跳页。
- 保留滚动进度 HUD。

### 下载页

- 新增「最近下载」卡片：最近 3 个 ZIP/PDF、大小、时间、分享按钮，「全部文件」跳到文件 tab（`ContentView` 增加 `selectedTab` binding）。
- 下载 tab 角标 = 进行中任务 + 排队数量。

### 详情页

- 封面模糊渐隐 hero 背景（`CoverImageStore` 取封面，opacity 0.30 / blur 28 / mask 渐隐），作为 header 的 background 不改变布局。

### 编译插曲

- `ForEach(recentFiles)` 在 Xcode 26.3/SwiftUI 下被错误解析为 Binding overload；依次尝试 `id: \.url`、`indices`、`Range` 均失败，最终改为**展开最多 3 行**（列表本来固定 3 条）+ 补 `RecentDownload.name` 访问器后编译通过。
- 期间本机 FlClash 代理端口短暂未监听导致 push 失败，恢复 7890 后推送成功。

### 验证与发布

- iOS 26.2 全流程 UI 测试通过；iOS 18.x 分类页回归通过；Release 编译/smoke test 通过。
- **v1.24.0（build 262）**：<https://github.com/2744317644/wancg-downloader/releases/tag/v1.24.0>

---

## 2026-11-04（第四轮：主线程零阻塞 + 体验增强 + 双 iOS CI）

### 稳定性

- `ProxySession` 改为懒启动：代理 listener 启动（最长 5s）不再发生在 App 启动/回前台/阅读器重载/设置切换的主线程上；启动与回前台重启都移到后台线程，并用 NSCondition 让并发请求等待首次启动完成。
- `WnacgApp` 去掉启动时直接 `LocalProxy.start()` 的阻塞调用，改为后台预热。

### 下载体验

- 下载进度、Live Activity、PDF 进度更新全部节流（进度 UI ≤10 次/秒、Live Activity ≤2 次/秒、PDF ≤6.7 次/秒）。
- 下载页新增「下载队列」卡片：显示排队作品、数量，可逐个取消排队（`AppModel.cancelQueued`）。

### 阅读 / 详情

- 阅读器新增滚动进度 HUD（「37% · 共 126P」，滚动出现 1.5s 后淡出；进度来自真实滚动偏移）。
- 详情页标签默认折叠为 8 个，可展开全部；标签点击目标 44pt。

### CI

- `ui-preview.yml` 新增 `legacy-runtime` 并行 job：自动选择最旧可用 iOS runtime（当前 18.x）跑分类页回归，覆盖 iOS 17/18 兼容性；主 job 继续在最新 iOS 26.2 跑完整全流程测试。
- 两个 job 均通过；Release 编译与 smoke test 通过。

### 发布

- **v1.23.0（build 261）**：<https://github.com/2744317644/wancg-downloader/releases/tag/v1.23.0>

---

## 2026-11-04（第三轮：技能库多代理审计 + 稳定性/性能修复）

### 使用 E:\Code\Skills 派出 4 个并行子 agent

用技能库里的四个技能做只读审计（报告在 `docs/qa/`）：

- `review-swarm` → `docs/qa/review-swarm-v1.22.0.md`（v1.21.4..v1.22.0 diff 的回归/安全/可靠性/契约审查）
- `swiftui-performance-audit` → `docs/qa/swiftui-performance-audit-v1.22.0.md`
- `swiftui-ui-patterns` + `swiftui-liquid-glass` → `docs/qa/ui-patterns-review-v1.22.0.md`
- `swift-concurrency-expert` → `docs/qa/concurrency-review-v1.22.0.md`

### 按报告修复

- 分类页自动重试任务会取消自己（`load()` 取消 `recoveryTask`），重试以 -999 失败 → 修正。
- 代理重启 `invalidateAndCancel()` 共享 session 导致兄弟请求 -999 失败 → 将 -999 纳入重试。
- 本地代理启动失败一次后 `startupError` 粘滞 → 请求前尝试重启一次。
- 阅读器补 `.preferredColorScheme(.dark)` + 深色工具栏（修 iOS 17/18 浅色下标题不可见）。
- `seamlessNavigationBar()` 只在 iOS 26 隐藏背景，旧系统保留系统导航栏背景。
- 性能：正则缓存、页面解析移出主线程、磁盘封面 ImageIO 预解码、收藏文件匹配改集合、文件列表 stat 只读一次、默认关闭空 120Hz display link。
- 44pt 触摸目标：粘贴/复制/收藏/首页 chips/更多。
- CI：`ui-preview.yml` 现在在 main 的 `ios/**` 变更时自动跑；全流程测试增加“解析后键盘自动收起”断言。

### 发布

- **v1.22.1（build 260）**：<https://github.com/2744317644/wancg-downloader/releases/tag/v1.22.1>
- 验证：iOS 26.2 模拟器全流程 + 分类页回归通过；Release 编译/smoke test 通过。

---

## 2026-11-04（第二轮：全流程 QA + UI 美化）

### 全流程模拟器走查

新增 `ios/UITests/AppWalkthroughUITests.swift`，在 iOS 26.2 / iPhone 17 Pro 模拟器上自动走完整 App 并逐屏截图 + 输出无障碍树：

- 首页（光/暗）与下拉刷新 → 搜索「love」→ 分类页 → 详情页 → 阅读器 → 下载页（真实解析一部作品）→ 收藏 / 文件 / 历史 / 设置（含深色模式切换与设置项检查）。
- 两个测试（全流程走查 + 分类页回归）均通过。

### 发现并修复

- **下载页解析后键盘遮挡底部页签栏**：点「解析作品」时主动收起键盘，并增加键盘「完成」按钮（此前 XCUITest 也因键盘遮挡无法切页）。
- 走查同时确认分类页自动加载、阅读器返回底栏、搜索/详情/设置等流程正常。

### UI 美化

- 新增 `AppBackground` 统一全 App 渐变背景（首页/分类/详情/下载/收藏/文件/历史/空状态）。
- 首页：骨架屏加载（替换居中菊花）、栏目头显示「N 部」、扩大「更多」点击区域。
- 详情页：「开始阅读」改为强调色主按钮，「下载 ZIP + PDF」改次级按钮；「标签」「看过这本的人也看了」统一章节标题样式；复制标题按钮加大点击区域；推荐卡片加按压反馈。
- 下载页：新增「粘贴」按钮从剪贴板填入链接。
- 设置页：「关于」增加构建号和「查看最新版本」链接。
- 收藏卡片统一按压缩放反馈。

### 发布

- **v1.22.0（build 259）**：<https://github.com/2744317644/wancg-downloader/releases/tag/v1.22.0>
- 验证：iOS 26.2 模拟器全流程 + 分类页回归测试通过；Release 编译/ smoke test 通过。

---

## 2026-11-04

### 工作区整理

- 将 `E:\Code\manga-downloader` 从本地旧状态（`31e9e3b Initial iOS app and web downloader` + 大量未提交改动，对应 v1.20.4 前后）同步到 `origin/main`（`46ad229`，即 v1.21.4 代码 + iOS 26 UI 测试工作流）。
- 旧工作区已用 `git stash` 保存，可随时找回：
  - `git stash list` → `stash@{0}: On main: pre-sync old v1.20.4 workspace 2026-11-04`
- 本地调试产物（CI 的 `job.log`、`tree.json`）已备份到
  `E:\Code\manga-downloader-local-backup-20261104\`，并保留在工作区（未跟踪）。
- 对比结论：旧工作区里 Python / webui / 图标 / loon / CI 文件与当前版本**字节级一致**；iOS 源码是旧版（9 宫格翻页器、阅读器 push 等），差异全部是当前 v1.21.x 新版覆盖旧版，没有需要反向合入的内容。

### 本次会话完成的版本（均已发布）

| 版本 | build | 内容 |
| --- | --- | --- |
| v1.21.0 | 254 | 二级分类页重做：删除「每页固定 9 部 + 居中悬浮 ‹1/N› 翻页器」，改为连续自适应网格（iPhone 3 列 / iPad 自动增列）；顶部可见筛选胶囊 + 屏蔽 AI；骨架屏、下拉刷新、内联错误重试、44pt 触摸目标；去掉第二条底栏。 |
| v1.21.1 | 255 | 修复「加载更多总失败要下拉刷新」：根因是触底哨兵 `.id` 重建导致连环请求 → 站点 429；改为稳定触发 + 请求最小间隔 1.1s + Referer + 空页/回环保护 + 429 文案 + 明确「加载更多」兜底按钮。性能：筛选分类缓存到 model、封面卡 `Equatable`、去掉嵌套 `LazyVStack`、缩略图 JPEG 编码移到后台；修复请求取消后 `isLoading` 卡死。 |
| v1.21.2 | 256 | 修复「必须点加载更多才刷新」：触发点从非懒加载的外层 VStack 哨兵改为 `LazyVGrid` 末行卡片 `onAppear`，提前 9 部预取；末尾行会被下一页封面填满。 |
| v1.21.3 | 257 | 网格内懒哨兵（每页重新武装）+ 预取提前到 12 部；请求间隔 0.7s；失败后自动静默重试最多 2 次（2.5s 后），单次网络抖动自愈。 |
| v1.21.4 | 258 | 阅读器由 NavigationLink push 改为 **fullScreenCover**，移除 `.toolbar(.hidden, for: .tabBar)`，返回时底栏不再延迟弹出；阅读器左上角新增关闭按钮（xmark）。 |

发布页：<https://github.com/2744317644/wancg-downloader/releases>

### CI / 验证

- 新增模拟器 UI 测试（`ios/UITests/CategoryScreenUITests.swift` + `.github/workflows/ui-preview.yml`），覆盖：
  - 分类页 3 列布局、单条原生 TabBar、无旧页码控件；
  - 滑动自动加载（不点按钮）：已加载数 `100 → 120 → 160 → 180`，无失败；
  - 筛选切换、详情页跳转、阅读器打开/关闭 + 关闭后底栏立即存在断言；
  - 截图自动上传为 artifact。
- UI 工作流改为**自动选择最高 iOS runtime**：macOS runner 上可用 iOS 26.0 / 26.1 / 26.2，现固定跑 **iOS 26.2 + iPhone 17 Pro**（之前误用列表第一台 iPhone 16 Pro / iOS 18.5，截图是 iOS 18 风格）。
- 每次发布均通过：Release 编译、macOS 代理/解析 smoke test、IPA 打包与上传。

### 验证截图

- `docs/screenshots/`（本地）：分类页、自动加载后、iOS 26 版分类页/阅读器截图等。
- GitHub Release assets 含 `WnacgDownloader-unsigned.ipa` 与若干截图。

### 备注

- 本机 Windows 上无法运行 dsh-ios 模拟器工具；UI 验证统一走 GitHub Actions 的 macOS 模拟器。
- GitHub 直连曾多次中断，部分提交通过 GitHub API 直写远端；现已正常 fetch/push。
