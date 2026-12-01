using Kakh.Data.Entities;

namespace Kakh.Modules.Auth;

/// <summary>
/// مدل دسترسی کاربر به یک ماژول
/// </summary>
public class ModulePermission
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string ModuleKey { get; set; } = string.Empty;
    public bool CanView { get; set; }
    public bool CanAdd { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanPrint { get; set; }
    public int CustomBits { get; set; }
}

/// <summary>
/// کلیدهای ماژول‌های نرم‌افزار — برای استفاده در سیستم دسترسی
/// </summary>
public static class ModuleKeys
{
    public const string Dashboard = "dashboard";
    public const string Invoices = "invoices";
    public const string Products = "products";
    public const string Customers = "customers";
    public const string SmsPanel = "sms-panel";
    public const string Returns = "returns";
    public const string Inventory = "inventory";
    public const string IncomeExpense = "income-expense";
    public const string BalanceReports = "balance-reports";
    public const string Debtors = "debtors";
    public const string ActivityLog = "activity-log";
    public const string Backup = "backup";
    public const string UsersPermissions = "users-permissions";
    public const string Settings = "settings";

    public static readonly string[] All =
    {
        Dashboard, Invoices, Products, Customers, SmsPanel, Returns,
        Inventory, IncomeExpense, BalanceReports, Debtors, ActivityLog,
        Backup, UsersPermissions, Settings
    };
}

/// <summary>
/// سرویس مدیریت دسترسی‌های ماژول‌محور کاربران
/// </summary>
public interface IPermissionService
{
    /// <summary>دریافت همه دسترسی‌های یک کاربر</summary>
    Task<IEnumerable<ModulePermission>> GetUserPermissionsAsync(int userId);

    /// <summary>دریافت دسترسی یک کاربر برای یک ماژول خاص</summary>
    Task<ModulePermission?> GetUserModulePermissionAsync(int userId, string moduleKey);

    /// <summary>آیا کاربر دسترسی مشخص را دارد؟</summary>
    Task<bool> HasPermissionAsync(int userId, string moduleKey, PermissionAction action);

    /// <summary>تنظیم دسترسی یک کاربر برای یک ماژول</summary>
    Task<bool> SetPermissionAsync(int adminId, int userId, string moduleKey, PermissionAction action, bool value);

    /// <summary>ایجاد یا به‌روزرسانی همه دسترسی‌های یک کاربر برای یک ماژول</summary>
    Task<bool> SetModulePermissionAsync(int adminId, int userId, ModulePermission permission);

    /// <summary>حذف دسترسی یک کاربر برای یک ماژول</summary>
    Task<bool> RemovePermissionAsync(int adminId, int userId, string moduleKey);

    /// <summary>راه‌اندازی دسترسی‌های پیش‌فرض برای یک کاربر جدید</summary>
    Task InitializeDefaultPermissionsAsync(int userId);
}

public enum PermissionAction
{
    View,
    Add,
    Edit,
    Delete,
    Print,
    Custom
}
