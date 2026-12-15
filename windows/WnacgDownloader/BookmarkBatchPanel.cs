using System.Diagnostics;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;
using WnacgDownloader.Core;

namespace WnacgDownloader;

public sealed class BookmarkBatchPanel
{
    private readonly ListView _list = new()
    {
        SelectionMode = ListViewSelectionMode.Multiple,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        BorderThickness = new Thickness(0),
        Padding = new Thickness(0),
    };
    private readonly Grid _listHost = new();

    private readonly StackPanel _queueHost = new() { Spacing = 10 };
    private readonly TextBlock _queueCount = Ui.Secondary("暂无任务", 12);
    private readonly Border _queueEmpty = Ui.EmptyState(
        "\uE896",
        "还没有批量任务",
        "选择作品后点击「下载选中」或「下载全部」，结束后会生成下载报告。"
    );

    private readonly TextBox _pasteBox = Ui.Input("每行一个作品链接");
    private readonly TextBox _searchBox = Ui.Input("搜索书签…");
    private readonly InfoBar _info = Ui.Info();
    private readonly TextBlock _status = Ui.Secondary("尚未导入书签。", 12);
    private readonly TextBlock _listCount = Ui.Secondary("0 个作品", 12);
    private readonly TextBlock _batchStatus = Ui.Secondary(
        "尚未开始批量下载。选择作品后点「下载选中」或「下载全部」，结束后会生成下载报告。",
        12
    );
    private readonly ProgressBar _progress = new()
    {
        Minimum = 0,
        Maximum = 100,
        Height = 6,
        Margin = new Thickness(0, 2, 0, 0),
    };
    private readonly Button _downloadSelected = Ui.AccentButton("下载选中");
    private readonly Button _downloadAll = Ui.SecondaryButton("下载全部");
    private readonly Button _selectAll = Ui.SecondaryButton("全选");
    private readonly Button _cancel = Ui.SecondaryButton("停止");
    private readonly Button _importFile = Ui.AccentButton("导入书签文件");
    private readonly Button _toFavorites = Ui.SecondaryButton("加入收藏");
    private readonly Button _clear = Ui.SecondaryButton("清空");
    private readonly Button _clearQueue = Ui.SecondaryButton("清空记录");
    private readonly Border _listEmpty = Ui.EmptyState(
        "\uE8A4",
        "还没有书签",
        "导入浏览器导出的 HTML，或展开上方粘贴链接。"
    );

    private readonly ReportPanel _reportPanel;
    private readonly StackPanel _failuresHost = new() { Spacing = 6 };
    private Border _failuresCard = null!;

    private List<BookmarkItem> _items = new();
    private Dictionary<string, BookmarkItem> _displayMap = new();
    private List<BatchItemResult> _lastResults = new();
    private string _query = "";
    private CancellationTokenSource? _cts;
    public FrameworkElement Root { get; }

    public BookmarkBatchPanel()
    {
        _reportPanel = new ReportPanel(() => AppServices.Instance.Settings.DownloadDirectory);
        var stack = new StackPanel
        {
            Spacing = 20,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        stack.Children.Add(_info);
        stack.Children.Add(BuildImportCard());
        stack.Children.Add(BuildPasteExpander());
        stack.Children.Add(BuildListCard());
        stack.Children.Add(BuildActionCard());
        stack.Children.Add(_reportPanel.Root);
        _failuresCard = BuildFailuresCard();
        stack.Children.Add(_failuresCard);
        stack.Children.Add(BuildQueueSection());
        Root = stack;

        _list.SelectionChanged += (_, _) => UpdateSelectionStatus();
        _searchBox.TextChanged += (_, _) =>
        {
            _query = _searchBox.Text.Trim();
            RebuildDisplay();
        };
        UpdateButtons();
        UpdateCounts();
    }

    private FrameworkElement BuildImportCard()
    {
        var stack = new StackPanel { Spacing = 12 };
        var heading = new Grid { ColumnSpacing = 12 };
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        var badge = Ui.IconBadge("\uE8B5", 38, 17);
        Grid.SetColumn(badge, 0);
        heading.Children.Add(badge);
        var headingText = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        headingText.Children.Add(Ui.Text("导入书签", 16, bold: true));
        headingText.Children.Add(
            Ui.Secondary("支持 Chrome / Edge / Firefox 导出的 HTML，也会自动去重。", 12)
        );
        Grid.SetColumn(headingText, 1);
        heading.Children.Add(headingText);
        stack.Children.Add(heading);

        var importRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
        };
        _importFile.Click += async (_, _) => await ImportFileAsync();
        _toFavorites.Click += async (_, _) => await ImportToFavoritesAsync();
        _selectAll.Click += (_, _) => ToggleSelectAll();
        _clear.Click += (_, _) => ApplyItems(new List<BookmarkItem>());
        importRow.Children.Add(_importFile);
        importRow.Children.Add(_selectAll);
        importRow.Children.Add(_clear);
        importRow.Children.Add(_toFavorites);
        stack.Children.Add(importRow);

        return Ui.Card(stack, 22, elevated: true);
    }

    private FrameworkElement BuildListCard()
    {
        var stack = new StackPanel { Spacing = 10 };
        var header = new Grid { ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var headerText = new StackPanel { Spacing = 2 };
        headerText.Children.Add(Ui.Text("书签列表", 17, bold: true));
        headerText.Children.Add(_status);
        Grid.SetColumn(headerText, 0);
        header.Children.Add(headerText);
        _listCount.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_listCount, 1);
        header.Children.Add(_listCount);
        stack.Children.Add(header);

        _searchBox.HorizontalAlignment = HorizontalAlignment.Stretch;
        stack.Children.Add(_searchBox);

        _listHost.Height = 168;
        _listHost.Children.Add(_list);
        _listEmpty.HorizontalAlignment = HorizontalAlignment.Stretch;
        _listEmpty.VerticalAlignment = VerticalAlignment.Center;
        _listHost.Children.Add(_listEmpty);
        stack.Children.Add(_listHost);

        return Ui.Card(stack, 18);
    }

    private FrameworkElement BuildActionCard()
    {
        _downloadSelected.Click += async (_, _) => await DownloadSelectedAsync();
        _downloadAll.Click += async (_, _) => await DownloadAllAsync();
        _cancel.Click += (_, _) =>
        {
            try
            {
                _batchStatus.Text = "正在停止批量下载…";
                _cts?.Cancel();
            }
            catch
            {
                // Already finished.
            }
        };

        var actionRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
        };
        actionRow.Children.Add(_downloadSelected);
        actionRow.Children.Add(_downloadAll);
        actionRow.Children.Add(_cancel);

        var actionCard = new StackPanel { Spacing = 10 };
        actionCard.Children.Add(actionRow);
        actionCard.Children.Add(_progress);
        actionCard.Children.Add(_batchStatus);
        return Ui.Card(actionCard, 16);
    }

    private FrameworkElement BuildQueueSection()
    {
        _clearQueue.IsEnabled = false;
        _clearQueue.Click += (_, _) => ClearFinishedQueue();
        var openDir = Ui.SecondaryButton("打开下载目录");
        openDir.Click += async (_, _) =>
        {
            var dir = SettingsStore.Expand(AppServices.Instance.Settings.DownloadDirectory);
            Directory.CreateDirectory(dir);
            await AppServices.Instance.Downloader.OpenFolderAsync(dir);
        };

        _queueCount.VerticalAlignment = VerticalAlignment.Center;
        var trailing = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        trailing.Children.Add(_queueCount);
        trailing.Children.Add(openDir);
        trailing.Children.Add(_clearQueue);

        var queueSection = new StackPanel { Spacing = 12 };
        queueSection.Children.Add(
            Ui.SectionHeader(
                "下载队列",
                "最近任务按顺序显示（最多 30 项）；完整结果和失败原因见上方下载报告。",
                trailing
            )
        );
        queueSection.Children.Add(_queueEmpty);
        queueSection.Children.Add(
            new ScrollViewer
            {
                Content = _queueHost,
                MaxHeight = 300,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            }
        );
        return queueSection;
    }

    private Border BuildFailuresCard()
    {
        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(Ui.Text("未下载明细", 15, bold: true));
        stack.Children.Add(
            Ui.Secondary(
                "下列作品没有成功保存。每条都附有具体原因；完整清单已写入下载报告。",
                12
            )
        );
        stack.Children.Add(
            new ScrollViewer
            {
                Content = _failuresHost,
                MaxHeight = 260,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            }
        );
        var card = Ui.Card(stack, 16);
        card.Visibility = Visibility.Collapsed;
        return card;
    }

    private FrameworkElement BuildPasteExpander()
    {
        _pasteBox.AcceptsReturn = true;
        _pasteBox.TextWrapping = TextWrapping.Wrap;
        _pasteBox.Height = 92;
        _pasteBox.VerticalContentAlignment = VerticalAlignment.Top;
        _pasteBox.HorizontalAlignment = HorizontalAlignment.Stretch;

        var pasteCard = new StackPanel
        {
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        pasteCard.Children.Add(_pasteBox);
        var addPasted = Ui.SecondaryButton("添加到列表");
        addPasted.HorizontalAlignment = HorizontalAlignment.Left;
        addPasted.Click += (_, _) => AddPastedLinks();
        pasteCard.Children.Add(addPasted);

        var card = Ui.Card(pasteCard, 16);
        card.HorizontalAlignment = HorizontalAlignment.Stretch;
        card.Margin = new Thickness(0, 0, 0, 2);

        return new Expander
        {
            Header = "粘贴链接（可选）",
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = card,
        };
    }

    private async Task ImportFileAsync()
    {
        try
        {
            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.Downloads,
            };
            picker.FileTypeFilter.Add(".html");
            picker.FileTypeFilter.Add(".htm");
            picker.FileTypeFilter.Add(".txt");
            if (App.MainWindow != null)
            {
                WinRT.Interop.InitializeWithWindow.Initialize(
                    picker,
                    WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow)
                );
            }

            var file = await picker.PickSingleFileAsync();
            if (file == null)
            {
                return;
            }

            var result = BookmarkParser.ParseFileWithStats(file.Path);
            ApplyItems(result.Items);
            var duplicateCount = Math.Max(0, result.RawLinks - result.Items.Count);
            Ui.ShowInfo(
                _info,
                result.Items.Count > 0
                    ? duplicateCount > 0
                        ? $"从 {file.Name} 找到 {result.RawLinks} 条作品链接，去重后 {result.Items.Count} 个作品（{duplicateCount} 条重复）。"
                        : $"从 {file.Name} 解析到 {result.Items.Count} 个作品。"
                    : "文件里没有找到 wnacg 作品链接。",
                result.Items.Count > 0
                    ? InfoBarSeverity.Success
                    : InfoBarSeverity.Warning
            );
        }
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, "导入失败：" + ex.Message, InfoBarSeverity.Error);
        }
    }

    private void AddPastedLinks()
    {
        var parsed = BookmarkParser.ParseText(_pasteBox.Text ?? "");
        if (parsed.Count == 0)
        {
            Ui.ShowInfo(_info, "没有识别到作品链接。", InfoBarSeverity.Warning);
            return;
        }

        var merged = _items.ToList();
        foreach (var item in parsed)
        {
            if (!merged.Any(x => x.Aid == item.Aid))
            {
                merged.Add(item);
            }
        }

        ApplyItems(merged);
        _pasteBox.Text = "";
        Ui.ShowInfo(_info, $"已添加 {parsed.Count} 个链接。", InfoBarSeverity.Success);
    }

    public void ApplySearch(string query)
    {
        _query = (query ?? "").Trim();
        RebuildDisplay();
    }

    private void ApplyItems(List<BookmarkItem> items)
    {
        _items = items;
        RebuildDisplay();
    }

    private void RebuildDisplay()
    {
        _displayMap = new Dictionary<string, BookmarkItem>();
        var displays = new List<string>();
        var filtered = string.IsNullOrWhiteSpace(_query)
            ? _items
            : _items
                .Where(item =>
                    item.Display.Contains(_query, StringComparison.OrdinalIgnoreCase)
                    || item.Aid.Contains(_query, StringComparison.OrdinalIgnoreCase))
                .ToList();
        var index = 0;
        foreach (var item in filtered)
        {
            index++;
            var display = item.Display;
            if (_displayMap.ContainsKey(display))
            {
                display = $"{display}  (#{index})";
            }

            _displayMap[display] = item;
            displays.Add(display);
        }

        _list.ItemsSource = displays;
        _selectAll.Content = "全选";
        UpdateSelectionStatus();
        UpdateButtons();
        UpdateCounts();
    }

    private void UpdateCounts()
    {
        var count = _displayMap.Count;
        _listCount.Text = count == 0
            ? (_items.Count == 0 ? "0 个作品" : "没有匹配的作品")
            : $"{count} 个作品";
        _listEmpty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        // Let a short bookmark list keep its compact card instead of leaving a
        // large blank area; long lists scroll inside the same card.
        _listHost.Height = count == 0
            ? 168
            : Math.Clamp(count * 44 + 12, 100, 340);

        var queueCount = _queueHost.Children.Count;
        _queueCount.Text = queueCount == 0 ? "暂无任务" : $"{queueCount} 个任务";
        _queueEmpty.Visibility = queueCount == 0 ? Visibility.Visible : Visibility.Collapsed;
        _clearQueue.IsEnabled =
            _cts == null
            && _queueHost.Children.Any(c => c is FrameworkElement { Tag: QueueRow row }
                && row.State is QueueState.Completed or QueueState.Failed or QueueState.Cancelled);
    }

    /// <summary>
    /// Do not rely on ListView.SelectAll(): with a virtualized list it can
    /// leave items unselected. Adding each item to SelectedItems is reliable
    /// and also gives us a visible selected count.
    /// </summary>
    private void ToggleSelectAll()
    {
        if (_items.Count == 0)
        {
            return;
        }

        var allSelected = _list.SelectedItems.Count == _list.Items.Count;
        _list.SelectedItems.Clear();
        if (!allSelected)
        {
            foreach (var item in _list.Items)
            {
                _list.SelectedItems.Add(item);
            }
        }

        UpdateSelectionStatus();
    }

    private void UpdateSelectionStatus()
    {
        if (_items.Count == 0)
        {
            _status.Text = "尚未导入书签。";
            _selectAll.Content = "全选";
            return;
        }

        var selected = _list.SelectedItems.Count;
        _status.Text =
            selected > 0
                ? $"共 {_items.Count} 个作品，已选 {selected} 个。"
                : $"共 {_items.Count} 个作品，勾选后下载，或直接点「下载全部」。";
        _selectAll.Content = selected == _items.Count ? "取消全选" : "全选";
    }

    private void UpdateButtons()
    {
        var idle = _cts == null;
        _downloadAll.IsEnabled = idle && _items.Count > 0;
        _downloadSelected.IsEnabled = idle && _items.Count > 0;
        _selectAll.IsEnabled = idle && _items.Count > 0;
        _importFile.IsEnabled = idle;
        _clear.IsEnabled = idle && _items.Count > 0;
        _toFavorites.IsEnabled = idle && _items.Count > 0;
        _cancel.IsEnabled = !idle;
    }

    private async Task ImportToFavoritesAsync()
    {
        if (_items.Count == 0)
        {
            Ui.ShowInfo(_info, "请先导入书签或粘贴链接。", InfoBarSeverity.Warning);
            return;
        }

        _toFavorites.IsEnabled = false;
        try
        {
            Ui.ShowInfo(
                _info,
                $"正在把 {_items.Count} 条书签整理并加入收藏夹…",
                InfoBarSeverity.Informational
            );
            var added = await FavoritesStore.ImportAsync(_items);
            Ui.ShowInfo(
                _info,
                added > 0
                    ? $"已把 {added} 条书签加入收藏夹。"
                    : "这些书签已经在收藏夹里了。",
                InfoBarSeverity.Success
            );
            if (App.MainWindow is MainWindow main)
            {
                main.NotifyFavoritesChanged();
            }
        }
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, "加入收藏失败：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            UpdateButtons();
        }
    }

    private async Task DownloadSelectedAsync()
    {
        var selected = GetSelectedItems();
        if (selected.Count == 0)
        {
            Ui.ShowInfo(_info, "请先在列表里选择作品。", InfoBarSeverity.Warning);
            return;
        }

        await DownloadItemsAsync(selected);
    }

    private async Task DownloadAllAsync()
    {
        if (_items.Count == 0)
        {
            Ui.ShowInfo(_info, "列表为空。", InfoBarSeverity.Warning);
            return;
        }

        await DownloadItemsAsync(_items.ToList());
    }

    private List<BookmarkItem> GetSelectedItems()
    {
        var selected = new List<BookmarkItem>();
        foreach (var display in _list.SelectedItems)
        {
            if (display is string key && _displayMap.TryGetValue(key, out var item))
            {
                selected.Add(item);
            }
        }

        return selected;
    }

    private async Task DownloadItemsAsync(List<BookmarkItem> items)
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _downloadSelected.IsEnabled = false;
        _downloadAll.IsEnabled = false;
        _selectAll.IsEnabled = false;
        _importFile.IsEnabled = false;
        _clear.IsEnabled = false;
        _cancel.IsEnabled = true;
        _progress.IsIndeterminate = false;
        _progress.Value = 0;
        _queueHost.Children.Clear();
        _failuresCard.Visibility = Visibility.Collapsed;
        _failuresHost.Children.Clear();
        _reportPanel.Hide();
        _info.IsOpen = false;
        _lastResults = new List<BatchItemResult>();
        _batchStatus.Text = $"准备开始，共 {items.Count} 个作品…";
        UpdateCounts();

        var startedAt = DateTime.Now;
        var results = items
            .Select(
                (item, index) =>
                    new BatchItemResult
                    {
                        Index = index + 1,
                        Aid = item.Aid,
                        Title = string.IsNullOrWhiteSpace(item.Title)
                            ? $"aid {item.Aid}"
                            : item.Title,
                        Url = item.Url,
                    }
            )
            .ToList();
        var stopped = false;
        var stopReason = "批量任务未执行";
        PowerKeepAwake.Acquire();
        var existingItems = new List<LibraryItem>();
        try
        {
            existingItems = await Task.Run(() => LibraryStore.Scan(AppServices.Instance.Settings));
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("existing-scan", ex);
        }

        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (token.IsCancellationRequested)
                {
                    stopped = true;
                    stopReason = "批量任务已停止，未开始下载";
                    break;
                }

                var item = items[i];
                var result = results[i];
                var row = new QueueRow(item.Display, item.Url);
                row.CancelRequested += () =>
                {
                    try
                    {
                        _cts?.Cancel();
                    }
                    catch
                    {
                        // Already disposed.
                    }
                };
                row.Root.Tag = row;
                _queueHost.Children.Insert(0, row.Root);
                while (_queueHost.Children.Count > 30)
                {
                    _queueHost.Children.RemoveAt(_queueHost.Children.Count - 1);
                }

                UpdateCounts();
                var existing = ExistingDownloadService.Find(existingItems, item.Aid, item.Title);
                if (existing != null)
                {
                    row.UpdateTitle(existing.Title);
                    row.Skip(existing.FolderPath);
                    result.Outcome = BatchItemOutcome.Skipped;
                    result.Title = existing.Title;
                    result.Aid = string.IsNullOrWhiteSpace(existing.Aid) ? item.Aid : existing.Aid;
                    result.OutputFolder = existing.FolderPath;
                    result.Reason = "本地已存在，已跳过";
                    result.Seconds = 0;
                    result.FinishedAt = DateTime.Now;
                    _status.Text = $"[{i + 1}/{items.Count}] 本地已存在，跳过：{existing.Title}";
                    _progress.Value = (i + 1) * 100.0 / items.Count;
                    UpdateBatchStatus(results, i + 1, items.Count, "已跳过");
                    continue;
                }

                _status.Text = $"[{i + 1}/{items.Count}] 正在解析 {item.Display}";
                UpdateBatchStatus(results, i, items.Count, "解析中");
                var itemWatch = Stopwatch.StartNew();
                AlbumPreview? preview = null;
                try
                {
                    preview = await AppServices.Instance.Client.GetPreviewAsync(item.Url, token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    itemWatch.Stop();
                    row.Cancelled();
                    result.Outcome = BatchItemOutcome.NotStarted;
                    result.Reason = "用户停止批量下载，当前作品尚未开始下载";
                    result.Seconds = Math.Round(itemWatch.Elapsed.TotalSeconds, 1);
                    result.FinishedAt = DateTime.Now;
                    stopped = true;
                    stopReason = "批量任务已停止，未开始下载";
                    break;
                }
                catch (OperationCanceledException ex)
                {
                    itemWatch.Stop();
                    AppDiagnostics.Exception("bookmark-preview-timeout", ex);
                    result.Outcome = BatchItemOutcome.Failed;
                    result.Reason = "解析作品超时：网络请求超时或被中断";
                    result.Seconds = Math.Round(itemWatch.Elapsed.TotalSeconds, 1);
                    result.FinishedAt = DateTime.Now;
                    row.Fail(DownloadReportService.ReasonText(result));
                    _status.Text = $"[{i + 1}/{items.Count}] 解析超时：{item.Display}";
                    _progress.Value = (i + 1) * 100.0 / items.Count;
                    UpdateBatchStatus(results, i + 1, items.Count, "解析超时");
                    continue;
                }
                catch (Exception ex)
                {
                    itemWatch.Stop();
                    AppDiagnostics.Exception("bookmark-preview-failed", ex);
                    result.Outcome = BatchItemOutcome.Failed;
                    result.Reason = "解析作品失败：" + DownloadReportService.DescribeError(ex);
                    result.Seconds = Math.Round(itemWatch.Elapsed.TotalSeconds, 1);
                    result.FinishedAt = DateTime.Now;
                    row.Fail(DownloadReportService.ReasonText(result));
                    _status.Text = $"[{i + 1}/{items.Count}] 解析失败：{item.Display}";
                    _progress.Value = (i + 1) * 100.0 / items.Count;
                    UpdateBatchStatus(results, i + 1, items.Count, "解析失败");
                    continue;
                }

                row.UpdateTitle(preview.Title);
                if (!string.IsNullOrWhiteSpace(preview.Title))
                {
                    result.Title = preview.Title;
                }
                if (!string.IsNullOrWhiteSpace(preview.Aid))
                {
                    result.Aid = preview.Aid;
                }

                var existingAfterPreview = ExistingDownloadService.Find(
                    existingItems,
                    preview.Aid,
                    preview.Title
                );
                if (existingAfterPreview != null)
                {
                    itemWatch.Stop();
                    row.UpdateTitle(existingAfterPreview.Title);
                    row.Skip(existingAfterPreview.FolderPath);
                    result.Outcome = BatchItemOutcome.Skipped;
                    result.Title = existingAfterPreview.Title;
                    result.Aid = string.IsNullOrWhiteSpace(existingAfterPreview.Aid)
                        ? preview.Aid
                        : existingAfterPreview.Aid;
                    result.OutputFolder = existingAfterPreview.FolderPath;
                    result.Reason = "本地已存在，已跳过";
                    result.Seconds = Math.Round(itemWatch.Elapsed.TotalSeconds, 1);
                    result.FinishedAt = DateTime.Now;
                    _status.Text = $"[{i + 1}/{items.Count}] 本地已存在，跳过：{existingAfterPreview.Title}";
                    _progress.Value = (i + 1) * 100.0 / items.Count;
                    UpdateBatchStatus(results, i + 1, items.Count, "已跳过");
                    continue;
                }

                _status.Text = $"[{i + 1}/{items.Count}] 正在下载 {preview.Title}";
                UpdateBatchStatus(results, i + 1, items.Count, "下载中");
                try
                {
                    var progress = new Progress<DownloadProgress>(row.Update);
                    var folder = await AppServices.Instance.Downloader.DownloadAsync(
                        preview,
                        AppServices.Instance.Settings,
                        progress,
                        token
                    );
                    itemWatch.Stop();
                    result.Outcome = BatchItemOutcome.Downloaded;
                    result.OutputFolder = folder;
                    result.Reason = "";
                    result.Seconds = Math.Round(itemWatch.Elapsed.TotalSeconds, 1);
                    result.FinishedAt = DateTime.Now;
                    row.Complete(folder);
                    existingItems.Add(
                        new LibraryItem
                        {
                            Aid = preview.Aid,
                            Title = preview.Title,
                            FolderPath = folder,
                        }
                    );
                    _status.Text = $"[{i + 1}/{items.Count}] 完成：{folder}";
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    itemWatch.Stop();
                    row.Cancelled();
                    result.Outcome = BatchItemOutcome.NotStarted;
                    result.Reason = "用户停止批量下载，当前作品未完成";
                    result.Seconds = Math.Round(itemWatch.Elapsed.TotalSeconds, 1);
                    result.FinishedAt = DateTime.Now;
                    stopped = true;
                    stopReason = "批量任务已停止，未开始下载";
                    break;
                }
                catch (OperationCanceledException ex)
                {
                    itemWatch.Stop();
                    AppDiagnostics.Exception("bookmark-download-timeout", ex);
                    result.Outcome = BatchItemOutcome.Failed;
                    result.Reason = "下载超时：网络请求超时或被中断";
                    result.Seconds = Math.Round(itemWatch.Elapsed.TotalSeconds, 1);
                    result.FinishedAt = DateTime.Now;
                    row.Fail(DownloadReportService.ReasonText(result));
                    _status.Text = $"[{i + 1}/{items.Count}] 下载超时：{item.Display}";
                }
                catch (Exception ex)
                {
                    itemWatch.Stop();
                    AppDiagnostics.Exception("bookmark-download-failed", ex);
                    result.Outcome = BatchItemOutcome.Failed;
                    result.Reason = "下载失败：" + DownloadReportService.DescribeError(ex);
                    result.Seconds = Math.Round(itemWatch.Elapsed.TotalSeconds, 1);
                    result.FinishedAt = DateTime.Now;
                    row.Fail(DownloadReportService.ReasonText(result));
                    _status.Text = $"[{i + 1}/{items.Count}] 下载失败：{item.Display}";
                }

                _progress.Value = (i + 1) * 100.0 / items.Count;
                UpdateBatchStatus(results, i + 1, items.Count, "已处理");
            }
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("bookmark-batch-failed", ex);
            stopped = true;
            stopReason = "批量任务异常中断，未开始下载";
            Ui.ShowInfo(
                _info,
                "批量下载异常中断：" + DownloadReportService.DescribeError(ex),
                InfoBarSeverity.Error
            );
        }
        finally
        {
            foreach (var result in results.Where(r =>
                r.Outcome == BatchItemOutcome.NotStarted && string.IsNullOrEmpty(r.Reason)))
            {
                result.Reason = stopReason;
                result.FinishedAt ??= DateTime.Now;
            }

            var report = DownloadReportService.WriteBatchReport(
                AppServices.Instance.Settings.DownloadDirectory,
                results,
                startedAt,
                stopped
            );
            _lastResults = results;
            _reportPanel.ShowReport(report);
            ShowFailures(results);
            if (!stopped)
            {
                _progress.Value = 100;
            }

            var skippedNote = report.SkippedCount > 0
                ? $"，已跳过 {report.SkippedCount}"
                : "";
            var summary =
                $"批量下载结束：已下载 {report.DownloadedCount}{skippedNote}，下载失败 {report.FailedCount}"
                + (report.NotStartedCount > 0 ? $"，未下载 {report.NotStartedCount}" : "")
                + "。";
            var reportNote = string.IsNullOrEmpty(report.ReportPath)
                ? report.WriteError is { Length: > 0 }
                    ? $" 报告写入失败：{report.WriteError}"
                    : ""
                : $" 报告：{Path.GetFileName(report.ReportPath)}";
            _batchStatus.Text = summary + reportNote;
            _status.Text = summary + reportNote;
            Ui.ShowInfo(
                _info,
                summary + reportNote,
                report.FailedCount + report.NotStartedCount == 0
                    ? InfoBarSeverity.Success
                    : InfoBarSeverity.Warning
            );

            if (App.MainWindow is MainWindow main)
            {
                main.NotifyDownloadCompleted();
            }

            PowerKeepAwake.Release();
            _cts.Dispose();
            _cts = null;
            _cancel.IsEnabled = false;
            UpdateButtons();
            UpdateCounts();
            try
            {
                _reportPanel.Root.StartBringIntoView();
            }
            catch
            {
                // Scroll is best effort.
            }
        }
    }

    private void UpdateBatchStatus(
        IReadOnlyList<BatchItemResult> results,
        int processed,
        int total,
        string stage
    )
    {
        var done = results.Count(r => r.Outcome == BatchItemOutcome.Downloaded);
        var skipped = results.Count(r => r.Outcome == BatchItemOutcome.Skipped);
        var failed = results.Count(r => r.Outcome == BatchItemOutcome.Failed);
        var pending = Math.Max(0, total - processed);
        var text = $"{stage} · 已处理 {processed} / {total} · 已下载 {done}"
            + (skipped > 0 ? $" · 已跳过 {skipped}" : "")
            + $" · 下载失败 {failed}";
        if (pending > 0)
        {
            text += $" · 待处理 {pending}";
        }
        _batchStatus.Text = text;
    }

    private void ShowFailures(IReadOnlyList<BatchItemResult> results)
    {
        _failuresHost.Children.Clear();
        var failed = results
            .Where(r => r.Outcome is BatchItemOutcome.Failed or BatchItemOutcome.NotStarted)
            .OrderBy(r => r.Index)
            .ToList();
        if (failed.Count == 0)
        {
            _failuresCard.Visibility = Visibility.Collapsed;
            return;
        }

        const int displayLimit = 40;
        foreach (var item in failed.Take(displayLimit))
        {
            _failuresHost.Children.Add(BuildFailureRow(item));
        }
        if (failed.Count > displayLimit)
        {
            _failuresHost.Children.Add(
                Ui.Secondary(
                    $"另有 {failed.Count - displayLimit} 项未在此展开，请打开上方下载报告查看完整清单。",
                    12
                )
            );
        }
        _failuresCard.Visibility = Visibility.Visible;
    }

    private FrameworkElement BuildFailureRow(BatchItemResult item)
    {
        var isFailed = item.Outcome == BatchItemOutcome.Failed;
        var titleText = string.IsNullOrWhiteSpace(item.Title)
            ? $"aid {item.Aid}"
            : item.Title;
        var reasonText = DownloadReportService.ReasonText(item);

        var icon = new FontIcon
        {
            Glyph = isFailed ? "\uE7BA" : "\uE711",
            FontSize = 13,
            Foreground = Ui.DangerTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var badge = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(9),
            Background = Ui.DangerSoftBrush,
            VerticalAlignment = VerticalAlignment.Top,
            Child = icon,
        };

        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(Ui.Text(titleText, 13, bold: true));
        var reason = Ui.Secondary(reasonText, 12);
        reason.Foreground = Ui.DangerTextBrush;
        text.Children.Add(reason);

        var grid = new Grid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        grid.Children.Add(badge);
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        return new Border
        {
            Padding = new Thickness(0, 7, 0, 7),
            BorderBrush = Ui.DividerBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = grid,
        };
    }

    private void ClearFinishedQueue()
    {
        if (_cts != null)
        {
            return;
        }
        foreach (
            var child in _queueHost.Children
                .OfType<FrameworkElement>()
                .Where(c => c.Tag is QueueRow row
                    && row.State is QueueState.Completed or QueueState.Failed or QueueState.Cancelled or QueueState.Skipped)
                .ToList()
        )
        {
            _queueHost.Children.Remove(child);
        }
        UpdateCounts();
    }
}
