using Kakh.Core.Localization;

namespace Kakh.Core.Logging;

/// <summary>
/// سرویس گزارش فعالیت‌های کاربر (User Activity Log)
/// این لاگ در دیتابیس (جدول ActivityLogs) ذخیره می‌شود و در منوی «گزارش فعالیت‌ها» نمایش داده می‌شود.
/// </summary>
public interface IActivityLogger
{
    void LogActivity(int userId, string action, string description, string? entityType = null, int? entityId = null);
    Task LogActivityAsync(int userId, string action, string description, string? entityType = null, int? entityId = null);
    IEnumerable<ActivityLogRecord> GetActivities(DateTime? from = null, DateTime? to = null, int? userId = null);
}

public class ActivityLogRecord
{
    public int Id { get; set; }
    public DateTime Timestamp { get; set; }
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public int? EntityId { get; set; }
}

/// <summary>
/// پیاده‌سازی پایه — در فاز ۲ به دیتابیس متصل می‌شود
/// فعلاً یک facade برای IAuditLogger است تا عملیات تکراری نشود
/// </summary>
public class ActivityLogger : IActivityLogger
{
    private readonly IAuditLogger _auditLogger;

    public ActivityLogger(IAuditLogger auditLogger)
    {
        _auditLogger = auditLogger ?? throw new ArgumentNullException(nameof(auditLogger));
    }

    public void LogActivity(int userId, string action, string description, string? entityType = null, int? entityId = null)
    {
        // نگاشت اکشن متنی به AuditAction enum
        var auditAction = MapAction(action);
        _auditLogger.Log(userId, auditAction, description, entityType, entityId);
    }

    public async Task LogActivityAsync(int userId, string action, string description, string? entityType = null, int? entityId = null)
    {
        var auditAction = MapAction(action);
        await _auditLogger.LogAsync(userId, auditAction, description, entityType, entityId);
    }

    public IEnumerable<ActivityLogRecord> GetActivities(DateTime? from = null, DateTime? to = null, int? userId = null)
    {
        var entries = _auditLogger.GetEntries(from, to, userId);
        var id = 1;
        foreach (var e in entries)
        {
            yield return new ActivityLogRecord
            {
                Id = id++,
                Timestamp = e.Timestamp,
                UserId = e.UserId,
                Username = $"User#{e.UserId}",
                Action = e.Action.ToString(),
                Description = e.Description,
                EntityType = e.EntityType,
                EntityId = e.EntityId
            };
        }
    }

    private static AuditAction MapAction(string action)
    {
        if (string.IsNullOrWhiteSpace(action))
            return AuditAction.Other;

        return action.ToLowerInvariant() switch
        {
            "login" => AuditAction.Login,
            "logout" => AuditAction.Logout,
            "create_invoice" or "create-invoice" => AuditAction.CreateInvoice,
            "edit_invoice" or "edit-invoice" => AuditAction.EditInvoice,
            "void_invoice" or "void-invoice" => AuditAction.VoidInvoice,
            "return_invoice" or "return-invoice" => AuditAction.ReturnInvoice,
            "create_user" or "create-user" => AuditAction.CreateUser,
            "edit_user" or "edit-user" => AuditAction.EditUser,
            "delete_user" or "delete-user" => AuditAction.DeleteUser,
            "change_password" or "change-password" => AuditAction.ChangePassword,
            "reset_user_password" or "reset-user-password" => AuditAction.ResetUserPassword,
            "change_permission" or "change-permission" => AuditAction.ChangePermission,
            "adjust_inventory" or "adjust-inventory" => AuditAction.AdjustInventory,
            "backup_now" or "backup-now" => AuditAction.BackupNow,
            "restore" => AuditAction.Restore,
            "change_settings" or "change-settings" => AuditAction.ChangeSettings,
            "activate_license" or "activate-license" => AuditAction.ActivateLicense,
            "send_sms" or "send-sms" => AuditAction.SendSms,
            "send_to_messenger" or "send-to-messenger" => AuditAction.SendToMessenger,
            _ => AuditAction.Other
        };
    }
}
