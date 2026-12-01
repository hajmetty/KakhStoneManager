using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

/// <summary>
/// کالا — ثبت نامحدود
/// موجودی فعلی هرگز منفی نمی‌شود (حداقل صفر).
/// </summary>
public class Product
{
    public int Id { get; set; }

    [Required]
    [MaxLength(30)]
    public string Code { get; set; } = string.Empty; // کد کالا یکتا

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public int UnitId { get; set; }

    /// <summary>قیمت خرید (ریال)</summary>
    public long PurchasePrice { get; set; } = 0;

    /// <summary>قیمت فروش (ریال)</summary>
    public long SalePrice { get; set; } = 0;

    /// <summary>حداقل موجودی — تعیین دستی توسط کاربر</summary>
    public double MinStock { get; set; } = 0;

    /// <summary>موجودی فعلی — هرگز منفی</summary>
    public double CurrentStock { get; set; } = 0;

    [MaxLength(500)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public string CreatedAt { get; set; } = string.Empty;
    public string UpdatedAt { get; set; } = string.Empty;

    // Navigation
    public Unit Unit { get; set; } = null!;
    public ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();
    public ICollection<InvoiceItem> InvoiceItems { get; set; } = new List<InvoiceItem>();
}
