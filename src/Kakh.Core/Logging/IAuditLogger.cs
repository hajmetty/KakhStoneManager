namespace Kakh.Core.Logging;

public enum LogLevel
{
    Debug,
    Info,
    Warning,
    Error,
    Critical
}

/// <summary>
/// سطح عملیات برای Audit Trail
/// </summary>
public enum AuditAction
{
    Login,
    Logout,
    CreateInvoice,
    EditInvoice,
    VoidInvoice,
    ReturnInvoice,
    CreateUser,
    EditUser,
    DeleteUser,
    ChangePassword,
    ResetUserPassword,
    ChangePermission,
    AdjustInventory,
    BackupNow,
    Restore,
    ChangeSettings,
    ActivateLicense,
    SendSms,
    SendToMessenger,
    Other
}

/// <summary>
/// سرویس لاگ راه‌دور (Audit Trail)
/// همه عملیات حساس در این لاگ ثبت می‌شوند. لاگ رمزنگاری‌شده و فقط append است.
/// </summary>
public interface IAuditLogger
{
    void Log(int userId, AuditAction action, string description, string? entityType = null, int? entityId = null);
    void LogWithException(int userId, AuditAction action, string description, Exception exception);
    Task LogAsync(int userId, AuditAction action, string description, string? entityType = null, int? entityId = null);
    IEnumerable<AuditLogEntry> GetEntries(DateTime? from = null, DateTime? to = null, int? userId = null);
}

public class AuditLogEntry
{
    public DateTime Timestamp { get; set; }
    public int UserId { get; set; }
    public AuditAction Action { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public int? EntityId { get; set; }
    public string? ExceptionDetails { get; set; }
}
