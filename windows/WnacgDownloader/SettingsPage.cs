using System.Diagnostics;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;
using WnacgDownloader.Core;

namespace WnacgDownloader;

public sealed class SettingsPage : Page
{
    private readonly TextBox _dirBox = Ui.Input();
    private readonly ComboBox _modeBox = new()
    {
        ItemsSource = new List<string> { "系统代理", "DoH 直连" },
        SelectedIndex = 0,
        Width = 180,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    private readonly CheckBox _customPortBox = Ui.CheckBox("使用自定义代理端口（127.0.0.1）");

    private readonly NumberBox _portBox = new()
    {
        Minimum = 1,
        Maximum = 65535,
        SmallChange = 1,
        Value = 7890,
        Width = 150,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
    };

    private readonly TextBox _dohBox = Ui.Input();
    private readonly NumberBox _concurrencyBox = new()
    {
        Minimum = 1,
        Maximum = 12,
        SmallChange = 1,
        Value = 4,
        Width = 150,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
    };

    private readonly CheckBox _zipBox = Ui.CheckBox("下载完成后额外打包一份 ZIP", true);
    private readonly CheckBox _pdfBox = Ui.CheckBox("下载完成后生成 PDF（每页一张原图）", true);

    private readonly ComboBox _languageBox = new()
    {
        ItemsSource = new List<string> { "全部作品", "仅翻译", "仅日语" },
        SelectedIndex = 0,
        Width = 180,
        HorizontalAlignment = HorizontalAlignment.Left,
    };
    private readonly CheckBox _hideAiBox = Ui.CheckBox(
        "屏蔽 AI 生成作品（按标题中的 AI 标记识别）"
    );
    private readonly TextBox _blockTagBox = Ui.Input("输入要屏蔽的标签，如 NTR、触手");
    private readonly StackPanel _blockedTagsPanel = new() { Spacing = 6 };
    private readonly List<string> _blockedTags = new();

    private readonly InfoBar _info = Ui.Info();

    public SettingsPage()
    {
        NavigationCacheMode = NavigationCacheMode.Required;

        var save = Ui.AccentButton("保存设置");
        save.Click += (_, _) => Save();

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
            Ui.PageHeader("设置", save)
        );

        stack.Children.Add(BuildDirectoryCard());
        stack.Children.Add(BuildNetworkCard());
        stack.Children.Add(BuildDownloadCard());
        stack.Children.Add(BuildContentCard());
        stack.Children.Add(BuildAboutCard());
        stack.Children.Add(_info);

        page.Children.Add(stack);
        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Ui.PageBackground,
            Content = page,
        };

        _modeBox.SelectionChanged += (_, _) => UpdateNetworkControls();
        _customPortBox.Checked += (_, _) => UpdateNetworkControls();
        _customPortBox.Unchecked += (_, _) => UpdateNetworkControls();
        LoadSettings();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadSettings();
    }

    private FrameworkElement BuildDirectoryCard()
    {
        var dirRow = new Grid { ColumnSpacing = 8 };
        dirRow.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var browse = Ui.SecondaryButton("浏览…");
        browse.Click += async (_, _) => await PickFolderAsync();
        Grid.SetColumn(_dirBox, 0);
        Grid.SetColumn(browse, 1);
        dirRow.Children.Add(_dirBox);
        dirRow.Children.Add(browse);

        return new SettingsCard
        {
            Header = "下载目录",
            Description = "每部作品会在这里创建同名文件夹；勾选 ZIP 时还会生成同名 .zip。",
            HeaderIcon = new FontIcon { Glyph = "\uE8B7" },
            Content = dirRow,
        };
    }

    private FrameworkElement BuildNetworkCard()
    {
        var stack = new StackPanel { Spacing = 12 };

        var modeRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };
        modeRow.Children.Add(Ui.Text("连接方式", 13));
        modeRow.Children.Add(_modeBox);
        stack.Children.Add(modeRow);
        stack.Children.Add(_customPortBox);
        stack.Children.Add(_portBox);

        var dohLabel = Ui.Text("DoH 端点", 13, bold: true);
        stack.Children.Add(dohLabel);
        stack.Children.Add(_dohBox);
        stack.Children.Add(
            Ui.Secondary("地址中的 {host} 会被替换为域名，例如 doh.pub 或 AliDNS；默认会并行兜底多个 DoH。", 12)
        );

        return new SettingsCard
        {
            Header = "网络",
            Description = "系统代理使用 Windows 系统代理；DoH 直连通过 DoH 解析真实 IP。",
            HeaderIcon = new FontIcon { Glyph = "\uE774" },
            ContentAlignment = ContentAlignment.Vertical,
            Content = stack,
        };
    }

    private FrameworkElement BuildDownloadCard()
    {
        var stack = new StackPanel { Spacing = 12 };

        var concurrencyRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };
        concurrencyRow.Children.Add(Ui.Text("图片并发数", 13));
        concurrencyRow.Children.Add(_concurrencyBox);
        stack.Children.Add(concurrencyRow);
        stack.Children.Add(_zipBox);
        stack.Children.Add(_pdfBox);

        return new SettingsCard
        {
            Header = "下载",
            Description = "并发数越高越快，但站点压力也更大。",
            HeaderIcon = new FontIcon { Glyph = "\uE896" },
            ContentAlignment = ContentAlignment.Vertical,
            Content = stack,
        };
    }

    private FrameworkElement BuildContentCard()
    {
        var stack = new StackPanel { Spacing = 12 };

        var languageRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };
        languageRow.Children.Add(Ui.Text("语言筛选", 13));
        languageRow.Children.Add(_languageBox);
        stack.Children.Add(languageRow);

        stack.Children.Add(_hideAiBox);

        var addRow = new Grid { ColumnSpacing = 8 };
        addRow.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var addTag = Ui.SecondaryButton("添加标签");
        addTag.Click += (_, _) => AddBlockedTag();
        Grid.SetColumn(_blockTagBox, 0);
        Grid.SetColumn(addTag, 1);
        addRow.Children.Add(_blockTagBox);
        addRow.Children.Add(addTag);
        stack.Children.Add(Ui.Text("屏蔽标签", 13, bold: true));
        stack.Children.Add(addRow);
        stack.Children.Add(
            Ui.Secondary("标题或分类中包含这些关键词的作品会被隐藏；支持多个标签。", 12)
        );
        stack.Children.Add(_blockedTagsPanel);

        return new SettingsCard
        {
            Header = "内容筛选",
            Description = "按语言、AI 标记和自定义标签隐藏不想看到的作品；在线阅读和本地作品库通用。",
            HeaderIcon = new FontIcon { Glyph = "\uE71C" },
            ContentAlignment = ContentAlignment.Vertical,
            Content = stack,
        };
    }

    private void AddBlockedTag()
    {
        var tag = (_blockTagBox.Text ?? "").Trim();
        if (tag.Length == 0)
        {
            return;
        }
        if (tag.Length > 40)
        {
            tag = tag[..40];
        }
        if (!_blockedTags.Any(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase)))
        {
            _blockedTags.Add(tag);
        }
        _blockTagBox.Text = "";
        RebuildBlockedTags();
    }

    private void RebuildBlockedTags()
    {
        _blockedTagsPanel.Children.Clear();
        if (_blockedTags.Count == 0)
        {
            _blockedTagsPanel.Children.Add(Ui.Secondary("还没有屏蔽标签。", 12));
            return;
        }
        foreach (var tag in _blockedTags.ToList())
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
            };
            row.Children.Add(Ui.Pill(tag));
            var remove = Ui.SecondaryButton("移除");
            remove.Click += (_, _) =>
            {
                _blockedTags.RemoveAll(x =>
                    string.Equals(x, tag, StringComparison.OrdinalIgnoreCase)
                );
                RebuildBlockedTags();
            };
            row.Children.Add(remove);
            _blockedTagsPanel.Children.Add(row);
        }
    }

    private FrameworkElement BuildAboutCard()
    {
        var stack = new StackPanel { Spacing = 10 };

        var versionRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        versionRow.Children.Add(Ui.Text("版本", 13));
            versionRow.Children.Add(Ui.Pill("v1.0.34", accent: true));
        stack.Children.Add(versionRow);
        stack.Children.Add(
            Ui.Secondary("如果下载中途停止或窗口异常，可打开日志查看详细信息。", 12)
        );

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
        };
        var openLog = Ui.SecondaryButton("打开日志");
        openLog.Click += (_, _) => OpenPath(AppDiagnostics.LogPath);
        var openData = Ui.SecondaryButton("打开数据目录");
        openData.Click += (_, _) =>
            OpenPath(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WnacgDownloader"
            ));
        buttons.Children.Add(openLog);
        buttons.Children.Add(openData);
        stack.Children.Add(buttons);

        return new SettingsCard
        {
            Header = "关于",
            Description = "Yomio · Windows 桌面版",
            HeaderIcon = new FontIcon { Glyph = "\uE946" },
            ContentAlignment = ContentAlignment.Vertical,
            Content = stack,
        };
    }

    private void OpenPath(string path)
    {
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
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, "打开失败：" + ex.Message, InfoBarSeverity.Error);
        }
    }

    private void LoadSettings()
    {
        var settings = AppServices.Instance.Settings;
        _dirBox.Text = settings.DownloadDirectory;
        _modeBox.SelectedIndex = settings.NetworkMode == NetworkMode.Doh ? 1 : 0;
        _customPortBox.IsChecked = settings.UseCustomProxyPort;
        _portBox.Value = settings.ProxyPort;
        _dohBox.Text = settings.DohEndpoint;
        _concurrencyBox.Value = settings.ImageConcurrency;
        _zipBox.IsChecked = settings.CreateZip;
        _pdfBox.IsChecked = settings.CreatePdf;
        _languageBox.SelectedIndex = settings.LanguageFilter switch
        {
            ContentFilter.Translated => 1,
            ContentFilter.Japanese => 2,
            _ => 0,
        };
        _hideAiBox.IsChecked = settings.HideAI;
        _blockedTags.Clear();
        _blockedTags.AddRange(settings.BlockedTags ?? new List<string>());
        RebuildBlockedTags();
        UpdateNetworkControls();
    }

    private void UpdateNetworkControls()
    {
        var systemProxyMode = _modeBox.SelectedIndex == 0;
        _customPortBox.IsEnabled = systemProxyMode;
        _portBox.IsEnabled = systemProxyMode && _customPortBox.IsChecked == true;
    }

    private async Task PickFolderAsync()
    {
        try
        {
            var picker = new FolderPicker
            {
                SuggestedStartLocation = PickerLocationId.Downloads,
            };
            picker.FileTypeFilter.Add("*");
            if (App.MainWindow != null)
            {
                WinRT.Interop.InitializeWithWindow.Initialize(
                    picker,
                    WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow)
                );
            }

            var folder = await picker.PickSingleFolderAsync();
            if (folder != null)
            {
                _dirBox.Text = folder.Path;
            }
        }
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, "选择目录失败：" + ex.Message, InfoBarSeverity.Error);
        }
    }

    private void Save()
    {
        try
        {
            var directory = SettingsStore.Expand(_dirBox.Text ?? "");
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new InvalidOperationException("下载目录不能为空。");
            }

            Directory.CreateDirectory(directory);
            var settings = new AppSettings
            {
                DownloadDirectory = directory,
                NetworkMode = _modeBox.SelectedIndex == 1
                    ? NetworkMode.Doh
                    : NetworkMode.SystemProxy,
                UseCustomProxyPort = _customPortBox.IsChecked == true,
                ProxyPort = (int)Math.Clamp(_portBox.Value, 1, 65535),
                DohEndpoint = string.IsNullOrWhiteSpace(_dohBox.Text)
                    ? new AppSettings().DohEndpoint
                    : _dohBox.Text.Trim(),
                ImageConcurrency = (int)Math.Clamp(_concurrencyBox.Value, 1, 12),
                CreateZip = _zipBox.IsChecked == true,
                CreatePdf = _pdfBox.IsChecked == true,
                LibraryGridView = AppServices.Instance.Settings.LibraryGridView,
                LanguageFilter = _languageBox.SelectedIndex switch
                {
                    1 => ContentFilter.Translated,
                    2 => ContentFilter.Japanese,
                    _ => ContentFilter.All,
                },
                HideAI = _hideAiBox.IsChecked == true,
                BlockedTags = _blockedTags.ToList(),
            };
            AppServices.Instance.SaveSettings(settings);
            _dirBox.Text = directory;
            Ui.ShowInfo(_info, "设置已保存，新的网络配置已生效。", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            Ui.ShowInfo(_info, "保存失败：" + ex.Message, InfoBarSeverity.Error);
        }
    }
}
