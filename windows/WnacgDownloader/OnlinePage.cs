using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WnacgDownloader.Core;

namespace WnacgDownloader;

/// <summary>
/// iOS-style online browser: home sections, category feeds and site search.
/// Covers and pages are loaded through the same WnacgClient/DoH stack used by
/// downloads, and are cached on disk so revisiting a page is instant.
/// </summary>
public sealed class OnlinePage : Page, ISearchablePage, IRefreshablePage
{
    private const int Columns = 5;
    private readonly StackPanel _content = new() { Spacing = 22 };
    private readonly StackPanel _chips = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
    };
    private readonly ProgressRing _ring = new()
    {
        IsActive = false,
        Width = 32,
        Height = 32,
        HorizontalAlignment = HorizontalAlignment.Center,
        Margin = new Thickness(0, 28, 0, 20),
    };
    private readonly TextBlock _state = Ui.Secondary("", 12);
    private readonly List<HomeSection> _sections = new();

    private string _query = "";
    private string? _feedUrl;
    private string? _feedTitle;
    private string? _nextUrl;
    private int _generation;
    private CancellationTokenSource? _cts;
    private bool _loading;

    public OnlinePage()
    {
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Required;
        var page = new Grid
        {
            Padding = new Thickness(Ui.PagePadding, 10, Ui.PagePadding, 48),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var host = new StackPanel
        {
            Spacing = 16,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        host.Children.Add(Ui.PageHeader("在线作品"));
        var chipScroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Disabled,
            Content = _chips,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        host.Children.Add(chipScroll);
        host.Children.Add(_ring);
        host.Children.Add(_state);
        host.Children.Add(_content);
        page.Children.Add(host);
        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Ui.PageBackground,
            Content = page,
        };

        Loaded += (_, _) =>
        {
            if (_sections.Count == 0 && _content.Children.Count == 0 && !_loading)
            {
                _ = RefreshAsync();
            }
        };
    }

    public async Task RefreshAsync()
    {
        if (_query.Length > 0)
        {
            await LoadSearchAsync(_query, false);
        }
        else if (_feedUrl != null)
        {
            await LoadFeedAsync(_feedUrl, _feedTitle ?? "在线作品", false);
        }
        else
        {
            await LoadHomeAsync();
        }
    }

    public void ApplySearch(string query)
    {
        query = (query ?? "").Trim();
        if (query == _query)
        {
            return;
        }

        _query = query;
        _ = DebouncedSearchAsync(query);
    }

    private async Task DebouncedSearchAsync(string query)
    {
        var generation = ++_generation;
        try
        {
            await Task.Delay(320);
        }
        catch
        {
            return;
        }

        if (generation != _generation)
        {
            return;
        }

        if (query.Length == 0)
        {
            await LoadHomeAsync();
        }
        else
        {
            await LoadSearchAsync(query, true);
        }
    }

    private async Task LoadHomeAsync()
    {
        var generation = BeginLoad();
        ShowLoading();
        try
        {
            var html = await AppServices.Instance.Client.GetStringAsync(
                HomeParser.BaseUrl,
                HomeParser.BaseUrl,
                Token(generation)
            );
            if (generation != _generation)
            {
                return;
            }

            var sections = HomeParser.Parse(html);
            _sections.Clear();
            _sections.AddRange(sections);
            _feedUrl = null;
            _feedTitle = null;
            _nextUrl = null;
            if (sections.Count == 0)
            {
                ShowState("首页没有解析到作品，可能站点结构变了。");
                return;
            }

            BuildChips();
            _content.Children.Clear();
            foreach (var section in sections)
            {
                var block = new StackPanel { Spacing = 12 };
                var more = section.MoreUrl != null
                    ? Ui.SecondaryButton("更多")
                    : null;
                if (more != null && section.MoreUrl != null)
                {
                    var url = section.MoreUrl;
                    more.Click += (_, _) => _ = LoadFeedAsync(url, section.Title, true);
                }

                block.Children.Add(
                    Ui.SectionHeader(
                        section.Title,
                        $"{Math.Min(5, section.Albums.Count)} 部作品",
                        more
                    )
                );
                block.Children.Add(BuildCards(section.Albums.Take(5).ToList(), generation));
                _content.Children.Add(block);
            }

            HideState();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (generation == _generation)
            {
                AppDiagnostics.Exception("online-home", ex);
                ShowState("加载失败：" + ex.Message);
            }
        }
        finally
        {
            EndLoad(generation);
        }
    }

    private async Task LoadFeedAsync(string url, string title, bool fromUser)
    {
        var generation = BeginLoad();
        ShowLoading();
        try
        {
            var html = await AppServices.Instance.Client.GetStringAsync(
                url,
                HomeParser.BaseUrl,
                Token(generation)
            );
            if (generation != _generation)
            {
                return;
            }

            var cards = HomeParser.ParseCards(html);
            _feedUrl = url;
            _feedTitle = title;
            _nextUrl = HomeParser.NextPageUrl(html, url);
            _content.Children.Clear();
            BuildChips();
            _content.Children.Add(BuildFeedHeader(title, null));
            if (cards.Count == 0)
            {
                ShowState("这个分类下没有解析到作品。");
                return;
            }

            _content.Children.Add(BuildCards(cards, generation));
            _content.Children.Add(BuildFeedFooter(generation));
            HideState();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (generation == _generation)
            {
                AppDiagnostics.Exception("online-feed", ex);
                ShowState("加载失败：" + ex.Message);
            }
        }
        finally
        {
            EndLoad(generation);
        }
    }

    private async Task LoadSearchAsync(string query, bool fromUser)
    {
        var generation = BeginLoad();
        ShowLoading();
        try
        {
            var url = HomeParser.SearchUrl(query);
            var html = await AppServices.Instance.Client.GetStringAsync(
                url,
                HomeParser.BaseUrl,
                Token(generation)
            );
            if (generation != _generation)
            {
                return;
            }

            var cards = HomeParser.ParseCards(html);
            _feedUrl = url;
            _feedTitle = $"搜索：{query}";
            _nextUrl = HomeParser.NextPageUrl(html, url);
            _content.Children.Clear();
            BuildChips();
            _content.Children.Add(BuildFeedHeader(_feedTitle, query));
            if (cards.Count == 0)
            {
                ShowState($"没有找到与「{query}」相关的作品。");
                return;
            }

            _content.Children.Add(BuildCards(cards, generation));
            _content.Children.Add(BuildFeedFooter(generation));
            HideState();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (generation == _generation)
            {
                AppDiagnostics.Exception("online-search", ex);
                ShowState("搜索失败：" + ex.Message);
            }
        }
        finally
        {
            EndLoad(generation);
        }
    }

    private async Task LoadMoreAsync()
    {
        if (_nextUrl == null || _loading)
        {
            return;
        }

        var generation = _generation;
        var url = _nextUrl;
        var current = _feedTitle ?? "在线作品";
        ShowLoading();
        try
        {
            var html = await AppServices.Instance.Client.GetStringAsync(
                url,
                HomeParser.BaseUrl,
                Token(generation)
            );
            if (generation != _generation || _feedUrl == null)
            {
                return;
            }

            var cards = HomeParser.ParseCards(html);
            _nextUrl = HomeParser.NextPageUrl(html, url);
            var footerIndex = _content.Children.Count - 1;
            _content.Children.Insert(
                Math.Max(0, _content.Children.Count - 1),
                BuildCards(cards, generation)
            );
            _content.Children.RemoveAt(footerIndex + 1);
            _content.Children.Add(BuildFeedFooter(generation));
            HideState();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("online-more", ex);
            ShowState("加载更多失败：" + ex.Message);
        }
        finally
        {
            EndLoad(generation);
        }
    }

    private int BeginLoad()
    {
        _generation++;
        _loading = true;
        try
        {
            _cts?.Cancel();
            _cts?.Dispose();
        }
        catch
        {
            // ignore
        }

        _cts = new CancellationTokenSource();
        return _generation;
    }

    private CancellationToken Token(int generation)
    {
        return generation == _generation
            ? (_cts?.Token ?? CancellationToken.None)
            : CancellationToken.None;
    }

    private void EndLoad(int generation)
    {
        if (generation == _generation)
        {
            _loading = false;
            _ring.IsActive = false;
            _ring.Visibility = Visibility.Collapsed;
        }
    }

    private void ShowLoading()
    {
        _ring.Visibility = Visibility.Visible;
        _ring.IsActive = true;
        _state.Visibility = Visibility.Collapsed;
    }

    private void ShowState(string text)
    {
        _state.Text = text;
        _state.Visibility = Visibility.Visible;
        _ring.IsActive = false;
        _ring.Visibility = Visibility.Collapsed;
    }

    private void HideState()
    {
        _state.Visibility = Visibility.Collapsed;
        _ring.IsActive = false;
        _ring.Visibility = Visibility.Collapsed;
    }

    private void BuildChips()
    {
        _chips.Children.Clear();
        var all = new Button
        {
            Content = "全部作品",
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 6, 14, 7),
            Background =
                _feedUrl == null && _query.Length == 0
                    ? Ui.AccentSoftBrush
                    : Ui.CardBackground,
            BorderBrush = Ui.CardBorderBrush,
            BorderThickness = new Thickness(1),
            FontSize = 12,
        };
        all.Click += (_, _) =>
        {
            _query = "";
            _feedUrl = null;
            _ = LoadHomeAsync();
        };
        _chips.Children.Add(all);
        foreach (var section in _sections)
        {
            if (section.MoreUrl == null)
            {
                continue;
            }

            var url = section.MoreUrl;
            var chip = new Button
            {
                Content = section.Title,
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(14, 6, 14, 7),
                Background = _feedUrl == url ? Ui.AccentSoftBrush : Ui.CardBackground,
                BorderBrush = Ui.CardBorderBrush,
                BorderThickness = new Thickness(1),
                FontSize = 12,
            };
            chip.Click += (_, _) =>
            {
                _query = "";
                _ = LoadFeedAsync(url, section.Title, true);
            };
            _chips.Children.Add(chip);
        }
    }

    private FrameworkElement BuildFeedHeader(string title, string? searchQuery)
    {
        var back = Ui.SecondaryButton("← 返回首页");
        back.Click += (_, _) =>
        {
            _query = "";
            _feedUrl = null;
            _ = LoadHomeAsync();
        };
        _content.Children.Clear();
        return Ui.SectionHeader(
            title,
            searchQuery == null
                ? "来自 wnacg 在线列表"
                : "在 wnacg 搜索：直接点击封面进入详情",
            back
        );
    }

    private FrameworkElement BuildFeedFooter(int generation)
    {
        var footer = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 10),
        };
        if (_nextUrl != null)
        {
            var more = Ui.AccentButton("加载更多");
            more.Click += async (_, _) => await LoadMoreAsync();
            footer.Children.Add(more);
        }
        return footer;
    }

    private FrameworkElement BuildCards(List<HomeAlbum> albums, int generation)
    {
        var grid = new Grid
        {
            ColumnSpacing = 14,
            RowSpacing = 18,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        for (var c = 0; c < Columns; c++)
        {
            grid.ColumnDefinitions.Add(
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            );
        }

        var rows = (albums.Count + Columns - 1) / Columns;
        for (var r = 0; r < rows; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        for (var i = 0; i < albums.Count; i++)
        {
            var album = albums[i];
            var card = BuildCard(album, generation);
            Grid.SetColumn(card, i % Columns);
            Grid.SetRow(card, i / Columns);
            grid.Children.Add(card);
        }

        return grid;
    }

    private FrameworkElement BuildCard(HomeAlbum album, int generation)
    {
        var image = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var cover = new Border
        {
            Height = 208,
            CornerRadius = new CornerRadius(10),
            Background = Ui.AccentSoftBrush,
            Child = image,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        // Online covers are portrait 3:4. Give the tile the same aspect ratio
        // as the actual column width so the image is never cropped.
        cover.SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width <= 1)
            {
                return;
            }
            var height = Math.Round(e.NewSize.Width * 4.0 / 3.0);
            if (Math.Abs(cover.Height - height) > 0.5)
            {
                cover.Height = height;
            }
        };
        var placeholder = new FontIcon
        {
            Glyph = "\uE8F1",
            FontSize = 26,
            Foreground = Ui.TextSecondaryBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var coverHost = new Grid();
        coverHost.Children.Add(placeholder);
        coverHost.Children.Add(cover);

        var title = Ui.Text(album.Title, 13, bold: true);
        title.TextWrapping = TextWrapping.Wrap;
        title.MaxLines = 2;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var info = Ui.Secondary(
            string.IsNullOrWhiteSpace(album.Info)
                ? album.Date
                : album.Info,
            11
        );
        info.MaxLines = 1;
        info.TextTrimming = TextTrimming.CharacterEllipsis;
        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(coverHost);
        stack.Children.Add(title);
        stack.Children.Add(info);

        var button = new Button
        {
            Content = stack,
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            CornerRadius = new CornerRadius(10),
        };
        AutomationProperties.SetName(button, album.Title);
        button.Click += (_, _) =>
        {
            var preview = new AlbumPreview
            {
                Aid = album.Aid,
                Title = album.Title,
                CoverUrl = album.CoverUrl,
                Pages = album.Pages,
                PageUrl = album.PageUrl,
                Category = "",
                Uploaded = album.Date,
            };
            if (App.MainWindow is MainWindow main)
            {
                main.ShowPreview(preview);
            }
        };

        if (!string.IsNullOrWhiteSpace(album.CoverUrl))
        {
            _ = LoadCoverAsync(image, placeholder, album.CoverUrl, generation);
        }

        return button;
    }

    private async Task LoadCoverAsync(
        Image image,
        FontIcon placeholder,
        string url,
        int generation
    )
    {
        try
        {
            var bytes = await RemoteImageCache.GetAsync(
                url,
                HomeParser.BaseUrl,
                Token(generation)
            );
            if (bytes == null || generation != _generation)
            {
                return;
            }

            var bitmap = await Ui.CreateBitmapAsync(bytes, 360);
            if (generation != _generation)
            {
                return;
            }

            image.Source = bitmap;
            placeholder.Visibility = Visibility.Collapsed;
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            // Keep the placeholder icon.
        }
    }
}
