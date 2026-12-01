using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Kakh.Modules.Customers;
using Kakh.Modules.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Invoices;

/// <summary>
/// تولید شماره فاکتور با فرمت شمسی
/// فرمت: NNN-DD-MM-YYYY (شماره-روز-ماه-سال)
/// - شماره از 001 در ابتدای هر سال شمسی شروع می‌شود
/// - شماره‌ها در طول سال متوالی افزایش می‌یابند
/// - در سال بعد دوباره از 001 شروع می‌شود
/// </summary>
public interface IInvoiceNumberGenerator
{
    /// <summary>تولید شماره فاکتور بعدی برای تاریخ شمسی مشخص</summary>
    Task<(string fullNumber, int sequential)> GenerateNextAsync(int persianYear, int persianMonth, int persianDay);
}

public class InvoiceNumberGenerator : IInvoiceNumberGenerator
{
    private readonly IInvoiceRepository _invoiceRepository;

    public InvoiceNumberGenerator(IInvoiceRepository invoiceRepository)
        => _invoiceRepository = invoiceRepository;

    public async Task<(string fullNumber, int sequential)> GenerateNextAsync(
        int persianYear, int persianMonth, int persianDay)
    {
        // آخرین شماره ترتیبی در این سال
        var lastSeq = await _invoiceRepository.GetLastSequentialNumberAsync(persianYear);
        var nextSeq = lastSeq + 1;

        // فرمت: NNN-DD-MM-YYYY (سمت راست: شماره، سپس روز، ماه، سال)
        var fullNumber = $"{nextSeq:000}-{persianDay:00}-{persianMonth:00}-{persianYear:0000}";

        return (fullNumber, nextSeq);
    }
}

/// <summary>
/// سرویس مدیریت فاکتورها — پیچیده‌ترین ماژول نرم‌افزار
///
/// ویژگی‌ها:
/// - شماره‌گذاری شمسی: NNN-DD-MM-YYYY با شروع از 001 در هر سال
/// - تبدیل مبلغ به حروف فارسی
/// - انتخاب تصادفی بیت شعر یا جمله اخلاقی
/// - محاسبه خودکار ارزش افزوده
/// - مهر ابطال (قرمز) و مهر پیش‌خرید (سبز)
/// - عدم حذف (حتی ابطال‌شده)
/// - کاهش خودکار موجودی انبار پس از صدور فاکتور
/// - به‌روزرسانی خودکار بدهی مشتری
/// </summary>
public interface IInvoiceService
{
    Task<Invoice?> GetByIdAsync(int id);
    Task<Invoice?> GetByNumberAsync(string number);
    Task<IEnumerable<Invoice>> GetAllAsync();
    Task<IEnumerable<Invoice>> SearchAsync(string keyword);
    Task<IEnumerable<Invoice>> GetByCustomerAsync(int customerId);
    Task<IEnumerable<Invoice>> GetByDateRangeAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);

    /// <summary>صدور فاکتور جدید با اقلام و تنظیم خودکار همه محاسبات</summary>
    Task<ServiceResult<Invoice>> CreateAsync(int userId, InvoiceCreateRequest request);

    /// <summary>ویرایش فاکتور (فقط اگر وضعیت ابطال نباشد)</summary>
    Task<ServiceResult> UpdateAsync(int userId, Invoice invoice);

    /// <summary>ابطال فاکتور با مهر قرمز — حذف نمی‌شود</summary>
    Task<ServiceResult> VoidAsync(int userId, int invoiceId, string reason);

    /// <summary>ثبت فاکتور به‌عنوان پیش‌خرید سفارشی با مهر سبز</summary>
    Task<ServiceResult> MarkAsPreorderAsync(int userId, int invoiceId);

    /// <summary>
    /// تسویه پیش‌خرید سفارشی — پس از تسویه کامل:
    /// - اقلام به‌صورت اتوماتیک در موجودی فعلی اضافه و بلافاصله کسر می‌شوند
    /// - تراکنش IN و OUT با علت Preorder در InventoryTransactions ثبت می‌شود
    /// - درآمد ثبت می‌شود
    /// - هشدار داشبورد پاک می‌شود
    /// </summary>
    Task<ServiceResult> SettlePreorderAsync(int userId, int invoiceId, long receivedAmount, string paymentDescription);

    /// <summary>ثبت دریافتی و کاهش بدهی مشتری</summary>
    Task<ServiceResult> RecordPaymentAsync(int userId, int invoiceId, long receivedAmount, string paymentDescription);

    /// <summary>تولید PDF فاکتور با واترمارک لوگو</summary>
    Task<byte[]> GeneratePdfAsync(int invoiceId, PaperSize paperSize);

    /// <summary>تولید Excel همه فاکتورها در یک بازه (برای حسابداری)</summary>
    Task<byte[]> GenerateExcelAsync(DateTime? from, DateTime? to);
}

/// <summary>
/// درخواست صدور فاکتور جدید
/// </summary>
public class InvoiceCreateRequest
{
    public int CustomerId { get; set; }
    public int PersianYear { get; set; }
    public int PersianMonth { get; set; }
    public int PersianDay { get; set; }
    public string IssueTime { get; set; } = string.Empty;
    public PaperSize PaperSize { get; set; } = PaperSize.A4;
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;
    public string? PaymentDescription { get; set; }
    public long ReceivedAmount { get; set; }
    public List<InvoiceItemCreateRequest> Items { get; set; } = new();
    public bool IsPreorder { get; set; } = false;
}

public class InvoiceItemCreateRequest
{
    public int? ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public long UnitPrice { get; set; }
}

public class InvoiceService : IInvoiceService
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IInvoiceNumberGenerator _numberGenerator;
    private readonly IRandomQuoteService _quoteService;
    private readonly IInventoryService _inventoryService;
    private readonly ICustomerService _customerService;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<InvoiceService> _logger;

    public InvoiceService(
        IInvoiceRepository invoiceRepository,
        Data.Context.KakhDbContext dbContext,
        IInvoiceNumberGenerator numberGenerator,
        IRandomQuoteService quoteService,
        IInventoryService inventoryService,
        ICustomerService customerService,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<InvoiceService> logger)
    {
        _invoiceRepository = invoiceRepository;
        _dbContext = dbContext;
        _numberGenerator = numberGenerator;
        _quoteService = quoteService;
        _inventoryService = inventoryService;
        _customerService = customerService;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public Task<Invoice?> GetByIdAsync(int id) => _invoiceRepository.GetByIdWithDetailsAsync(id);
    public Task<Invoice?> GetByNumberAsync(string number) => _invoiceRepository.GetByNumberAsync(number);

    public async Task<IEnumerable<Invoice>> GetAllAsync()
    {
        return await _dbContext.Invoices
            .Include(i => i.Customer)
            .OrderByDescending(i => i.PersianYear)
            .ThenByDescending(i => i.SequentialNumber)
            .AsNoTracking()
            .ToListAsync();
    }

    public Task<IEnumerable<Invoice>> SearchAsync(string keyword) => _invoiceRepository.SearchAsync(keyword);
    public Task<IEnumerable<Invoice>> GetByCustomerAsync(int customerId) => _invoiceRepository.GetByCustomerAsync(customerId);
    public Task<IEnumerable<Invoice>> GetByDateRangeAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay)
        => _invoiceRepository.GetByDateRangeAsync(fromYear, fromMonth, fromDay, toYear, toMonth, toDay);

    /// <summary>
    /// صدور فاکتور جدید
    /// مراحل:
    /// 1. اعتبارسنجی ورودی‌ها
    /// 2. تولید شماره فاکتور با فرمت شمسی
    /// 3. محاسبه جمع کل، ارزش افزوده، مبلغ نهایی
    /// 4. تبدیل مبلغ به حروف فارسی
    /// 5. انتخاب تصادفی بیت/جمله اخلاقی
    /// 6. ذخیره فاکتور و اقلام
    /// 7. کاهش خودکار موجودی انبار (به‌جز پیش‌خرید)
    /// 8. به‌روزرسانی بدهی مشتری
    /// 9. ثبت در AuditLogger
    /// </summary>
    public async Task<ServiceResult<Invoice>> CreateAsync(int userId, InvoiceCreateRequest request)
    {
        // ===== ۱. اعتبارسنجی =====
        if (request.CustomerId <= 0)
            return ServiceResult<Invoice>.Fail("مشتری را انتخاب کنید.", "INVALID_CUSTOMER");

        if (request.Items == null || request.Items.Count == 0)
            return ServiceResult<Invoice>.Fail("حداقل یک قلم به فاکتور اضافه کنید.", "NO_ITEMS");

        if (request.PersianYear < 1400 || request.PersianMonth < 1 || request.PersianMonth > 12 ||
            request.PersianDay < 1 || request.PersianDay > 31)
            return ServiceResult<Invoice>.Fail("تاریخ شمسی نامعتبر است.", "INVALID_DATE");

        // اعتبارسنجی اقلام
        foreach (var item in request.Items)
        {
            if (string.IsNullOrWhiteSpace(item.ProductName))
                return ServiceResult<Invoice>.Fail("نام کالا در همه اقلام الزامی است.", "INVALID_ITEM");
            if (item.Quantity <= 0)
                return ServiceResult<Invoice>.Fail($"تعداد برای '{item.ProductName}' باید مثبت باشد.", "INVALID_QUANTITY");
            if (item.UnitPrice < 0)
                return ServiceResult<Invoice>.Fail($"قیمت واحد برای '{item.ProductName}' نمی‌تواند منفی باشد.", "INVALID_PRICE");
        }

        // بررسی موجودی انبار (به‌جز پیش‌خرید)
        if (!request.IsPreorder)
        {
            foreach (var item in request.Items)
            {
                if (item.ProductId.HasValue)
                {
                    var product = await _dbContext.Products.FindAsync(item.ProductId.Value);
                    if (product != null && product.CurrentStock < item.Quantity)
                    {
                        return ServiceResult<Invoice>.Fail(
                            $"موجودی انبار برای '{product.Name}' کافی نیست. موجودی: {product.CurrentStock}، درخواستی: {item.Quantity}. " +
                            "برای صدور فاکتور با موجودی صفر، فاکتور پیش‌خرید صادر کنید.",
                            "INSUFFICIENT_STOCK");
                    }
                }
            }
        }

        // ===== ۲. تولید شماره فاکتور =====
        var (invoiceNumber, sequential) = await _numberGenerator.GenerateNextAsync(
            request.PersianYear, request.PersianMonth, request.PersianDay);

        // ===== ۳. محاسبه مبالغ =====
        var now = _calendar.FormatDateTime(DateTime.Now);
        var defaultVatPercent = await GetDefaultVatPercentAsync();

        long subTotal = 0;
        var invoiceItems = new List<InvoiceItem>();

        for (var i = 0; i < request.Items.Count; i++)
        {
            var req = request.Items[i];
            var lineTotal = (long)(req.Quantity * req.UnitPrice);
            subTotal += lineTotal;

            invoiceItems.Add(new InvoiceItem
            {
                ProductId = req.ProductId,
                ProductCode = req.ProductCode,
                ProductName = req.ProductName,
                UnitName = req.UnitName,
                Quantity = req.Quantity,
                UnitPrice = req.UnitPrice,
                VatPercent = defaultVatPercent,
                LineTotal = lineTotal,
                DisplayOrder = i + 1
            });
        }

        var vatAmount = (long)(subTotal * defaultVatPercent / 100.0);
        var totalAmount = subTotal + vatAmount;
        var remaining = totalAmount - request.ReceivedAmount;

        // ===== ۴. تبدیل مبلغ به حروف =====
        var totalText = AmountToTextConverter.ConvertWithCurrency(totalAmount, "ریال");

        // ===== ۵. انتخاب تصادفی بیت/جمله =====
        var randomQuote = await _quoteService.GetRandomQuoteAsync();

        // ===== ۶. ایجاد فاکتور =====
        var invoice = new Invoice
        {
            InvoiceNumber = invoiceNumber,
            SequentialNumber = sequential,
            PersianYear = request.PersianYear,
            PersianMonth = request.PersianMonth,
            PersianDay = request.PersianDay,
            IssueTime = string.IsNullOrEmpty(request.IssueTime)
                ? _calendar.FormatTime(DateTime.Now)
                : request.IssueTime,
            CustomerId = request.CustomerId,
            SubTotal = subTotal,
            VatPercent = defaultVatPercent,
            VatAmount = vatAmount,
            TotalAmount = totalAmount,
            TotalText = totalText,
            ReceivedAmount = request.ReceivedAmount,
            RemainingAmount = remaining,
            PaymentMethod = request.PaymentMethod,
            PaymentDescription = request.PaymentDescription,
            Status = request.IsPreorder ? InvoiceStatus.Preorder
                   : remaining <= 0 ? InvoiceStatus.Settled
                   : InvoiceStatus.Debtor,
            PaperSize = request.PaperSize,
            RandomQuote = randomQuote,
            CreatedBy = userId,
            CreatedAt = now,
            UpdatedAt = now,
            Items = invoiceItems
        };

        await _dbContext.Invoices.AddAsync(invoice);
        await _dbContext.SaveChangesAsync();

        // ===== ۷. کاهش موجودی انبار =====
        // برای پیش‌خرید: اقلام بعداً (هنگام تسویه) وارد و خارج می‌شوند
        if (!request.IsPreorder)
        {
            foreach (var item in invoiceItems)
            {
                if (item.ProductId.HasValue)
                {
                    await _inventoryService.RecordOutAsync(
                        userId,
                        item.ProductId.Value,
                        item.Quantity,
                        InventoryReason.Invoice,
                        $"فاکتور فروش شماره {invoiceNumber}",
                        invoice.Id,
                        "invoice");
                }
            }
        }

        // ===== ۸. به‌روزرسانی بدهی مشتری =====
        if (remaining > 0)
        {
            await _customerService.UpdateDebtAsync(request.CustomerId);
        }

        // ===== ۹. ثبت در AuditLogger =====
        _auditLogger.Log(userId, AuditAction.CreateInvoice,
            $"صدور فاکتور {invoiceNumber} برای مشتری #{request.CustomerId}. مبلغ: {totalAmount} ریال. " +
            $"وضعیت: {invoice.Status}.{(request.IsPreorder ? " (پیش‌خرید سفارشی)" : "")}");

        _logger.LogInformation("Invoice created: Number={Number} Total={Total} Status={Status}",
            invoiceNumber, totalAmount, invoice.Status);

        // بارگذاری مجدد با navigation properties
        return ServiceResult<Invoice>.Ok(await _invoiceRepository.GetByIdWithDetailsAsync(invoice.Id)
            ?? invoice);
    }

    public async Task<ServiceResult> UpdateAsync(int userId, Invoice invoice)
    {
        var existing = await _invoiceRepository.GetByIdAsync(invoice.Id);
        if (existing == null)
            return ServiceResult.Fail("فاکتور یافت نشد.", "NOT_FOUND");

        if (existing.IsVoided)
            return ServiceResult.Fail("فاکتور ابطال‌شده قابل ویرایش نیست.", "VOIDED");

        // فقط فیلدهای قابل ویرایش
        existing.PaymentMethod = invoice.PaymentMethod;
        existing.PaymentDescription = invoice.PaymentDescription;
        existing.PaperSize = invoice.PaperSize;
        existing.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);

        _invoiceRepository.Update(existing);
        await _invoiceRepository.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.EditInvoice,
            $"ویرایش فاکتور {existing.InvoiceNumber}");

        return ServiceResult.Ok();
    }

    /// <summary>
    /// ابطال فاکتور با مهر قرمز
    /// - فاکتور حذف نمی‌شود
    /// - اگر فاکتور قبلاً باعث کاهش موجودی شده، باید برگشت ثبت شود
    /// </summary>
    public async Task<ServiceResult> VoidAsync(int userId, int invoiceId, string reason)
    {
        var invoice = await _invoiceRepository.GetByIdWithDetailsAsync(invoiceId);
        if (invoice == null)
            return ServiceResult.Fail("فاکتور یافت نشد.", "NOT_FOUND");

        if (invoice.IsVoided)
            return ServiceResult.Fail("فاکتور قبلاً ابطال شده است.", "ALREADY_VOIDED");

        if (string.IsNullOrWhiteSpace(reason))
            return ServiceResult.Fail("علت ابطال را وارد کنید.", "REASON_REQUIRED");

        // مهر قرمز ابطال
        invoice.IsVoided = true;
        invoice.VoidedAt = _calendar.FormatDateTime(DateTime.Now);
        invoice.VoidedBy = userId;
        invoice.VoidReason = reason;
        invoice.Status = InvoiceStatus.Void;
        invoice.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);

        _invoiceRepository.Update(invoice);
        await _invoiceRepository.SaveChangesAsync();

        // بازگرداندن موجودی به انبار (در صورت نیاز)
        // NOTE: در فاز بعدی، برگشت کامل با ایجاد رکورد Return انجام می‌شود

        // به‌روزرسانی بدهی مشتری
        await _customerService.UpdateDebtAsync(invoice.CustomerId);

        _auditLogger.Log(userId, AuditAction.VoidInvoice,
            $"ابطال فاکتور {invoice.InvoiceNumber}. علت: {reason}");

        _logger.LogInformation("Invoice voided: {Number} Reason: {Reason}", invoice.InvoiceNumber, reason);

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> MarkAsPreorderAsync(int userId, int invoiceId)
    {
        var invoice = await _invoiceRepository.GetByIdAsync(invoiceId);
        if (invoice == null)
            return ServiceResult.Fail("فاکتور یافت نشد.", "NOT_FOUND");

        if (invoice.IsVoided)
            return ServiceResult.Fail("فاکتور ابطال‌شده قابل تغییر نیست.", "VOIDED");

        invoice.Status = InvoiceStatus.Preorder;
        invoice.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);

        _invoiceRepository.Update(invoice);
        await _invoiceRepository.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.EditInvoice,
            $"فاکتور {invoice.InvoiceNumber} به‌عنوان پیش‌خرید سفارشی علامت‌گذاری شد.");

        return ServiceResult.Ok();
    }

    /// <summary>
    /// تسویه پیش‌خرید سفارشی
    /// پس از تسویه کامل:
    /// ۱. اقلام به‌صورت اتوماتیک در موجودی اضافه می‌شوند (RecordInAsync با علت Preorder)
    /// ۲. بلافاصله کسر می‌شوند (RecordOutAsync با علت Preorder)
    /// ۳. درآمد ثبت می‌شود
    /// ۴. وضعیت فاکتور به Settled تغییر می‌کند
    /// ۵. هشدار داشبورد پاک می‌شود
    /// </summary>
    public async Task<ServiceResult> SettlePreorderAsync(
        int userId, int invoiceId, long receivedAmount, string paymentDescription)
    {
        var invoice = await _invoiceRepository.GetByIdWithDetailsAsync(invoiceId);
        if (invoice == null)
            return ServiceResult.Fail("فاکتور یافت نشد.", "NOT_FOUND");

        if (invoice.IsVoided)
            return ServiceResult.Fail("فاکتور ابطال‌شده قابل تسویه نیست.", "VOIDED");

        if (invoice.Status != InvoiceStatus.Preorder)
            return ServiceResult.Fail("این فاکتور پیش‌خرید نیست.", "NOT_PREORDER");

        if (receivedAmount <= 0)
            return ServiceResult.Fail("مبلغ دریافتی باید مثبت باشد.", "INVALID_AMOUNT");

        // ثبت دریافتی
        invoice.ReceivedAmount += receivedAmount;
        invoice.RemainingAmount = Math.Max(0, invoice.TotalAmount - invoice.ReceivedAmount);

        if (!string.IsNullOrEmpty(paymentDescription))
        {
            invoice.PaymentDescription = string.IsNullOrEmpty(invoice.PaymentDescription)
                ? paymentDescription
                : $"{invoice.PaymentDescription} | {paymentDescription}";
        }

        // اگر تسویه کامل شد
        if (invoice.RemainingAmount == 0)
        {
            invoice.Status = InvoiceStatus.Settled;

            // ورود و خروج خودکار اقلام
            foreach (var item in invoice.Items)
            {
                if (item.ProductId.HasValue)
                {
                    // ۱. ورود به انبار (افزایش موقت موجودی)
                    await _inventoryService.RecordInAsync(
                        userId,
                        item.ProductId.Value,
                        item.Quantity,
                        Kakh.Modules.Inventory.InventoryReason.Preorder,
                        $"ورود از پیش‌خرید فاکتور {invoice.InvoiceNumber}",
                        invoice.Id,
                        "invoice");

                    // ۲. خروج فوری (چون قبلاً فروخته شده)
                    await _inventoryService.RecordOutAsync(
                        userId,
                        item.ProductId.Value,
                        item.Quantity,
                        Kakh.Modules.Inventory.InventoryReason.Preorder,
                        $"خروج پیش‌خرید فاکتور {invoice.InvoiceNumber}",
                        invoice.Id,
                        "invoice");
                }
            }
        }

        invoice.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);
        _invoiceRepository.Update(invoice);
        await _invoiceRepository.SaveChangesAsync();

        // ثبت درآمد
        _dbContext.Incomes.Add(new Income
        {
            Title = $"تسویه پیش‌خرید فاکتور {invoice.InvoiceNumber}",
            Amount = receivedAmount,
            Category = "preorder",
            ReferenceInvoiceId = invoiceId,
            Description = paymentDescription,
            CreatedBy = userId,
            CreatedAt = _calendar.FormatDateTime(DateTime.Now)
        });
        await _dbContext.SaveChangesAsync();

        // به‌روزرسانی بدهی مشتری
        await _customerService.UpdateDebtAsync(invoice.CustomerId);

        _auditLogger.Log(userId, AuditAction.EditInvoice,
            $"تسویه پیش‌خرید فاکتور {invoice.InvoiceNumber}. مبلغ: {receivedAmount} ریال. " +
            $"وضعیت: {invoice.Status}.{(invoice.RemainingAmount == 0 ? " (تسویه کامل — اقلام وارد و خارج شدند)" : "")}");

        _logger.LogInformation("Preorder settled: {Number} Amount={Amount} Status={Status}",
            invoice.InvoiceNumber, receivedAmount, invoice.Status);

        return ServiceResult.Ok();
    }

    /// <summary>
    /// ثبت دریافتی و کاهش بدهی مشتری
    /// </summary>
    public async Task<ServiceResult> RecordPaymentAsync(int userId, int invoiceId, long receivedAmount, string paymentDescription)
    {
        var invoice = await _invoiceRepository.GetByIdAsync(invoiceId);
        if (invoice == null)
            return ServiceResult.Fail("فاکتور یافت نشد.", "NOT_FOUND");

        if (invoice.IsVoided)
            return ServiceResult.Fail("فاکتور ابطال‌شده قابل پرداخت نیست.", "VOIDED");

        if (receivedAmount <= 0)
            return ServiceResult.Fail("مبلغ دریافتی باید مثبت باشد.", "INVALID_AMOUNT");

        invoice.ReceivedAmount += receivedAmount;
        invoice.RemainingAmount = Math.Max(0, invoice.TotalAmount - invoice.ReceivedAmount);

        if (invoice.RemainingAmount == 0)
        {
            invoice.Status = InvoiceStatus.Settled;
        }

        invoice.PaymentDescription = string.IsNullOrEmpty(paymentDescription)
            ? invoice.PaymentDescription
            : $"{invoice.PaymentDescription} | {paymentDescription}";
        invoice.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);

        _invoiceRepository.Update(invoice);
        await _invoiceRepository.SaveChangesAsync();

        // ثبت درآمد
        _dbContext.Incomes.Add(new Income
        {
            Title = $"دریافتی فاکتور {invoice.InvoiceNumber}",
            Amount = receivedAmount,
            Category = "sale",
            ReferenceInvoiceId = invoiceId,
            Description = paymentDescription,
            CreatedBy = userId,
            CreatedAt = _calendar.FormatDateTime(DateTime.Now)
        });
        await _dbContext.SaveChangesAsync();

        // به‌روزرسانی بدهی مشتری
        await _customerService.UpdateDebtAsync(invoice.CustomerId);

        _auditLogger.Log(userId, AuditAction.EditInvoice,
            $"ثبت دریافتی {receivedAmount} ریال برای فاکتور {invoice.InvoiceNumber}. مانده: {invoice.RemainingAmount}");

        return ServiceResult.Ok();
    }

    /// <summary>
    /// تولید PDF فاکتور با واترمارک لوگو
    /// در فاز بعدی با QuestPDF پیاده‌سازی می‌شود
    /// </summary>
    public Task<byte[]> GeneratePdfAsync(int invoiceId, PaperSize paperSize)
    {
        // NOTE: در پیاده‌سازی نهایی با QuestPDF تولید PDF می‌شود
        // شامل: اطلاعات فروشگاه، شماره فاکتور، تاریخ، اقلام، مبالغ، واترمارک لوگو، بیت شعر
        _logger.LogInformation("PDF generation requested for invoice {Id} (placeholder)", invoiceId);
        return Task.FromResult(Array.Empty<byte>());
    }

    /// <summary>
    /// تولید Excel همه فاکتورها در بازه مشخص (برای حسابداری)
    /// در فاز بعدی با ClosedXML پیاده‌سازی می‌شود
    /// </summary>
    public Task<byte[]> GenerateExcelAsync(DateTime? from, DateTime? to)
    {
        _logger.LogInformation("Excel export requested (placeholder)");
        return Task.FromResult(Array.Empty<byte>());
    }

    private async Task<double> GetDefaultVatPercentAsync()
    {
        var storeInfo = await _dbContext.StoreInfo.FirstOrDefaultAsync(s => s.Id == 1);
        return storeInfo?.DefaultVatPercent ?? 9.0;
    }
}
