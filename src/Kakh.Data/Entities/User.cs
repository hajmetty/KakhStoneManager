using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

/// <summary>
/// سطح دسترسی کاربر
/// </summary>
public enum UserRole
{
    Admin,
    User
}

/// <summary>
/// کاربر نرم‌افزار — ادمین یا یوزر عادی
/// رمز عبور به‌صورت هش SHA-256 + salt ذخیره می‌شود.
/// </summary>
public class User
{
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    /// <summary>هش SHA-256 رمز عبور</summary>
    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>salt تصادفی ۱۶ بایتی برای هر کاربر</summary>
    [Required]
    public string PasswordSalt { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.User;

    public bool IsActive { get; set; } = true;

    /// <summary>اجبار تغییر رمز در اولین ورود (برای رمزهای پیش‌فرض)</summary>
    public bool MustChangePwd { get; set; } = true;

    /// <summary>تاریخ ایجاد (ISO 8601 شمسی)</summary>
    public string CreatedAt { get; set; } = string.Empty;

    public string UpdatedAt { get; set; } = string.Empty;

    public string? LastLoginAt { get; set; }

    /// <summary>تعداد تلاش‌های ناموفق ورود (برای rate limiting)</summary>
    public int FailedLoginAttempts { get; set; } = 0;

    /// <summary>زمان قفل شدن حساب (در صورت تجاوز از حد مجاز)</summary>
    public string? LockedUntil { get; set; }

    // Navigation properties
    public ICollection<Permission> Permissions { get; set; } = new List<Permission>();
}
