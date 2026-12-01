using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

/// <summary>
/// دسترسی‌های ماژول‌محور برای هر کاربر
/// ادمین دسترسی کامل دارد و این رکوردها برای User تعریف می‌شود.
/// </summary>
public class Permission
{
    public int Id { get; set; }

    public int UserId { get; set; }

    /// <summary>کلید ماژول: 'invoices', 'inventory', 'products', ...</summary>
    [Required]
    [MaxLength(50)]
    public string ModuleKey { get; set; } = string.Empty;

    public bool CanView { get; set; } = false;
    public bool CanAdd { get; set; } = false;
    public bool CanEdit { get; set; } = false;
    public bool CanDelete { get; set; } = false;
    public bool CanPrint { get; set; } = false;

    /// <summary>ماسک بیت‌های سفارشی برای دسترسی‌های ریزتر (مثلاً فقط فاکتورهای A5)</summary>
    public int CustomBits { get; set; } = 0;

    // Navigation
    public User User { get; set; } = null!;
}
