using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WnacgDownloader.Core;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace WnacgDownloader;

/// <summary>
/// Immersive vertical (webtoon-style) reader in a separate, portrait window.
/// Pages are lazy-loaded around the viewport and unloaded when far away, so
/// long albums do not keep every decoded page in memory.
/// </summary>
public sealed class ReaderWindow : Window
{
    private const double SidePadding = 22;
    private const double TopPadding = 12;
    private const double BottomPadding = 26;
    private const double PageGap = 8;
    private const double PlaceholderRatio = 1.42;
    private const double AutoSpeedMin = 0.3;
    private const double AutoSpeedMax = 4.0;
    private const double AutoSpeedStep = 0.1;
    private const double AutoBaseDipsPerSecond = 60;
    private const VirtualKey OemPlusKey = (VirtualKey)187;
    private const VirtualKey OemMinusKey = (VirtualKey)189;

    private static readonly Color BgColor = Color.FromArgb(255, 8, 10, 15);
    private static readonly Color BarColor = Color.FromArgb(255, 14, 17, 24);
    private static readonly Color PageColor = Color.FromArgb(255, 18, 21, 29);
    private static readonly Color PageBorderColor = Color.FromArgb(255, 34, 40, 54);
    private static readonly Color TextColor = Color.FromArgb(255, 240, 243, 250);
    private static readonly Color MutedColor = Color.FromArgb(255, 150, 160, 180);
    private static readonly Color HoverColor = Color.FromArgb(255, 34, 40, 54);
    private static readonly Color PressedColor = Color.FromArgb(255, 44, 52, 70);
    private static readonly Color ChipColor = Color.FromArgb(255, 24, 29, 41);

    private readonly LibraryItem? _item;
    private readonly string? _onlineAid;
    private readonly string? _onlineTitle;
    private readonly string _onlineReferer;
    private readonly Action<int>? _onlineProgress;
    private readonly bool _isOnline;
    private readonly string _formatText;
    private readonly Action _onClosed;
    private readonly List<string> _images;
    private readonly List<PageSlot> _slots = new();
    private readonly double[] _aspects;
    private readonly bool[] _loaded;
    private readonly bool[] _loading;

    private readonly ScrollViewer _scroll = new();
    private readonly StackPanel _stack = new() { Spacing = PageGap };
    private readonly TextBlock _titleText = new();
    private readonly TextBlock _metaText = new();
    private readonly TextBlock _pageLabel = new();
    private readonly DispatcherQueueTimer _saveTimer;
    private readonly DispatcherQueueTimer _autoTimer;

    private int _currentIndex;
    private readonly int _startIndex;
    private bool _positioned;
    private bool _closed;
    private bool _didResize;
    private double _pageWidth = 680;
    private double _scale = 1;
    private IntPtr _hwnd;
    private readonly CancellationTokenSource _lifetime = new();
    private Button? _autoButton;
    private Border? _autoPanel;
    private Slider? _autoSlider;
    private TextBlock? _autoSpeedLabel;
    private bool _autoScrolling;
    private double _autoSpeed = 1.0;
    private long _autoLastTick;

    private sealed class PageSlot
    {
        public required Border Root { get; init; }
        public required Image Image { get; init; }
        public required ProgressRing Ring { get; init; }
        public required TextBlock Error { get; init; }
        public required int Index { get; init; }
    }

    public ReaderWindow(LibraryItem item, Action onClosed)
        : this(item, null, null, null, 0, null, onClosed, null)
    {
    }

    /// <summary>
    /// Online reader: pages are remote image URLs fetched through the same
    /// WnacgClient/DoH pipeline as downloads. Progress is reported back to the
    /// favorites entry so online reading resumes where it stopped.
    /// </summary>
    public ReaderWindow(
        string aid,
        string title,
        IReadOnlyList<string> pageUrls,
        int startIndex,
        string referer,
        Action onClosed,
        Action<int>? onProgress = null
    )
        : this(null, aid, title, pageUrls, startIndex, referer, onClosed, onProgress)
    {
    }

    private ReaderWindow(
        LibraryItem? item,
        string? onlineAid,
        string? onlineTitle,
        IReadOnlyList<string>? onlinePages,
        int onlineStartIndex,
        string? onlineReferer,
        Action onClosed,
        Action<int>? onlineProgress
    )
    {
        _item = item;
        _onlineAid = onlineAid;
        _onlineTitle = onlineTitle;
        _isOnline = onlineAid != null;
        _onlineReferer =
            onlineReferer
            ?? (onlineAid == null
                ? ""
                : $"https://www.wnacg.com/photos-index-aid-{onlineAid}.html");
        _onlineProgress = onlineProgress;
        _formatText = item?.FormatText ?? "在线浏览";
        _onClosed = onClosed;
        _images = item != null
            ? LibraryStore.GetLocalImages(item)
            : (onlinePages?.ToList() ?? new List<string>());
        var initialPage = item != null ? item.LastPage : onlineStartIndex;
        _startIndex = Math.Clamp(initialPage, 0, Math.Max(0, _images.Count - 1));
        _currentIndex = _startIndex;
        _aspects = new double[_images.Count];
        _loaded = new bool[_images.Count];
        _loading = new bool[_images.Count];

        Title = item?.Title ?? onlineTitle ?? "在线阅读";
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
            _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WindowSizing.Apply(_hwnd, 560, 640);
            ResizePortrait(_hwnd);
            Activated += (_, _) =>
            {
                if (_didResize)
                {
                    return;
                }

                _didResize = true;
                ResizePortrait(_hwnd);
            };
        }
        catch
        {
            // Window sizing is best-effort.
        }

        var titleBar = BuildTitleBar(out var titleBarElement);
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(titleBarElement);

        var root = new Grid
        {
            Background = new SolidColorBrush(BgColor),
            RequestedTheme = ElementTheme.Dark,
        };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        _stack.Background = new SolidColorBrush(BgColor);
        _stack.HorizontalAlignment = HorizontalAlignment.Stretch;

        _scroll.Content = new Border
        {
            Padding = new Thickness(SidePadding, TopPadding, SidePadding, BottomPadding),
            Child = _stack,
            Background = new SolidColorBrush(BgColor),
        };
        _scroll.Background = new SolidColorBrush(BgColor);
        _scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _scroll.HorizontalScrollMode = ScrollMode.Disabled;
        _scroll.VerticalScrollMode = ScrollMode.Enabled;
        _scroll.ZoomMode = ZoomMode.Disabled;
        _scroll.IsTabStop = true;

        Grid.SetRow(titleBar, 0);
        Grid.SetRow(_scroll, 1);
        root.Children.Add(titleBar);
        root.Children.Add(_scroll);
        _autoPanel = BuildAutoPanel();
        Grid.SetRow(_autoPanel, 1);
        root.Children.Add(_autoPanel);
        Content = root;

        BuildPages();
        UpdateChrome();

        _scroll.SizeChanged += (_, _) =>
        {
            var width = _scroll.ActualWidth - SidePadding * 2;
            if (width > 120)
            {
                _pageWidth = width;
                foreach (var slot in _slots)
                {
                    UpdateHeight(slot);
                }
            }
        };
        _scroll.ViewChanged += OnViewChanged;
        root.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown), true);

        _saveTimer = DispatcherQueue.CreateTimer();
        _saveTimer.Interval = TimeSpan.FromMilliseconds(450);
        _saveTimer.IsRepeating = false;
        _saveTimer.Tick += (_, _) => SaveProgress();

        _autoTimer = DispatcherQueue.CreateTimer();
        _autoTimer.Interval = TimeSpan.FromMilliseconds(16);
        _autoTimer.IsRepeating = true;
        _autoTimer.Tick += OnAutoTick;

        Closed += (_, _) => OnClosedInternal();
        root.Loaded += async (_, _) =>
        {
            _scroll.Focus(FocusState.Programmatic);
            await PositionInitialAsync();
        };
    }

    private Grid BuildTitleBar(out FrameworkElement titleBarElement)
    {
        var bar = new Grid
        {
            Height = 48,
            Background = new SolidColorBrush(BarColor),
            Padding = new Thickness(12, 0, 150, 0),
            ColumnSpacing = 10,
        };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var back = MakeButton("\uE72B", "返回作品库");
        back.Width = 34;
        back.Height = 34;
        back.Click += (_, _) => Close();
        Grid.SetColumn(back, 0);
        bar.Children.Add(back);

        var titleStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 1,
            Margin = new Thickness(2, 0, 0, 0),
        };
        _titleText.Text = _item?.Title ?? _onlineTitle ?? "在线阅读";
        _titleText.FontSize = 14;
        _titleText.FontWeight = FontWeights.SemiBold;
        _titleText.Foreground = new SolidColorBrush(TextColor);
        _titleText.MaxLines = 1;
        _titleText.TextTrimming = TextTrimming.CharacterEllipsis;
        _metaText.FontSize = 11;
        _metaText.Foreground = new SolidColorBrush(MutedColor);
        _metaText.MaxLines = 1;
        _metaText.TextTrimming = TextTrimming.CharacterEllipsis;
        titleStack.Children.Add(_titleText);
        titleStack.Children.Add(_metaText);
        Grid.SetColumn(titleStack, 1);
        bar.Children.Add(titleStack);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var pageChip = new Border
        {
            Background = new SolidColorBrush(ChipColor),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10, 5, 10, 5),
            VerticalAlignment = VerticalAlignment.Center,
            Child = _pageLabel,
        };
        _pageLabel.FontSize = 12;
        _pageLabel.FontWeight = FontWeights.SemiBold;
        _pageLabel.Foreground = new SolidColorBrush(TextColor);
        actions.Children.Add(pageChip);

        var auto = MakeButton("\uE768", "自动下滑 (A)");
        auto.Click += (_, _) => SetAutoScroll(!_autoScrolling);
        AutomationProperties.SetAutomationId(auto, "AutoScrollButton");
        _autoButton = auto;
        actions.Children.Add(auto);

        if (!_isOnline)
        {
            var folder = MakeButton("\uE838", "打开文件夹");
            folder.Click += (_, _) => OpenFolder();
            actions.Children.Add(folder);

            if (!string.IsNullOrWhiteSpace(_item?.PdfPath))
            {
                var pdf = MakeButton("\uE7C5", "打开 PDF");
                pdf.Click += (_, _) => OpenFile(_item!.PdfPath);
                actions.Children.Add(pdf);
            }
        }

        Grid.SetColumn(actions, 2);
        bar.Children.Add(actions);
        titleBarElement = bar;
        return bar;
    }

    private Border BuildAutoPanel()
    {
        var speedLabel = new TextBlock
        {
            Text = "1.0×",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextColor),
            Width = 38,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _autoSpeedLabel = speedLabel;

        var slider = new Slider
        {
            Minimum = AutoSpeedMin,
            Maximum = AutoSpeedMax,
            StepFrequency = AutoSpeedStep,
            Value = _autoSpeed,
            Width = 112,
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            IsThumbToolTipEnabled = true,
        };
        AutomationProperties.SetName(slider, "自动下滑速度");
        AutomationProperties.SetAutomationId(slider, "AutoScrollSpeed");
        slider.ValueChanged += (_, e) =>
        {
            _autoSpeed = Math.Clamp(e.NewValue, AutoSpeedMin, AutoSpeedMax);
            UpdateAutoSpeedLabel();
        };
        _autoSlider = slider;

        var minus = MakeSpeedButton("\uE738", "减速 (-)", "AutoScrollSlower");
        minus.Click += (_, _) => ChangeAutoSpeed(-AutoSpeedStep);
        var plus = MakeSpeedButton("\uE710", "加速 (+)", "AutoScrollFaster");
        plus.Click += (_, _) => ChangeAutoSpeed(AutoSpeedStep);

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(
            new TextBlock
            {
                Text = "自动下滑",
                FontSize = 11,
                Foreground = new SolidColorBrush(MutedColor),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 2, 0),
            }
        );
        row.Children.Add(minus);
        row.Children.Add(slider);
        row.Children.Add(plus);
        row.Children.Add(speedLabel);

        return new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(240, 20, 24, 34)),
            BorderBrush = new SolidColorBrush(PageBorderColor),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(12, 6, 12, 6),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 24, 18),
            Visibility = Visibility.Collapsed,
            Child = row,
        };
    }

    private static Button MakeSpeedButton(string glyph, string tooltip, string automationId)
    {
        var button = new Button
        {
            Content = new FontIcon
            {
                Glyph = glyph,
                FontSize = 11,
                Foreground = new SolidColorBrush(TextColor),
            },
            Width = 26,
            Height = 26,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(13),
            Background = new SolidColorBrush(ChipColor),
            BorderBrush = new SolidColorBrush(PageBorderColor),
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(TextColor),
            IsTabStop = false,
        };
        ToolTipService.SetToolTip(button, tooltip);
        AutomationProperties.SetName(button, tooltip);
        AutomationProperties.SetAutomationId(button, automationId);
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(HoverColor);
        button.Resources["ButtonForegroundPointerOver"] = new SolidColorBrush(TextColor);
        button.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(PageBorderColor);
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(PressedColor);
        return button;
    }

    private void SetAutoScroll(bool on)
    {
        if (_closed)
        {
            on = false;
        }

        if (_autoScrolling == on)
        {
            return;
        }

        _autoScrolling = on;
        UpdateAutoButton();
        if (_autoPanel != null)
        {
            _autoPanel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }

        if (on)
        {
            _autoLastTick = Stopwatch.GetTimestamp();
            _autoTimer.Start();
        }
        else
        {
            _autoTimer.Stop();
        }
    }

    private void UpdateAutoButton()
    {
        if (_autoButton == null)
        {
            return;
        }

        var tip = _autoScrolling ? "暂停自动下滑 (A)" : "自动下滑 (A)";
        ToolTipService.SetToolTip(_autoButton, tip);
        AutomationProperties.SetName(_autoButton, tip);
        if (_autoButton.Content is FontIcon icon)
        {
            icon.Glyph = _autoScrolling ? "\uE769" : "\uE768";
            icon.Foreground = new SolidColorBrush(
                _autoScrolling ? Colors.White : TextColor
            );
        }

        _autoButton.Background = new SolidColorBrush(
            _autoScrolling ? Color.FromArgb(255, 79, 107, 237) : ChipColor
        );
        _autoButton.BorderBrush = new SolidColorBrush(
            _autoScrolling ? Color.FromArgb(255, 79, 107, 237) : PageBorderColor
        );
        _autoButton.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(
            _autoScrolling ? Color.FromArgb(255, 68, 96, 224) : HoverColor
        );
        _autoButton.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(
            _autoScrolling ? Color.FromArgb(255, 58, 84, 208) : PressedColor
        );
    }

    private void ChangeAutoSpeed(double delta)
    {
        var next = Math.Clamp(
            Math.Round((_autoSpeed + delta) / AutoSpeedStep) * AutoSpeedStep,
            AutoSpeedMin,
            AutoSpeedMax
        );
        _autoSpeed = next;
        if (_autoSlider != null && Math.Abs(_autoSlider.Value - next) > 0.001)
        {
            _autoSlider.Value = next;
        }
        UpdateAutoSpeedLabel();
    }

    private void UpdateAutoSpeedLabel()
    {
        if (_autoSpeedLabel != null)
        {
            _autoSpeedLabel.Text = $"{_autoSpeed:0.0}×";
        }
    }

    private void OnAutoTick(object? sender, object e)
    {
        if (_closed || !_autoScrolling)
        {
            _autoTimer.Stop();
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var elapsed = (now - _autoLastTick) / (double)Stopwatch.Frequency;
        _autoLastTick = now;
        if (elapsed <= 0)
        {
            return;
        }

        // Avoid a large jump after the UI thread was busy for a moment.
        elapsed = Math.Min(elapsed, 0.12);
        var max = _scroll.ScrollableHeight;
        var current = _scroll.VerticalOffset;
        if (max <= 0 || current >= max - 0.5)
        {
            SetAutoScroll(false);
            return;
        }

        var next = current + AutoBaseDipsPerSecond * _autoSpeed * elapsed;
        if (next >= max)
        {
            _scroll.ChangeView(null, max, null, true);
            SetAutoScroll(false);
            return;
        }

        _scroll.ChangeView(null, next, null, true);
    }

    private static Button MakeButton(string glyph, string tooltip)
    {
        var button = new Button
        {
            Content = new FontIcon
            {
                Glyph = glyph,
                FontSize = 14,
                Foreground = new SolidColorBrush(TextColor),
            },
            Width = 34,
            Height = 34,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(ChipColor),
            BorderBrush = new SolidColorBrush(PageBorderColor),
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(TextColor),
            IsTabStop = false,
        };
        ToolTipService.SetToolTip(button, tooltip);
        AutomationProperties.SetName(button, tooltip);
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(HoverColor);
        button.Resources["ButtonForegroundPointerOver"] = new SolidColorBrush(TextColor);
        button.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(PageBorderColor);
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(PressedColor);
        button.Resources["ButtonForegroundPressed"] = new SolidColorBrush(TextColor);
        button.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(PageBorderColor);
        return button;
    }

    private void BuildPages()
    {
        for (var i = 0; i < _images.Count; i++)
        {
            var image = new Image
            {
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                Height = Math.Max(120, _pageWidth * PlaceholderRatio),
            };
            var ring = new ProgressRing
            {
                IsActive = false,
                Visibility = Visibility.Collapsed,
                Width = 34,
                Height = 34,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 142, 168, 255)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var error = new TextBlock
            {
                Visibility = Visibility.Collapsed,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 255, 178, 178)),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(24),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var content = new Grid();
            content.Children.Add(image);
            content.Children.Add(ring);
            content.Children.Add(error);
            var root = new Border
            {
                Background = new SolidColorBrush(PageColor),
                BorderBrush = new SolidColorBrush(PageBorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Child = content,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            var slot = new PageSlot
            {
                Root = root,
                Image = image,
                Ring = ring,
                Error = error,
                Index = i,
            };
            _slots.Add(slot);
            _stack.Children.Add(root);
        }
    }

    private async Task PositionInitialAsync()
    {
        if (_images.Count == 0 || _closed)
        {
            _positioned = true;
            return;
        }

        _scroll.UpdateLayout();
        var initialTop = ComputePageTop(_startIndex);
        _scroll.ChangeView(null, initialTop, null, true);
        await LoadPageAsync(_startIndex);
        if (_closed)
        {
            return;
        }

        _scroll.UpdateLayout();
        try
        {
            _slots[_startIndex].Root.StartBringIntoView(
                new BringIntoViewOptions
                {
                    AnimationDesired = false,
                    VerticalAlignmentRatio = 0.0,
                    HorizontalAlignmentRatio = 0.5,
                }
            );
        }
        catch
        {
            // Keeping the estimated offset is fine if bring-into-view is unavailable.
        }

        _positioned = true;
        _currentIndex = _startIndex;
        UpdateChrome();
        UpdateVisible();
        ScheduleSave();
    }

    private double SlotHeight(int index)
    {
        var slot = _slots[index];
        // Image.Height is updated synchronously from loaded aspect ratios; the
        // container's ActualHeight can lag a layout pass behind while pages
        // above the viewport replace their placeholders.
        var height = slot.Image.Height;
        if (!double.IsNaN(height) && height > 0.5)
        {
            return height;
        }

        var ratio = _aspects[index] > 0 ? _aspects[index] : PlaceholderRatio;
        return Math.Max(120, _pageWidth * ratio);
    }

    private double ComputePageTop(int index)
    {
        var top = TopPadding;
        for (var i = 0; i < index && i < _slots.Count; i++)
        {
            top += SlotHeight(i) + PageGap;
        }

        return top;
    }

    private void UpdateHeight(PageSlot slot)
    {
        var ratio = _aspects[slot.Index] > 0 ? _aspects[slot.Index] : PlaceholderRatio;
        var width = slot.Root.ActualWidth > 1 ? slot.Root.ActualWidth : _pageWidth;
        var height = Math.Max(120, width * ratio);
        var previous = slot.Image.Height;
        if (double.IsNaN(previous) || Math.Abs(height - previous) < 0.5)
        {
            slot.Image.Height = height;
            return;
        }

        slot.Image.Height = height;
        // A page above the current one just replaced its placeholder height.
        // Keep the page the user is looking at anchored instead of letting it
        // slide under the viewport (most visible when resuming mid-album).
        if (_positioned && slot.Index < _currentIndex && previous > 0)
        {
            var target = Math.Clamp(
                _scroll.VerticalOffset + (height - previous),
                0,
                Math.Max(0, _scroll.ScrollableHeight)
            );
            _scroll.ChangeView(null, target, null, true);
        }
    }

    private async Task LoadPageAsync(int index)
    {
        if (
            _closed
            || index < 0
            || index >= _images.Count
            || _loaded[index]
            || _loading[index]
        )
        {
            return;
        }

        _loading[index] = true;
        var slot = _slots[index];
        slot.Error.Visibility = Visibility.Collapsed;
        slot.Ring.Visibility = Visibility.Visible;
        slot.Ring.IsActive = true;
        try
        {
            var bytes = _isOnline
                ? await RemoteImageCache.GetAsync(
                        _images[index],
                        _onlineReferer,
                        _lifetime.Token
                    ) ?? throw new InvalidOperationException("图片下载失败")
                : await File.ReadAllBytesAsync(_images[index], _lifetime.Token);
            var decodeWidth = (int)Math.Clamp(Math.Round(_pageWidth * _scale * 1.15), 480, 2000);
            var bitmap = await Ui.CreateBitmapAsync(bytes, decodeWidth);
            if (_closed || _lifetime.IsCancellationRequested)
            {
                return;
            }

            slot.Image.Source = bitmap;
            var ratio =
                bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0
                    ? (double)bitmap.PixelHeight / bitmap.PixelWidth
                    : PlaceholderRatio;
            _aspects[index] = Math.Clamp(ratio, 0.15, 4.0);
            _loaded[index] = true;
            UpdateHeight(slot);
        }
        catch (OperationCanceledException)
        {
            // The window is closing.
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("reader-page-load", ex);
            slot.Error.Text = $"第 {index + 1} 页读取失败\n{ex.Message}";
            slot.Error.Visibility = Visibility.Visible;
        }
        finally
        {
            _loading[index] = false;
            if (!_closed)
            {
                slot.Ring.IsActive = false;
                slot.Ring.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void UnloadPage(int index)
    {
        if (index < 0 || index >= _images.Count || !_loaded[index])
        {
            return;
        }

        _loaded[index] = false;
        var slot = _slots[index];
        slot.Image.Source = null;
        slot.Error.Visibility = Visibility.Collapsed;
        slot.Ring.IsActive = false;
        slot.Ring.Visibility = Visibility.Collapsed;
    }

    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (_closed || !_positioned)
        {
            return;
        }

        UpdateCurrentFromScroll();
        UpdateVisible();
    }

    private int FindIndexAt(double y)
    {
        var top = TopPadding;
        for (var i = 0; i < _slots.Count; i++)
        {
            var height = SlotHeight(i);
            if (y < top + height)
            {
                return i;
            }

            top += height + PageGap;
        }

        return Math.Max(0, _slots.Count - 1);
    }

    private void UpdateCurrentFromScroll()
    {
        if (_images.Count == 0)
        {
            return;
        }

        var viewport = _scroll.ViewportHeight;
        var focus = _scroll.VerticalOffset + Math.Min(viewport * 0.35, 240);
        var index = FindIndexAt(focus);
        if (index == _currentIndex)
        {
            return;
        }

        _currentIndex = index;
        UpdateChrome();
        ScheduleSave();
    }

    private void UpdateVisible()
    {
        if (_images.Count == 0 || _scroll.ViewportHeight <= 0)
        {
            return;
        }

        var offset = _scroll.VerticalOffset;
        var viewport = _scroll.ViewportHeight;
        var top = TopPadding;
        var first = -1;
        var last = -1;
        for (var i = 0; i < _slots.Count; i++)
        {
            var height = SlotHeight(i);
            if (top + height >= offset - PageGap && top <= offset + viewport + PageGap)
            {
                if (first < 0)
                {
                    first = i;
                }

                last = i;
            }

            top += height + PageGap;
        }

        if (first < 0 || last < 0)
        {
            return;
        }

        var from = Math.Max(0, first - 1);
        var to = Math.Min(_images.Count - 1, last + 1);
        for (var i = from; i <= to; i++)
        {
            _ = LoadPageAsync(i);
        }

        // Keep only a small window of decoded pages; aspect ratios stay cached.
        for (var i = 0; i < _images.Count; i++)
        {
            if ((i < first - 3 || i > last + 3) && _loaded[i])
            {
                UnloadPage(i);
            }
        }
    }

    private void UpdateChrome()
    {
        if (_images.Count == 0)
        {
            _pageLabel.Text = "0 / 0";
            _metaText.Text = _formatText;
            return;
        }

        _pageLabel.Text = $"{_currentIndex + 1} / {_images.Count}";
        _metaText.Text = _isOnline
            ? $"{_formatText} · {_images.Count}P"
            : $"{_formatText} · 上下滚动阅读";
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var viewport = _scroll.ViewportHeight;
        var step = Math.Max(120, viewport * 0.86);
        switch (e.Key)
        {
            case VirtualKey.Escape:
                Close();
                e.Handled = true;
                break;
            case VirtualKey.Up:
                ScrollBy(-110);
                e.Handled = true;
                break;
            case VirtualKey.Down:
                ScrollBy(110);
                e.Handled = true;
                break;
            case VirtualKey.PageUp:
                ScrollBy(-step);
                e.Handled = true;
                break;
            case VirtualKey.PageDown:
            case VirtualKey.Space:
                ScrollBy(step);
                e.Handled = true;
                break;
            case VirtualKey.Home:
                _scroll.ChangeView(null, 0, null, true);
                e.Handled = true;
                break;
            case VirtualKey.End:
                _scroll.ChangeView(null, _scroll.ScrollableHeight, null, true);
                e.Handled = true;
                break;
            case VirtualKey.A:
                SetAutoScroll(!_autoScrolling);
                e.Handled = true;
                break;
            case VirtualKey.Add:
            case OemPlusKey:
                ChangeAutoSpeed(AutoSpeedStep);
                e.Handled = true;
                break;
            case VirtualKey.Subtract:
            case OemMinusKey:
                ChangeAutoSpeed(-AutoSpeedStep);
                e.Handled = true;
                break;
            case VirtualKey.Left:
                ScrollToPage(_currentIndex - 1);
                e.Handled = true;
                break;
            case VirtualKey.Right:
                ScrollToPage(_currentIndex + 1);
                e.Handled = true;
                break;
        }
    }

    private void ScrollBy(double delta)
    {
        var target = Math.Clamp(_scroll.VerticalOffset + delta, 0, _scroll.ScrollableHeight);
        _scroll.ChangeView(null, target, null, false);
    }

    private void ScrollToPage(int index)
    {
        if (_images.Count == 0 || index < 0 || index >= _images.Count)
        {
            return;
        }

        _scroll.ChangeView(null, ComputePageTop(index), null, false);
    }

    private void ScheduleSave()
    {
        if (_closed)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveProgress()
    {
        if (_closed || _images.Count == 0)
        {
            return;
        }

        try
        {
            if (_item != null)
            {
                LibraryStore.RecordRead(_item.StateKey, _currentIndex);
                _item.LastPage = _currentIndex;
                _item.LastReadAt = DateTime.UtcNow;
            }
            else if (_onlineAid != null)
            {
                _onlineProgress?.Invoke(_currentIndex);
                FavoritesStore.RecordRead(_onlineAid, _currentIndex);
            }
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("reader-save-progress", ex);
        }
    }

    private void OnClosedInternal()
    {
        if (_closed)
        {
            return;
        }

        _autoTimer?.Stop();
        _autoScrolling = false;
        _saveTimer?.Stop();
        _lifetime.Cancel();
        SaveProgress();
        _closed = true;
        _lifetime.Dispose();
        try
        {
            _onClosed();
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("reader-closed", ex);
        }
    }

    private void ResizePortrait(IntPtr hwnd)
    {
        try
        {
            _scale = WindowSizing.DpiScale(hwnd);
            var work = DisplayArea
                .GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary)
                .WorkArea;
            var minWidth = WindowSizing.MinWidthPixels(hwnd);
            var minHeight = WindowSizing.MinHeightPixels(hwnd);
            var maxWidth = Math.Max(minWidth, work.Width - 80);
            var maxHeight = Math.Max(minHeight, work.Height - 80);
            var width = Math.Clamp((int)Math.Round(780 * _scale), minWidth, maxWidth);
            var height = Math.Clamp((int)Math.Round(1120 * _scale), minHeight, maxHeight);
            var x = work.X + Math.Max(0, (work.Width - width) / 2);
            var y = work.Y + Math.Max(0, (work.Height - height) / 2);
            if (
                AppWindow.Size.Width != width
                || AppWindow.Size.Height != height
                || AppWindow.Position.X != x
                || AppWindow.Position.Y != y
            )
            {
                AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
            }

            try
            {
                var titleBar = AppWindow.TitleBar;
                titleBar.ButtonBackgroundColor = Colors.Transparent;
                titleBar.ButtonForegroundColor = TextColor;
                titleBar.ButtonHoverBackgroundColor = Color.FromArgb(40, 255, 255, 255);
                titleBar.ButtonHoverForegroundColor = Colors.White;
                titleBar.ButtonPressedBackgroundColor = Color.FromArgb(64, 255, 255, 255);
                titleBar.ButtonPressedForegroundColor = Colors.White;
                titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
                titleBar.ButtonInactiveForegroundColor = Color.FromArgb(160, 150, 160, 180);
            }
            catch
            {
                // Caption colors are cosmetic.
            }

            _pageWidth = Math.Max(240, (width / _scale) - 44);
        }
        catch
        {
            // Window sizing is best-effort.
        }
    }

    private void OpenFolder()
    {
        try
        {
            if (_item != null && Directory.Exists(_item.FolderPath))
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
                new ProcessStartInfo { FileName = path, UseShellExecute = true }
            );
        }
        catch
        {
            // The file association is owned by the user's system.
        }
    }
}
