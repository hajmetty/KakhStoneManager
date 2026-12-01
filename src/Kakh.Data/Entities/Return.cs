using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

/// <summary>
/// برگشت از فروش
/// </summary>
public class Return
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string ReturnNumber { get; set; } = string.Empty;

    public int OriginalInvoiceId { get; set; }

    public int CustomerId { get; set; }

    [Required]
    public string ReturnDate { get; set; } = string.Empty;

    [Required]
    public string ReturnTime { get; set; } = string.Empty;

    /// <summary>مبلغ برگشتی — ریال</summary>
    public long TotalAmount { get; set; }

    [MaxLength(500)]
    public string? Reason { get; set; }

    public int CreatedBy { get; set; }
    public string CreatedAt { get; set; } = string.Empty;

    // Navigation
    public Invoice OriginalInvoice { get; set; } = null!;
    public Customer Customer { get; set; } = null!;
    public ICollection<ReturnItem> Items { get; set; } = new List<ReturnItem>();
}
