using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.UI;

namespace WnacgDownloader;

/// <summary>
/// Shared look and feel for the Windows client. The app intentionally follows
/// the system light/dark theme, but uses a small custom palette so the pages
/// feel like one product instead of a stock WinUI sample.
/// </summary>
public static class Ui
{
    public static readonly Color AccentColor = Color.FromArgb(255, 79, 107, 237);
    public static readonly Color AccentInk = Color.FromArgb(255, 255, 255, 255);
    public static readonly Color VioletColor = Color.FromArgb(255, 139, 92, 246);
    private static readonly FontFamily AppFont = new("Segoe UI Variable Text");

    private static bool Dark => Application.Current?.RequestedTheme == ApplicationTheme.Dark;

    public static double PageMaxWidth => 1180;
    public static double PagePadding => 28;

    public static Brush PageBackground
    {
        get
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
            };
            if (Dark)
            {
                brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 6, 9, 16), Offset = 0 });
                brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 10, 17, 30), Offset = 0.52 });
                brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 15, 23, 40), Offset = 1 });
            }
            else
            {
                brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 255, 255, 255), Offset = 0 });
                brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 252, 253, 255), Offset = 0.55 });
                brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 247, 249, 253), Offset = 1 });
            }

            return brush;
        }
    }

    public static Brush CardBackground =>
        new SolidColorBrush(
            Dark ? Color.FromArgb(236, 18, 26, 41) : Color.FromArgb(255, 255, 255, 255)
        );

    public static Brush ElevatedCardBackground =>
        new SolidColorBrush(
            Dark ? Color.FromArgb(250, 24, 34, 53) : Color.FromArgb(255, 255, 255, 255)
        );

    public static Brush CardBorderBrush =>
        new SolidColorBrush(
            Dark ? Color.FromArgb(46, 72, 91, 126) : Color.FromArgb(255, 225, 233, 245)
        );

    public static Brush AccentBrush => new SolidColorBrush(AccentColor);

    public static Brush AccentGradient
    {
        get
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
            };
            brush.GradientStops.Add(new GradientStop { Color = AccentColor, Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = VioletColor, Offset = 1 });
            return brush;
        }
    }

    public static Brush AccentTextBrush =>
        new SolidColorBrush(Dark ? Color.FromArgb(255, 168, 190, 255) : Color.FromArgb(255, 53, 81, 200));

    public static Brush AccentSoftBrush =>
        new SolidColorBrush(
            Dark ? Color.FromArgb(40, 124, 155, 255) : Color.FromArgb(255, 238, 243, 255)
        );

    public static Brush TextPrimaryBrush =>
        new SolidColorBrush(Dark ? Color.FromArgb(255, 242, 246, 255) : Color.FromArgb(255, 17, 24, 39));

    public static Brush TextSecondaryBrush =>
        new SolidColorBrush(
            Dark ? Color.FromArgb(170, 160, 176, 204) : Color.FromArgb(255, 100, 116, 139)
        );

    public static Brush InputBackgroundBrush =>
        new SolidColorBrush(Dark ? Color.FromArgb(255, 14, 21, 35) : Color.FromArgb(255, 255, 255, 255));

    public static Brush InputBorderBrush =>
        new SolidColorBrush(
            Dark ? Color.FromArgb(52, 64, 84, 118) : Color.FromArgb(255, 219, 227, 240)
        );

    public static Brush DividerBrush =>
        new SolidColorBrush(
            Dark ? Color.FromArgb(38, 72, 91, 126) : Color.FromArgb(255, 230, 236, 245)
        );

    public static Brush NavPaneBackground =>
        new SolidColorBrush(Dark ? Color.FromArgb(255, 7, 11, 19) : Color.FromArgb(255, 247, 249, 253));

    /// <summary>
    /// Title-bar tint. Mostly opaque so a colourful desktop wallpaper cannot
    /// turn the custom caption into a different colour from the nav pane.
    /// </summary>
    public static Brush ChromeBackground =>
        new SolidColorBrush(Dark ? Color.FromArgb(255, 7, 11, 19) : Color.FromArgb(255, 255, 255, 255));

    public static Brush SuccessSoftBrush =>
        new SolidColorBrush(
            Dark ? Color.FromArgb(42, 52, 211, 153) : Color.FromArgb(24, 5, 150, 105)
        );

    public static Brush DangerSoftBrush =>
        new SolidColorBrush(
            Dark ? Color.FromArgb(42, 248, 113, 113) : Color.FromArgb(24, 220, 38, 38)
        );

    /// <summary>
    /// Overrides the handful of WinUI accent resources that controls use.
    /// Call once, before the main window is created.
    /// </summary>
    public static void ApplyThemeResources()
    {
        try
        {
            var resources = Application.Current.Resources;
            resources["SystemAccentColor"] = AccentColor;
            resources["AccentFillColorDefaultBrush"] = AccentBrush;
            resources["AccentFillColorSecondaryBrush"] = new SolidColorBrush(
                Color.FromArgb(235, 91, 124, 250)
            );
            resources["AccentFillColorTertiaryBrush"] = new SolidColorBrush(
                Color.FromArgb(215, 62, 86, 217)
            );
            resources["AccentFillColorDisabledBrush"] = new SolidColorBrush(
                Color.FromArgb(255, 182, 196, 245)
            );
            resources["TextOnAccentFillColorPrimaryBrush"] = new SolidColorBrush(AccentInk);
            resources["TextOnAccentFillColorSecondaryBrush"] = new SolidColorBrush(
                Color.FromArgb(220, 255, 255, 255)
            );
            resources["TextOnAccentFillColorDisabledBrush"] = new SolidColorBrush(
                Dark ? Color.FromArgb(150, 15, 23, 42) : Color.FromArgb(210, 255, 255, 255)
            );
            resources["AccentTextFillColorPrimaryBrush"] = AccentTextBrush;
            resources["AccentTextFillColorSecondaryBrush"] = AccentTextBrush;

            // AccentButtonStyle resolves these through StaticResource aliases
            // baked into generic.xaml, so overriding only AccentFillColor...
            // leaves the default Windows blue in place.
            var accent = new SolidColorBrush(AccentColor);
            var accentHover = new SolidColorBrush(Color.FromArgb(255, 99, 126, 244));
            var accentPressed = new SolidColorBrush(Color.FromArgb(255, 61, 84, 211));
            var accentDisabled = new SolidColorBrush(Color.FromArgb(255, 174, 188, 238));
            var accentInk = new SolidColorBrush(AccentInk);
            var transparent = new SolidColorBrush(Colors.Transparent);
            resources["AccentButtonBackground"] = accent;
            resources["AccentButtonBackgroundPointerOver"] = accentHover;
            resources["AccentButtonBackgroundPressed"] = accentPressed;
            resources["AccentButtonBackgroundDisabled"] = accentDisabled;
            resources["AccentButtonForeground"] = accentInk;
            resources["AccentButtonForegroundPointerOver"] = accentInk;
            resources["AccentButtonForegroundPressed"] = accentInk;
            resources["AccentButtonForegroundDisabled"] = new SolidColorBrush(
                Color.FromArgb(180, 71, 85, 105)
            );
            resources["AccentButtonBorderBrush"] = transparent;
            resources["AccentButtonBorderBrushPointerOver"] = transparent;
            resources["AccentButtonBorderBrushPressed"] = transparent;
            resources["AccentButtonBorderBrushDisabled"] = transparent;
            resources["ControlCornerRadius"] = new CornerRadius(8);
            resources["OverlayCornerRadius"] = new CornerRadius(12);

            // CheckBox and TextBox use their own theme brushes instead of the
            // AccentButton keys, so a stock blue would otherwise survive.
            resources["CheckBoxCheckBackgroundFillChecked"] = accent;
            resources["CheckBoxCheckBackgroundFillCheckedPointerOver"] = accentHover;
            resources["CheckBoxCheckBackgroundFillCheckedPressed"] = accentPressed;
            resources["CheckBoxCheckBackgroundFillCheckedDisabled"] = accentDisabled;
            resources["CheckBoxCheckBackgroundStrokeChecked"] = transparent;
            resources["CheckBoxCheckBackgroundStrokeCheckedPointerOver"] = transparent;
            resources["CheckBoxCheckBackgroundStrokeCheckedPressed"] = transparent;
            resources["CheckBoxCheckGlyphForegroundChecked"] = accentInk;
            resources["CheckBoxCheckGlyphForegroundCheckedPointerOver"] = accentInk;
            resources["CheckBoxCheckGlyphForegroundCheckedPressed"] = accentInk;
            resources["TextControlElevationBorderFocusedBrush"] = accent;
            resources["TextControlBorderBrushFocused"] = accent;
            resources["TextControlForegroundFocused"] = TextPrimaryBrush;
            resources["NavigationViewDefaultPaneBackground"] = NavPaneBackground;
            resources["NavigationViewContentBackground"] = transparent;
            resources["NavigationViewContentGridBorderBrush"] = transparent;
            resources["NavigationViewContentGridBorderThickness"] = new Thickness(0);
            resources["NavigationViewContentGridCornerRadius"] = new CornerRadius(0);
        }
        catch
        {
            // Theme resources are cosmetic; the default WinUI palette is a
            // perfectly usable fallback if a resource key changes upstream.
        }
    }

    public static Brush? GetBrush(string key)
    {
        try
        {
            return Application.Current.Resources[key] as Brush;
        }
        catch
        {
            return null;
        }
    }

    public static Border Card(UIElement child, double padding = 20, bool elevated = false)
    {
        return new Border
        {
            Background = elevated ? ElevatedCardBackground : CardBackground,
            BorderBrush = CardBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(padding),
            Child = child,
        };
    }

    public static Border IconBadge(string glyph, double size = 46, double fontSize = 20)
    {
        return new Border
        {
            Width = size,
            Height = size,
            Background = AccentSoftBrush,
            CornerRadius = new CornerRadius(size * 0.3),
            Child = new FontIcon
            {
                Glyph = glyph,
                FontSize = fontSize,
                Foreground = AccentTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
    }

    public static TextBlock Text(string text, double size = 14, bool bold = false)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontFamily = AppFont,
            Foreground = TextPrimaryBrush,
            TextWrapping = TextWrapping.Wrap,
        };
        if (bold)
        {
            block.FontWeight = FontWeights.SemiBold;
        }

        return block;
    }

    public static TextBlock Secondary(string text, double size = 12) =>
        new()
        {
            Text = text,
            FontSize = size,
            FontFamily = AppFont,
            Foreground = TextSecondaryBrush,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = size <= 12 ? 18 : size * 1.55,
        };

    public static TextBlock Heading(string text) => Text(text, 30, bold: true);

    public static TextBlock Eyebrow(string text) =>
        new()
        {
            Text = text,
            FontSize = 10,
            FontFamily = AppFont,
            CharacterSpacing = 130,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSecondaryBrush,
            TextWrapping = TextWrapping.Wrap,
        };

    public static Grid PageHeader(
        string glyph,
        string title,
        string subtitle,
        FrameworkElement? actions = null,
        string eyebrow = "YOMIO LIBRARY"
    )
    {
        var grid = new Grid
        {
            ColumnSpacing = 16,
            Margin = new Thickness(0, 4, 0, 2),
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var badge = IconBadge(glyph, 50, 22);
        badge.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(badge, 0);
        grid.Children.Add(badge);

        var text = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(Eyebrow(eyebrow));
        text.Children.Add(Text(title, 32, bold: true));
        text.Children.Add(Secondary(subtitle, 13));
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        if (actions != null)
        {
            actions.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(actions, 2);
            grid.Children.Add(actions);
        }

        return grid;
    }

    public static Grid SectionHeader(
        string title,
        string? subtitle = null,
        FrameworkElement? trailing = null
    )
    {
        var grid = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 4, 0, 0) };
        grid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(Text(title, 19, bold: true));
        if (!string.IsNullOrEmpty(subtitle))
        {
            text.Children.Add(Secondary(subtitle, 12));
        }

        Grid.SetColumn(text, 0);
        grid.Children.Add(text);

        if (trailing != null)
        {
            trailing.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(trailing, 1);
            grid.Children.Add(trailing);
        }

        return grid;
    }

    public static Border Pill(string text, bool accent = false)
    {
        return new Border
        {
            Background = accent ? AccentSoftBrush : CardBackground,
            BorderBrush = accent
                ? new SolidColorBrush(Color.FromArgb(80, AccentColor.R, AccentColor.G, AccentColor.B))
                : CardBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(9, 3, 9, 4),
            Child = new TextBlock
            {
                Text = text,
                FontSize = 11,
                FontFamily = AppFont,
                FontWeight = FontWeights.SemiBold,
                Foreground = accent ? AccentTextBrush : TextSecondaryBrush,
            },
        };
    }

    public static Border Divider()
    {
        return new Border
        {
            Height = 1,
            Background = DividerBrush,
            Margin = new Thickness(0, 2, 0, 2),
        };
    }

    public static Border EmptyState(string glyph, string title, string description)
    {
        var stack = new StackPanel
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(24, 30, 24, 30),
        };
        var icon = new FontIcon
        {
            Glyph = glyph,
            FontSize = 26,
            Foreground = TextSecondaryBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        stack.Children.Add(icon);
        var titleBlock = Text(title, 15, bold: true);
        titleBlock.HorizontalAlignment = HorizontalAlignment.Center;
        stack.Children.Add(titleBlock);
        var desc = Secondary(description, 12);
        desc.HorizontalAlignment = HorizontalAlignment.Center;
        desc.TextAlignment = TextAlignment.Center;
        stack.Children.Add(desc);

        return new Border
        {
            Background = CardBackground,
            BorderBrush = CardBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Child = stack,
        };
    }

    public static TextBox Input(string? placeholder = null)
    {
        var box = new TextBox
        {
            PlaceholderText = placeholder,
            Background = InputBackgroundBrush,
            BorderBrush = InputBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(12, 8, 12, 8),
            MinHeight = 40,
            FontFamily = AppFont,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        ApplyFocusAccent(box);
        return box;
    }

    /// <summary>
    /// Some WinUI controls resolve their accent brushes from the default style
    /// before application resources are queried. A control-local override is
    /// the reliable place for the focus underline and checked-state fill.
    /// </summary>
    public static void ApplyFocusAccent(TextBox box)
    {
        box.Resources["TextControlElevationBorderFocusedBrush"] = AccentBrush;
        box.Resources["TextControlBorderBrushFocused"] = AccentBrush;
        box.Resources["TextControlForegroundFocused"] = TextPrimaryBrush;
    }

    public static CheckBox CheckBox(string text, bool? isChecked = false)
    {
        var box = new CheckBox { Content = text, IsChecked = isChecked };
        box.Resources["CheckBoxCheckBackgroundFillChecked"] = AccentBrush;
        box.Resources["CheckBoxCheckBackgroundFillCheckedPointerOver"] = AccentBrush;
        box.Resources["CheckBoxCheckBackgroundFillCheckedPressed"] = AccentBrush;
        box.Resources["CheckBoxCheckBackgroundFillCheckedDisabled"] = new SolidColorBrush(
            Color.FromArgb(255, 148, 163, 184)
        );
        box.Resources["CheckBoxCheckBackgroundStrokeChecked"] = new SolidColorBrush(
            Colors.Transparent
        );
        box.Resources["CheckBoxCheckBackgroundStrokeCheckedPointerOver"] = new SolidColorBrush(
            Colors.Transparent
        );
        box.Resources["CheckBoxCheckBackgroundStrokeCheckedPressed"] = new SolidColorBrush(
            Colors.Transparent
        );
        box.Resources["CheckBoxCheckGlyphForegroundChecked"] = new SolidColorBrush(AccentInk);
        box.Resources["CheckBoxCheckGlyphForegroundCheckedPointerOver"] = new SolidColorBrush(
            AccentInk
        );
        box.Resources["CheckBoxCheckGlyphForegroundCheckedPressed"] = new SolidColorBrush(
            AccentInk
        );
        return box;
    }

    public static Button AccentButton(string text)
    {
        var button = new Button
        {
            Content = text,
            Background = AccentBrush,
            Foreground = new SolidColorBrush(AccentInk),
            BorderBrush = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(9),
            MinHeight = 38,
            Padding = new Thickness(16, 7, 16, 7),
            FontWeight = FontWeights.SemiBold,
            FontFamily = AppFont,
        };
        try
        {
            if (Application.Current.Resources["AccentButtonStyle"] is Style style)
            {
                button.Style = style;
                button.CornerRadius = new CornerRadius(9);
                button.MinHeight = 38;
                button.FontWeight = FontWeights.SemiBold;
                button.FontFamily = AppFont;
            }
        }
        catch
        {
            // Default style is fine.
        }

        return button;
    }

    public static Button SecondaryButton(string text)
    {
        return new Button
        {
            Content = text,
            Background = CardBackground,
            BorderBrush = CardBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            MinHeight = 38,
            Padding = new Thickness(14, 6, 14, 6),
            FontFamily = AppFont,
        };
    }

    public static InfoBar Info() =>
        new()
        {
            IsOpen = false,
            IsClosable = true,
            Severity = InfoBarSeverity.Informational,
            Margin = new Thickness(0, 0, 0, 0),
        };

    public static void ShowInfo(
        InfoBar bar,
        string message,
        InfoBarSeverity severity = InfoBarSeverity.Informational
    )
    {
        bar.Severity = severity;
        bar.Message = message;
        bar.IsOpen = true;
    }

    public static async Task<BitmapImage> CreateBitmapAsync(
        byte[] bytes,
        int decodePixelWidth = 0
    )
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            await writer.FlushAsync();
            writer.DetachStream();
        }

        stream.Seek(0);
        var bitmap = new BitmapImage();
        if (decodePixelWidth > 0)
        {
            bitmap.DecodePixelWidth = decodePixelWidth;
        }

        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

    public static Task OnUIAsync(Func<Task> action)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dispatcher = App.MainWindow?.DispatcherQueue;
        if (dispatcher == null)
        {
            tcs.SetException(new InvalidOperationException("窗口尚未初始化"));
            return tcs.Task;
        }

        dispatcher.TryEnqueue(
            async () =>
            {
                try
                {
                    await action();
                    tcs.TrySetResult();
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            }
        );
        return tcs.Task;
    }

    public static void OnUI(Action action)
    {
        var dispatcher = App.MainWindow?.DispatcherQueue;
        dispatcher?.TryEnqueue(() => action());
    }
}
