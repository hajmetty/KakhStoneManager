using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

public enum InvoiceStatus
{
    Settled,    // تسویه — سبز
    Debtor,     // بدهکار — سفید
    Void,       // ابطال — قرمز
    Preorder    // پیش‌خرید سفارشی — سبز با مهر سبز
}

public enum PaymentMethod
{
    Cash,         // نقدی
    Installments, // نقد-اقساط
    Preorder      // پیش‌خرید سفارشی
}

public enum PaperSize
{
    A4,
    A5
}

/// <summary>
/// فاکتور فروش
/// شماره‌گذاری: NNN-DD-MM-YYYY (شماره-روز-ماه-سال شمسی)
/// شماره پیوسته در طول سال، شروع از 001 در ابتدای هر سال شمسی.
/// هیچ فاکتوری قابل حذف نیست — حتی ابطال‌شده.
/// </summary>
public class Invoice
{
    public int Id { get; set; }

    /// <summary>شماره فاکتور با فرمت NNN-DD-MM-YYYY</summary>
    [Required]
    [MaxLength(20)]
    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>شماره ترتیبی در سال (NNN)</summary>
    public int SequentialNumber { get; set; }

    public int PersianYear { get; set; }
    public int PersianMonth { get; set; }
    public int PersianDay { get; set; }

    /// <summary>ساعت صدور (HH:MM:SS)</summary>
    public string IssueTime { get; set; } = string.Empty;

    public int CustomerId { get; set; }

    /// <summary>جمع کل قبل از ارزش افزوده — ریال</summary>
    public long SubTotal { get; set; }

    public double VatPercent { get; set; }

    public long VatAmount { get; set; }

    /// <summary>مبلغ نهایی — ریال</summary>
    public long TotalAmount { get; set; }

    /// <summary>مبلغ به حروف فارسی</summary>
    [Required]
    public string TotalText { get; set; } = string.Empty;

    /// <summary>مبلغ دریافتی — ریال</summary>
    public long ReceivedAmount { get; set; }

    /// <summary>مانده — ریال</summary>
    public long RemainingAmount { get; set; }

    public PaymentMethod PaymentMethod { get; set; }

    [MaxLength(500)]
    public string? PaymentDescription { get; set; }

    public InvoiceStatus Status { get; set; } = InvoiceStatus.Debtor;

    public PaperSize PaperSize { get; set; } = PaperSize.A4;

    /// <summary>بیت شعر یا جمله اخلاقی تصادفی</summary>
    [MaxLength(500)]
    public string? RandomQuote { get; set; }

    public int CreatedBy { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public string UpdatedAt { get; set; } = string.Empty;

    /// <summary>آیا فاکتور ابطال‌شده است؟ (مهر قرمز)</summary>
    public bool IsVoided { get; set; } = false;
    public string? VoidedAt { get; set; }
    public int? VoidedBy { get; set; }
    public string? VoidReason { get; set; }

    // Navigation
    public Customer Customer { get; set; } = null!;
    public ICollection<InvoiceItem> Items { get; set; } = new List<InvoiceItem>();
    public ICollection<BankCheck> Checks { get; set; } = new List<BankCheck>();
}
