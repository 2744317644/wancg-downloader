using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;
using WnacgDownloader.Core;

namespace WnacgDownloader;

public sealed class BookmarksPage : Page, ISearchablePage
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
        "选择作品后点击「下载选中」或「下载全部」。"
    );

    private readonly TextBox _pasteBox = Ui.Input("每行一个作品链接");
    private readonly InfoBar _info = Ui.Info();
    private readonly TextBlock _status = Ui.Secondary("尚未导入收藏。", 12);
    private readonly TextBlock _listCount = Ui.Secondary("0 个作品", 12);
    private readonly ProgressBar _progress = new()
    {
        Minimum = 0,
        Maximum = 100,
        Height = 4,
        Margin = new Thickness(0, 4, 0, 0),
    };
    private readonly Button _downloadSelected = Ui.AccentButton("下载选中");
    private readonly Button _downloadAll = Ui.SecondaryButton("下载全部");
    private readonly Button _selectAll = Ui.SecondaryButton("全选");
    private readonly Button _cancel = Ui.SecondaryButton("停止");
    private readonly Border _listEmpty = Ui.EmptyState(
        "\uE8A4",
        "还没有收藏",
        "导入浏览器导出的 HTML，或展开下方粘贴链接。"
    );

    private List<BookmarkItem> _items = new();
    private Dictionary<string, BookmarkItem> _displayMap = new();
    private string _query = "";
    private CancellationTokenSource? _cts;

    public BookmarksPage()
    {
        NavigationCacheMode = NavigationCacheMode.Required;

        var page = new Grid
        {
            MaxWidth = Ui.PageMaxWidth,
            HorizontalAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(Ui.PagePadding, 24, Ui.PagePadding, 48),
        };
        var stack = new StackPanel
        {
            Spacing = 20,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        stack.Children.Add(
            Ui.PageHeader(
                "\uE8A4",
                "收藏",
                "把浏览器书签或作品链接收进来，批量下载到书架。",
                Ui.Pill("COLLECTION", accent: true)
            )
        );
        stack.Children.Add(BuildImportCard());
        stack.Children.Add(BuildListCard());

        var actionRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
        };
        _downloadSelected.Click += async (_, _) => await DownloadSelectedAsync();
        _downloadAll.Click += async (_, _) => await DownloadAllAsync();
        _cancel.IsEnabled = false;
        _cancel.Click += (_, _) =>
        {
            try
            {
                _cts?.Cancel();
            }
            catch
            {
                // Already finished.
            }
        };
        actionRow.Children.Add(_downloadSelected);
        actionRow.Children.Add(_downloadAll);
        actionRow.Children.Add(_cancel);

        var actionCard = new StackPanel { Spacing = 10 };
        actionCard.Children.Add(actionRow);
        actionCard.Children.Add(_progress);
        stack.Children.Add(Ui.Card(actionCard, 16));

        var queueSection = new StackPanel { Spacing = 12 };
        queueSection.Children.Add(
            Ui.SectionHeader("下载队列", "批量任务会按顺序下载。", _queueCount)
        );
        queueSection.Children.Add(_queueEmpty);
        queueSection.Children.Add(
            new ScrollViewer
            {
                Content = _queueHost,
                MaxHeight = 260,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            }
        );
        stack.Children.Add(queueSection);
        stack.Children.Add(_info);
        stack.Children.Add(BuildPasteExpander());

        page.Children.Add(stack);
        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Ui.PageBackground,
            Content = page,
        };

        _list.SelectionChanged += (_, _) => UpdateSelectionStatus();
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
        var importFile = Ui.AccentButton("导入书签文件");
        importFile.Click += async (_, _) => await ImportFileAsync();
        _selectAll.Click += (_, _) => ToggleSelectAll();
        var clear = Ui.SecondaryButton("清空");
        clear.Click += (_, _) => ApplyItems(new List<BookmarkItem>());
        importRow.Children.Add(importFile);
        importRow.Children.Add(_selectAll);
        importRow.Children.Add(clear);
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
        headerText.Children.Add(Ui.Text("收藏列表", 17, bold: true));
        headerText.Children.Add(_status);
        Grid.SetColumn(headerText, 0);
        header.Children.Add(headerText);
        _listCount.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_listCount, 1);
        header.Children.Add(_listCount);
        stack.Children.Add(header);

        _listHost.Height = 168;
        _listHost.Children.Add(_list);
        _listEmpty.HorizontalAlignment = HorizontalAlignment.Stretch;
        _listEmpty.VerticalAlignment = VerticalAlignment.Center;
        _listHost.Children.Add(_listEmpty);
        stack.Children.Add(_listHost);

        return Ui.Card(stack, 18);
    }

    private FrameworkElement BuildPasteExpander()
    {
        _pasteBox.AcceptsReturn = true;
        _pasteBox.TextWrapping = TextWrapping.Wrap;
        _pasteBox.Height = 92;
        _pasteBox.VerticalContentAlignment = VerticalAlignment.Top;

        var pasteCard = new StackPanel { Spacing = 10 };
        pasteCard.Children.Add(_pasteBox);
        var addPasted = Ui.SecondaryButton("添加到列表");
        addPasted.HorizontalAlignment = HorizontalAlignment.Left;
        addPasted.Click += (_, _) => AddPastedLinks();
        pasteCard.Children.Add(addPasted);

        return new Expander
        {
            Header = "粘贴链接（可选）",
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = Ui.Card(pasteCard, 16),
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
        _queueCount.Text = _queueHost.Children.Count == 0
            ? "暂无任务"
            : $"{_queueHost.Children.Count} 个任务";
        _queueEmpty.Visibility = _queueHost.Children.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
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
        _downloadAll.IsEnabled = _items.Count > 0 && _cts == null;
        _downloadSelected.IsEnabled = _items.Count > 0 && _cts == null;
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
        _cancel.IsEnabled = true;
        _progress.IsIndeterminate = false;
        _progress.Value = 0;
        _queueHost.Children.Clear();
        UpdateCounts();
        var succeeded = 0;
        var failed = 0;
        PowerKeepAwake.Acquire();

        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var item = items[i];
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
                _queueHost.Children.Insert(0, row.Root);
                while (_queueHost.Children.Count > 30)
                {
                    _queueHost.Children.RemoveAt(_queueHost.Children.Count - 1);
                }

                UpdateCounts();
                _status.Text = $"[{i + 1}/{items.Count}] 正在解析 {item.Display}";
                try
                {
                    var preview = await AppServices.Instance.Client.GetPreviewAsync(
                        item.Url,
                        token
                    );
                    row.UpdateTitle(preview.Title);
                    _status.Text = $"[{i + 1}/{items.Count}] 正在下载 {preview.Title}";
                    var progress = new Progress<DownloadProgress>(row.Update);
                    var folder = await AppServices.Instance.Downloader.DownloadAsync(
                        preview,
                        AppServices.Instance.Settings,
                        progress,
                        token
                    );
                    succeeded++;
                    row.Complete(folder);
                    _status.Text = $"[{i + 1}/{items.Count}] 完成：{folder}";
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    row.Cancelled();
                    throw;
                }
                catch (OperationCanceledException ex)
                {
                    // HttpClient timeout, not a user-requested stop.
                    failed++;
                    AppDiagnostics.Exception("bookmark-download-timeout", ex);
                    row.Fail("网络请求超时或被中断");
                    _status.Text = $"[{i + 1}/{items.Count}] 超时：{item.Display}";
                }
                catch (Exception ex)
                {
                    failed++;
                    AppDiagnostics.Exception("bookmark-download-failed", ex);
                    row.Fail(ex.Message);
                    _status.Text = $"[{i + 1}/{items.Count}] 失败：{ex.Message}";
                }

                _progress.Value = (i + 1) * 100.0 / items.Count;
            }

            Ui.ShowInfo(
                _info,
                $"批量下载结束：成功 {succeeded}，失败 {failed}。",
                failed == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning
            );
        }
        catch (OperationCanceledException)
        {
            Ui.ShowInfo(_info, "已停止批量下载。", InfoBarSeverity.Warning);
        }
        finally
        {
            PowerKeepAwake.Release();
            _cts.Dispose();
            _cts = null;
            _cancel.IsEnabled = false;
            UpdateButtons();
            UpdateSelectionStatus();
            UpdateCounts();
        }
    }
}
