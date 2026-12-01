using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

public enum CheckStatus
{
    Pending,   // پاس نشده (پیش‌فرض تا تاریخ وصول)
    Passed,    // پاس شده
    Bounced    // برگشتی
}

/// <summary>
/// چک بانکی
/// نام کلاس BankCheck (و نه Check) برای جلوگیری از تداخل با کلمه کلیدی checked در C#
/// </summary>
public class BankCheck
{
    public int Id { get; set; }

    public int? InvoiceId { get; set; } // nullable چون ممکن است چک بدون فاکتور باشد

    public int CustomerId { get; set; }

    [Required]
    [MaxLength(30)]
    public string CheckNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string BankName { get; set; } = string.Empty;

    [MaxLength(10)]
    public string? IssuerNationalId { get; set; }

    [MaxLength(10)]
    public string? ReceiverNationalId { get; set; }

    /// <summary>مبلغ چک — ریال</summary>
    public long Amount { get; set; }

    /// <summary>تاریخ صدور — شمسی</summary>
    [Required]
    public string IssueDate { get; set; } = string.Empty;

    /// <summary>تاریخ وصول — شمسی</summary>
    [Required]
    public string DueDate { get; set; } = string.Empty;

    public CheckStatus Status { get; set; } = CheckStatus.Pending;

    public string? StatusChangedAt { get; set; }
    public int? StatusChangedBy { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    public string CreatedAt { get; set; } = string.Empty;

    // Navigation
    public Invoice? Invoice { get; set; }
    public Customer Customer { get; set; } = null!;
}
