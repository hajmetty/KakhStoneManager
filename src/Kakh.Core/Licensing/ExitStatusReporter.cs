using System.Runtime.InteropServices;

namespace Kakh.Core.Licensing;

/// <summary>
/// گزارش وضعیت خروج غیرعادی نرم‌افزار
/// - در هر بستن برنامه، فایل last-session.json نوشته می‌شود.
/// - در اجرای بعدی، اگر فایل موجود ولی lastExitMode != normal باشد، یعنی بستن غیرعادی.
/// - نوع خروج: قطعی برق، Shut down، Restart، Kill Process، Crash، Unknown
/// </summary>
public interface IExitStatusReporter
{
    void MarkNormalExit();
    void MarkAbnormalExit(ExitType exitType);
    ExitReport? CheckPreviousExit();
    void Clear();
}

public enum ExitType
{
    Normal,
    Shutdown,
    Restart,
    PowerOutage,
    ProcessKilled,
    ApplicationCrash,
    AntivirusInterrupted,
    WindowsUpdate,
    Unknown
}

public class ExitReport
{
    public DateTime? LastExitAt { get; set; }
    public ExitType LastExitMode { get; set; }
    public int? LastUserId { get; set; }
    public string? LastActivity { get; set; }
}

public class ExitStatusReporter : IExitStatusReporter
{
    private readonly string _stateFilePath;

    public ExitStatusReporter(string stateFilePath)
    {
        _stateFilePath = stateFilePath ?? throw new ArgumentNullException(nameof(stateFilePath));
    }

    public void MarkNormalExit()
    {
        WriteState(ExitType.Normal, null, null);
    }

    public void MarkAbnormalExit(ExitType exitType)
    {
        // این متد معمولاً قبل از شروع shutdown سیستم یا در رویداد SessionEnding فراخوانی می‌شود
        WriteState(exitType, null, null);
    }

    public ExitReport? CheckPreviousExit()
    {
        if (!File.Exists(_stateFilePath))
            return null;

        try
        {
            var json = File.ReadAllText(_stateFilePath);
            var report = System.Text.Json.JsonSerializer.Deserialize<ExitReport>(json);
            return report;
        }
        catch
        {
            return new ExitReport { LastExitMode = ExitType.Unknown };
        }
    }

    public void Clear()
    {
        if (File.Exists(_stateFilePath))
        {
            try { File.Delete(_stateFilePath); }
            catch { /* ignore */ }
        }
    }

    private void WriteState(ExitType exitType, int? userId, string? lastActivity)
    {
        var directory = Path.GetDirectoryName(_stateFilePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var report = new ExitReport
        {
            LastExitAt = DateTime.Now,
            LastExitMode = exitType,
            LastUserId = userId,
            LastActivity = lastActivity
        };

        var json = System.Text.Json.JsonSerializer.Serialize(report);
        File.WriteAllText(_stateFilePath, json);
    }
}
