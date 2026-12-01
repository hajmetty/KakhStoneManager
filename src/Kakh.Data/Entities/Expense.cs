using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

public enum ExpenseCategory
{
    Utility,        // قبوض
    Rent,           // اجاره دفتر
    Repair,         // تعمیرات
    Transport,      // کرایه
    Tip,            // انعام
    Salary,         // حقوق و دستمزد
    Purchase,       // خرید و تامین اقلام
    Refund,         // فاکتور برگشتی
    Other
}

/// <summary>
/// هزینه فروشگاه (بدهی)
/// </summary>
public class Expense
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Title { get; set; } = string.Empty;

    /// <summary>مبلغ — ریال</summary>
    public long Amount { get; set; }

    [MaxLength(50)]
    public string? Category { get; set; }

    public int? ReferenceInvoiceId { get; set; } // برای فاکتورهای برگشتی

    [MaxLength(500)]
    public string? Description { get; set; }

    public int CreatedBy { get; set; }
    public string CreatedAt { get; set; } = string.Empty;

    // Navigation
    public Invoice? ReferenceInvoice { get; set; }
}
