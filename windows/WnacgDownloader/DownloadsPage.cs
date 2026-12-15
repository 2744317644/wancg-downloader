using System.IO;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using WnacgDownloader.Core;

namespace WnacgDownloader;

public sealed class DownloadsPage : Page
{
    private readonly TextBox _urlBox = Ui.Input(
        "https://www.wnacg.com/photos-index-aid-383877.html"
    );

    private readonly Button _parseButton = Ui.AccentButton("解析作品");
    private readonly InfoBar _info = Ui.Info();
    private readonly StackPanel _previewHost = new() { Spacing = 16 };
    private readonly StackPanel _queueHost = new() { Spacing = 14 };
    private readonly List<QueueRow> _rows = new();
    private readonly TextBlock _queueCount = Ui.Secondary("0 个任务", 12);
    private readonly TextBlock _queueSummary = Ui.Secondary("暂无下载任务。", 12);
    private readonly Button _clearQueue = Ui.SecondaryButton("清空记录");
    private readonly ReportPanel _reportPanel;
    private readonly BookmarkBatchPanel _batch = new();
    private readonly StackPanel _linkHost = new() { Spacing = 20 };
    private readonly Segmented _modeSwitch = new()
    {
        Items =
        {
            new SegmentedItem { Content = "链接下载" },
            new SegmentedItem { Content = "书签批量" },
        },
        SelectedIndex = 0,
        HorizontalAlignment = HorizontalAlignment.Left,
    };
    private ScrollViewer _scroll = null!;
    private StackPanel _queueSection = null!;
    private readonly Border _queueEmpty = Ui.EmptyState(
        "\uE896",
        "下载队列是空的",
        "解析作品后点击「下载到本地」，任务会在这里显示实时进度。"
    );

    private AlbumPreview? _preview;

    public void FocusUrl()
    {
        if (_modeSwitch.SelectedIndex != 0)
        {
            _modeSwitch.SelectedIndex = 0;
        }
        _scroll.ChangeView(null, 0, null, true);
        _urlBox.Focus(FocusState.Programmatic);
        _urlBox.SelectAll();
    }

    public void NotifyDownloadCompleted()
    {
        ((MainWindow)App.MainWindow!)?.RefreshLibrary();
    }

    public DownloadsPage()
    {
        NavigationCacheMode = NavigationCacheMode.Required;
        _reportPanel = new ReportPanel(() => AppServices.Instance.Settings.DownloadDirectory);

        var page = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(Ui.PagePadding, 24, Ui.PagePadding, 48),
        };
        var stack = new StackPanel
        {
            Spacing = 20,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        stack.Children.Add(
            Ui.PageHeader("下载")
        );
        stack.Children.Add(_modeSwitch);
        _linkHost.Children.Add(BuildInputCard());
        _linkHost.Children.Add(_info);
        _linkHost.Children.Add(_previewHost);

        _queueSection = BuildQueueSection();
        _linkHost.Children.Add(_queueSection);
        _linkHost.Children.Add(_reportPanel.Root);
        stack.Children.Add(_linkHost);
        _batch.Root.Visibility = Visibility.Collapsed;
        stack.Children.Add(_batch.Root);

        page.Children.Add(stack);
        _scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Ui.PageBackground,
            Content = page,
        };
        Content = _scroll;
        _modeSwitch.SelectionChanged += (_, _) => ApplyMode();
        ApplyMode();
    }

    private void ApplyMode()
    {
        var batch = _modeSwitch.SelectedIndex == 1;
        _linkHost.Visibility = batch ? Visibility.Collapsed : Visibility.Visible;
        _batch.Root.Visibility = batch ? Visibility.Visible : Visibility.Collapsed;
        _scroll.ChangeView(null, 0, null, true);
    }

    private StackPanel BuildQueueSection()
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

        var section = new StackPanel { Spacing = 12 };
        section.Children.Add(
            Ui.SectionHeader(
                "下载队列",
                "按状态分组，实时显示速度、进度与保存位置；完成后会在下方留下批量报告入口。",
                trailing
            )
        );
        section.Children.Add(_queueSummary);
        section.Children.Add(_queueEmpty);
        section.Children.Add(_queueHost);
        return section;
    }

    private FrameworkElement BuildInputCard()
    {
        var stack = new StackPanel { Spacing = 12 };

        var heading = new Grid { ColumnSpacing = 12 };
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        var badge = Ui.IconBadge("\uE71B", 38, 17);
        Grid.SetColumn(badge, 0);
        heading.Children.Add(badge);

        var headingText = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        headingText.Children.Add(Ui.Text("作品链接", 16, bold: true));
        headingText.Children.Add(
            Ui.Secondary("支持作品页、阅读页，也可以直接粘贴 aid 数字。", 12)
        );
        Grid.SetColumn(headingText, 1);
        heading.Children.Add(headingText);
        stack.Children.Add(heading);

        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var paste = Ui.SecondaryButton("粘贴");
        paste.Click += async (_, _) =>
        {
            try
            {
                var content = Windows.ApplicationModel.DataTransfer.Clipboard.GetContent();
                if (content.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text))
                {
                    var text = await content.GetTextAsync();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        _urlBox.Text = text.Trim();
                    }
                }
            }
            catch
            {
                // Clipboard can fail when another app is locking it.
            }
        };

        _parseButton.Click += async (_, _) => await ParseAsync();
        Grid.SetColumn(_urlBox, 0);
        Grid.SetColumn(paste, 1);
        Grid.SetColumn(_parseButton, 2);
        row.Children.Add(_urlBox);
        row.Children.Add(paste);
        row.Children.Add(_parseButton);
        stack.Children.Add(row);

        var hints = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 2, 0, 0),
        };
        hints.Children.Add(Ui.Pill("作品页"));
        hints.Children.Add(Ui.Pill("阅读页"));
        hints.Children.Add(Ui.Pill("aid 数字"));
        stack.Children.Add(hints);

        return Ui.Card(stack, 22, elevated: true);
    }

    private async Task ParseAsync()
    {
        var input = _urlBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(input))
        {
            Ui.ShowInfo(_info, "请先粘贴作品链接。", InfoBarSeverity.Warning);
            return;
        }

        _parseButton.IsEnabled = false;
        Ui.ShowInfo(_info, "正在解析…", InfoBarSeverity.Informational);
        _previewHost.Children.Clear();

        try
        {
            var preview = await AppServices.Instance.Client.GetPreviewAsync(input);
            _preview = preview;
            _previewHost.Children.Add(BuildPreviewCard(preview));
            Ui.ShowInfo(_info, $"解析成功：{preview.Title}", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            _parseButton.IsEnabled = true;
        }
    }

    private FrameworkElement BuildPreviewCard(AlbumPreview preview)
    {
        var grid = new Grid { ColumnSpacing = 20 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );

        var coverImage = new Image { Stretch = Stretch.UniformToFill };
        var coverBorder = new Border
        {
            Width = 132,
            Height = 176,
            CornerRadius = new CornerRadius(14),
            Background = Ui.AccentSoftBrush,
            Child = coverImage,
        };
        _ = LoadImageAsync(coverImage, preview.CoverUrl, preview.PageUrl);

        var right = new StackPanel { Spacing = 8 };
        right.Children.Add(TextBlockTruncated(preview.Title, 24));
        if (!string.IsNullOrWhiteSpace(preview.MetaLine))
        {
            right.Children.Add(Ui.Secondary(preview.MetaLine, 13));
        }

        if (preview.Tags.Count > 0)
        {
            var tags = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Margin = new Thickness(0, 2, 0, 0),
            };
            foreach (var tag in preview.Tags.Take(6))
            {
                tags.Children.Add(Ui.Pill(tag));
            }

            right.Children.Add(tags);
        }

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 8, 0, 0),
        };
        var previewButton = Ui.SecondaryButton("预览漫画");
        previewButton.Click += (_, _) =>
            ((MainWindow)App.MainWindow!).ShowPreview(preview);
        var downloadButton = Ui.AccentButton("下载到本地");
        downloadButton.Click += (_, _) => StartDownload(preview);
        buttons.Children.Add(previewButton);
        buttons.Children.Add(downloadButton);
        right.Children.Add(buttons);

        Grid.SetColumn(coverBorder, 0);
        Grid.SetColumn(right, 1);
        grid.Children.Add(coverBorder);
        grid.Children.Add(right);
        return Ui.Card(grid, 20, elevated: true);
    }

    private static TextBlock TextBlockTruncated(string text, double size)
    {
        var block = Ui.Text(text, size, bold: true);
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        block.MaxLines = 2;
        return block;
    }

    private async Task LoadImageAsync(Image image, string? url, string referer)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        try
        {
            var bytes = await AppServices.Instance.Client.GetBytesAsync(url, referer);
            image.Source = await Ui.CreateBitmapAsync(bytes);
        }
        catch
        {
            // Keep the placeholder background when the cover fails.
        }
    }

    private async void StartDownload(AlbumPreview preview)
    {
        var existing = await ExistingDownloadService.FindAsync(
            AppServices.Instance.Settings,
            preview.Aid,
            preview.Title
        );
        if (existing != null)
        {
            Ui.ShowInfo(
                _info,
                $"本地已存在，已跳过：{existing.Title}",
                InfoBarSeverity.Informational
            );
            return;
        }

        var row = new QueueRow(preview.Title, preview.PageUrl);
        row.SetDownloading();
        _rows.Insert(0, row);
        row.StateChanged += RebuildQueue;
        _queueEmpty.Visibility = Visibility.Collapsed;
        RebuildQueue();
        Ui.ShowInfo(_info, $"已开始下载：{preview.Title}", InfoBarSeverity.Informational);
        DispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                _queueSection.StartBringIntoView();
            }
            catch
            {
                // Scroll is best effort.
            }
        });
        var cts = new CancellationTokenSource();
        row.CancelRequested += () =>
        {
            try
            {
                cts.Cancel();
            }
            catch
            {
                // Already disposed.
            }
        };

        _ = RunDownloadAsync(preview, row, cts);
    }

    private void RebuildQueue()
    {
        try
        {
            AppDiagnostics.Log("queue", $"rebuild rows={_rows.Count}");
            _queueHost.Children.Clear();
            AddQueueGroup("正在下载", QueueState.Downloading, accent: true);
            AddQueueGroup("等待中", QueueState.Waiting);
            AddQueueGroup("已完成", QueueState.Completed);
            AddQueueGroup("失败", QueueState.Failed);
            AddQueueGroup("已取消", QueueState.Cancelled);
            UpdateQueueCount();
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("queue-rebuild", ex);
        }
    }

    private void AddQueueGroup(string title, QueueState state, bool accent = false)
    {
        var rows = _rows.Where(row => row.State == state).ToList();
        if (rows.Count == 0)
        {
            return;
        }

        var group = new StackPanel { Spacing = 8 };
        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(2, rows.Count > 0 ? 4 : 0, 0, 0),
        };
        header.Children.Add(
            new Border
            {
                Width = 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = accent ? Ui.AccentBrush : Ui.DividerBrush,
                VerticalAlignment = VerticalAlignment.Center,
            }
        );
        header.Children.Add(Ui.Text(title, 12, bold: true));
        header.Children.Add(Ui.Secondary(rows.Count.ToString(), 11));
        group.Children.Add(header);
        foreach (var row in rows)
        {
            group.Children.Add(row.Root);
        }

        _queueHost.Children.Add(group);
    }

    private void UpdateQueueCount()
    {
        var count = _rows.Count;
        _queueCount.Text = count == 0 ? "暂无任务" : $"{count} 个任务";
        _queueEmpty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var active = _rows.Count(r => r.State is QueueState.Waiting or QueueState.Downloading);
        var completed = _rows.Count(r => r.State == QueueState.Completed);
        var failed = _rows.Count(r => r.State == QueueState.Failed);
        var cancelled = _rows.Count(r => r.State == QueueState.Cancelled);
        _queueSummary.Text = count == 0
            ? "解析作品后点击「下载到本地」，任务会显示在这里；批量下载结束后，完整报告会出现在队列下方。"
            : $"进行中 {active} · 已完成 {completed} · 失败 {failed}"
                + (cancelled > 0 ? $" · 已取消 {cancelled}" : "");
        _clearQueue.IsEnabled =
            completed + failed + cancelled > 0;
    }

    private void ClearFinishedQueue()
    {
        foreach (
            var row in _rows
                .Where(r => r.State is QueueState.Completed or QueueState.Failed or QueueState.Cancelled)
                .ToList()
        )
        {
            _rows.Remove(row);
        }
        RebuildQueue();
    }

    private async Task RunDownloadAsync(
        AlbumPreview preview,
        QueueRow row,
        CancellationTokenSource cts
    )
    {
        AppDiagnostics.Log(
            "download",
            $"start aid={preview.Aid} title={preview.Title} url={preview.PageUrl}"
        );
        PowerKeepAwake.Acquire();
        try
        {
            var progress = new Progress<DownloadProgress>(row.Update);
            var folder = await AppServices.Instance.Downloader.DownloadAsync(
                preview,
                AppServices.Instance.Settings,
                progress,
                cts.Token
            );
            AppDiagnostics.Log("download", $"complete aid={preview.Aid} folder={folder}");
            row.Complete(folder);
            Ui.ShowInfo(
                _info,
                $"下载完成：{preview.Title}  →  {folder}",
                InfoBarSeverity.Success
            );
            if (App.MainWindow is MainWindow main)
            {
                main.NotifyDownloadCompleted();
            }
        }
        catch (OperationCanceledException) when (!cts.IsCancellationRequested)
        {
            // HttpClient timeout is reported as OperationCanceledException,
            // but it is NOT the user pressing Cancel. Showing "已取消" here
            // made a timed-out first download look like it had stopped.
            const string message = "网络请求超时或被中断（不是手动停止）";
            AppDiagnostics.Log("download", $"timeout aid={preview.Aid}");
            row.Fail(message);
            Ui.ShowInfo(
                _info,
                "下载超时：站点连接被中断。请检查「设置」里的网络模式（系统代理 / DoH）后重试。",
                InfoBarSeverity.Warning
            );
        }
        catch (OperationCanceledException)
        {
            AppDiagnostics.Log("download", $"cancelled aid={preview.Aid}");
            row.Cancelled();
            Ui.ShowInfo(_info, $"已取消下载：{preview.Title}", InfoBarSeverity.Warning);
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("download-failed", ex);
            row.Fail(ex.Message);
            Ui.ShowInfo(_info, "下载失败：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            PowerKeepAwake.Release();
            cts.Dispose();
            UpdateQueueCount();
        }
    }
}
