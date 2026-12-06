using System.Diagnostics;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WnacgDownloader.Core;

namespace WnacgDownloader;

/// <summary>Local reader for downloaded image folders. Progress is persisted to library.json.</summary>
public sealed class ReaderPage : Page
{
    private readonly LibraryItem _item;
    private readonly Action _onBack;
    private readonly List<string> _images;
    private readonly Image _image = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _title = Ui.Text("", 17, bold: true);
    private readonly TextBlock _status = Ui.Secondary("", 12);
    private readonly TextBlock _pageLabel = Ui.Text("", 13, bold: true);
    private readonly ProgressRing _ring = new()
    {
        IsActive = false,
        Width = 38,
        Height = 38,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly Border _loadingOverlay;
    private readonly InfoBar _info = Ui.Info();
    private readonly Button _prev = Ui.SecondaryButton("上一页");
    private readonly Button _next = Ui.SecondaryButton("下一页");
    private readonly Border _empty;
    private CancellationTokenSource? _loadCts;
    private int _index;

    public ReaderPage(LibraryItem item, Action onBack)
    {
        _item = item;
        _onBack = onBack;
        _images = LibraryStore.GetLocalImages(item);
        _index = Math.Clamp(item.LastPage, 0, Math.Max(0, _images.Count - 1));

        var header = new Grid { ColumnSpacing = 14 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var back = new Button
        {
            Content = "← 返回",
            Background = Ui.CardBackground,
            BorderBrush = Ui.CardBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(13, 7, 13, 7),
        };
        back.Click += (_, _) => Close();
        Grid.SetColumn(back, 0);
        header.Children.Add(back);

        var titleStack = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        _title.Text = item.Title;
        _title.MaxLines = 1;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        _status.Text = item.MetaText;
        titleStack.Children.Add(_title);
        titleStack.Children.Add(_status);
        Grid.SetColumn(titleStack, 1);
        header.Children.Add(titleStack);

        var headerActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var folder = Ui.SecondaryButton("文件夹");
        folder.Click += (_, _) => OpenFolder();
        headerActions.Children.Add(folder);
        if (!string.IsNullOrWhiteSpace(item.PdfPath))
        {
            var pdf = Ui.SecondaryButton("打开 PDF");
            pdf.Click += (_, _) => OpenFile(item.PdfPath);
            headerActions.Children.Add(pdf);
        }

        Grid.SetColumn(headerActions, 2);
        header.Children.Add(headerActions);

        var pageArea = new Grid();
        pageArea.Children.Add(_image);

        var tapGrid = new Grid();
        tapGrid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        tapGrid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        var prevZone = new Button
        {
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(1, 0, 0, 0)),
            BorderThickness = new Thickness(0),
            IsTabStop = false,
        };
        prevZone.Click += (_, _) => Navigate(-1);
        var nextZone = new Button
        {
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(1, 0, 0, 0)),
            BorderThickness = new Thickness(0),
            IsTabStop = false,
        };
        nextZone.Click += (_, _) => Navigate(1);
        Grid.SetColumn(prevZone, 0);
        Grid.SetColumn(nextZone, 1);
        tapGrid.Children.Add(prevZone);
        tapGrid.Children.Add(nextZone);
        pageArea.Children.Add(tapGrid);

        _loadingOverlay = new Border
        {
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(150, 0, 0, 0)),
            Child = _ring,
            Visibility = Visibility.Collapsed,
        };
        pageArea.Children.Add(_loadingOverlay);

        _empty = new Border
        {
            Background = Ui.CardBackground,
            BorderBrush = Ui.CardBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Visibility = _images.Count == 0 ? Visibility.Visible : Visibility.Collapsed,
            Child = new StackPanel
            {
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new FontIcon
                    {
                        Glyph = "\uE7C5",
                        FontSize = 28,
                        Foreground = Ui.TextSecondaryBrush,
                        HorizontalAlignment = HorizontalAlignment.Center,
                    },
                    Ui.Text("没有可读图片", 16, bold: true),
                    Ui.Secondary(
                        item.HasPdf ? "这组文件只有 PDF，可使用顶部「打开 PDF」。" : "下载文件夹里没有图片。",
                        12
                    ),
                },
            },
        };
        pageArea.Children.Add(_empty);

        var pageBorder = new Border
        {
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 4, 7, 13)),
            BorderBrush = Ui.CardBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(5),
            Child = pageArea,
        };

        var footer = new Grid { ColumnSpacing = 12 };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var nav = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _prev.Click += (_, _) => Navigate(-1);
        _next.Click += (_, _) => Navigate(1);
        nav.Children.Add(_prev);
        nav.Children.Add(_pageLabel);
        nav.Children.Add(_next);
        Grid.SetColumn(nav, 0);
        footer.Children.Add(nav);

        var hint = Ui.Secondary("点击页面左右两侧或使用 ← → 翻页", 12);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        hint.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(hint, 1);
        footer.Children.Add(hint);

        var root = new Grid { Background = Ui.PageBackground };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var headerBorder = new Border { Padding = new Thickness(24, 18, 24, 10), Child = header };
        var pageHost = new Border { Padding = new Thickness(24, 4, 24, 8), Child = pageBorder };
        var footerBorder = new Border { Padding = new Thickness(24, 6, 24, 8), Child = footer };
        var infoBorder = new Border { Padding = new Thickness(24, 0, 24, 12), Child = _info };
        Grid.SetRow(headerBorder, 0);
        Grid.SetRow(pageHost, 1);
        Grid.SetRow(footerBorder, 2);
        Grid.SetRow(infoBorder, 3);
        root.Children.Add(headerBorder);
        root.Children.Add(pageHost);
        root.Children.Add(footerBorder);
        root.Children.Add(infoBorder);
        Content = root;

        KeyDown += OnKeyDown;
        Loaded += (_, _) =>
        {
            Focus(FocusState.Programmatic);
            UpdateChrome();
            if (_images.Count > 0)
            {
                _ = LoadAsync();
            }
        };
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Left)
        {
            Navigate(-1);
            e.Handled = true;
        }
        else if (e.Key == Windows.System.VirtualKey.Right)
        {
            Navigate(1);
            e.Handled = true;
        }
        else if (e.Key == Windows.System.VirtualKey.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void Navigate(int delta)
    {
        if (_images.Count == 0)
        {
            return;
        }

        var next = Math.Clamp(_index + delta, 0, _images.Count - 1);
        if (next == _index)
        {
            return;
        }

        _index = next;
        LibraryStore.RecordRead(_item.StateKey, _index);
        _item.LastPage = _index;
        _item.LastReadAt = DateTime.UtcNow;
        UpdateChrome();
        _ = LoadAsync();
    }

    private void UpdateChrome()
    {
        _prev.IsEnabled = _images.Count > 0 && _index > 0;
        _next.IsEnabled = _images.Count > 0 && _index < _images.Count - 1;
        _pageLabel.Text = _images.Count == 0
            ? "0 / 0"
            : $"{_index + 1} / {_images.Count}";
        if (_images.Count > 0)
        {
            _status.Text = $"{_item.FormatText} · 第 {_index + 1} 页";
        }
    }

    private async Task LoadAsync()
    {
        if (_images.Count == 0)
        {
            return;
        }

        _loadCts?.Cancel();
        var cts = new CancellationTokenSource();
        _loadCts = cts;
        _ring.IsActive = true;
        _loadingOverlay.Visibility = Visibility.Visible;
        try
        {
            var bytes = await File.ReadAllBytesAsync(_images[_index], cts.Token);
            var bitmap = await Ui.CreateBitmapAsync(bytes);
            if (!cts.IsCancellationRequested)
            {
                _image.Source = bitmap;
                LibraryStore.RecordRead(_item.StateKey, _index);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer page won.
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("reader-load", ex);
            Ui.ShowInfo(_info, "这一页读取失败：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            if (!cts.IsCancellationRequested)
            {
                _ring.IsActive = false;
                _loadingOverlay.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void Close()
    {
        if (_images.Count > 0)
        {
            LibraryStore.RecordRead(_item.StateKey, _index);
        }

        _onBack();
    }

    private void OpenFolder()
    {
        try
        {
            if (Directory.Exists(_item.FolderPath))
            {
                Process.Start(
                    new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = $"\"{_item.FolderPath}\"",
                        UseShellExecute = true,
                    }
                );
            }
        }
        catch
        {
            // Explorer is best-effort.
        }
    }

    private void OpenFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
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
