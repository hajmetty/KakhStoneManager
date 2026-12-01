using System.IO;
using System.Text;
using System.Text.Json;
using Kakh.Core.Crypto;
using Kakh.Core.Localization;
using Microsoft.Extensions.Logging;

namespace Kakh.Core.Logging;

/// <summary>
/// پیاده‌سازی لاگ راه‌دور با رمزنگاری AES-256
/// هر ورودی لاگ به فایل audit.log.enc اضافه (append) می‌شود.
/// فایل هرگز قابل ویرایش یا حذف از طریق این سرویس نیست.
/// </summary>
public class AuditLogger : IAuditLogger
{
    private readonly IAesCryptoProvider _crypto;
    private readonly IPersianCalendarService _calendar;
    private readonly ILogger<AuditLogger> _logger;
    private readonly string _logFilePath;
    private readonly string _encryptionKey;
    private readonly string _encryptionSalt;
    private readonly object _lock = new();

    public AuditLogger(
        IAesCryptoProvider crypto,
        IPersianCalendarService calendar,
        ILogger<AuditLogger> logger,
        string logFilePath,
        string encryptionKey,
        string encryptionSalt)
    {
        _crypto = crypto ?? throw new ArgumentNullException(nameof(crypto));
        _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _logFilePath = logFilePath ?? throw new ArgumentNullException(nameof(logFilePath));
        _encryptionKey = encryptionKey ?? throw new ArgumentNullException(nameof(encryptionKey));
        _encryptionSalt = encryptionSalt ?? throw new ArgumentNullException(nameof(encryptionSalt));

        EnsureFileExists();
    }

    public void Log(int userId, AuditAction action, string description, string? entityType = null, int? entityId = null)
    {
        var entry = new AuditLogEntry
        {
            Timestamp = _calendar.NowInTehran(),
            UserId = userId,
            Action = action,
            Description = description,
            EntityType = entityType,
            EntityId = entityId
        };

        WriteEntry(entry);
        _logger.LogInformation("Audit: User={UserId} Action={Action} Desc={Description}", userId, action, description);
    }

    public void LogWithException(int userId, AuditAction action, string description, Exception exception)
    {
        var entry = new AuditLogEntry
        {
            Timestamp = _calendar.NowInTehran(),
            UserId = userId,
            Action = action,
            Description = description,
            ExceptionDetails = exception.ToString()
        };

        WriteEntry(entry);
        _logger.LogError(exception, "Audit: User={UserId} Action={Action} Desc={Description}", userId, action, description);
    }

    public async Task LogAsync(int userId, AuditAction action, string description, string? entityType = null, int? entityId = null)
    {
        await Task.Run(() => Log(userId, action, description, entityType, entityId));
    }

    public IEnumerable<AuditLogEntry> GetEntries(DateTime? from = null, DateTime? to = null, int? userId = null)
    {
        if (!File.Exists(_logFilePath))
            yield break;

        List<AuditLogEntry> allEntries;

        lock (_lock)
        {
            var content = File.ReadAllText(_logFilePath);
            var lines = content.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            allEntries = lines
                .Select(TryDecryptLine)
                .Where(e => e != null)
                .Cast<AuditLogEntry>()
                .ToList();
        }

        foreach (var entry in allEntries)
        {
            if (from.HasValue && entry.Timestamp < from.Value)
                continue;
            if (to.HasValue && entry.Timestamp > to.Value)
                continue;
            if (userId.HasValue && entry.UserId != userId.Value)
                continue;

            yield return entry;
        }
    }

    private void WriteEntry(AuditLogEntry entry)
    {
        var json = JsonSerializer.Serialize(entry, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        var encryptedLine = _crypto.EncryptString(json, _encryptionKey, _encryptionSalt);

        lock (_lock)
        {
            File.AppendAllText(_logFilePath, encryptedLine + Environment.NewLine);
        }
    }

    private AuditLogEntry? TryDecryptLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        try
        {
            var json = _crypto.DecryptString(line, _encryptionKey, _encryptionSalt);
            return JsonSerializer.Deserialize<AuditLogEntry>(json, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to decrypt audit log line");
            return null;
        }
    }

    private void EnsureFileExists()
    {
        var directory = Path.GetDirectoryName(_logFilePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (!File.Exists(_logFilePath))
        {
            File.WriteAllText(_logFilePath, string.Empty);
        }
    }
}
