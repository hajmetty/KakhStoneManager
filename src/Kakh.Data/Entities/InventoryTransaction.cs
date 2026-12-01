using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

public enum InventoryTransactionType
{
    IN,
    OUT
}

/// <summary>
/// نوع دلیل تراکنش انبار
/// </summary>
public enum InventoryReason
{
    Purchase,        // خرید و تامین کالا
    ManualEntry,     // ثبت دستی
    Return,          // برگشت از فروش
    Invoice,         // صدور فاکتور فروش
    Adjustment,      // اصلاح موجودی
    Preorder         // پیش‌خرید سفارشی تسویه‌شده
}

/// <summary>
/// تراکنش ورود/خروج انبار
/// همه تغییرات موجودی (دستی یا اتوماتیک) در این جدول ثبت می‌شوند.
/// </summary>
public class InventoryTransaction
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public InventoryTransactionType TransactionType { get; set; }

    public InventoryReason Reason { get; set; }

    /// <summary>تعداد (مثبت)</summary>
    public double Quantity { get; set; }

    /// <summary>موجودی قبل از تراکنش</summary>
    public double PreviousStock { get; set; }

    /// <summary>موجودی بعد از تراکنش</summary>
    public double NewStock { get; set; }

    /// <summary>ارجاع به فاکتور یا برگشت</summary>
    public int? ReferenceId { get; set; }

    [MaxLength(30)]
    public string? ReferenceType { get; set; } // 'invoice' یا 'return'

    [MaxLength(500)]
    public string? Description { get; set; }

    public int CreatedBy { get; set; } // UserId

    public string CreatedAt { get; set; } = string.Empty;

    /// <summary>حذف نرم (soft delete)</summary>
    public bool IsDeleted { get; set; } = false;

    public string? DeletedAt { get; set; }
    public int? DeletedBy { get; set; }
    public string? DeleteReason { get; set; }

    // Navigation
    public Product Product { get; set; } = null!;
}
