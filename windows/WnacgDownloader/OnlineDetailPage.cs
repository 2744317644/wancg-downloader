using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WnacgDownloader.Core;

namespace WnacgDownloader;

/// <summary>
/// iOS-style detail page for an online work. Shows the cover, metadata and
/// tags (tags are clickable and search the online page), plus read / favorite
/// / download actions. Local library items keep using the library list.
/// </summary>
public sealed class OnlineDetailPage : Page
{
    private readonly HomeAlbum _album;
    private readonly Action _onBack;
    private readonly Action<string>? _onTagSearch;

    private readonly TextBlock _titleBlock = Ui.Text("", 24, bold: true);
    private readonly StackPanel _pillHost = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
    };
    private readonly StackPanel _metaStack = new() { Spacing = 6 };
    private readonly TextBlock _pagesText = Ui.Text("", 13);
    private readonly TextBlock _uploaderText = Ui.Text("", 13);
    private readonly TextBlock _uploadedText = Ui.Text("", 13);
    private readonly TextBlock _aidText = Ui.Text("", 13);
    private readonly StackPanel _tagsBlock = new() { Spacing = 8 };
    private readonly StackPanel _tagRow = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
    };
    private readonly StackPanel _loadingRow = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private readonly Button _readButton = Ui.AccentButton("在线阅读");
    private readonly Button _favoriteButton = Ui.SecondaryButton("收藏");
    private readonly Button _downloadButton = Ui.SecondaryButton("下载到本地");
    private readonly InfoBar _info = Ui.Info();
    private readonly Image _coverImage = new()
    {
        Stretch = Stretch.UniformToFill,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Stretch,
    };

    private AlbumPreview _current;
    private bool _started;

    public OnlineDetailPage(
        HomeAlbum album,
        Action onBack,
        Action<string>? onTagSearch = null
    )
    {
        _album = album;
        _onBack = onBack;
        _onTagSearch = onTagSearch;
        _current = new AlbumPreview
        {
            Aid = album.Aid,
            Title = album.Title,
            CoverUrl = album.CoverUrl,
            Pages = album.Pages,
            PageUrl = string.IsNullOrWhiteSpace(album.PageUrl)
                ? $"https://www.wnacg.com/photos-index-aid-{album.Aid}.html"
                : album.PageUrl,
            Uploaded = album.Date,
        };

        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Disabled;

        var back = Ui.SecondaryButton("← 返回");
        back.Click += (_, _) => _onBack();
        var top = new Grid { ColumnSpacing = 12 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        var topHint = Ui.Secondary("在线作品详情", 12);
        topHint.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(back, 0);
        Grid.SetColumn(topHint, 1);
        top.Children.Add(back);
        top.Children.Add(topHint);

        // Cover.
        var coverPlaceholder = new FontIcon
        {
            Glyph = "\uE8F1",
            FontSize = 36,
            Foreground = Ui.TextSecondaryBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var coverHost = new Grid();
        coverHost.Children.Add(coverPlaceholder);
        coverHost.Children.Add(_coverImage);
        var coverBorder = new Border
        {
            Width = 200,
            Height = 267,
            CornerRadius = new CornerRadius(14),
            Background = Ui.AccentSoftBrush,
            VerticalAlignment = VerticalAlignment.Top,
            Child = coverHost,
        };

        // Title + metadata.
        _titleBlock.TextWrapping = TextWrapping.Wrap;
        _titleBlock.MaxLines = 4;
        _titleBlock.TextTrimming = TextTrimming.CharacterEllipsis;
        _titleBlock.Text = _current.Title;

        _metaStack.Children.Add(MetaRow("\uE8A5", _pagesText));
        _metaStack.Children.Add(MetaRow("\uE77B", _uploaderText));
        _metaStack.Children.Add(MetaRow("\uE787", _uploadedText));
        _metaStack.Children.Add(MetaRow("\uE8D7", _aidText));

        _tagsBlock.Children.Add(Ui.Text("标签", 13, bold: true));
        _tagsBlock.Children.Add(
            new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollMode = ScrollMode.Enabled,
                VerticalScrollMode = ScrollMode.Disabled,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = _tagRow,
            }
        );
        _tagsBlock.Visibility = Visibility.Collapsed;

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 4, 0, 0),
        };
        _readButton.Click += async (_, _) => await OpenOnlineAsync();
        _favoriteButton.Click += (_, _) => ToggleFavorite();
        _downloadButton.Click += async (_, _) => await DownloadAsync();
        actions.Children.Add(_readButton);
        actions.Children.Add(_favoriteButton);
        actions.Children.Add(_downloadButton);

        var ring = new ProgressRing
        {
            IsActive = true,
            Width = 20,
            Height = 20,
        };
        _loadingRow.Children.Add(ring);
        _loadingRow.Children.Add(Ui.Secondary("正在加载详情…", 12));

        var infoStack = new StackPanel { Spacing = 12 };
        infoStack.Children.Add(_pillHost);
        infoStack.Children.Add(_titleBlock);
        infoStack.Children.Add(_metaStack);
        infoStack.Children.Add(_tagsBlock);
        infoStack.Children.Add(actions);
        infoStack.Children.Add(_loadingRow);
        infoStack.Children.Add(_info);

        var body = new Grid { ColumnSpacing = 24 };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        Grid.SetColumn(coverBorder, 0);
        Grid.SetColumn(infoStack, 1);
        body.Children.Add(coverBorder);
        body.Children.Add(infoStack);

        var card = new Border
        {
            Padding = new Thickness(24),
            CornerRadius = new CornerRadius(18),
            Background = Ui.CardBackground,
            BorderBrush = Ui.CardBorderBrush,
            BorderThickness = new Thickness(1),
            Child = body,
        };

        var stack = new StackPanel
        {
            Spacing = 16,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        stack.Children.Add(top);
        stack.Children.Add(card);

        var page = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(Ui.PagePadding, 16, Ui.PagePadding, 48),
        };
        page.Children.Add(stack);
        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Ui.PageBackground,
            Content = page,
        };

        ApplyPreview(_current, initial: true);
        Loaded += async (_, _) =>
        {
            if (_started)
            {
                return;
            }
            _started = true;
            await LoadPreviewAsync();
        };
    }

    private static StackPanel MetaRow(string glyph, TextBlock value)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(
            new FontIcon
            {
                Glyph = glyph,
                FontSize = 12,
                Foreground = Ui.TextSecondaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
            }
        );
        value.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(value);
        return row;
    }

    private async Task LoadPreviewAsync()
    {
        try
        {
            var preview = await AppServices.Instance.Client.GetPreviewAsync(_album.Aid);
            if (string.IsNullOrWhiteSpace(preview.Title))
            {
                preview.Title = _album.Title;
            }
            if (string.IsNullOrWhiteSpace(preview.PageUrl))
            {
                preview.PageUrl = _current.PageUrl;
            }
            if (string.IsNullOrWhiteSpace(preview.CoverUrl))
            {
                preview.CoverUrl = _album.CoverUrl;
            }
            _current = preview;
            ApplyPreview(preview, initial: false);
            if (FavoritesStore.Contains(preview.Aid))
            {
                FavoritesStore.AddOrUpdate(FavoritesStore.FromAlbum(preview));
            }
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("online-detail", ex);
            _loadingRow.Visibility = Visibility.Collapsed;
            Ui.ShowInfo(_info, "详情加载失败：" + ex.Message, InfoBarSeverity.Error);
        }
    }

    private void ApplyPreview(AlbumPreview preview, bool initial)
    {
        _titleBlock.Text = preview.Title;

        _pillHost.Children.Clear();
        if (!string.IsNullOrWhiteSpace(preview.Category))
        {
            _pillHost.Children.Add(Ui.Pill(preview.Category, accent: true));
        }

        _pagesText.Text =
            preview.Pages is int pages && pages > 0 ? $"共 {pages} 页" : "";
        _pagesText.Visibility = _pagesText.Text.Length > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        _uploaderText.Text = preview.Uploader;
        _uploaderText.Visibility = preview.Uploader.Length > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        _uploadedText.Text = preview.Uploaded;
        _uploadedText.Visibility = preview.Uploaded.Length > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        _aidText.Text = string.IsNullOrWhiteSpace(preview.Aid) ? "" : $"aid {preview.Aid}";
        _aidText.Visibility = _aidText.Text.Length > 0
            ? Visibility.Visible
            : Visibility.Collapsed;

        _tagRow.Children.Clear();
        foreach (var rawTag in preview.Tags)
        {
            var tag = rawTag.Trim();
            if (tag.Length == 0)
            {
                continue;
            }

            var button = new Button
            {
                Content = tag,
                Padding = new Thickness(10, 4, 10, 5),
                CornerRadius = new CornerRadius(14),
                Background = Ui.AccentSoftBrush,
                BorderThickness = new Thickness(0),
                FontSize = 12,
            };
            AutomationProperties.SetName(button, "标签：" + tag);
            button.Click += (_, _) => _onTagSearch?.Invoke(tag);
            _tagRow.Children.Add(button);
        }
        _tagsBlock.Visibility = _tagRow.Children.Count > 0
            ? Visibility.Visible
            : Visibility.Collapsed;

        UpdateFavoriteButton();
        if (!initial)
        {
            _loadingRow.Visibility = Visibility.Collapsed;
        }

        if (!string.IsNullOrWhiteSpace(preview.CoverUrl))
        {
            _ = LoadCoverAsync(preview.CoverUrl);
        }
    }

    private async Task LoadCoverAsync(string url)
    {
        try
        {
            var bytes = await RemoteImageCache.GetAsync(url, HomeParser.BaseUrl);
            if (bytes == null)
            {
                return;
            }
            _coverImage.Source = await Ui.CreateBitmapAsync(bytes, 700);
        }
        catch
        {
            // Keep the placeholder; cover failures should not break the page.
        }
    }

    private void UpdateFavoriteButton()
    {
        var saved = !string.IsNullOrWhiteSpace(_current.Aid)
            && FavoritesStore.Contains(_current.Aid);
        _favoriteButton.Content = saved ? "已收藏" : "收藏";
        _favoriteButton.IsEnabled = !string.IsNullOrWhiteSpace(_current.Aid);
    }

    private void ToggleFavorite()
    {
        if (string.IsNullOrWhiteSpace(_current.Aid))
        {
            return;
        }
        if (FavoritesStore.Contains(_current.Aid))
        {
            FavoritesStore.Remove(_current.Aid);
            Ui.ShowInfo(_info, "已从收藏夹移除。", InfoBarSeverity.Informational);
        }
        else
        {
            FavoritesStore.AddOrUpdate(FavoritesStore.FromAlbum(_current));
            Ui.ShowInfo(
                _info,
                "已加入收藏夹，可在「收藏」里在线阅读。",
                InfoBarSeverity.Success
            );
        }
        UpdateFavoriteButton();
        if (App.MainWindow is MainWindow main)
        {
            main.NotifyFavoritesChanged();
        }
    }

    private async Task OpenOnlineAsync()
    {
        if (App.MainWindow is not MainWindow main)
        {
            return;
        }
        _readButton.IsEnabled = false;
        Ui.ShowInfo(_info, "正在获取在线页面…", InfoBarSeverity.Informational);
        try
        {
            await main.OpenOnlineReaderAsync(
                _current.Aid,
                _current.Title,
                _current.PageUrl,
                0
            );
        }
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, "在线阅读失败：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            _readButton.IsEnabled = true;
        }
    }

    private async Task DownloadAsync()
    {
        _downloadButton.IsEnabled = false;
        Ui.ShowInfo(_info, "正在准备下载…", InfoBarSeverity.Informational);
        try
        {
            var settings = AppServices.Instance.Settings;
            var existing = await ExistingDownloadService.FindAsync(
                settings,
                _current.Aid,
                _current.Title
            );
            if (existing != null)
            {
                Ui.ShowInfo(
                    _info,
                    "本地已存在，已跳过：" + existing.Title,
                    InfoBarSeverity.Informational
                );
                return;
            }
            var folder = await AppServices.Instance.Downloader.DownloadAsync(
                _current,
                settings
            );
            Ui.ShowInfo(_info, "下载完成：" + folder, InfoBarSeverity.Success);
            if (App.MainWindow is MainWindow main)
            {
                main.NotifyDownloadCompleted();
            }
        }
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, "下载失败：" + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            _downloadButton.IsEnabled = true;
        }
    }
}
