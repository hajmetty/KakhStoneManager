using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Inventory;

/// <summary>
/// سرویس ورود و خروج انبار
/// - ثبت ورود (خرید، برگشت، ثبت دستی)
/// - ثبت خروج (فاکتور، اصلاح موجودی)
/// - موجودی هرگز منفی نمی‌شود
/// - حذف نرم با ثبت علت و کاربر حذف‌کننده
/// - رنگ سبز + فلش پایین برای ورود، قرمز + فلش بالا برای خروج
/// </summary>
public interface IInventoryService
{
    Task<IEnumerable<InventoryTransaction>> GetAllAsync();
    Task<IEnumerable<InventoryTransaction>> GetByProductAsync(int productId);
    Task<IEnumerable<InventoryTransaction>> GetByDateRangeAsync(DateTime from, DateTime to);
    Task<InventoryTransaction?> GetByIdAsync(int id);

    /// <summary>ثبت ورود به انبار</summary>
    Task<ServiceResult<InventoryTransaction>> RecordInAsync(
        int userId, int productId, double quantity,
        InventoryReason reason, string? description = null,
        int? referenceId = null, string? referenceType = null);

    /// <summary>ثبت خروج از انبار</summary>
    Task<ServiceResult<InventoryTransaction>> RecordOutAsync(
        int userId, int productId, double quantity,
        InventoryReason reason, string? description = null,
        int? referenceId = null, string? referenceType = null);

    /// <summary>حذف نرم یک تراکنش</summary>
    Task<ServiceResult> SoftDeleteAsync(int userId, int transactionId, string reason);

    /// <summary>دریافت موجودی فعلی همه کالاها</summary>
    Task<IEnumerable<ProductStockInfo>> GetCurrentStockAsync();

    /// <summary>دریافت آخرین حرکت‌های انبار</summary>
    Task<IEnumerable<InventoryTransaction>> GetLatestMovementsAsync(int count = 10);
}

/// <summary>
/// اطلاعات موجودی فعلی یک کالا
/// </summary>
public class ProductStockInfo
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductCode { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public double CurrentStock { get; set; }
    public double MinStock { get; set; }
    public bool IsLowStock => MinStock > 0 && CurrentStock <= MinStock;
    public string StatusDisplay => IsLowStock ? "کمبود موجودی" : "نرمال";
}

public class InventoryService : IInventoryService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IProductRepository _productRepository;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<InventoryService> _logger;

    public InventoryService(
        Data.Context.KakhDbContext dbContext,
        IProductRepository productRepository,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<InventoryService> logger)
    {
        _dbContext = dbContext;
        _productRepository = productRepository;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public async Task<IEnumerable<InventoryTransaction>> GetAllAsync()
    {
        return await _dbContext.InventoryTransactions
            .Include(t => t.Product)
                .ThenInclude(p => p!.Unit)
            .Where(t => !t.IsDeleted)
            .OrderByDescending(t => t.CreatedAt)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<IEnumerable<InventoryTransaction>> GetByProductAsync(int productId)
    {
        return await _dbContext.InventoryTransactions
            .Include(t => t.Product)
            .Where(t => t.ProductId == productId && !t.IsDeleted)
            .OrderByDescending(t => t.CreatedAt)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<IEnumerable<InventoryTransaction>> GetByDateRangeAsync(DateTime from, DateTime to)
    {
        // NOTE: از آنجا که CreatedAt به‌صورت ISO 8601 شمسی ذخیره می‌شود،
        // در فاز بعدی این متد با مبدل تاریخ شمسی به میلادی بهبود می‌یابد
        return await _dbContext.InventoryTransactions
            .Include(t => t.Product)
            .Where(t => !t.IsDeleted)
            .OrderByDescending(t => t.CreatedAt)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<InventoryTransaction?> GetByIdAsync(int id)
    {
        return await _dbContext.InventoryTransactions
            .Include(t => t.Product)
                .ThenInclude(p => p!.Unit)
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);
    }

    /// <summary>
    /// ثبت ورود به انبار
    /// - افزایش موجودی کالا
    /// - ثبت تراکنش با رنگ سبز و فلش پایین
    /// </summary>
    public async Task<ServiceResult<InventoryTransaction>> RecordInAsync(
        int userId, int productId, double quantity,
        InventoryReason reason, string? description = null,
        int? referenceId = null, string? referenceType = null)
    {
        if (quantity <= 0)
            return ServiceResult<InventoryTransaction>.Fail("تعداد باید مثبت باشد.", "INVALID_QUANTITY");

        var product = await _productRepository.GetByIdAsync(productId);
        if (product == null)
            return ServiceResult<InventoryTransaction>.Fail("کالا یافت نشد.", "PRODUCT_NOT_FOUND");

        if (!product.IsActive)
            return ServiceResult<InventoryTransaction>.Fail("کالا غیرفعال است.", "PRODUCT_INACTIVE");

        var previousStock = product.CurrentStock;
        var newStock = previousStock + quantity;

        // ایجاد تراکنش
        var transaction = new InventoryTransaction
        {
            ProductId = productId,
            TransactionType = InventoryTransactionType.IN,
            Reason = reason,
            Quantity = quantity,
            PreviousStock = previousStock,
            NewStock = newStock,
            Description = description,
            ReferenceId = referenceId,
            ReferenceType = referenceType,
            CreatedBy = userId,
            CreatedAt = _calendar.FormatDateTime(DateTime.Now)
        };

        _dbContext.InventoryTransactions.Add(transaction);

        // به‌روزرسانی موجودی
        product.CurrentStock = newStock;
        product.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);
        _dbContext.Products.Update(product);

        await _dbContext.SaveChangesAsync();

        var reasonText = GetReasonDisplay(reason);
        _auditLogger.Log(userId, AuditAction.AdjustInventory,
            $"ورود انبار: کالا='{product.Name}' تعداد={quantity} {reasonText}. موجودی: {previousStock} → {newStock}");

        _logger.LogInformation("Inventory IN: Product={ProductId} Qty={Quantity} Reason={Reason} Stock={Previous}->{New}",
            productId, quantity, reason, previousStock, newStock);

        return ServiceResult<InventoryTransaction>.Ok(transaction);
    }

    /// <summary>
    /// ثبت خروج از انبار
    /// - کاهش موجودی کالا
    /// - اگر موجودی کافی نباشد، خطا (مگر اینکه reason=Preorder باشد)
    /// - ثبت تراکنش با رنگ قرمز و فلش بالا
    /// </summary>
    public async Task<ServiceResult<InventoryTransaction>> RecordOutAsync(
        int userId, int productId, double quantity,
        InventoryReason reason, string? description = null,
        int? referenceId = null, string? referenceType = null)
    {
        if (quantity <= 0)
            return ServiceResult<InventoryTransaction>.Fail("تعداد باید مثبت باشد.", "INVALID_QUANTITY");

        var product = await _productRepository.GetByIdAsync(productId);
        if (product == null)
            return ServiceResult<InventoryTransaction>.Fail("کالا یافت نشد.", "PRODUCT_NOT_FOUND");

        if (!product.IsActive)
            return ServiceResult<InventoryTransaction>.Fail("کالا غیرفعال است.", "PRODUCT_INACTIVE");

        var previousStock = product.CurrentStock;

        // بررسی موجودی کافی (به‌جز پیش‌خرید که از قبل ثبت می‌شود)
        if (reason != InventoryReason.Preorder && previousStock < quantity)
        {
            return ServiceResult<InventoryTransaction>.Fail(
                $"موجودی انبار کافی نیست. موجودی فعلی: {previousStock}، درخواستی: {quantity}. " +
                "در صورت موجود نبودن کالا، فاکتور پیش‌خرید صادر کنید.",
                "INSUFFICIENT_STOCK");
        }

        // موجودی هرگز منفی نمی‌شود (در حالت پیش‌خرید قبلاً کالا وارد شده و خارج می‌شود)
        var newStock = Math.Max(0, previousStock - quantity);

        var transaction = new InventoryTransaction
        {
            ProductId = productId,
            TransactionType = InventoryTransactionType.OUT,
            Reason = reason,
            Quantity = quantity,
            PreviousStock = previousStock,
            NewStock = newStock,
            Description = description,
            ReferenceId = referenceId,
            ReferenceType = referenceType,
            CreatedBy = userId,
            CreatedAt = _calendar.FormatDateTime(DateTime.Now)
        };

        _dbContext.InventoryTransactions.Add(transaction);

        product.CurrentStock = newStock;
        product.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);
        _dbContext.Products.Update(product);

        await _dbContext.SaveChangesAsync();

        var reasonText = GetReasonDisplay(reason);
        _auditLogger.Log(userId, AuditAction.AdjustInventory,
            $"خروج انبار: کالا='{product.Name}' تعداد={quantity} {reasonText}. موجودی: {previousStock} → {newStock}");

        _logger.LogInformation("Inventory OUT: Product={ProductId} Qty={Quantity} Reason={Reason} Stock={Previous}->{New}",
            productId, quantity, reason, previousStock, newStock);

        return ServiceResult<InventoryTransaction>.Ok(transaction);
    }

    /// <summary>
    /// حذف نرم یک تراکنش
    /// - علت حذف، تاریخ و نام کاربر حذف‌کننده ثبت می‌شود
    /// - قابل رهگیری کامل
    /// </summary>
    public async Task<ServiceResult> SoftDeleteAsync(int userId, int transactionId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return ServiceResult.Fail("علت حذف را وارد کنید.", "REASON_REQUIRED");

        var transaction = await _dbContext.InventoryTransactions
            .Include(t => t.Product)
            .FirstOrDefaultAsync(t => t.Id == transactionId && !t.IsDeleted);

        if (transaction == null)
            return ServiceResult.Fail("تراکنش یافت نشد.", "NOT_FOUND");

        // حذف نرم
        transaction.IsDeleted = true;
        transaction.DeletedAt = _calendar.FormatDateTime(DateTime.Now);
        transaction.DeletedBy = userId;
        transaction.DeleteReason = reason;

        _dbContext.InventoryTransactions.Update(transaction);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.AdjustInventory,
            $"حذف نرم تراکنش انبار #{transactionId} (کالا='{transaction.Product?.Name}'). علت: {reason}");

        _logger.LogInformation("Inventory transaction soft-deleted: ID={Id} By User={UserId} Reason={Reason}",
            transactionId, userId, reason);

        return ServiceResult.Ok();
    }

    /// <summary>
    /// دریافت موجودی فعلی همه کالاها
    /// </summary>
    public async Task<IEnumerable<ProductStockInfo>> GetCurrentStockAsync()
    {
        var products = await _productRepository.GetActiveAsync();
        return products.Select(p => new ProductStockInfo
        {
            ProductId = p.Id,
            ProductName = p.Name,
            ProductCode = p.Code,
            UnitName = p.Unit?.Name ?? "—",
            CurrentStock = p.CurrentStock,
            MinStock = p.MinStock
        }).ToList();
    }

    public async Task<IEnumerable<InventoryTransaction>> GetLatestMovementsAsync(int count = 10)
    {
        return await _dbContext.InventoryTransactions
            .Include(t => t.Product)
                .ThenInclude(p => p!.Unit)
            .Where(t => !t.IsDeleted)
            .OrderByDescending(t => t.CreatedAt)
            .Take(count)
            .AsNoTracking()
            .ToListAsync();
    }

    /// <summary>
    /// تبدیل enum InventoryReason به متن فارسی برای گزارش
    /// </summary>
    public static string GetReasonDisplay(InventoryReason reason) => reason switch
    {
        InventoryReason.Purchase => "خرید و تامین کالا",
        InventoryReason.ManualEntry => "ثبت دستی",
        InventoryReason.Return => "برگشت از فروش",
        InventoryReason.Invoice => "فاکتور فروش",
        InventoryReason.Adjustment => "اصلاح موجودی",
        InventoryReason.Preorder => "پیش‌خرید سفارشی",
        _ => reason.ToString()
    };

    /// <summary>
    /// آیکون فلش برای نمایش در UI
    /// </summary>
    public static string GetArrowSymbol(InventoryTransactionType type) => type switch
    {
        InventoryTransactionType.IN => "↓",  // ورود: فلش پایین
        InventoryTransactionType.OUT => "↑", // خروج: فلش بالا
        _ => "—"
    };

    /// <summary>
    /// کد رنگ برای نمایش در UI (سبز برای ورود، قرمز برای خروج)
    /// </summary>
    public static string GetColorCode(InventoryTransactionType type) => type switch
    {
        InventoryTransactionType.IN => "#4CAF50",  // سبز
        InventoryTransactionType.OUT => "#D32F2F", // قرمز
        _ => "#999999"
    };
}
