using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

public enum IncomeCategory
{
    Sale,
    Preorder,
    CheckCleared,
    Other
}

/// <summary>
/// درآمد فروشگاه
/// فروش روزانه + دریافتی‌های چک پاس‌شده + سایر
/// </summary>
public class Income
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Title { get; set; } = string.Empty;

    /// <summary>مبلغ — ریال</summary>
    public long Amount { get; set; }

    [MaxLength(50)]
    public string? Category { get; set; }

    public int? ReferenceInvoiceId { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    public int CreatedBy { get; set; }
    public string CreatedAt { get; set; } = string.Empty;

    // Navigation
    public Invoice? ReferenceInvoice { get; set; }
}
