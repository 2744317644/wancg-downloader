using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WnacgDownloader.Core;

namespace WnacgDownloader;

/// <summary>
/// Shows the latest batch-download report and gives one-click access to the
/// text report, CSV table and report folder.
/// </summary>
public sealed class ReportPanel
{
    private readonly Func<string> _directoryProvider;
    private readonly Border _root;
    private readonly TextBlock _summary;
    private readonly TextBlock _path;
    private readonly Button _openTxt;
    private readonly Button _openCsv;
    private readonly Button _openFolder;
    private BatchDownloadReport? _report;

    public FrameworkElement Root => _root;

    public ReportPanel(Func<string> directoryProvider)
    {
        _directoryProvider = directoryProvider;

        var icon = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(10),
            Background = Ui.AccentSoftBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new FontIcon
            {
                Glyph = "\uE8A5",
                FontSize = 16,
                Foreground = Ui.AccentTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };

        var title = Ui.Text("批量下载报告", 15, bold: true);
        _summary = Ui.Secondary("", 12);
        _path = Ui.Secondary("", 11);
        _path.TextWrapping = TextWrapping.NoWrap;
        _path.TextTrimming = TextTrimming.CharacterEllipsis;
        _path.MaxLines = 1;

        var text = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(title);
        text.Children.Add(_summary);
        text.Children.Add(_path);

        _openTxt = Ui.AccentButton("打开报告");
        _openCsv = Ui.SecondaryButton("CSV 表格");
        _openFolder = Ui.SecondaryButton("报告文件夹");

        _openTxt.Click += (_, _) => DownloadReportService.OpenFile(_report?.ReportPath);
        _openCsv.Click += (_, _) => DownloadReportService.OpenFile(_report?.CsvPath);
        _openFolder.Click += (_, _) => DownloadReportService.OpenFolder(_report?.ReportDirectory);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        actions.Children.Add(_openTxt);
        actions.Children.Add(_openCsv);
        actions.Children.Add(_openFolder);

        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
        );
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(icon);
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        Grid.SetColumn(actions, 2);
        grid.Children.Add(actions);

        _root = Ui.Card(grid, 16);
        _root.Visibility = Visibility.Collapsed;

        DownloadReportService.ReportsChanged += OnReportsChanged;
        AppServices.Instance.SettingsChanged += OnSettingsChanged;

        ShowReport(DownloadReportService.FindLatest(_directoryProvider()));
    }

    public void Refresh()
    {
        Ui.OnUI(() => ShowReport(DownloadReportService.FindLatest(_directoryProvider())));
    }

    public void ShowReport(BatchDownloadReport? report)
    {
        _report = report;
        UpdateUi();
    }

    public void Hide()
    {
        _report = null;
        UpdateUi();
    }

    private void OnReportsChanged()
    {
        Refresh();
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        Refresh();
    }

    private void UpdateUi()
    {
        if (
            _report == null
            || string.IsNullOrWhiteSpace(_report.ReportPath)
            || !File.Exists(_report.ReportPath)
        )
        {
            _root.Visibility = Visibility.Collapsed;
            return;
        }

        var state = _report.Stopped ? " · 已手动停止" : "";
        var skipped = _report.SkippedCount > 0 ? $"，已跳过 {_report.SkippedCount}" : "";
        var notStarted = _report.NotStartedCount > 0 ? $"，未下载 {_report.NotStartedCount}" : "";
        _summary.Text =
            $"{_report.FinishedAt:yyyy-MM-dd HH:mm} 完成 · 共 {_report.TotalCount} 项"
            + $"：已下载 {_report.DownloadedCount}{skipped}，下载失败 {_report.FailedCount}{notStarted}{state}";
        _path.Text = $"报告已保存：{_report.ReportPath}";
        ToolTipService.SetToolTip(_path, _report.ReportPath);

        var hasCsv = !string.IsNullOrWhiteSpace(_report.CsvPath) && File.Exists(_report.CsvPath);
        _openCsv.Visibility = hasCsv ? Visibility.Visible : Visibility.Collapsed;
        _openFolder.Visibility =
            !string.IsNullOrWhiteSpace(_report.ReportDirectory)
            && Directory.Exists(_report.ReportDirectory)
                ? Visibility.Visible
                : Visibility.Collapsed;

        _root.Visibility = Visibility.Visible;
    }
}
