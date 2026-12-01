using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Kakh.Modules.Customers;
using Kakh.Modules.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Returns;

/// <summary>
/// سرویس برگشت از فروش
///
/// سناریوها:
/// - انصراف بخش یا تمام خرید مشتری
/// - اصلاح فاکتور (کاهش تعداد اقلام یا کل فاکتور باطل)
///
/// عملیات اتوماتیک پس از ثبت برگشت:
/// 1. مقدار برگشتی به‌صورت اتوماتیک به موجودی انبار اضافه می‌شود (ثبت تراکنش IN)
/// 2. مبلغ برگشتی به‌عنوان هزینه (refund) در جدول Expenses ثبت می‌شود
/// 3. به‌روزرسانی بدهی مشتری (در صورت لزوم)
/// 4. در گزارش ورود/خروج انبار با علت «برگشت از فروش» ثبت می‌شود
/// </summary>
public interface IReturnService
{
    Task<Return?> GetByIdAsync(int id);
    Task<IEnumerable<Return>> GetAllAsync();
    Task<IEnumerable<Return>> GetByInvoiceAsync(int originalInvoiceId);
    Task<IEnumerable<Return>> GetByCustomerAsync(int customerId);

    /// <summary>
    /// ثبت برگشت از فروش
    /// - items: لیست اقلام برگشتی (ProductId, Quantity)
    /// - reason: علت برگشت
    /// </summary>
    Task<ServiceResult<Return>> CreateAsync(
        int userId,
        int originalInvoiceId,
        List<ReturnItemRequest> items,
        string reason);

    /// <summary>تولید PDF گزارش برگشت</summary>
    Task<byte[]> GeneratePdfAsync(int returnId);
}

public class ReturnItemRequest
{
    public int InvoiceItemId { get; set; }
    public int ProductId { get; set; }
    public double Quantity { get; set; }
}

public class ReturnService : IReturnService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IInventoryService _inventoryService;
    private readonly ICustomerService _customerService;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<ReturnService> _logger;

    public ReturnService(
        Data.Context.KakhDbContext dbContext,
        IInventoryService inventoryService,
        ICustomerService customerService,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<ReturnService> logger)
    {
        _dbContext = dbContext;
        _inventoryService = inventoryService;
        _customerService = customerService;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public async Task<Return?> GetByIdAsync(int id)
        => await _dbContext.Returns
            .Include(r => r.Items)
                .ThenInclude(i => i.Product)
            .Include(r => r.OriginalInvoice)
                .ThenInclude(i => i!.Customer)
            .Include(r => r.Customer)
            .FirstOrDefaultAsync(r => r.Id == id);

    public async Task<IEnumerable<Return>> GetAllAsync()
        => await _dbContext.Returns
            .Include(r => r.OriginalInvoice)
            .Include(r => r.Customer)
            .OrderByDescending(r => r.CreatedAt)
            .AsNoTracking()
            .ToListAsync();

    public async Task<IEnumerable<Return>> GetByInvoiceAsync(int originalInvoiceId)
        => await _dbContext.Returns
            .Where(r => r.OriginalInvoiceId == originalInvoiceId)
            .OrderByDescending(r => r.CreatedAt)
            .AsNoTracking()
            .ToListAsync();

    public async Task<IEnumerable<Return>> GetByCustomerAsync(int customerId)
        => await _dbContext.Returns
            .Where(r => r.CustomerId == customerId)
            .OrderByDescending(r => r.CreatedAt)
            .AsNoTracking()
            .ToListAsync();

    /// <summary>
    /// ثبت برگشت از فروش
    /// </summary>
    public async Task<ServiceResult<Return>> CreateAsync(
        int userId,
        int originalInvoiceId,
        List<ReturnItemRequest> items,
        string reason)
    {
        // اعتبارسنجی
        if (originalInvoiceId <= 0)
            return ServiceResult<Return>.Fail("فاکتور اصلی را انتخاب کنید.", "INVALID_INVOICE");

        if (items == null || items.Count == 0)
            return ServiceResult<Return>.Fail("حداقل یک قلم برگشتی را وارد کنید.", "NO_ITEMS");

        if (string.IsNullOrWhiteSpace(reason))
            return ServiceResult<Return>.Fail("علت برگشت را وارد کنید.", "REASON_REQUIRED");

        var originalInvoice = await _dbContext.Invoices
            .Include(i => i.Items)
            .Include(i => i.Customer)
            .FirstOrDefaultAsync(i => i.Id == originalInvoiceId);

        if (originalInvoice == null)
            return ServiceResult<Return>.Fail("فاکتور اصلی یافت نشد.", "INVOICE_NOT_FOUND");

        if (originalInvoice.IsVoided)
            return ServiceResult<Return>.Fail("فاکتور ابطال‌شده قابل برگشت نیست.", "INVOICE_VOIDED");

        // اعتبارسنجی اقلام برگشتی
        long totalReturnAmount = 0;
        var returnItems = new List<ReturnItem>();

        foreach (var req in items)
        {
            if (req.Quantity <= 0)
                return ServiceResult<Return>.Fail($"تعداد برگشتی باید مثبت باشد.", "INVALID_QUANTITY");

            var invoiceItem = originalInvoice.Items.FirstOrDefault(ii => ii.Id == req.InvoiceItemId);
            if (invoiceItem == null)
                return ServiceResult<Return>.Fail($"قلم فاکتور #{req.InvoiceItemId} یافت نشد.", "ITEM_NOT_FOUND");

            // بررسی تعداد برگشتی تجمعی
            var alreadyReturned = await _dbContext.ReturnItems
                .Where(ri => ri.InvoiceItemId == req.InvoiceItemId)
                .SumAsync(ri => (double?)ri.Quantity) ?? 0;

            var remaining = invoiceItem.Quantity - alreadyReturned;
            if (req.Quantity > remaining)
            {
                return ServiceResult<Return>.Fail(
                    $"تعداد برگشتی برای '{invoiceItem.ProductName}' بیش از حد مجاز است. " +
                    $"تعداد در فاکتور: {invoiceItem.Quantity}، قبلاً برگشتی: {alreadyReturned}، حداکثر برگشتی: {remaining}.",
                    "QUANTITY_EXCEEDED");
            }

            var lineTotal = (long)(req.Quantity * invoiceItem.UnitPrice);
            totalReturnAmount += lineTotal;

            returnItems.Add(new ReturnItem
            {
                InvoiceItemId = req.InvoiceItemId,
                ProductId = req.ProductId,
                Quantity = req.Quantity,
                UnitPrice = invoiceItem.UnitPrice,
                LineTotal = lineTotal
            });
        }

        // تولید شماره برگشت
        var returnNumber = $"RET-{originalInvoice.InvoiceNumber}-{DateTime.Now:HHmmss}";
        var now = _calendar.NowInTehran();
        var persianDate = _calendar.NowInTehranAsPersianDate();

        var returnRecord = new Return
        {
            ReturnNumber = returnNumber,
            OriginalInvoiceId = originalInvoiceId,
            CustomerId = originalInvoice.CustomerId,
            ReturnDate = persianDate.ToIso(),
            ReturnTime = $"{now.Hour:00}:{now.Minute:00}:{now.Second:00}",
            TotalAmount = totalReturnAmount,
            Reason = reason,
            CreatedBy = userId,
            CreatedAt = _calendar.FormatDateTime(DateTime.Now),
            Items = returnItems
        };

        await _dbContext.Returns.AddAsync(returnRecord);
        await _dbContext.SaveChangesAsync();

        // ===== ۱. افزایش خودکار موجودی انبار =====
        foreach (var item in returnItems)
        {
            await _inventoryService.RecordInAsync(
                userId,
                item.ProductId,
                item.Quantity,
                InventoryReason.Return,
                $"برگشت از فاکتور {originalInvoice.InvoiceNumber}",
                returnRecord.Id,
                "return");
        }

        // ===== ۲. ثبت به‌عنوان هزینه (refund) =====
        _dbContext.Expenses.Add(new Expense
        {
            Title = $"برگشت از فاکتور {originalInvoice.InvoiceNumber}",
            Amount = totalReturnAmount,
            Category = "refund",
            ReferenceInvoiceId = originalInvoiceId,
            Description = $"برگشت از فروش — علت: {reason}",
            CreatedBy = userId,
            CreatedAt = _calendar.FormatDateTime(DateTime.Now)
        });
        await _dbContext.SaveChangesAsync();

        // ===== ۳. به‌روزرسانی بدهی مشتری =====
        // اگر مشتری بدهکار بود، مبلغ برگشتی از بدهی او کسر می‌شود
        await _customerService.UpdateDebtAsync(originalInvoice.CustomerId);

        // ===== ۴. ثبت در AuditLogger =====
        _auditLogger.Log(userId, AuditAction.ReturnInvoice,
            $"ثبت برگشت از فاکتور {originalInvoice.InvoiceNumber}. مبلغ: {totalReturnAmount} ریال. علت: {reason}");

        _logger.LogInformation("Return created: Number={Number} Invoice={InvoiceNumber} Total={Total}",
            returnNumber, originalInvoice.InvoiceNumber, totalReturnAmount);

        return ServiceResult<Return>.Ok(await GetByIdAsync(returnRecord.Id) ?? returnRecord);
    }

    public Task<byte[]> GeneratePdfAsync(int returnId)
    {
        // NOTE: در فاز بعدی با QuestPDF پیاده‌سازی می‌شود
        _logger.LogInformation("Return PDF requested for {Id} (placeholder)", returnId);
        return Task.FromResult(Array.Empty<byte>());
    }
}
