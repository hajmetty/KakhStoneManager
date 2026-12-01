using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

/// <summary>
/// اقلام فاکتور
/// </summary>
public class InvoiceItem
{
    public int Id { get; set; }

    public int InvoiceId { get; set; }

    public int? ProductId { get; set; } // nullable چون ممکن است کالا حذف شده باشد

    /// <summary>کد کالا در زمان صدور فاکتور</summary>
    [Required]
    [MaxLength(30)]
    public string ProductCode { get; set; } = string.Empty;

    /// <summary>نام کالا در زمان صدور فاکتور</summary>
    [Required]
    [MaxLength(100)]
    public string ProductName { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string UnitName { get; set; } = string.Empty;

    public double Quantity { get; set; }

    public long UnitPrice { get; set; }

    public double VatPercent { get; set; }

    public long LineTotal { get; set; }

    public int DisplayOrder { get; set; }

    // Navigation
    public Invoice Invoice { get; set; } = null!;
    public Product? Product { get; set; }
}
