using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Kakh.Core.Crypto;
using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Backup;

/// <summary>
/// مدل تنظیمات بکاپ
/// </summary>
public class BackupSettings
{
    public bool AutoBackupEnabled { get; set; } = true;
    public TimeSpan BackupTime { get; set; } = new(2, 0, 0); // 02:00 بامداد
    public string BackupPath { get; set; } = string.Empty;
    public bool EncryptionEnabled { get; set; } = true;
    public int WarnMinutesBefore { get; set; } = 10;
    public int WarnDurationSeconds { get; set; } = 15;
}

/// <summary>
/// مدل گزارش فایل بکاپ
/// </summary>
public class BackupFileInfo
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public double FileSizeKB { get; set; }
    public string SizeDisplay { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string TypeDisplay { get; set; } = string.Empty;
    public string StatusDisplay { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// نتیجه اعتبارسنجی فایل بکاپ
/// </summary>
public class BackupValidationResult
{
    public bool IsValid { get; set; }
    public string? ErrorMessage { get; set; }
    public long RecordCount { get; set; }
    public DateTime? BackupDate { get; set; }
}

/// <summary>
/// سرویس پشتیبان‌گیری و بازگردانی
///
/// ویژگی‌ها:
/// - بکاپ خودکار روزانه با زمان قابل تنظیم
/// - مسیر بکاپ نباید در درایو ویندوز باشد
/// - هشدار ۱۰ دقیقه قبل از بکاپ (حداکثر ۱۵ ثانیه نمایش)
/// - فرمت فایل: backup_YYYY-MM-DD_HH-MM.json با AES-256
/// - اعتبارسنجی checksum هنگام Restore
/// - گزارش فایل‌های بکاپ با نام و حجم (KB)
/// </summary>
public interface IBackupService
{
    /// <summary>دریافت تنظیمات بکاپ</summary>
    Task<BackupSettings> GetSettingsAsync();

    /// <summary>ذخیره تنظیمات بکاپ</summary>
    Task<bool> SaveSettingsAsync(int userId, BackupSettings settings);

    /// <summary>ایجاد بکاپ (دستی یا خودکار)</summary>
    Task<BackupHistory> CreateBackupAsync(int userId, bool isAuto = false);

    /// <summary>بازگردانی از فایل بکاپ</summary>
    Task<ServiceResult> RestoreAsync(int userId, string backupFilePath);

    /// <summary>اعتبارسنجی فایل بکاپ بدون بازگردانی</summary>
    Task<BackupValidationResult> ValidateBackupFileAsync(string backupFilePath);

    /// <summary>دریافت تاریخچه فایل‌های بکاپ</summary>
    Task<IEnumerable<BackupFileInfo>> GetHistoryAsync();

    /// <summary>بررسی فضای کافی در مسیر بکاپ</summary>
    Task<(bool hasSpace, long availableMB, string message)> CheckDiskSpaceAsync(string path);

    /// <summary>بررسی اینکه مسیر در درایو ویندوز نیست</summary>
    Task<bool> IsPathSafeAsync(string path);

    /// <summary>زمانبندی بکاپ خودکار</summary>
    Task<bool> ScheduleAutoBackupAsync(BackupSettings settings);
}

public class BackupService : IBackupService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IAesCryptoProvider _crypto;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<BackupService> _logger;

    private const string EncryptionKey = "kakh-backup-key-2026";
    private const string EncryptionSalt = "backup-salt";
    private const long MinRequiredSpaceMB = 100; // حداقل ۱۰۰ مگابایت فضای آزاد

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public BackupService(
        Data.Context.KakhDbContext dbContext,
        IAesCryptoProvider crypto,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<BackupService> logger)
    {
        _dbContext = dbContext;
        _crypto = crypto;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    /// <summary>
    /// دریافت تنظیمات بکاپ از فایل پیکربندی
    /// </summary>
    public async Task<BackupSettings> GetSettingsAsync()
    {
        // NOTE: در پیاده‌سازی نهایی، تنظیمات در فایل جداگانه backup.settings.json ذخیره می‌شوند
        // فعلاً پیش‌فرض برمی‌گردد
        return await Task.FromResult(new BackupSettings
        {
            AutoBackupEnabled = true,
            BackupTime = new TimeSpan(2, 0, 0),
            BackupPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KakhStoneManager", "backups"),
            EncryptionEnabled = true,
            WarnMinutesBefore = 10,
            WarnDurationSeconds = 15
        });
    }

    public async Task<bool> SaveSettingsAsync(int userId, BackupSettings settings)
    {
        try
        {
            // بررسی مسیر امن
            if (!await IsPathSafeAsync(settings.BackupPath))
            {
                _logger.LogWarning("Unsafe backup path: {Path}", settings.BackupPath);
                return false;
            }

            // ایجاد مسیر در صورت عدم وجود
            if (!Directory.Exists(settings.BackupPath))
            {
                Directory.CreateDirectory(settings.BackupPath);
            }

            // NOTE: در پیاده‌سازی نهایی، در فایل backup.settings.json ذخیره می‌شود
            _auditLogger.Log(userId, AuditAction.ChangeSettings,
                $"به‌روزرسانی تنظیمات بکاپ: مسیر='{settings.BackupPath}' زمان='{settings.BackupTime}'");

            return await Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save backup settings");
            return false;
        }
    }

    /// <summary>
    /// ایجاد بکاپ
    ///
    /// مراحل:
    /// ۱. استخراج همه داده‌ها از دیتابیس به یک مدل در حافظه
    /// ۲. تبدیل به JSON
    /// ۳. محاسبه checksum (SHA-256)
    /// ۴. رمزنگاری کل با AES-256
    /// ۵. ذخیره در فایل با نام backup_YYYY-MM-DD_HH-MM.json
    /// ۶. ثبت در جدول BackupHistory
    /// </summary>
    public async Task<BackupHistory> CreateBackupAsync(int userId, bool isAuto = false)
    {
        var settings = await GetSettingsAsync();
        var now = _calendar.NowInTehran();
        var pdate = _calendar.NowInTehranAsPersianDate();

        // نام فایل: backup_YYYY-MM-DD_HH-MM.json
        var fileName = $"backup_{pdate.Year:0000}-{pdate.Month:00}-{pdate.Day:00}_{now.Hour:00}-{now.Minute:00}.json";
        var filePath = Path.Combine(settings.BackupPath, fileName);

        // ایجاد مسیر در صورت عدم وجود
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var history = new BackupHistory
        {
            FileName = fileName,
            FilePath = filePath,
            BackupType = isAuto ? BackupType.Auto : BackupType.Manual,
            Status = BackupStatus.Success,
            CreatedAt = _calendar.FormatDateTime(DateTime.Now)
        };

        try
        {
            // بررسی فضای کافی
            var (hasSpace, availableMB, message) = await CheckDiskSpaceAsync(settings.BackupPath);
            if (!hasSpace)
            {
                history.Status = BackupStatus.Failed;
                history.ErrorMessage = message;
                _dbContext.BackupHistories.Add(history);
                await _dbContext.SaveChangesAsync();

                _auditLogger.Log(userId, AuditAction.BackupNow,
                    $"بکاپ ناموفق — فضای کافی نیست: {message}");
                return history;
            }

            // استخراج داده‌ها
            var backupData = await ExtractAllDataAsync();

            // محاسبه checksum
            var jsonData = JsonSerializer.Serialize(backupData, JsonOptions);
            var checksum = ComputeChecksum(jsonData);

            // ساخت مدل بکاپ با checksum
            var backupContainer = new BackupContainer
            {
                Version = "1.0.0",
                CreatedAt = history.CreatedAt,
                Checksum = checksum,
                Data = backupData
            };

            var fullJson = JsonSerializer.Serialize(backupContainer, JsonOptions);

            // رمزنگاری (در صورت فعال بودن)
            var fileContent = settings.EncryptionEnabled
                ? _crypto.EncryptString(fullJson, EncryptionKey, EncryptionSalt)
                : fullJson;

            // ذخیره در فایل
            await File.WriteAllTextAsync(filePath, fileContent);

            // محاسبه حجم
            var fileInfo = new FileInfo(filePath);
            history.FileSizeKB = Math.Round(fileInfo.Length / 1024.0, 2);

            _dbContext.BackupHistories.Add(history);
            await _dbContext.SaveChangesAsync();

            _auditLogger.Log(userId, AuditAction.BackupNow,
                $"بکاپ موفق ({(isAuto ? "خودکار" : "دستی")}): {fileName} — حجم: {history.FileSizeKB} KB");

            _logger.LogInformation("Backup created: {FileName} Size: {Size}KB", fileName, history.FileSizeKB);

            return history;
        }
        catch (Exception ex)
        {
            history.Status = BackupStatus.Failed;
            history.ErrorMessage = ex.Message;

            _dbContext.BackupHistories.Add(history);
            await _dbContext.SaveChangesAsync();

            _auditLogger.LogWithException(userId, AuditAction.BackupNow,
                "خطا در بکاپ‌گیری", ex);

            _logger.LogError(ex, "Backup failed");
            return history;
        }
    }

    /// <summary>
    /// بازگردانی از فایل بکاپ
    ///
    /// مراحل:
    /// ۱. اعتبارسنجی فایل (checksum)
    /// ۲. نمایش پیش‌نمایش داده‌ها به کاربر
    /// ۳. بکاپ خودکار از داده‌های فعلی قبل از Restore
    /// ۴. تأیید نهایی توسط کاربر
    /// ۵. پاکسازی داده‌های فعلی
    /// ۶. درج داده‌های بکاپ
    /// </summary>
    public async Task<ServiceResult> RestoreAsync(int userId, string backupFilePath)
    {
        if (!File.Exists(backupFilePath))
            return ServiceResult.Fail("فایل بکاپ یافت نشد.", "FILE_NOT_FOUND");

        try
        {
            // ۱. اعتبارسنجی
            var validation = await ValidateBackupFileAsync(backupFilePath);
            if (!validation.IsValid)
                return ServiceResult.Fail($"فایل بکاپ معتبر نیست: {validation.ErrorMessage}", "INVALID_FILE");

            // ۲. بکاپ خودکار از داده‌های فعلی قبل از Restore
            _logger.LogInformation("Creating pre-restore backup...");
            await CreateBackupAsync(userId, isAuto: false);

            // ۳. خواندن فایل بکاپ
            var fileContent = await File.ReadAllTextAsync(backupFilePath);

            // ۴. رمزگشایی
            string json;
            var settings = await GetSettingsAsync();
            try
            {
                json = settings.EncryptionEnabled
                    ? _crypto.DecryptString(fileContent, EncryptionKey, EncryptionSalt)
                    : fileContent;
            }
            catch
            {
                // اگر رمزگشایی ناموفق بود، شاید فایل رمزنگاری‌نشده است
                json = fileContent;
            }

            // ۵. تجزیه
            var container = JsonSerializer.Deserialize<BackupContainer>(json, JsonOptions);
            if (container == null)
                return ServiceResult.Fail("ساختار فایل بکاپ نامعتبر است.", "INVALID_STRUCTURE");

            // ۶. بررسی checksum
            var dataJson = JsonSerializer.Serialize(container.Data, JsonOptions);
            var computedChecksum = ComputeChecksum(dataJson);
            if (!string.Equals(computedChecksum, container.Checksum, StringComparison.OrdinalIgnoreCase))
            {
                return ServiceResult.Fail(
                    "checksum فایل بکاپ نامعتبر است. فایل ممکن است خراب شده باشد.",
                    "CHECKSUM_MISMATCH");
            }

            // ۷. پاکسازی داده‌های فعلی
            // NOTE: در پیاده‌سازی نهایی، باید با احتیاط کامل انجام شود
            // و در یک transaction باشد
            await ClearDatabaseAsync();

            // ۸. درج داده‌های بکاپ
            await RestoreDataAsync(container.Data);

            _auditLogger.Log(userId, AuditAction.Restore,
                $"بازگردانی موفق از فایل {Path.GetFileName(backupFilePath)}. رکوردها: {validation.RecordCount}");

            _logger.LogInformation("Restore completed from {File}", backupFilePath);

            return ServiceResult.Ok();
        }
        catch (Exception ex)
        {
            _auditLogger.LogWithException(userId, AuditAction.Restore,
                $"خطا در بازگردانی: {ex.Message}", ex);
            _logger.LogError(ex, "Restore failed");
            return ServiceResult.Fail($"خطا در بازگردانی: {ex.Message}", "RESTORE_ERROR");
        }
    }

    /// <summary>
    /// اعتبارسنجی فایل بکاپ بدون بازگردانی
    /// </summary>
    public async Task<BackupValidationResult> ValidateBackupFileAsync(string backupFilePath)
    {
        var result = new BackupValidationResult();

        if (!File.Exists(backupFilePath))
        {
            result.ErrorMessage = "فایل یافت نشد.";
            return result;
        }

        try
        {
            var fileContent = await File.ReadAllTextAsync(backupFilePath);

            // تلاش برای رمزگشایی
            string json;
            try
            {
                json = _crypto.DecryptString(fileContent, EncryptionKey, EncryptionSalt);
            }
            catch
            {
                // شاید رمزنگاری‌نشده است
                json = fileContent;
            }

            var container = JsonSerializer.Deserialize<BackupContainer>(json, JsonOptions);
            if (container == null)
            {
                result.ErrorMessage = "ساختار فایل نامعتبر.";
                return result;
            }

            // بررسی checksum
            var dataJson = JsonSerializer.Serialize(container.Data, JsonOptions);
            var computedChecksum = ComputeChecksum(dataJson);
            if (!string.Equals(computedChecksum, container.Checksum, StringComparison.OrdinalIgnoreCase))
            {
                result.ErrorMessage = "checksum نامعتبر — فایل خراب است.";
                return result;
            }

            result.IsValid = true;
            result.BackupDate = DateTime.TryParse(container.CreatedAt, out var dt) ? dt : null;
            result.RecordCount = CountRecords(container.Data);

            return result;
        }
        catch (Exception ex)
        {
            result.ErrorMessage = $"خطا در اعتبارسنجی: {ex.Message}";
            return result;
        }
    }

    public async Task<IEnumerable<BackupFileInfo>> GetHistoryAsync()
    {
        var histories = await _dbContext.BackupHistories
            .OrderByDescending(b => b.CreatedAt)
            .Take(100)
            .AsNoTracking()
            .ToListAsync();

        return histories.Select(b => new BackupFileInfo
        {
            Id = b.Id,
            FileName = b.FileName,
            FilePath = b.FilePath,
            FileSizeKB = b.FileSizeKB,
            SizeDisplay = FormatFileSize(b.FileSizeKB),
            CreatedAt = b.CreatedAt,
            TypeDisplay = b.BackupType == BackupType.Auto ? "خودکار" : "دستی",
            StatusDisplay = b.Status == BackupStatus.Success ? "موفق" : "ناموفق",
            ErrorMessage = b.ErrorMessage
        }).ToList();
    }

    /// <summary>
    /// بررسی فضای کافی در مسیر
    /// </summary>
    public async Task<(bool hasSpace, long availableMB, string message)> CheckDiskSpaceAsync(string path)
    {
        try
        {
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }

            var drive = new DriveInfo(Path.GetPathRoot(path) ?? path);
            if (!drive.IsReady)
            {
                return (false, 0, "درایو آماده نیست.");
            }

            var availableMB = drive.AvailableFreeSpace / (1024 * 1024);
            if (availableMB < MinRequiredSpaceMB)
            {
                return (false, availableMB,
                    $"فضای کافی نیست. موجود: {availableMB} MB، حداقل لازم: {MinRequiredSpaceMB} MB. لطفاً مسیر دیگری انتخاب کنید.");
            }

            return (true, availableMB, $"فضای موجود: {availableMB} MB");
        }
        catch (Exception ex)
        {
            return (false, 0, $"خطا در بررسی فضای دیسک: {ex.Message}");
        }
    }

    /// <summary>
    /// بررسی اینکه مسیر در درایو ویندوز نیست
    /// </summary>
    public async Task<bool> IsPathSafeAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        try
        {
            var windowsDrive = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var windowsRoot = Path.GetPathRoot(windowsDrive) ?? "C:\\";

            var pathRoot = Path.GetPathRoot(path);
            if (string.IsNullOrEmpty(pathRoot))
                return false;

            // اگر مسیر در همان درایو ویندوز است، ناامن است
            if (string.Equals(pathRoot, windowsRoot, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Backup path is on Windows drive: {Path}", path);
                return false;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// زمان‌بندی بکاپ خودکار
    /// در پیاده‌سازی نهایی، با Windows Task Scheduler یا Hosted Service انجام می‌شود
    /// </summary>
    public async Task<bool> ScheduleAutoBackupAsync(BackupSettings settings)
    {
        try
        {
            // NOTE: در پیاده‌سازی نهایی با IHostedService در ASP.NET یا
            // Windows Task Scheduler در دسکتاپ انجام می‌شود
            // فعلاً فقط بررسی تنظیمات
            if (!settings.AutoBackupEnabled)
                return true;

            if (!await IsPathSafeAsync(settings.BackupPath))
                return false;

            var (hasSpace, _, _) = await CheckDiskSpaceAsync(settings.BackupPath);
            return hasSpace;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to schedule auto backup");
            return false;
        }
    }

    // ===== متدهای کمکی =====

    /// <summary>
    /// استخراج همه داده‌ها از دیتابیس
    /// </summary>
    private async Task<BackupData> ExtractAllDataAsync()
    {
        return new BackupData
        {
            Users = await _dbContext.Users.AsNoTracking().ToListAsync(),
            Permissions = await _dbContext.Permissions.AsNoTracking().ToListAsync(),
            StoreInfo = await _dbContext.StoreInfo.AsNoTracking().ToListAsync(),
            Units = await _dbContext.Units.AsNoTracking().ToListAsync(),
            Products = await _dbContext.Products.AsNoTracking().ToListAsync(),
            InventoryTransactions = await _dbContext.InventoryTransactions.AsNoTracking().ToListAsync(),
            Customers = await _dbContext.Customers.AsNoTracking().ToListAsync(),
            Invoices = await _dbContext.Invoices.AsNoTracking().ToListAsync(),
            InvoiceItems = await _dbContext.InvoiceItems.AsNoTracking().ToListAsync(),
            Checks = await _dbContext.Checks.AsNoTracking().ToListAsync(),
            Returns = await _dbContext.Returns.AsNoTracking().ToListAsync(),
            ReturnItems = await _dbContext.ReturnItems.AsNoTracking().ToListAsync(),
            Incomes = await _dbContext.Incomes.AsNoTracking().ToListAsync(),
            Expenses = await _dbContext.Expenses.AsNoTracking().ToListAsync(),
            ActivityLogs = await _dbContext.ActivityLogs.AsNoTracking().ToListAsync(),
            SmsSettings = await _dbContext.SmsSettings.AsNoTracking().ToListAsync()
        };
    }

    private async Task ClearDatabaseAsync()
    {
        // حذف داده‌ها به ترتیب وابستگی
        _dbContext.ActivityLogs.RemoveRange(_dbContext.ActivityLogs);
        _dbContext.Expenses.RemoveRange(_dbContext.Expenses);
        _dbContext.Incomes.RemoveRange(_dbContext.Incomes);
        _dbContext.ReturnItems.RemoveRange(_dbContext.ReturnItems);
        _dbContext.Returns.RemoveRange(_dbContext.Returns);
        _dbContext.Checks.RemoveRange(_dbContext.Checks);
        _dbContext.InvoiceItems.RemoveRange(_dbContext.InvoiceItems);
        _dbContext.Invoices.RemoveRange(_dbContext.Invoices);
        _dbContext.InventoryTransactions.RemoveRange(_dbContext.InventoryTransactions);
        _dbContext.Products.RemoveRange(_dbContext.Products);
        _dbContext.Units.RemoveRange(_dbContext.Units);
        _dbContext.Customers.RemoveRange(_dbContext.Customers);
        _dbContext.Permissions.RemoveRange(_dbContext.Permissions);
        _dbContext.Users.RemoveRange(_dbContext.Users);
        _dbContext.SmsSettings.RemoveRange(_dbContext.SmsSettings);
        // StoreInfo نگه داشته می‌شود

        await _dbContext.SaveChangesAsync();
    }

    private async Task RestoreDataAsync(BackupData data)
    {
        // درج داده‌ها به ترتیب وابستگی
        if (data.Users?.Any() == true) await _dbContext.Users.AddRangeAsync(data.Users);
        if (data.Permissions?.Any() == true) await _dbContext.Permissions.AddRangeAsync(data.Permissions);
        if (data.StoreInfo?.Any() == true) await _dbContext.StoreInfo.AddRangeAsync(data.StoreInfo);
        if (data.Units?.Any() == true) await _dbContext.Units.AddRangeAsync(data.Units);
        if (data.Products?.Any() == true) await _dbContext.Products.AddRangeAsync(data.Products);
        if (data.Customers?.Any() == true) await _dbContext.Customers.AddRangeAsync(data.Customers);
        if (data.InventoryTransactions?.Any() == true) await _dbContext.InventoryTransactions.AddRangeAsync(data.InventoryTransactions);
        if (data.Invoices?.Any() == true) await _dbContext.Invoices.AddRangeAsync(data.Invoices);
        if (data.InvoiceItems?.Any() == true) await _dbContext.InvoiceItems.AddRangeAsync(data.InvoiceItems);
        if (data.Checks?.Any() == true) await _dbContext.Checks.AddRangeAsync(data.Checks);
        if (data.Returns?.Any() == true) await _dbContext.Returns.AddRangeAsync(data.Returns);
        if (data.ReturnItems?.Any() == true) await _dbContext.ReturnItems.AddRangeAsync(data.ReturnItems);
        if (data.Incomes?.Any() == true) await _dbContext.Incomes.AddRangeAsync(data.Incomes);
        if (data.Expenses?.Any() == true) await _dbContext.Expenses.AddRangeAsync(data.Expenses);
        if (data.ActivityLogs?.Any() == true) await _dbContext.ActivityLogs.AddRangeAsync(data.ActivityLogs);
        if (data.SmsSettings?.Any() == true) await _dbContext.SmsSettings.AddRangeAsync(data.SmsSettings);

        await _dbContext.SaveChangesAsync();
    }

    private static string ComputeChecksum(string data)
    {
        using var sha256 = SHA256.Create();
        var bytes = System.Text.Encoding.UTF8.GetBytes(data);
        var hash = sha256.ComputeHash(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static long CountRecords(BackupData data)
    {
        return (data.Users?.Count ?? 0) +
               (data.Permissions?.Count ?? 0) +
               (data.Products?.Count ?? 0) +
               (data.Units?.Count ?? 0) +
               (data.Customers?.Count ?? 0) +
               (data.Invoices?.Count ?? 0) +
               (data.InvoiceItems?.Count ?? 0) +
               (data.Checks?.Count ?? 0) +
               (data.Returns?.Count ?? 0) +
               (data.ReturnItems?.Count ?? 0) +
               (data.Incomes?.Count ?? 0) +
               (data.Expenses?.Count ?? 0) +
               (data.InventoryTransactions?.Count ?? 0) +
               (data.ActivityLogs?.Count ?? 0);
    }

    private static string FormatFileSize(double sizeKB)
    {
        if (sizeKB < 1024)
            return $"{Kakh.Core.Localization.PersianDate.ToPersianDigits(sizeKB.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))} KB";
        var mb = sizeKB / 1024.0;
        return $"{Kakh.Core.Localization.PersianDate.ToPersianDigits(mb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))} MB";
    }
}

/// <summary>
/// مدل container بکاپ — شامل داده‌ها و checksum
/// </summary>
public class BackupContainer
{
    public string Version { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string Checksum { get; set; } = string.Empty;
    public BackupData Data { get; set; } = new();
}

/// <summary>
/// مدل همه داده‌های قابل بکاپ
/// </summary>
public class BackupData
{
    public List<User>? Users { get; set; }
    public List<Permission>? Permissions { get; set; }
    public List<StoreInfo>? StoreInfo { get; set; }
    public List<Unit>? Units { get; set; }
    public List<Product>? Products { get; set; }
    public List<InventoryTransaction>? InventoryTransactions { get; set; }
    public List<Customer>? Customers { get; set; }
    public List<Invoice>? Invoices { get; set; }
    public List<InvoiceItem>? InvoiceItems { get; set; }
    public List<BankCheck>? Checks { get; set; }
    public List<Return>? Returns { get; set; }
    public List<ReturnItem>? ReturnItems { get; set; }
    public List<Income>? Incomes { get; set; }
    public List<Expense>? Expenses { get; set; }
    public List<ActivityLog>? ActivityLogs { get; set; }
    public List<SmsSetting>? SmsSettings { get; set; }
}
