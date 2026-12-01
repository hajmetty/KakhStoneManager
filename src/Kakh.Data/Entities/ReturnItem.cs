namespace Kakh.Data.Entities;

/// <summary>
/// اقلام برگشتی فاکتور
/// </summary>
public class ReturnItem
{
    public int Id { get; set; }

    public int ReturnId { get; set; }

    public int InvoiceItemId { get; set; }

    public int ProductId { get; set; }

    public double Quantity { get; set; }

    public long UnitPrice { get; set; }

    public long LineTotal { get; set; }

    // Navigation
    public Return Return { get; set; } = null!;
    public Product Product { get; set; } = null!;
}
