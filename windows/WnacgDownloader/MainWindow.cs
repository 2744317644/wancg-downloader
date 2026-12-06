using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WnacgDownloader.Core;

namespace WnacgDownloader;

public sealed class MainWindow : Window
{
    private bool _didInitialResize;
    private readonly NavigationView _nav = new();
    private readonly NavigationViewItem _downloadItem = new()
    {
        Content = "下载",
        Tag = "download",
        Icon = new FontIcon { Glyph = "\uE896" },
    };
    private readonly DownloadPage _downloadPage = new();
    private readonly BookmarksPage _bookmarksPage = new();
    private readonly SettingsPage _settingsPage = new();

    public MainWindow()
    {
        Title = "wnacg 下载器";
        try
        {
            var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (File.Exists(icon))
            {
                AppWindow.SetIcon(icon);
            }
        }
        catch
        {
            // A custom title-bar icon is cosmetic.
        }

        try
        {
            SystemBackdrop = new MicaBackdrop();
        }
        catch
        {
            // Mica is available on Windows 11 only; the page gradients are the
            // fallback and keep the app looking intentional on older systems.
        }

        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WindowSizing.Apply(hwnd);
            AppWindow.Resize(new Windows.Graphics.SizeInt32(1400, 950));
            Activated += (_, _) =>
            {
                if (_didInitialResize)
                {
                    return;
                }

                _didInitialResize = true;
                try
                {
                    var size = AppWindow.Size;
                    if (size.Width < 1100 || size.Height < 700)
                    {
                        AppWindow.Resize(new Windows.Graphics.SizeInt32(1400, 950));
                    }
                }
                catch
                {
                    // Window sizing is best-effort.
                }
            };
        }
        catch
        {
            // Window sizing is best-effort.
        }

        var titleBar = BuildTitleBar();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(titleBar);

        _nav.PaneDisplayMode = NavigationViewPaneDisplayMode.Left;
        _nav.IsSettingsVisible = false;
        _nav.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;
        _nav.IsPaneOpen = true;
        _nav.OpenPaneLength = 224;
        _nav.CompactPaneLength = 56;
        _nav.Background = Ui.NavPaneBackground;
        _nav.PaneFooter = new TextBlock
        {
            Text = "v1.0.7 · Windows",
            FontSize = 11,
            Foreground = Ui.TextSecondaryBrush,
            Margin = new Thickness(16, 8, 16, 16),
        };
        try
        {
            var transparent = new SolidColorBrush(Colors.Transparent);
            _nav.Resources["NavigationViewDefaultPaneBackground"] = Ui.NavPaneBackground;
            _nav.Resources["NavigationViewContentBackground"] = transparent;
            _nav.Resources["NavigationViewContentGridBorderBrush"] = transparent;
            _nav.Resources["NavigationViewContentGridBorderThickness"] = new Thickness(0);
            _nav.Resources["NavigationViewContentGridCornerRadius"] = new CornerRadius(0);
        }
        catch
        {
            // Pane background is cosmetic.
        }

        _nav.MenuItems.Add(new NavigationViewItemHeader { Content = "工作区" });
        _nav.MenuItems.Add(_downloadItem);
        _nav.MenuItems.Add(
            new NavigationViewItem
            {
                Content = "书签",
                Tag = "bookmarks",
                Icon = new FontIcon { Glyph = "\uE8A4" },
            }
        );
        _nav.MenuItems.Add(
            new NavigationViewItem
            {
                Content = "设置",
                Tag = "settings",
                Icon = new FontIcon { Glyph = "\uE713" },
            }
        );

        _nav.SelectionChanged += OnSelectionChanged;
        _nav.Content = _downloadPage;

        var root = new Grid { Background = new SolidColorBrush(Colors.Transparent) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(titleBar, 0);
        Grid.SetRow(_nav, 1);
        root.Children.Add(titleBar);
        root.Children.Add(_nav);
        Content = root;
        _nav.SelectedItem = _downloadItem;
    }

    private static Grid BuildTitleBar()
    {
        var bar = new Grid
        {
            Height = 48,
            Padding = new Thickness(16, 0, 150, 0),
            Background = Ui.ChromeBackground,
        };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 9,
            VerticalAlignment = VerticalAlignment.Center,
        };
        left.Children.Add(
            new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(8),
                Background = Ui.AccentBrush,
                Child = new TextBlock
                {
                    Text = "w",
                    FontSize = 16,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = new SolidColorBrush(Ui.AccentInk),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            }
        );
        var name = new TextBlock
        {
            Text = "wnacg",
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = Ui.TextPrimaryBrush,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var suffix = new TextBlock
        {
            Text = "下载器",
            FontSize = 12,
            Foreground = Ui.TextSecondaryBrush,
            VerticalAlignment = VerticalAlignment.Center,
        };
        left.Children.Add(name);
        left.Children.Add(suffix);
        bar.Children.Add(left);
        return bar;
    }

    private void OnSelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args
    )
    {
        var tag = (args.SelectedItemContainer?.Tag as string) ?? "download";
        switch (tag)
        {
            case "bookmarks":
                _nav.Content = _bookmarksPage;
                break;
            case "settings":
                _nav.Content = _settingsPage;
                break;
            default:
                _nav.Content = _downloadPage;
                break;
        }
    }

    public void ShowPreview(AlbumPreview album)
    {
        _nav.IsPaneVisible = false;
        _nav.IsPaneToggleButtonVisible = false;
        _nav.Content = new PreviewPage(album);
    }

    public void ShowDownloadPage()
    {
        _nav.IsPaneVisible = true;
        _nav.IsPaneToggleButtonVisible = true;
        _nav.SelectedItem = _downloadItem;
        _nav.Content = _downloadPage;
    }
}
