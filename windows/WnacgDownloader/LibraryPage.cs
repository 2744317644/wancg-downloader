using System.Diagnostics;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using WnacgDownloader.Core;

namespace WnacgDownloader;

/// <summary>The local collection: downloaded works, covers and reading progress.</summary>
public sealed class LibraryPage : Page, ISearchablePage, IRefreshablePage
{
    private Grid _recentHost = new();
    private readonly StackPanel _listHost = new() { Spacing = 10 };
    private readonly ToggleButton _listViewButton = new()
    {
        Content = new FontIcon
        {
            Glyph = "\uE8FD",
            FontSize = 14,
        },
        IsChecked = true,
        Width = 36,
        Height = 30,
        Padding = new Thickness(0),
    };
    private readonly ToggleButton _gridViewButton = new()
    {
        Content = new FontIcon
        {
            Glyph = "\uF0E2",
            FontSize = 14,
        },
        IsChecked = false,
        Width = 36,
        Height = 30,
        Padding = new Thickness(0),
    };
    private List<LibraryItem> _visible = new();
    private bool _gridView;
    private readonly StackPanel _filterCategories = new() { Spacing = 8 };
    private readonly TextBlock _count = Ui.Secondary("0 部作品", 12);
    private readonly TextBlock _status = Ui.Secondary("正在扫描下载目录…", 12);
    private readonly TextBlock _recentTitle = Ui.Text("最近", 19, bold: true);
    private readonly TextBlock _statCount = Ui.Text("0", 24, bold: true);
    private readonly TextBlock _statSize = Ui.Text("0 B", 24, bold: true);
    private readonly TextBlock _statRead = Ui.Text("0", 24, bold: true);
    private readonly Border _empty = Ui.EmptyState(
        "\uE8F1",
        "书架还是空的",
        "在「下载」里粘贴作品链接并下载后，作品会自动出现在这里。"
    );
    private readonly Border _recentCard = new();
    private FrameworkElement? _recentSection;
    private readonly ComboBox _categoryBox = new()
    {
        PlaceholderText = "全部分类",
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };
    private readonly Segmented _timeBox = new()
    {
        Items =
        {
            new SegmentedItem { Content = "全部" },
            new SegmentedItem { Content = "7 天" },
            new SegmentedItem { Content = "30 天" },
        },
        SelectedIndex = 0,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };
    private readonly ComboBox _sortBox = new()
    {
        ItemsSource = new List<string> { "最近更新", "最近阅读", "标题", "文件大小" },
        SelectedIndex = 0,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    private readonly Dictionary<string, List<Image>> _coverTargets = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly HashSet<string> _coverLoading = new(StringComparer.OrdinalIgnoreCase);

    private List<LibraryItem> _all = new();
    private string _query = "";
    private string _category = "";
    private bool _loading;
    private bool _updatingFilters;
    private int _recentColumns = 5;
    private double _recentItemWidth = 136;
    private double _recentWidth;
    private UniformGridLayout? _gridLayout;
    private double _gridItemWidth = 148;

    public LibraryPage()
    {
        _gridView = AppServices.Instance.Settings.LibraryGridView;
        AppServices.Instance.SettingsChanged += (_, _) =>
        {
            if (_all.Count > 0)
            {
                ApplyFilters();
            }
        };
        var page = new Grid
        {
            RowSpacing = 22,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        page.Children.Add(
            Ui.PageHeader("作品库")
        );

        var body = new Grid
        {
            ColumnSpacing = 22,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        body.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(286) });

        var left = new StackPanel
        {
            Spacing = 22,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 24),
        };
        _recentSection = BuildRecentSection();
        left.Children.Add(_recentSection);
        left.Children.Add(BuildListSection());

        // The library column scrolls as one page; the filter panel stays put.
        var listScroll = new ScrollViewer
        {
            Content = left,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(0, 0, 18, 0),
        };
        Grid.SetColumn(listScroll, 0);
        body.Children.Add(listScroll);

        var filterScroll = new ScrollViewer
        {
            Content = BuildFilterPanel(),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(0, 0, 14, 0),
        };
        Grid.SetColumn(filterScroll, 1);
        body.Children.Add(filterScroll);

        Grid.SetRow(body, 1);
        page.Children.Add(body);

        Content = new Grid
        {
            Background = Ui.PageBackground,
            Padding = new Thickness(Ui.PagePadding, 10, Ui.PagePadding, 28),
            Children = { page },
        };

        _categoryBox.SelectionChanged += (_, _) =>
        {
            if (!_updatingFilters && _categoryBox.SelectedItem is string category)
            {
                _category = category == "全部分类" ? "" : category;
                ApplyFilters();
            }
        };
        _timeBox.SelectionChanged += (_, _) => ApplyFilters();
        _sortBox.SelectionChanged += (_, _) => ApplyFilters();
        _listViewButton.Click += (_, _) => SetGridView(false);
        _gridViewButton.Click += (_, _) => SetGridView(true);
        _listHost.SizeChanged += (_, e) => OnListHostSizeChanged(e.NewSize.Width);
        ToolTipService.SetToolTip(_listViewButton, "列表视图");
        ToolTipService.SetToolTip(_gridViewButton, "网格视图");
        AutomationProperties.SetName(_listViewButton, "列表视图");
        AutomationProperties.SetName(_gridViewButton, "网格视图");
        UpdateViewSwitch();
    }

    private FrameworkElement BuildRecentSection()
    {
        var stack = new StackPanel { Spacing = 12 };
        var header = new Grid { ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleStack = new StackPanel { Spacing = 2 };
        titleStack.Children.Add(_recentTitle);
        titleStack.Children.Add(Ui.Secondary("从上次读到的地方继续。", 12));
        Grid.SetColumn(titleStack, 0);
        header.Children.Add(titleStack);
        var allButton = Ui.SecondaryButton("查看全部");
        allButton.Click += (_, _) => _listHost.StartBringIntoView();
        Grid.SetColumn(allButton, 1);
        header.Children.Add(allButton);
        stack.Children.Add(header);

        _recentHost = CreateRecentHost();
        _recentCard.Child = _recentHost;
        _recentCard.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _recentCard.BorderThickness = new Thickness(0);
        _recentCard.SizeChanged += (_, e) =>
        {
            // Keep the recent row as five equal columns, matching the grid
            // view below it; rebuild when the available width changes.
            if (e.NewSize.Width <= 8 || Math.Abs(e.NewSize.Width - _recentWidth) < 0.75)
            {
                return;
            }

            _recentWidth = e.NewSize.Width;
            BuildRecent();
        };
        stack.Children.Add(_recentCard);
        return stack;
    }

    private Grid CreateRecentHost()
    {
        return new Grid
        {
            MinHeight = 10,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ColumnSpacing = 14,
        };
    }

    private FrameworkElement BuildListSection()
    {
        var stack = new StackPanel { Spacing = 12 };
        var header = new Grid { ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleStack = new StackPanel { Spacing = 2 };
        titleStack.Children.Add(Ui.Text("全部作品", 19, bold: true));
        titleStack.Children.Add(_status);
        Grid.SetColumn(titleStack, 0);
        header.Children.Add(titleStack);
        var viewSwitch = BuildViewSwitch();
        Grid.SetColumn(viewSwitch, 1);
        header.Children.Add(viewSwitch);
        _count.VerticalAlignment = VerticalAlignment.Center;
        _count.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(_count, 2);
        header.Children.Add(_count);
        stack.Children.Add(header);
        stack.Children.Add(_listHost);
        stack.Children.Add(_empty);
        return stack;
    }

    private FrameworkElement BuildViewSwitch()
    {
        StyleViewButton(_listViewButton);
        StyleViewButton(_gridViewButton);
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Children = { _listViewButton, _gridViewButton },
        };
        var border = new Border
        {
            Background = Ui.InputBackgroundBrush,
            BorderBrush = Ui.InputBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(3),
            VerticalAlignment = VerticalAlignment.Center,
            Child = row,
        };
        AutomationProperties.SetName(border, "作品视图");
        return border;
    }

    private static void StyleViewButton(ToggleButton button)
    {
        button.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.BorderThickness = new Thickness(0);
        button.CornerRadius = new CornerRadius(8);
        button.Padding = new Thickness(0);
        button.FontSize = 14;
        button.Width = 36;
        button.Height = 30;
        button.VerticalAlignment = VerticalAlignment.Center;
    }

    private void SetGridView(bool grid)
    {
        if (_gridView == grid)
        {
            return;
        }

        _gridView = grid;
        AppServices.Instance.Settings.LibraryGridView = grid;
        SettingsStore.Save(AppServices.Instance.Settings);
        UpdateViewSwitch();
        BuildList(_visible);
    }

    private void UpdateViewSwitch()
    {
        _listViewButton.IsChecked = !_gridView;
        _gridViewButton.IsChecked = _gridView;
        _listViewButton.Background = _gridView
            ? new SolidColorBrush(Microsoft.UI.Colors.Transparent)
            : Ui.AccentBrush;
        _gridViewButton.Background = _gridView
            ? Ui.AccentBrush
            : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _listViewButton.Foreground = _gridView
            ? Ui.TextSecondaryBrush
            : new SolidColorBrush(Microsoft.UI.Colors.White);
        _gridViewButton.Foreground = _gridView
            ? new SolidColorBrush(Microsoft.UI.Colors.White)
            : Ui.TextSecondaryBrush;
    }

    private FrameworkElement BuildFilterPanel()
    {
        var stack = new StackPanel { Spacing = 18 };

        var heading = new StackPanel { Spacing = 2 };
        heading.Children.Add(Ui.Text("筛选", 16, bold: true));
        heading.Children.Add(Ui.Secondary("整理你的书架。", 12));
        stack.Children.Add(heading);

        stack.Children.Add(Labeled("分类", _categoryBox));
        stack.Children.Add(Labeled("时间", _timeBox));
        stack.Children.Add(Labeled("排序", _sortBox));

        var stats = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        for (var i = 0; i < 3; i++)
        {
            stats.ColumnDefinitions.Add(
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            );
        }

        AddStat(stats, 0, "作品", _statCount);
        AddStat(stats, 1, "容量", _statSize);
        AddStat(stats, 2, "已读", _statRead);
        stack.Children.Add(stats);

        stack.Children.Add(Ui.Divider());
        var refresh = Ui.AccentButton("重新扫描");
        refresh.HorizontalAlignment = HorizontalAlignment.Stretch;
        refresh.Click += async (_, _) => await RefreshAsync();
        stack.Children.Add(refresh);

        var openDir = Ui.SecondaryButton("打开下载目录");
        openDir.HorizontalAlignment = HorizontalAlignment.Stretch;
        openDir.Click += (_, _) =>
            OpenFolder(SettingsStore.Expand(AppServices.Instance.Settings.DownloadDirectory));
        stack.Children.Add(openDir);

        var card = Ui.Card(stack, 20, elevated: true);
        // Keep the filter panel at its natural height instead of stretching
        // a tall empty card down the whole column.
        card.VerticalAlignment = VerticalAlignment.Top;
        return card;
    }

    private static void AddStat(Grid grid, int column, string label, TextBlock value)
    {
        var stack = new StackPanel { Spacing = 1 };
        value.FontSize = 18;
        stack.Children.Add(value);
        stack.Children.Add(Ui.Secondary(label, 10));
        Grid.SetColumn(stack, column);
        grid.Children.Add(stack);
    }

    private static FrameworkElement Labeled(string label, FrameworkElement control)
    {
        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(Ui.Text(label, 12, bold: true));
        stack.Children.Add(control);
        return stack;
    }

    public void ApplySearch(string query)
    {
        query ??= "";
        if (string.Equals(query, _query, StringComparison.Ordinal))
        {
            return;
        }

        _query = query;
        ApplyFilters();
    }

    public async Task RefreshAsync()
    {
        if (_loading)
        {
            return;
        }

        _loading = true;
        _status.Text = "正在扫描下载目录…";
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var settings = AppServices.Instance.Settings;
            var cached = LibraryStore.TryLoadCache(settings);
            if (cached.Count > 0)
            {
                _all = cached;
                PopulateCategories();
                ApplyFilters();
                _status.Text = "正在检查作品更新…";
            }

            var items = await LibraryStore.ScanAsync(settings);
            var previous = _all.ToDictionary(x => x.StateKey, StringComparer.OrdinalIgnoreCase);
            var readingChanged = items.Any(x =>
                !previous.TryGetValue(x.StateKey, out var old)
                || old.LastPage != x.LastPage
                || old.LastReadAt != x.LastReadAt
            );
            var changed =
                items.Count != _all.Count
                || readingChanged
                || !items
                    .Select(x => x.StateKey)
                    .SequenceEqual(_all.Select(x => x.StateKey), StringComparer.OrdinalIgnoreCase);
            _all = items;
            if (changed || cached.Count == 0)
            {
                PopulateCategories();
                ApplyFilters();
            }

            AppDiagnostics.Log(
                "library",
                $"scan {items.Count} items in {stopwatch.ElapsedMilliseconds}ms cached={cached.Count} changed={changed}"
            );
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("library-scan", ex);
            _status.Text = "扫描失败：" + ex.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    private void PopulateCategories()
    {
        var categories = _all
            .Select(x => x.Category)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();
        categories.Insert(0, "全部分类");

        _updatingFilters = true;
        try
        {
            var selected = _categoryBox.SelectedItem as string;
            _categoryBox.ItemsSource = categories;
            var index = selected == null ? 0 : categories.IndexOf(selected);
            _categoryBox.SelectedIndex = index >= 0 ? index : 0;
            if (_categoryBox.SelectedItem is string current && current != "全部分类")
            {
                _category = current;
            }
            else
            {
                _category = "";
            }
        }
        finally
        {
            _updatingFilters = false;
        }
    }

    private void ApplyFilters()
    {
        IEnumerable<LibraryItem> query = _all;
        var settings = AppServices.Instance.Settings;
        query = query.Where(x => ContentFilter.IsVisible(x, settings));
        if (!string.IsNullOrWhiteSpace(_query))
        {
            query = query.Where(
                x =>
                    x.Title.Contains(_query, StringComparison.OrdinalIgnoreCase)
                    || x.Category.Contains(_query, StringComparison.OrdinalIgnoreCase)
                    || x.Aid.Contains(_query, StringComparison.OrdinalIgnoreCase)
            );
        }

        if (!string.IsNullOrWhiteSpace(_category))
        {
            query = query.Where(
                x => string.Equals(x.Category, _category, StringComparison.OrdinalIgnoreCase)
            );
        }

        var timeIndex = _timeBox.SelectedIndex;
        if (timeIndex == 1)
        {
            var since = DateTime.UtcNow.AddDays(-7);
            query = query.Where(x => x.Modified >= since);
        }
        else if (timeIndex == 2)
        {
            var since = DateTime.UtcNow.AddDays(-30);
            query = query.Where(x => x.Modified >= since);
        }

        query = _sortBox.SelectedIndex switch
        {
            1 => query.OrderByDescending(x => x.LastReadAt ?? DateTime.MinValue),
            2 => query.OrderBy(x => x.Title, StringComparer.OrdinalIgnoreCase),
            3 => query.OrderByDescending(x => x.Bytes),
            _ => query.OrderByDescending(x => x.Modified),
        };

        var filtering =
            !string.IsNullOrWhiteSpace(_query)
            || !string.IsNullOrWhiteSpace(_category)
            || _timeBox.SelectedIndex > 0;
        if (_recentSection != null)
        {
            _recentSection.Visibility = filtering ? Visibility.Collapsed : Visibility.Visible;
        }

        var items = query.ToList();
        var buildWatch = Stopwatch.StartNew();
        BuildRecent();
        BuildList(items);
        BuildStats();
        AppDiagnostics.Log("library", $"build {items.Count} cards in {buildWatch.ElapsedMilliseconds}ms");

        _count.Text = $"{items.Count} 部作品";
        _status.Text = _all.Count == 0 ? "下载完成后会自动收录。" : "全部保存在本地下载目录。";
        _empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _listHost.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void BuildStats()
    {
        _statCount.Text = _all.Count.ToString();
        _statSize.Text = LibraryItem.FormatSize(_all.Sum(x => x.Bytes));
        _statRead.Text = _all.Count(x => x.LastReadAt != null).ToString();
    }

    private void BuildRecent()
    {
        var available = _recentCard.ActualWidth > 8
            ? _recentCard.ActualWidth
            : (_recentHost.ActualWidth > 8 ? _recentHost.ActualWidth : 886);
        _recentItemWidth = Math.Max(100, (available - 4 * 14) / 5);
        var recent = _all
            .Where(
                x =>
                    (x.HasImages || x.HasPdf)
                    && ContentFilter.IsVisible(x, AppServices.Instance.Settings)
            )
            .OrderByDescending(x => x.LastReadAt ?? DateTime.MinValue)
            .ThenByDescending(x => x.Modified)
            .Take(_recentColumns)
            .ToList();
        _recentTitle.Text = recent.Any(x => x.LastReadAt != null) ? "最近阅读" : "最近添加";
        _recentCard.Visibility = recent.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var host = CreateRecentHost();
        for (var i = 0; i < recent.Count; i++)
        {
            host.ColumnDefinitions.Add(
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            );
            var card = BuildRecentCard(recent[i]);
            Grid.SetColumn(card, i);
            host.Children.Add(card);
        }
        _recentHost = host;
        _recentCard.Child = _recentHost;
    }

    private FrameworkElement BuildRecentCard(LibraryItem item) => BuildCard(item, _recentItemWidth);

    private FrameworkElement BuildGridCard(LibraryItem item) => BuildCard(item, _gridItemWidth);

    private void OnListHostSizeChanged(double width)
    {
        if (!_gridView || _gridLayout is null || width <= 8)
        {
            return;
        }

        var itemWidth = Math.Max(100, (width - 56) / 5 - 0.25);
        if (Math.Abs(itemWidth - _gridItemWidth) < 0.75)
        {
            return;
        }

        _gridItemWidth = itemWidth;
        _gridLayout.MinItemWidth = itemWidth;
        _gridLayout.MinItemHeight = Math.Ceiling(itemWidth * 1.338 + 82);
        BuildList(_visible);
    }

    private FrameworkElement BuildCard(LibraryItem item, double width)
    {
        var height = Math.Round(width * 1.338);
        var cover = new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(12),
            Background = Ui.AccentSoftBrush,
            Child = BuildCoverImage(item, width, height),
        };
        var title = Ui.Text(item.Title, 13, bold: true);
        title.MaxLines = 2;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var meta = Ui.Secondary(
            item.LastReadAt != null ? $"第 {item.LastPage + 1} 页继续" : item.MetaText,
            11
        );
        meta.MaxLines = 1;
        meta.TextTrimming = TextTrimming.CharacterEllipsis;
        var stack = new StackPanel { Spacing = 6, Width = width };
        stack.Children.Add(cover);
        stack.Children.Add(title);
        stack.Children.Add(meta);

        var button = new Button
        {
            Content = stack,
            Width = width,
            MinWidth = width,
            MaxWidth = width,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Top,
            Tag = item,
        };
        button.Click += (_, _) => OpenItem(item);
        return button;
    }

    private FrameworkElement BuildCoverImage(LibraryItem item, double width, double height)
    {
        var grid = new Grid();
        var icon = new FontIcon
        {
            Glyph = item.HasImages ? "\uE736" : "\uE8A5",
            FontSize = Math.Max(20, height * 0.2),
            Foreground = Ui.AccentTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        grid.Children.Add(icon);

        var kind = item.HasPdf ? "PDF" : item.HasZip ? "ZIP" : "图片";
        var badge = new Border
        {
            Background = new SolidColorBrush(
                Microsoft.UI.ColorHelper.FromArgb(170, 255, 255, 255)
            ),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 0, 9),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = new TextBlock
            {
                Text = kind,
                FontSize = 9,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.AccentTextBrush,
            },
        };
        grid.Children.Add(badge);

        var image = new Image
        {
            Stretch = Stretch.UniformToFill,
            Opacity = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        grid.Children.Add(image);

        var key = item.StateKey;
        if (!_coverTargets.TryGetValue(key, out var targets))
        {
            targets = new List<Image>();
            _coverTargets[key] = targets;
        }

        targets.Add(image);
        if (!string.IsNullOrWhiteSpace(item.CoverPath) && File.Exists(item.CoverPath))
        {
            _ = LoadCoverAsync(image, item.CoverPath, 320);
        }
        else
        {
            _ = EnsureCoverAsync(item);
        }

        return grid;
    }

    private async Task EnsureCoverAsync(LibraryItem item)
    {
        var key = item.StateKey;
        if (!_coverLoading.Add(key))
        {
            return;
        }

        try
        {
            var path = await Task.Run(() => CoverCache.GetOrCreateAsync(item));
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            // The recent row and the full list can be rebuilt while the cover
            // is being prepared; keep applying to newly registered images.
            while (_coverTargets.TryGetValue(key, out var targets) && targets.Count > 0)
            {
                var targetCount = targets.Count;
                await ApplyCoverAsync(key, path);
                if (
                    !_coverTargets.TryGetValue(key, out targets)
                    || targets.Count <= targetCount
                )
                {
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("library-cover", ex);
        }
        finally
        {
            _coverLoading.Remove(key);
        }
    }

    private async Task ApplyCoverAsync(string key, string path)
    {
        if (!_coverTargets.TryGetValue(key, out var targets) || targets.Count == 0)
        {
            return;
        }

        var bytes = await File.ReadAllBytesAsync(path);
        await Ui.OnUIAsync(async () =>
        {
            foreach (var image in targets.ToArray())
            {
                try
                {
                    image.Source = await Ui.CreateBitmapAsync(bytes, 320);
                    image.Opacity = 1;
                }
                catch (Exception ex)
                {
                    // One broken cover should not stop the rest.
                    AppDiagnostics.Exception("library-cover-decode", ex);
                }
            }
        });
    }

    private void BuildList(List<LibraryItem> items)
    {
        _visible = items;
        _listHost.Children.Clear();
        if (_gridView)
        {
            _listHost.Spacing = 0;
            var available = _listHost.ActualWidth > 8
                ? _listHost.ActualWidth
                : (_recentCard.ActualWidth > 8 ? _recentCard.ActualWidth : 900);
            var itemWidth = Math.Max(100, (available - 56) / 5 - 0.25);
            _gridItemWidth = itemWidth;
            var layout = new UniformGridLayout
            {
                MinItemWidth = itemWidth,
                MinItemHeight = Math.Ceiling(itemWidth * 1.338 + 82),
                MinColumnSpacing = 14,
                MinRowSpacing = 16,
                ItemsJustification = UniformGridLayoutItemsJustification.Start,
            };
            _gridLayout = layout;
            var grid = new ItemsRepeater
            {
                ItemsSource = items,
                Width = available,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemTemplate = new RecentCardFactory(BuildGridCard),
                Layout = layout,
            };
            _listHost.Children.Add(grid);
            return;
        }

        _gridLayout = null;
        _listHost.Spacing = 10;
        foreach (var item in items)
        {
            _listHost.Children.Add(BuildRow(item));
        }
    }

    private FrameworkElement BuildRow(LibraryItem item)
    {
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var cover = new Border
        {
            Width = 54,
            Height = 72,
            CornerRadius = new CornerRadius(9),
            Background = Ui.AccentSoftBrush,
            Child = BuildCoverImage(item, 54, 72),
        };
        Grid.SetColumn(cover, 0);
        grid.Children.Add(cover);

        var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        var title = Ui.Text(item.Title, 14, bold: true);
        title.MaxLines = 1;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        text.Children.Add(title);
        text.Children.Add(Ui.Secondary(item.MetaText, 11));
        if (item.LastReadAt != null)
        {
            text.Children.Add(
                Ui.Secondary($"上次读到第 {item.LastPage + 1} 页 · {item.LastReadAt:MM-dd HH:mm}", 11)
            );
        }
        else
        {
            text.Children.Add(Ui.Secondary($"添加于 {item.Modified.ToLocalTime():yyyy-MM-dd}", 11));
        }

        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var read = Ui.AccentButton(item.HasImages ? "阅读" : "打开");
        read.Click += (_, _) => OpenItem(item);
        var folder = Ui.SecondaryButton("文件夹");
        folder.Click += (_, _) => OpenFolder(item.FolderPath);
        actions.Children.Add(read);
        actions.Children.Add(folder);

        if (item.HasPdf)
        {
            var pdf = Ui.SecondaryButton("PDF");
            pdf.Click += (_, _) => OpenFile(item.PdfPath);
            actions.Children.Add(pdf);
        }

        Grid.SetColumn(actions, 2);
        grid.Children.Add(actions);
        return Ui.Card(grid, 12);
    }

    private void OpenItem(LibraryItem item)
    {
        if (item.HasImages)
        {
            ((MainWindow)App.MainWindow!).OpenReader(item);
        }
        else if (item.HasPdf)
        {
            OpenFile(item.PdfPath);
        }
        else if (item.HasZip)
        {
            OpenFile(item.ZipPath);
        }
        else
        {
            OpenFolder(item.FolderPath);
        }
    }

    private async Task LoadCoverAsync(Image image, string? path, int decodeWidth = 0)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            var bytes = await File.ReadAllBytesAsync(path);
            image.Source = await Ui.CreateBitmapAsync(bytes, decodeWidth);
            image.Opacity = 1;
        }
        catch
        {
            // Missing/broken cover keeps the placeholder.
        }
    }

    private void OpenFolder(string path)
    {
        try
        {
            if (!Directory.Exists(path))
            {
                return;
            }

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

    private sealed class RecentCardFactory : IElementFactory
    {
        private readonly Func<LibraryItem, FrameworkElement> _build;

        public RecentCardFactory(Func<LibraryItem, FrameworkElement> build)
        {
            _build = build;
        }

        public UIElement GetElement(ElementFactoryGetArgs args)
        {
            return _build((LibraryItem)args.Data);
        }

        public void RecycleElement(ElementFactoryRecycleArgs args)
        {
            if (args.Element is Button button)
            {
                button.Content = null;
            }
        }
    }
}
