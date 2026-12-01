using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

/// <summary>
/// مشتری
/// می‌تواند از قبل تعریف شود یا پس از صدور فاکتور اتوماتیک ایجاد شود.
/// </summary>
public class Customer
{
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string LastName { get; set; } = string.Empty;

    [MaxLength(10)]
    public string? NationalId { get; set; } // اختیاری

    [MaxLength(20)]
    public string? Phone { get; set; }

    [MaxLength(20)]
    public string? Mobile { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    /// <summary>بدهی فعلی (محاسبه خودکار از فاکتورها و چک‌ها) — ریال</summary>
    public long DebtAmount { get; set; } = 0;

    [MaxLength(500)]
    public string? Notes { get; set; }

    public string CreatedAt { get; set; } = string.Empty;
    public string UpdatedAt { get; set; } = string.Empty;

    // Navigation
    public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
    public ICollection<BankCheck> Checks { get; set; } = new List<BankCheck>();
}
