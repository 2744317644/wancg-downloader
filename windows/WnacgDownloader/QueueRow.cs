using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WnacgDownloader.Core;

namespace WnacgDownloader;

public enum QueueState
{
    Waiting,
    Downloading,
    Completed,
    Failed,
    Cancelled,
    Skipped,
}

public sealed class QueueRow
{
    private readonly TextBlock _title;
    private readonly TextBlock _status;
    private readonly ProgressBar _bar;
    private readonly Button _cancel;
    private readonly Button _open;
    private readonly FontIcon _statusIcon;
    private string? _folder;
    private long _lastBytes;
    private DateTime _lastSampleUtc;

    public Border Root { get; }
    public QueueState State { get; private set; } = QueueState.Waiting;

    public event Action? CancelRequested;
    public event Action? StateChanged;

    private void SetState(QueueState state)
    {
        if (State == state)
        {
            return;
        }

        Ui.OnUI(() =>
        {
            State = state;
            StateChanged?.Invoke();
        });
    }

    public QueueRow(string title, string referer)
    {
        _title = Ui.Text(title, 14, bold: true);
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        _title.MaxLines = 1;
        _status = Ui.Secondary("等待中…", 12);
        _bar = new ProgressBar
        {
            IsIndeterminate = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = 4,
            Foreground = Ui.AccentBrush,
        };
        _cancel = Ui.SecondaryButton("取消");
        _cancel.MinHeight = 32;
        _cancel.Padding = new Thickness(10, 3, 10, 3);
        _cancel.Click += (_, _) => CancelRequested?.Invoke();
        _open = Ui.SecondaryButton("打开文件夹");
        _open.MinHeight = 32;
        _open.Padding = new Thickness(10, 3, 10, 3);
        _open.IsEnabled = false;
        _open.Click += async (_, _) =>
        {
            if (_folder != null)
            {
                await AppServices.Instance.Downloader.OpenFolderAsync(_folder);
            }
        };

        _statusIcon = new FontIcon
        {
            Glyph = "\uE895",
            FontSize = 14,
            Foreground = Ui.AccentTextBrush,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var iconBadge = new Border
        {
            Width = 38,
            Height = 38,
            CornerRadius = new CornerRadius(11),
            Background = Ui.AccentSoftBrush,
            Child = _statusIcon,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var text = new StackPanel { Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(_title);
        text.Children.Add(_status);
        text.Children.Add(_bar);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        buttons.Children.Add(_open);
        buttons.Children.Add(_cancel);

        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(iconBadge, 0);
        Grid.SetColumn(text, 1);
        Grid.SetColumn(buttons, 2);
        grid.Children.Add(iconBadge);
        grid.Children.Add(text);
        grid.Children.Add(buttons);

        Root = Ui.Card(grid, 14);
    }

    public void SetDownloading()
    {
        State = QueueState.Downloading;
    }

    public void UpdateTitle(string title)
    {
        Ui.OnUI(() => _title.Text = title);
    }

    public void Update(DownloadProgress progress)
    {
        Ui.OnUI(() =>
        {
            _bar.IsIndeterminate = progress.Total <= 0;
            if (progress.Total > 0)
            {
                _bar.Value = progress.Fraction * 100;
            }

            var speed = "";
            var now = DateTime.UtcNow;
            if (progress.Total > 0)
            {
                if (_lastSampleUtc != default && (now - _lastSampleUtc).TotalSeconds >= 0.35)
                {
                    var seconds = (now - _lastSampleUtc).TotalSeconds;
                    var bytesPerSecond = (progress.Bytes - _lastBytes) / seconds;
                    if (bytesPerSecond > 0)
                    {
                        speed = $"  ·  {FormatBytes((long)bytesPerSecond)}/s";
                    }
                    _lastBytes = progress.Bytes;
                    _lastSampleUtc = now;
                }
                else if (_lastSampleUtc == default)
                {
                    _lastBytes = progress.Bytes;
                    _lastSampleUtc = now;
                }
            }

            _status.Text =
                progress.Total > 0
                    ? $"{progress.Status}  ·  {FormatBytes(progress.Bytes)}{speed}"
                    : progress.Status;
        });
    }

    public void Complete(string folder)
    {
        _folder = folder;
        SetState(QueueState.Completed);
        Ui.OnUI(() =>
        {
            _bar.IsIndeterminate = false;
            _bar.ShowError = false;
            _bar.Value = 100;
            _status.Text = "下载完成：" + folder;
            _status.Foreground = Ui.AccentTextBrush;
            _statusIcon.Glyph = "\uE73E";
            _cancel.Visibility = Visibility.Collapsed;
            _open.IsEnabled = true;
        });
    }

    public void Skip(string existingFolder)
    {
        _folder = existingFolder;
        SetState(QueueState.Skipped);
        Ui.OnUI(() =>
        {
            _bar.IsIndeterminate = false;
            _bar.ShowError = false;
            _bar.Value = 100;
            _status.Text = "已跳过：本地已存在";
            _status.Foreground = Ui.AccentTextBrush;
            _statusIcon.Glyph = "\uE73E";
            _cancel.Visibility = Visibility.Collapsed;
            _open.IsEnabled = true;
        });
    }

    public void Fail(string message)
    {
        SetState(QueueState.Failed);
        Ui.OnUI(() =>
        {
            _bar.IsIndeterminate = false;
            _bar.ShowError = true;
            _bar.Foreground = Ui.DangerTextBrush;
            _status.Text = "失败：" + message;
            _status.Foreground = Ui.DangerTextBrush;
            _statusIcon.Glyph = "\uE7BA";
            _statusIcon.Foreground = Ui.DangerTextBrush;
            _cancel.Visibility = Visibility.Collapsed;
        });
    }

    public void Cancelled()
    {
        SetState(QueueState.Cancelled);
        Ui.OnUI(() =>
        {
            _bar.IsIndeterminate = false;
            _bar.ShowError = false;
            _status.Text = "已取消";
            _statusIcon.Glyph = "\uE711";
            _cancel.Visibility = Visibility.Collapsed;
        });
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0) return "0 B";
        string[] units = { "B", "KB", "MB", "GB" };
        var value = (double)bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{value:0.#} {units[unit]}";
    }
}
