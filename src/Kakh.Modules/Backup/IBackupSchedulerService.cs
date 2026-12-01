using System.Windows.Threading;
using Kakh.Core.Logging;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Backup;

/// <summary>
/// سرویس زمان‌بندی بکاپ خودکار روزانه
///
/// ویژگی‌ها:
/// - اجرای بکاپ در زمان مشخص (مثلاً 02:00 بامداد)
/// - هشدار ۱۰ دقیقه قبل از بکاپ (حداکثر ۱۵ ثانیه نمایش)
/// - اگر کاربر روی صفحه کلیک کند، هشدار بسته می‌شود
/// - اجرای بکاپ در پس‌زمینه بدون اختلال در نرم‌افزار
///
/// NOTE: این سرویس با DispatcherTimer در WPF اجرا می‌شود.
/// در پیاده‌سازی نهایی با IHostedService یا Windows Task Scheduler قابل جایگزینی است.
/// </summary>
public interface IBackupSchedulerService
{
    /// <summary>شروع زمان‌بندی با تنظیمات مشخص</summary>
    Task StartAsync(BackupSettings settings);

    /// <summary>توقف زمان‌بندی</summary>
    Task StopAsync();

    /// <summary>آیا زمان‌بندی فعال است؟</summary>
    bool IsRunning { get; }

    /// <summary>زمان بعدی بکاپ</summary>
    DateTime? NextBackupTime { get; }

    /// <summary>رویداد هشدار قبل از بکاپ</summary>
    event EventHandler<BackupWarningEventArgs>? BackupWarning;

    /// <summary>رویداد شروع بکاپ</summary>
    event EventHandler<BackupStartedEventArgs>? BackupStarted;

    /// <summary>رویداد پایان بکاپ</summary>
    event EventHandler<BackupCompletedEventArgs>? BackupCompleted;
}

public class BackupWarningEventArgs : EventArgs
{
    public DateTime BackupTime { get; set; }
    public int MinutesUntilBackup { get; set; }
    public int DisplayDurationSeconds { get; set; }
}

public class BackupStartedEventArgs : EventArgs
{
    public DateTime StartedAt { get; set; }
}

public class BackupCompletedEventArgs : EventArgs
{
    public DateTime CompletedAt { get; set; }
    public bool IsSuccessful { get; set; }
    public string FileName { get; set; } = string.Empty;
    public double FileSizeKB { get; set; }
    public string? ErrorMessage { get; set; }
}

public class BackupSchedulerService : IBackupSchedulerService
{
    private readonly IBackupService _backupService;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<BackupSchedulerService> _logger;
    private readonly DispatcherTimer _checkTimer;
    private readonly DispatcherTimer _warningTimer;

    private BackupSettings? _settings;
    private DateTime? _nextBackupTime;
    private DateTime? _warningShownAt;
    private bool _warningDismissed;
    private int _currentUserId;

    public bool IsRunning { get; private set; }
    public DateTime? NextBackupTime => _nextBackupTime;

    public event EventHandler<BackupWarningEventArgs>? BackupWarning;
    public event EventHandler<BackupStartedEventArgs>? BackupStarted;
    public event EventHandler<BackupCompletedEventArgs>? BackupCompleted;

    public BackupSchedulerService(
        IBackupService backupService,
        IAuditLogger auditLogger,
        ILogger<BackupSchedulerService> logger)
    {
        _backupService = backupService;
        _auditLogger = auditLogger;
        _logger = logger;

        // تایمر بررسی هر ۱ دقیقه
        _checkTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(1)
        };
        _checkTimer.Tick += OnCheckTimerTick;

        // تایمر نمایش هشدار (۱۵ ثانیه)
        _warningTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _warningTimer.Tick += OnWarningTimerTick;
    }

    public Task StartAsync(BackupSettings settings)
    {
        _settings = settings;
        _currentUserId = 0; // در پیاده‌سازی نهایی از کاربر فعلی گرفته می‌شود

        if (!settings.AutoBackupEnabled)
        {
            _logger.LogInformation("Auto backup is disabled");
            return Task.CompletedTask;
        }

        // محاسبه زمان بعدی بکاپ
        _nextBackupTime = CalculateNextBackupTime(settings.BackupTime);
        _warningDismissed = false;

        _checkTimer.Start();
        IsRunning = true;

        _logger.LogInformation("Backup scheduler started. Next backup at {NextBackup}", _nextBackupTime);

        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        _checkTimer.Stop();
        _warningTimer.Stop();
        IsRunning = false;
        _nextBackupTime = null;

        _logger.LogInformation("Backup scheduler stopped");

        return Task.CompletedTask;
    }

    /// <summary>
    /// کاربر هشدار را رد کرده — هشدار بسته می‌شود
    /// </summary>
    public void DismissWarning()
    {
        _warningDismissed = true;
        _warningTimer.Stop();
        _logger.LogInformation("Backup warning dismissed by user");
    }

    private void OnCheckTimerTick(object? sender, EventArgs e)
    {
        if (_settings == null || _nextBackupTime == null) return;

        var now = DateTime.Now;
        var minutesUntilBackup = (_nextBackupTime.Value - now).TotalMinutes;

        // بررسی زمان هشدار (۱۰ دقیقه قبل)
        if (!_warningDismissed &&
            !_warningTimer.IsEnabled &&
            minutesUntilBackup <= _settings.WarnMinutesBefore &&
            minutesUntilBackup > 0)
        {
            // نمایش هشدار
            _warningShownAt = now;
            _warningTimer.Interval = TimeSpan.FromSeconds(_settings.WarnDurationSeconds);
            _warningTimer.Start();

            BackupWarning?.Invoke(this, new BackupWarningEventArgs
            {
                BackupTime = _nextBackupTime.Value,
                MinutesUntilBackup = (int)Math.Ceiling(minutesUntilBackup),
                DisplayDurationSeconds = _settings.WarnDurationSeconds
            });

            _logger.LogInformation("Backup warning shown. Backup in {Minutes} minutes", (int)minutesUntilBackup);
        }

        // بررسی زمان بکاپ
        if (now >= _nextBackupTime.Value)
        {
            _ = ExecuteBackupAsync();
        }
    }

    private void OnWarningTimerTick(object? sender, EventArgs e)
    {
        // پس از ۱۵ ثانیه، هشدار خودکار بسته می‌شود
        _warningTimer.Stop();
        _warningDismissed = true;
        _logger.LogInformation("Backup warning auto-dismissed after 15 seconds");
    }

    private async Task ExecuteBackupAsync()
    {
        if (_settings == null) return;

        _warningTimer.Stop();
        _warningDismissed = false;

        BackupStarted?.Invoke(this, new BackupStartedEventArgs { StartedAt = DateTime.Now });

        _logger.LogInformation("Starting scheduled backup");

        try
        {
            var history = await _backupService.CreateBackupAsync(_currentUserId, isAuto: true);

            BackupCompleted?.Invoke(this, new BackupCompletedEventArgs
            {
                CompletedAt = DateTime.Now,
                IsSuccessful = history.Status == BackupStatus.Success,
                FileName = history.FileName,
                FileSizeKB = history.FileSizeKB,
                ErrorMessage = history.ErrorMessage
            });

            // محاسبه زمان بعدی بکاپ (فردا همان ساعت)
            _nextBackupTime = CalculateNextBackupTime(_settings.BackupTime);
            _logger.LogInformation("Next backup scheduled at {NextBackup}", _nextBackupTime);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Scheduled backup failed");

            BackupCompleted?.Invoke(this, new BackupCompletedEventArgs
            {
                CompletedAt = DateTime.Now,
                IsSuccessful = false,
                ErrorMessage = ex.Message
            });

            // در صورت خطا، بکاپ بعدی فردا همان ساعت
            _nextBackupTime = CalculateNextBackupTime(_settings.BackupTime);
        }
    }

    /// <summary>
    /// محاسبه زمان بعدی بکاپ
    /// اگر ساعت فعلی قبل از ساعت بکاپ است → امروز همان ساعت
    /// اگر گذشته است → فردا همان ساعت
    /// </summary>
    private static DateTime CalculateNextBackupTime(TimeSpan backupTime)
    {
        var now = DateTime.Now;
        var today = now.Date.Add(backupTime);

        if (today > now)
            return today;

        return today.AddDays(1);
    }
}
