using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

/// <summary>
/// اطلاعات فروشگاه (singleton — Id همیشه 1 است)
/// همه فیلدها در پیکربندی پایه خالی هستند — کاربر بعداً پر می‌کند.
/// </summary>
public class StoreInfo
{
    public int Id { get; set; } = 1; // همیشه 1

    [MaxLength(100)]
    public string? Name { get; set; }

    /// <summary>شماره موبایل مدیر — در گزارش‌های عمومی نمایش داده نمی‌شود</summary>
    [MaxLength(20)]
    public string? ManagerPhone { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    [MaxLength(20)]
    public string? LandlinePhone { get; set; }

    /// <summary>JSON array از شماره کارت‌ها</summary>
    public string? Cards { get; set; }

    /// <summary>JSON array از شماره حساب‌ها</summary>
    public string? BankAccounts { get; set; }

    /// <summary>JSON array از شماره شباها</summary>
    public string? Ibans { get; set; }

    /// <summary>ارزش افزوده پیش‌فرض (درصد)</summary>
    public double DefaultVatPercent { get; set; } = 9.0;

    [MaxLength(300)]
    public string? LogoPath { get; set; }

    public string UpdatedAt { get; set; } = string.Empty;
}
