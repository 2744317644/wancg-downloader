using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WnacgDownloader.Core;

namespace WnacgDownloader;

public sealed class MainWindow : Window
{
    private readonly Grid _pageHost = new();
    private readonly AutoSuggestBox _searchBox = new();
    private readonly Button _addButton = Ui.AccentButton("＋ 添加下载");
    private readonly Grid _topBar = new();
    private readonly StackPanel _railItems = new() { Spacing = 6 };
    private readonly List<RailEntry> _rail = new();
    private readonly Dictionary<string, Page> _pages = new();
    private FrameworkElement? _transientPage;
    private ReaderWindow? _readerWindow;

    private LibraryPage? _libraryPage;
    private DownloadsPage? _downloadsPage;
    private ReadingPage? _readingPage;
    private FavoritesPage? _favoritesPage;
    private OnlinePage? _onlinePage;
    private SettingsPage? _settingsPage;

    private string _currentTag = "library";
    private string? _returnTag;
    private bool _didInitialResize;

    private sealed record RailEntry(string Tag, Button Button, FontIcon Icon, TextBlock Label);

    public MainWindow()
    {
        Title = "Yomio";
        AppDiagnostics.Log("app", "MainWindow constructing");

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
            // A window icon is cosmetic.
        }

        try
        {
            SystemBackdrop = new MicaBackdrop();
        }
        catch
        {
            // Mica is Windows 11 only; the dark gradient is the fallback.
        }

        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WindowSizing.Apply(hwnd);
            ResizeInitial(hwnd);
            Activated += (_, _) =>
            {
                if (_didInitialResize)
                {
                    return;
                }

                _didInitialResize = true;
                ResizeInitial(hwnd);
            };
        }
        catch
        {
            // Window sizing is best-effort.
        }

        var titleBar = BuildTitleBar();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(titleBar);

        var root = new Grid { Background = Ui.PageBackground };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
        body.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );

        var rail = BuildRail();
        Grid.SetColumn(rail, 0);

        var main = new Grid();
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var topBar = BuildTopBar();
        Grid.SetRow(topBar, 0);
        Grid.SetRow(_pageHost, 1);
        _pageHost.HorizontalAlignment = HorizontalAlignment.Stretch;
        _pageHost.VerticalAlignment = VerticalAlignment.Stretch;
        main.Children.Add(topBar);
        main.Children.Add(_pageHost);
        Grid.SetColumn(main, 1);

        body.Children.Add(rail);
        body.Children.Add(main);

        Grid.SetRow(titleBar, 0);
        Grid.SetRow(body, 1);
        root.Children.Add(titleBar);
        root.Children.Add(body);
        Content = root;

        _searchBox.TextChanged += (_, _) =>
        {
            if (CurrentPage is ISearchablePage searchable)
            {
                searchable.ApplySearch(_searchBox.Text.Trim());
            }
        };
        _addButton.Click += (_, _) =>
        {
            NavigateTo("downloads");
            _downloadsPage?.FocusUrl();
        };

        NavigateTo("library");
        Closed += (_, _) => _readerWindow?.Close();
    }

    private Page? CurrentPage =>
        _pageHost.Children.OfType<Page>()
            .FirstOrDefault(p => p.Visibility == Visibility.Visible);

    /// <summary>
    /// The default 1440x960 is expressed in DIPs; AppWindow.Resize expects
    /// physical pixels. Without scaling, a 150% display would open the window
    /// at 960x640 logical pixels — below the minimum the shell can lay out.
    /// </summary>
    private void ResizeInitial(IntPtr hwnd)
    {
        try
        {
            var scale = WindowSizing.DpiScale(hwnd);
            var work = Microsoft.UI.Windowing.DisplayArea
                .GetFromWindowId(AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary)
                .WorkArea;
            var minWidth = WindowSizing.MinWidthPixels(hwnd);
            var minHeight = WindowSizing.MinHeightPixels(hwnd);
            var width = Math.Max(
                minWidth,
                Math.Min((int)Math.Round(1440 * scale), work.Width - 48)
            );
            var height = Math.Max(
                minHeight,
                Math.Min((int)Math.Round(960 * scale), work.Height - 48)
            );
            // Centre the initial window inside the work area. Resizing alone
            // can leave the window partly under the taskbar or off-screen at
            // 150% scaling, which also makes the bottom of the rail unreachable.
            var x = work.X + Math.Max(0, (work.Width - width) / 2);
            var y = work.Y + Math.Max(0, (work.Height - height) / 2);
            var current = AppWindow.Position;
            if (
                AppWindow.Size.Width != width
                || AppWindow.Size.Height != height
                || current.X != x
                || current.Y != y
            )
            {
                AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
            }
        }
        catch
        {
            // Window sizing is best-effort.
        }
    }

    private Border BuildRail()
    {
        var railRoot = new Grid { Padding = new Thickness(10, 14, 10, 14) };
        railRoot.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        railRoot.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        railRoot.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _railItems.Margin = new Thickness(0, 2, 0, 0);
        AddRailItem("library", "作品库", "\uE8F1");
        AddRailItem("online", "在线", "\uE774");
        AddRailItem("downloads", "下载", "\uE896");
        AddRailItem("reading", "阅读", "\uE736");
        AddRailItem("favorites", "收藏", "\uE734");
        Grid.SetRow(_railItems, 0);
        railRoot.Children.Add(_railItems);

        var settings = BuildRailButton("settings", "设置", "\uE713");
        Grid.SetRow(settings, 2);
        railRoot.Children.Add(settings);

        return new Border
        {
            Background = Ui.NavPaneBackground,
            BorderBrush = Ui.DividerBrush,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = railRoot,
        };
    }

    private void AddRailItem(string tag, string label, string glyph)
    {
        _railItems.Children.Add(BuildRailButton(tag, label, glyph));
    }

    private Button BuildRailButton(string tag, string label, string glyph)
    {
        var icon = new FontIcon
        {
            Glyph = glyph,
            FontSize = 19,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var text = new TextBlock
        {
            Text = label,
            FontSize = 10,
            FontFamily = new FontFamily("Segoe UI Variable Text"),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var content = new StackPanel
        {
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        content.Children.Add(icon);
        content.Children.Add(text);

        var button = new Button
        {
            Content = content,
            Tag = tag,
            Height = 64,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(2),
            UseSystemFocusVisuals = false,
        };
        button.Resources["ButtonBackgroundPointerOver"] = Ui.AccentSoftBrush;
        button.Resources["ButtonBackgroundPressed"] = Ui.AccentSoftBrush;
        button.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Colors.Transparent);
        button.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Colors.Transparent);
        AutomationProperties.SetName(button, label);
        AutomationProperties.SetName(icon, "");
        button.Click += (_, _) => NavigateTo(tag);
        _rail.Add(new RailEntry(tag, button, icon, text));
        return button;
    }

    private Grid BuildTopBar()
    {
        _topBar.Height = 64;
        _topBar.Padding = new Thickness(28, 14, 28, 10);
        _topBar.ColumnSpacing = 12;
        _topBar.ColumnDefinitions.Add(
            new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star),
                // A 1300px-wide search field on a maximized window reads as an
                // empty sheet; cap the field and keep the action buttons near it.
                MaxWidth = 920,
            }
        );
        _topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _topBar.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );

        _searchBox.PlaceholderText = "搜索作品、文件夹…";
        _searchBox.QueryIcon = new SymbolIcon(Symbol.Find);
        // Let AutoSuggestBox measure its native content height. Forcing a
        // fixed Height clips the placeholder/baseline on some DPI scales.
        _searchBox.MinHeight = 40;
        _searchBox.FontSize = 13;
        _searchBox.VerticalContentAlignment = VerticalAlignment.Center;
        _searchBox.Background = Ui.InputBackgroundBrush;
        _searchBox.BorderBrush = Ui.InputBorderBrush;
        _searchBox.BorderThickness = new Thickness(1);
        _searchBox.CornerRadius = new CornerRadius(12);
        _searchBox.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(_searchBox, 0);
        _topBar.Children.Add(_searchBox);

        _addButton.Height = 40;
        _addButton.MinHeight = 40;
        _addButton.Padding = new Thickness(16, 6, 16, 6);
        Grid.SetColumn(_addButton, 1);
        _topBar.Children.Add(_addButton);

        var refresh = new Button
        {
            Content = new FontIcon { Glyph = "\uE72C", FontSize = 15 },
            Width = 40,
            Height = 40,
            CornerRadius = new CornerRadius(11),
            Background = Ui.CardBackground,
            BorderBrush = Ui.CardBorderBrush,
            BorderThickness = new Thickness(1),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        ToolTipService.SetToolTip(refresh, "刷新");
        AutomationProperties.SetName(refresh, "刷新");
        refresh.Click += async (_, _) =>
        {
            if (CurrentPage is IRefreshablePage refreshable)
            {
                await refreshable.RefreshAsync();
            }
        };
        Grid.SetColumn(refresh, 2);
        _topBar.Children.Add(refresh);

        return _topBar;
    }

    private Grid BuildTitleBar()
    {
        var bar = new Grid
        {
            Height = 44,
            Padding = new Thickness(18, 0, 150, 0),
            Background = Ui.ChromeBackground,
        };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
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
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(7),
                Background = new ImageBrush
                {
                    ImageSource = new BitmapImage(
                        new Uri("ms-appx:///Assets/app-icon.png")
                    ),
                    Stretch = Stretch.UniformToFill,
                },
            }
        );
        left.Children.Add(
            new TextBlock
            {
                Text = "Yomio",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.TextPrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
            }
        );
        left.Children.Add(
            new TextBlock
            {
                Text = "MANGA LIBRARY",
                FontSize = 9,
                CharacterSpacing = 100,
                Foreground = Ui.TextSecondaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
            }
        );
        Grid.SetColumn(left, 0);
        bar.Children.Add(left);

        var hint = new TextBlock
        {
            Text = "下载 · 阅读 · 作品库",
            FontSize = 11,
            Foreground = Ui.TextSecondaryBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(hint, 1);
        bar.Children.Add(hint);
        return bar;
    }

    public void NavigateTo(string tag)
    {
        var navWatch = System.Diagnostics.Stopwatch.StartNew();
        _returnTag = null;
        if (tag != _currentTag)
        {
            _searchBox.Text = "";
        }
        _currentTag = tag;

        // Update the chrome before swapping the page, otherwise the previous
        // page's top bar can stay composited over the new page for a frame.
        var showSearch = tag is "library" or "reading" or "favorites" or "online";
        _topBar.Visibility = showSearch ? Visibility.Visible : Visibility.Collapsed;
        _searchBox.Visibility = showSearch ? Visibility.Visible : Visibility.Collapsed;
        _addButton.Visibility = showSearch ? Visibility.Visible : Visibility.Collapsed;
        _searchBox.PlaceholderText = tag switch
        {
            "reading" => "搜索阅读记录与作品…",
            "favorites" => "搜索收藏夹…",
            "online" => "搜索在线作品…",
            _ => "搜索作品、文件夹…",
        };

        var isNewPage = !_pages.ContainsKey(tag);
        var page = GetOrCreatePage(tag);
        ShowCachedPage(page);
        if (isNewPage)
        {
            page.UpdateLayout();
        }
        ResetScroll(page);

        foreach (var entry in _rail)
        {
            var selected = entry.Tag == tag;
            entry.Button.Background = selected
                ? Ui.AccentSoftBrush
                : new SolidColorBrush(Colors.Transparent);
            entry.Icon.Foreground = selected ? Ui.AccentTextBrush : Ui.TextSecondaryBrush;
            entry.Label.Foreground = selected ? Ui.AccentTextBrush : Ui.TextSecondaryBrush;
            entry.Label.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        }

        if (page is ISearchablePage searchable)
        {
            searchable.ApplySearch(_searchBox.Text.Trim());
        }

        if (
            isNewPage
            && page is IRefreshablePage refreshable
            && tag is "library" or "reading" or "online" or "favorites"
        )
        {
            _ = refreshable.RefreshAsync();
        }

        AppDiagnostics.Log("nav", $"{tag} {navWatch.ElapsedMilliseconds}ms new={isNewPage}");
    }

    private void ShowCachedPage(Page page)
    {
        if (_transientPage != null)
        {
            _pageHost.Children.Remove(_transientPage);
            _transientPage = null;
        }

        if (!_pageHost.Children.Contains(page))
        {
            _pageHost.Children.Add(page);
        }

        foreach (var child in _pageHost.Children)
        {
            if (child is UIElement element)
            {
                element.Visibility = ReferenceEquals(child, page)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }
    }

    private void ShowTransientPage(FrameworkElement page)
    {
        if (_transientPage != null)
        {
            _pageHost.Children.Remove(_transientPage);
        }

        foreach (var child in _pageHost.Children)
        {
            if (child is UIElement element)
            {
                element.Visibility = Visibility.Collapsed;
            }
        }

        _transientPage = page;
        _pageHost.Children.Add(page);
    }

    private Page GetOrCreatePage(string tag)
    {
        if (_pages.TryGetValue(tag, out var cached))
        {
            return cached;
        }

        Page page = tag switch
        {
            "downloads" => _downloadsPage ??= new DownloadsPage(),
            "reading" => _readingPage ??= new ReadingPage(),
            "favorites" => _favoritesPage ??= new FavoritesPage(),
            "online" => _onlinePage ??= new OnlinePage(),
            "settings" => _settingsPage ??= new SettingsPage(),
            _ => _libraryPage ??= new LibraryPage(),
        };
        _pages[tag] = page;
        return page;
    }

    public void ShowDownloadPage()
    {
        NavigateTo("downloads");
    }

    public void ShowLibrary()
    {
        NavigateTo("library");
    }

    public void ShowPreview(AlbumPreview album)
    {
        _returnTag = _currentTag;
        _topBar.Visibility = Visibility.Collapsed;
        var reader = new PreviewPage(album, () => NavigateTo(_returnTag ?? "library"));
        ShowTransientPage(reader);
    }

    public void ShowOnlineDetail(HomeAlbum album)
    {
        _returnTag = _currentTag;
        _topBar.Visibility = Visibility.Collapsed;
        var detail = new OnlineDetailPage(
            album,
            () => NavigateTo(_returnTag ?? "online"),
            tag =>
            {
                _searchBox.Text = tag;
                NavigateTo("online");
            }
        );
        ShowTransientPage(detail);
    }

    public void ShowOnlineSearch(string query)
    {
        _searchBox.Text = query;
        NavigateTo("online");
    }

    public void OpenReader(LibraryItem item)
    {
        try
        {
            // The reader lives in its own portrait window; keep a single one.
            _readerWindow?.Close();
            var reader = new ReaderWindow(
                item,
                () =>
                {
                    _readerWindow = null;
                    RefreshLibrary();
                }
            );
            _readerWindow = reader;
            reader.Activate();
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("open-reader", ex);
        }
    }

    public async Task OpenOnlineReaderAsync(
        string aid,
        string title,
        string pageUrl,
        int startIndex = 0
    )
    {
        var urls = await AppServices.Instance.Client.GetPageUrlsAsync(aid, CancellationToken.None);
        if (urls.Count == 0)
        {
            throw new WnacgException("阅读页没有图片。");
        }

        _readerWindow?.Close();
        var reader = new ReaderWindow(
            aid,
            title,
            urls,
            Math.Clamp(startIndex, 0, urls.Count - 1),
            pageUrl,
            () =>
            {
                _readerWindow = null;
                _favoritesPage?.Refresh();
            }
        );
        _readerWindow = reader;
        reader.Activate();
    }

    private static void ResetScroll(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ScrollViewer scroll)
            {
                scroll.ChangeView(null, 0, null, true);
                return;
            }

            ResetScroll(child);
        }
    }

    public void RefreshLibrary()
    {
        _libraryPage?.RefreshAsync();
        _readingPage?.RefreshAsync();
    }

    public void NotifyDownloadCompleted()
    {
        RefreshLibrary();
    }

    public void NotifyFavoritesChanged()
    {
        _favoritesPage?.Refresh();
    }
}
