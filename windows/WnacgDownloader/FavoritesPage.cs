using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;
using WnacgDownloader.Core;

namespace WnacgDownloader;

/// <summary>
/// Real favorites: online works the user wants to keep without downloading.
/// Bookmarks can be imported here as well as into the batch downloader.
/// </summary>
public sealed class FavoritesPage : Page, ISearchablePage, IRefreshablePage
{
    private readonly StackPanel _list = new() { Spacing = 10 };
    private readonly TextBlock _count = Ui.Secondary("0 个作品", 13);
    private readonly InfoBar _info = Ui.Info();
    private readonly TextBlock _empty = new();
    private readonly Border _emptyCard;
    private readonly Button _importButton = Ui.AccentButton("导入书签");
    private readonly Button _refreshButton = Ui.SecondaryButton("刷新");
    private string _query = "";
    private List<FavoriteItem> _items = new();
    private readonly Dictionary<string, Image> _covers = new(StringComparer.OrdinalIgnoreCase);
    private int _generation;
    private bool _initialized;

    public FavoritesPage()
    {
        NavigationCacheMode = NavigationCacheMode.Required;
        _emptyCard = Ui.EmptyState(
            "\uE734",
            "还没有收藏",
            "在线浏览时点「收藏」，或从书签导入作品，都会出现在这里。"
        );

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        actions.Children.Add(_importButton);
        actions.Children.Add(_refreshButton);

        var stack = new StackPanel
        {
            Spacing = 16,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        stack.Children.Add(Ui.PageHeader("收藏夹", actions));
        stack.Children.Add(_info);
        _count.HorizontalAlignment = HorizontalAlignment.Right;
        stack.Children.Add(_count);
        stack.Children.Add(_emptyCard);
        stack.Children.Add(_list);

        var grid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(Ui.PagePadding, 16, Ui.PagePadding, 48),
        };
        grid.Children.Add(stack);
        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Ui.PageBackground,
            Content = grid,
        };

        _importButton.Click += async (_, _) => await ImportBookmarksAsync();
        _refreshButton.Click += (_, _) => Refresh();
        Loaded += (_, _) =>
        {
            if (!_initialized)
            {
                _initialized = true;
                Refresh();
            }
        };
    }

    public void ApplySearch(string query)
    {
        _query = (query ?? "").Trim();
        Rebuild();
    }

    public Task RefreshAsync()
    {
        Refresh();
        return Task.CompletedTask;
    }

    public void Refresh()
    {
        _items = FavoritesStore.Load();
        if (!_initialized)
        {
            _initialized = true;
        }
        Rebuild();
    }

    private void Rebuild()
    {
        _generation++;
        _covers.Clear();
        _list.Children.Clear();

        var filtered = _items.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(_query))
        {
            filtered = filtered.Where(i =>
                i.Title.Contains(_query, StringComparison.OrdinalIgnoreCase)
                || i.Aid.Contains(_query, StringComparison.OrdinalIgnoreCase)
                || i.MetaLine.Contains(_query, StringComparison.OrdinalIgnoreCase)
                || i.Uploader.Contains(_query, StringComparison.OrdinalIgnoreCase)
            );
        }
        var shown = filtered.ToList();
        _count.Text = _items.Count == 0
            ? "0 个作品"
            : string.IsNullOrWhiteSpace(_query)
                ? $"{_items.Count} 个作品"
                : $"{shown.Count} / {_items.Count} 个作品";
        _emptyCard.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _list.Visibility = shown.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        var gen = _generation;
        foreach (var item in shown)
        {
            _list.Children.Add(BuildRow(item, gen));
        }
    }

    private FrameworkElement BuildRow(FavoriteItem item, int generation)
    {
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var coverFrame = new Border
        {
            Width = 62,
            Height = 86,
            CornerRadius = new CornerRadius(8),
            Background = Ui.AccentSoftBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new FontIcon
            {
                Glyph = "\uE8B9",
                FontSize = 22,
                Foreground = Ui.AccentTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var image = new Image
        {
            Stretch = Stretch.UniformToFill,
            Opacity = 0,
        };
        coverFrame.Child = image;
        Grid.SetColumn(coverFrame, 0);
        grid.Children.Add(coverFrame);
        if (!string.IsNullOrWhiteSpace(item.CoverUrl))
        {
            _covers[item.Aid] = image;
            _ = LoadCoverAsync(item, image, generation);
        }

        var text = new StackPanel
        {
            Spacing = 3,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var title = Ui.Text(item.Title, 14, bold: true);
        title.TextWrapping = TextWrapping.Wrap;
        title.MaxLines = 2;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        text.Children.Add(title);
        text.Children.Add(Ui.Secondary(item.MetaLine, 12));
        text.Children.Add(Ui.Secondary($"aid {item.Aid}", 11));
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var online = Ui.AccentButton("在线阅读");
        online.IsEnabled = !string.IsNullOrWhiteSpace(item.Aid);
        online.Click += async (_, _) => await OpenOnlineAsync(item, online);

        var download = Ui.SecondaryButton("下载");
        download.IsEnabled = !string.IsNullOrWhiteSpace(item.Aid);
        download.Click += async (_, _) => await OpenPreviewAsync(item, download);

        var remove = Ui.SecondaryButton("移除");
        remove.Click += (_, _) =>
        {
            FavoritesStore.Remove(item.Aid);
            _items = FavoritesStore.Load();
            Rebuild();
            Ui.ShowInfo(_info, "已从收藏夹移除。", InfoBarSeverity.Informational);
            (App.MainWindow as MainWindow)?.NotifyFavoritesChanged();
        };
        actions.Children.Add(online);
        actions.Children.Add(download);
        actions.Children.Add(remove);
        Grid.SetColumn(actions, 2);
        grid.Children.Add(actions);

        return Ui.Card(grid, 14);
    }

    private async Task LoadCoverAsync(FavoriteItem item, Image image, int generation)
    {
        var coverUrl = item.CoverUrl;
        if (string.IsNullOrWhiteSpace(coverUrl))
        {
            return;
        }
        try
        {
            var bytes = await RemoteImageCache.GetAsync(
                coverUrl,
                item.Url,
                CancellationToken.None
            );
            if (bytes is not { Length: > 0 } || generation != _generation)
            {
                return;
            }
            image.Source = await Ui.CreateBitmapAsync(bytes, 140);
            image.Opacity = 1;
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("favorite-cover", ex);
        }
    }

    private async Task OpenOnlineAsync(FavoriteItem item, Button button)
    {
        if (App.MainWindow is not MainWindow main)
        {
            return;
        }
        button.IsEnabled = false;
        Ui.ShowInfo(_info, "正在获取在线页面…", InfoBarSeverity.Informational);
        try
        {
            await main.OpenOnlineReaderAsync(
                item.Aid,
                item.Title,
                item.Url,
                Math.Max(0, item.LastPage)
            );
            Ui.ShowInfo(_info, "已打开在线阅读窗口。", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, "在线阅读失败：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private async Task OpenPreviewAsync(FavoriteItem item, Button button)
    {
        if (App.MainWindow is not MainWindow main)
        {
            return;
        }
        button.IsEnabled = false;
        Ui.ShowInfo(_info, "正在加载作品详情…", InfoBarSeverity.Informational);
        try
        {
            var album = await AppServices.Instance.Client.GetPreviewAsync(item.Url);
            main.ShowPreview(album);
        }
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, "加载作品详情失败：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private async Task ImportBookmarksAsync()
    {
        if (App.MainWindow == null)
        {
            return;
        }
        _importButton.IsEnabled = false;
        try
        {
            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.Downloads,
            };
            picker.FileTypeFilter.Add(".html");
            picker.FileTypeFilter.Add(".htm");
            picker.FileTypeFilter.Add(".txt");
            WinRT.Interop.InitializeWithWindow.Initialize(
                picker,
                WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow)
            );
            var file = await picker.PickSingleFileAsync();
            if (file == null)
            {
                return;
            }

            var result = BookmarkParser.ParseFileWithStats(file.Path);
            if (result.Items.Count == 0)
            {
                Ui.ShowInfo(_info, "文件里没有找到 wnacg 作品链接。", InfoBarSeverity.Warning);
                return;
            }

            Ui.ShowInfo(
                _info,
                $"正在把 {result.Items.Count} 条书签加入收藏夹…",
                InfoBarSeverity.Informational
            );
            var added = await FavoritesStore.ImportAsync(result.Items);
            _items = FavoritesStore.Load();
            Rebuild();
            Ui.ShowInfo(
                _info,
                added > 0
                    ? $"已从 {file.Name} 导入 {added} 个作品到收藏夹。"
                    : "这些书签已经在收藏夹里了。",
                InfoBarSeverity.Success
            );
            (App.MainWindow as MainWindow)?.NotifyFavoritesChanged();
        }
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, "导入书签失败：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            _importButton.IsEnabled = true;
        }
    }
}
