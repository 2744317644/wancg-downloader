using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WnacgDownloader.Core;

public enum BatchItemOutcome
{
    Downloaded,
    Skipped,
    Failed,
    NotStarted,
}

public sealed class BatchItemResult
{
    public int Index { get; set; }
    public string Aid { get; set; } = "";
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public BatchItemOutcome Outcome { get; set; } = BatchItemOutcome.NotStarted;
    public string Reason { get; set; } = "";
    public string OutputFolder { get; set; } = "";
    public double Seconds { get; set; }
    public DateTime? FinishedAt { get; set; }
}

public sealed class BatchDownloadReport
{
    public DateTime StartedAt { get; set; }
    public DateTime FinishedAt { get; set; }
    public string DownloadDirectory { get; set; } = "";
    public string ReportDirectory { get; set; } = "";
    public bool Stopped { get; set; }
    public List<BatchItemResult> Items { get; set; } = new();
    public string? ReportPath { get; set; }
    public string? CsvPath { get; set; }
    public string? WriteError { get; set; }
    public int TotalCount { get; set; }
    public int DownloadedCount { get; set; }
    public int SkippedCount { get; set; }
    public int FailedCount { get; set; }
    public int NotStartedCount { get; set; }

    public double DurationSeconds => Math.Max(0, (FinishedAt - StartedAt).TotalSeconds);
    public bool HasReportFile => !string.IsNullOrEmpty(ReportPath) && File.Exists(ReportPath);
}

/// <summary>
/// Writes a human-readable report after a bookmark batch download and keeps
/// the latest report metadata in a small json file so the UI can reopen it.
/// </summary>
public static class DownloadReportService
{
    public const string FolderName = "下载报告";

    public static event Action? ReportsChanged;

    private static readonly UTF8Encoding Utf8Bom = new(encoderShouldEmitUTF8Identifier: true);

    private static readonly JsonSerializerOptions MetaJsonOptions = new()
    {
        WriteIndented = true,
    };

    private sealed class ReportMeta
    {
        public string ReportPath { get; set; } = "";
        public string? CsvPath { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime FinishedAt { get; set; }
        public bool Stopped { get; set; }
        public int Total { get; set; }
        public int Downloaded { get; set; }
        public int Skipped { get; set; }
        public int Failed { get; set; }
        public int NotStarted { get; set; }
        public string DownloadDirectory { get; set; } = "";
    }

    public static BatchDownloadReport WriteBatchReport(
        string downloadDirectory,
        IReadOnlyList<BatchItemResult> items,
        DateTime startedAt,
        bool stopped
    )
    {
        var finishedAt = DateTime.Now;
        var baseDir = SettingsStore.Expand(downloadDirectory);
        var report = new BatchDownloadReport
        {
            StartedAt = startedAt,
            FinishedAt = finishedAt,
            DownloadDirectory = baseDir,
            Stopped = stopped,
            Items = items.ToList(),
            TotalCount = items.Count,
            DownloadedCount = items.Count(i => i.Outcome == BatchItemOutcome.Downloaded),
            SkippedCount = items.Count(i => i.Outcome == BatchItemOutcome.Skipped),
            FailedCount = items.Count(i => i.Outcome == BatchItemOutcome.Failed),
            NotStartedCount = items.Count(i => i.Outcome == BatchItemOutcome.NotStarted),
        };

        var primary = Path.Combine(baseDir, FolderName);
        var directories = new List<string> { primary };
        var fallback = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Yomio",
            FolderName
        );
        if (!string.Equals(primary, fallback, StringComparison.OrdinalIgnoreCase))
        {
            directories.Add(fallback);
        }

        foreach (var dir in directories)
        {
            try
            {
                Directory.CreateDirectory(dir);
                var stamp = UniqueStamp(finishedAt, dir);
                var txtPath = Path.Combine(dir, $"Yomio-批量下载报告-{stamp}.txt");
                var csvPath = Path.Combine(dir, $"Yomio-批量下载报告-{stamp}.csv");

                File.WriteAllText(txtPath, BuildText(report), Utf8Bom);
                File.WriteAllText(csvPath, BuildCsv(report), Utf8Bom);

                var meta = new ReportMeta
                {
                    ReportPath = txtPath,
                    CsvPath = csvPath,
                    StartedAt = report.StartedAt,
                    FinishedAt = report.FinishedAt,
                    Stopped = report.Stopped,
                    Total = report.TotalCount,
                    Downloaded = report.DownloadedCount,
                    Skipped = report.SkippedCount,
                    Failed = report.FailedCount,
                    NotStarted = report.NotStartedCount,
                    DownloadDirectory = baseDir,
                };
                var metaPath = Path.Combine(dir, "latest.json");
                File.WriteAllText(metaPath, JsonSerializer.Serialize(meta, MetaJsonOptions), Utf8Bom);

                report.ReportDirectory = dir;
                report.ReportPath = txtPath;
                report.CsvPath = csvPath;
                report.WriteError = null;
                ReportsChanged?.Invoke();
                return report;
            }
            catch (Exception ex)
            {
                report.WriteError = DescribeError(ex);
            }
        }

        report.ReportDirectory = primary;
        report.WriteError ??= "无法写入下载报告目录";
        ReportsChanged?.Invoke();
        return report;
    }

    public static BatchDownloadReport? FindLatest(string downloadDirectory)
    {
        var dir = Path.Combine(SettingsStore.Expand(downloadDirectory), FolderName);
        try
        {
            var metaPath = Path.Combine(dir, "latest.json");
            if (!File.Exists(metaPath))
            {
                return null;
            }

            var meta = JsonSerializer.Deserialize<ReportMeta>(File.ReadAllText(metaPath));
            if (meta == null || string.IsNullOrWhiteSpace(meta.ReportPath) || !File.Exists(meta.ReportPath))
            {
                return null;
            }

            return new BatchDownloadReport
            {
                StartedAt = meta.StartedAt,
                FinishedAt = meta.FinishedAt,
                DownloadDirectory = meta.DownloadDirectory,
                ReportDirectory = dir,
                Stopped = meta.Stopped,
                ReportPath = meta.ReportPath,
                CsvPath = !string.IsNullOrWhiteSpace(meta.CsvPath) && File.Exists(meta.CsvPath) ? meta.CsvPath : null,
                TotalCount = meta.Total,
                DownloadedCount = meta.Downloaded,
                SkippedCount = meta.Skipped,
                FailedCount = meta.Failed,
                NotStartedCount = meta.NotStarted,
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Turn an exception into one readable, single-line reason.</summary>
    public static string DescribeError(Exception ex)
    {
        var raw = ex.Message ?? "";
        var text = ex switch
        {
            OperationCanceledException => "网络请求超时或被中断",
            WnacgException => raw,
            UnauthorizedAccessException => "没有写入权限：" + raw,
            IOException => "文件读写失败：" + raw,
            System.Net.Http.HttpRequestException => "网络连接失败：" + raw,
            _ => string.IsNullOrWhiteSpace(raw) ? ex.GetType().Name : raw,
        };
        return NormalizeReason(text);
    }

    public static string NormalizeReason(string? reason)
    {
        var text = Regex.Replace(reason ?? "", @"\s+", " ").Trim();
        if (text.Length > 400)
        {
            text = text[..397] + "...";
        }
        return text;
    }

    public static string ReasonText(BatchItemResult item)
    {
        var reason = NormalizeReason(item.Reason);
        if (!string.IsNullOrEmpty(reason))
        {
            return reason;
        }
        return item.Outcome switch
        {
            BatchItemOutcome.Downloaded => "",
            BatchItemOutcome.Skipped => "本地已存在，已跳过",
            BatchItemOutcome.Failed => "未知原因",
            _ => "批量任务已结束，但这一项没有开始下载。",
        };
    }

    public static void OpenFile(string? path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
        }
        catch
        {
            // Opening a report is best effort; the path is still shown in the UI.
        }
    }

    public static void OpenFolder(string? directory)
    {
        try
        {
            if (string.IsNullOrEmpty(directory))
            {
                return;
            }
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{directory}\"",
                UseShellExecute = true,
            });
        }
        catch
        {
            // Best effort only.
        }
    }

    private static string UniqueStamp(DateTime finishedAt, string dir)
    {
        var stamp = finishedAt.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var candidate = stamp;
        var suffix = 2;
        while (
            File.Exists(Path.Combine(dir, $"Yomio-批量下载报告-{candidate}.txt"))
            || File.Exists(Path.Combine(dir, $"Yomio-批量下载报告-{candidate}.csv"))
        )
        {
            candidate = $"{stamp}-{suffix}";
            suffix++;
        }
        return candidate;
    }

    private static string BuildText(BatchDownloadReport report)
    {
        var sb = new StringBuilder(4096);
        sb.AppendLine("Yomio 批量下载报告");
        sb.AppendLine(new string('=', 48));
        sb.AppendLine($"开始时间：{report.StartedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"结束时间：{report.FinishedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"总耗时：{report.DurationSeconds:0.0} 秒");
        sb.AppendLine($"下载目录：{report.DownloadDirectory}");
        sb.AppendLine($"任务状态：{(report.Stopped ? "用户手动停止" : "已完成")}");
        sb.AppendLine(
            $"统计：共 {report.TotalCount} 项，已下载 {report.DownloadedCount} 项，"
                + $"已跳过 {report.SkippedCount} 项，下载失败 {report.FailedCount} 项，"
                + $"未下载 {report.NotStartedCount} 项"
        );
        sb.AppendLine();
        sb.AppendLine("说明：“已下载”表示本次新保存到本地；“已跳过”表示本地已有相同作品，未重复下载；“下载失败”表示解析或下载过程中出错；“未下载”表示任务被停止后尚未开始。");
        sb.AppendLine();

        AppendSection(sb, "一、已下载", report, BatchItemOutcome.Downloaded);
        AppendSection(sb, "二、已跳过（本地已存在）", report, BatchItemOutcome.Skipped);
        AppendSection(sb, "三、下载失败", report, BatchItemOutcome.Failed);
        AppendSection(sb, "四、未下载（任务停止或异常中断）", report, BatchItemOutcome.NotStarted);

        return sb.ToString();
    }

    private static void AppendSection(
        StringBuilder sb,
        string heading,
        BatchDownloadReport report,
        BatchItemOutcome outcome
    )
    {
        var items = report.Items.Where(i => i.Outcome == outcome).ToList();
        if (items.Count == 0)
        {
            return;
        }

        sb.AppendLine($"【{heading}】({items.Count} 项)");
        sb.AppendLine(new string('-', 48));
        foreach (var item in items)
        {
            var title = string.IsNullOrWhiteSpace(item.Title) ? $"（未获取到标题）aid {item.Aid}" : item.Title;
            sb.AppendLine($"{item.Index}. {title}");
            sb.AppendLine($"   aid：{item.Aid}");
            sb.AppendLine($"   链接：{item.Url}");
            if (item.Outcome is BatchItemOutcome.Downloaded or BatchItemOutcome.Skipped)
            {
                sb.AppendLine($"   保存位置：{item.OutputFolder}");
            }
            if (item.Outcome != BatchItemOutcome.Downloaded)
            {
                sb.AppendLine($"   原因：{ReasonText(item)}");
            }
            if (item.Seconds > 0)
            {
                sb.AppendLine($"   耗时：{item.Seconds:0.0} 秒");
            }
            sb.AppendLine();
        }
        sb.AppendLine();
    }

    private static string BuildCsv(BatchDownloadReport report)
    {
        var sb = new StringBuilder(4096);
        sb.AppendLine("序号,aid,标题,链接,状态,原因,保存位置,耗时(秒),完成时间");
        foreach (var item in report.Items)
        {
            var state = item.Outcome switch
            {
                BatchItemOutcome.Downloaded => "已下载",
                BatchItemOutcome.Skipped => "已跳过",
                BatchItemOutcome.Failed => "下载失败",
                _ => "未下载",
            };
            sb.Append(Csv(item.Index.ToString(CultureInfo.InvariantCulture))).Append(',');
            sb.Append(Csv(item.Aid)).Append(',');
            sb.Append(Csv(item.Title)).Append(',');
            sb.Append(Csv(item.Url)).Append(',');
            sb.Append(Csv(state)).Append(',');
            sb.Append(Csv(item.Outcome == BatchItemOutcome.Downloaded ? "" : ReasonText(item))).Append(',');
            sb.Append(Csv(item.OutputFolder)).Append(',');
            sb.Append(Csv(item.Seconds.ToString("0.0", CultureInfo.InvariantCulture))).Append(',');
            sb.Append(Csv(item.FinishedAt?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? ""));
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static string Csv(string? value)
    {
        var text = (value ?? "").Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
        if (text.Contains(',') || text.Contains('"'))
        {
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }
        return text;
    }
}
