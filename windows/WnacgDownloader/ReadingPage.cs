using System.Diagnostics;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WnacgDownloader.Core;

namespace WnacgDownloader;

/// <summary>Reading history and a calm place to resume the current work.</summary>
public sealed class ReadingPage : Page, ISearchablePage, IRefreshablePage
{
    private readonly StackPanel _heroHost = new() { Spacing = 12 };
    private readonly StackPanel _historyHost = new() { Spacing = 10 };
    private readonly TextBlock _count = Ui.Secondary("0 部", 12);
    private readonly TextBlock _status = Ui.Secondary("正在读取阅读记录…", 12);
    private readonly Border _empty = Ui.EmptyState(
        "\uE736",
        "还没有阅读记录",
        "打开一部作品开始阅读，进度会自动保存在这里。"
    );

    private List<LibraryItem> _all = new();
    private string _query = "";
    private bool _loading;

    public ReadingPage()
    {
        var content = new StackPanel { Spacing = 22 };
        content.Children.Add(
            Ui.PageHeader(
                "\uE736",
                "阅读",
                "接着上次的进度继续。",
                Ui.Pill("READING", accent: true)
            )
        );
        content.Children.Add(_heroHost);

        var history = new StackPanel { Spacing = 12 };
        var header = new Grid { ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleStack = new StackPanel { Spacing = 2 };
        titleStack.Children.Add(Ui.Text("阅读记录", 19, bold: true));
        titleStack.Children.Add(_status);
        Grid.SetColumn(titleStack, 0);
        header.Children.Add(titleStack);
        _count.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_count, 1);
        header.Children.Add(_count);
        history.Children.Add(header);
        history.Children.Add(_historyHost);
        content.Children.Add(history);
        content.Children.Add(_empty);

        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Ui.PageBackground,
            Padding = new Thickness(Ui.PagePadding, 10, Ui.PagePadding, 32),
            Content = new Grid
            {
                MaxWidth = Ui.PageMaxWidth,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children = { content },
            },
        };

        _ = RefreshAsync();
    }

    public void ApplySearch(string query)
    {
        _query = query ?? "";
        Apply();
    }

    public async Task RefreshAsync()
    {
        if (_loading)
        {
            return;
        }

        _loading = true;
        _status.Text = "正在读取阅读记录…";
        try
        {
            _all = await LibraryStore.ScanAsync(AppServices.Instance.Settings);
            Apply();
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("reading-scan", ex);
            _status.Text = "读取失败：" + ex.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    private void Apply()
    {
        var items = _all
            .Where(x => x.LastReadAt != null && (x.HasImages || x.HasPdf))
            .Where(
                x =>
                    string.IsNullOrWhiteSpace(_query)
                    || x.Title.Contains(_query, StringComparison.OrdinalIgnoreCase)
                    || x.Category.Contains(_query, StringComparison.OrdinalIgnoreCase)
            )
            .OrderByDescending(x => x.LastReadAt)
            .ToList();

        _heroHost.Children.Clear();
        _historyHost.Children.Clear();
        foreach (var item in items)
        {
            _historyHost.Children.Add(BuildHistoryRow(item));
        }

        if (items.Count > 0)
        {
            _heroHost.Children.Add(BuildHero(items[0]));
        }

        _count.Text = $"{items.Count} 部";
        _status.Text = _all.Any(x => x.LastReadAt != null)
            ? "阅读进度保存在本机。"
            : "打开作品后会自动记录。";
        _empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _historyHost.Visibility =
            items.Count <= 1 ? Visibility.Collapsed : Visibility.Visible;
    }

    private FrameworkElement BuildHero(LibraryItem item)
    {
        var grid = new Grid { ColumnSpacing = 22 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var cover = new Border
        {
            Width = 132,
            Height = 176,
            CornerRadius = new CornerRadius(14),
            Background = Ui.AccentSoftBrush,
            Child = BuildCover(item, 132, 176),
        };
        Grid.SetColumn(cover, 0);
        grid.Children.Add(cover);

        var info = new StackPanel { Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(Ui.Eyebrow("CONTINUE READING"));
        var title = Ui.Text(item.Title, 22, bold: true);
        title.MaxLines = 2;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        info.Children.Add(title);
        info.Children.Add(Ui.Secondary(item.MetaText, 12));
        info.Children.Add(
            Ui.Secondary($"上次读到第 {item.LastPage + 1} 页 · {item.LastReadAt:MM-dd HH:mm}", 12)
        );

        var progress = new ProgressBar
        {
            Minimum = 0,
            Maximum = Math.Max(1, item.PageCount),
            Value = Math.Clamp(item.LastPage + 1, 0, Math.Max(1, item.PageCount)),
            Height = 4,
            Margin = new Thickness(0, 4, 0, 2),
        };
        info.Children.Add(progress);
        info.Children.Add(
            Ui.Secondary(
                item.PageCount > 0
                    ? $"{Math.Clamp(item.LastPage + 1, 1, item.PageCount)} / {item.PageCount} 页"
                    : item.FormatText,
                11
            )
        );
        Grid.SetColumn(info, 1);
        grid.Children.Add(info);

        var actions = new StackPanel
        {
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var read = Ui.AccentButton("继续阅读");
        read.Click += (_, _) => OpenItem(item);
        var folder = Ui.SecondaryButton("文件夹");
        folder.Click += (_, _) => OpenFolder(item.FolderPath);
        actions.Children.Add(read);
        actions.Children.Add(folder);
        Grid.SetColumn(actions, 2);
        grid.Children.Add(actions);

        return Ui.Card(grid, 20, elevated: true);
    }

    private FrameworkElement BuildHistoryRow(LibraryItem item)
    {
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var cover = new Border
        {
            Width = 46,
            Height = 62,
            CornerRadius = new CornerRadius(8),
            Background = Ui.AccentSoftBrush,
            Child = BuildCover(item, 46, 62),
        };
        Grid.SetColumn(cover, 0);
        grid.Children.Add(cover);

        var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        var title = Ui.Text(item.Title, 14, bold: true);
        title.MaxLines = 1;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        text.Children.Add(title);
        text.Children.Add(Ui.Secondary(item.MetaText, 11));
        text.Children.Add(
            Ui.Secondary(
                $"读到第 {item.LastPage + 1} 页 · {item.LastReadAt:yyyy-MM-dd HH:mm}",
                11
            )
        );
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var read = Ui.SecondaryButton("继续");
        read.Click += (_, _) => OpenItem(item);
        Grid.SetColumn(read, 2);
        grid.Children.Add(read);
        return Ui.Card(grid, 11);
    }

    private FrameworkElement BuildCover(LibraryItem item, double width, double height)
    {
        var grid = new Grid();
        grid.Children.Add(
            new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(item.Title) ? "漫" : item.Title[..1],
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.AccentTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            }
        );
        var image = new Image { Stretch = Stretch.UniformToFill };
        grid.Children.Add(image);
        _ = LoadCoverAsync(image, item.CoverPath);
        return grid;
    }

    private async Task LoadCoverAsync(Image image, string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            var bytes = await File.ReadAllBytesAsync(path);
            image.Source = await Ui.CreateBitmapAsync(bytes);
        }
        catch
        {
            // Keep the placeholder when a cover is missing.
        }
    }

    private void OpenItem(LibraryItem item)
    {
        if (item.HasImages)
        {
            ((MainWindow)App.MainWindow!).OpenReader(item);
            return;
        }

        if (!string.IsNullOrWhiteSpace(item.PdfPath))
        {
            OpenFile(item.PdfPath);
        }
        else if (!string.IsNullOrWhiteSpace(item.ZipPath))
        {
            OpenFile(item.ZipPath);
        }
    }

    private void OpenFolder(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        try
        {
            Process.Start(
                new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{path}\"",
                    UseShellExecute = true,
                }
            );
        }
        catch
        {
            // Explorer is best-effort.
        }
    }

    private void OpenFile(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            Process.Start(
                new ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = true,
                }
            );
        }
        catch
        {
            // The file association is owned by the user's system.
        }
    }
}
