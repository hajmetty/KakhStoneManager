using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Products;

/// <summary>
/// پیاده‌سازی کامل سرویس کالاها
/// - افزودن/ویرایش/حذف نامحدود
/// - جستجوی عمیق
/// - مدیریت موجودی (هرگز منفی)
/// - هشدار کاهش موجودی
/// - ثبت تغییرات موجودی در InventoryTransactions
/// </summary>
public class ProductService : IProductService
{
    private readonly IProductRepository _repository;
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<ProductService> _logger;

    public ProductService(
        IProductRepository repository,
        Data.Context.KakhDbContext dbContext,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<ProductService> logger)
    {
        _repository = repository;
        _dbContext = dbContext;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public Task<IEnumerable<Product>> GetAllAsync() => _repository.GetActiveAsync();

    public Task<Product?> GetByIdAsync(int id) => _repository.GetByIdWithUnitAsync(id);

    public Task<Product?> GetByCodeAsync(string code) => _repository.GetByCodeAsync(code);

    public Task<IEnumerable<Product>> SearchAsync(string keyword) => _repository.SearchAsync(keyword);

    public Task<IEnumerable<Product>> GetLowStockAsync() => _repository.GetLowStockAsync();

    /// <summary>
    /// افزودن کالای جدید
    /// - کد کالا یکتا
    /// - نام لازم
    /// - موجودی اولیه = 0 (کاربر بعداً با AdjustStock تنظیم می‌کند)
    /// </summary>
    public async Task<ServiceResult<Product>> CreateAsync(int userId, Product product)
    {
        // اعتبارسنجی
        if (string.IsNullOrWhiteSpace(product.Code))
            return ServiceResult<Product>.Fail("کد کالا الزامی است.", "INVALID_CODE");

        if (string.IsNullOrWhiteSpace(product.Name))
            return ServiceResult<Product>.Fail("نام کالا الزامی است.", "INVALID_NAME");

        if (product.UnitId <= 0)
            return ServiceResult<Product>.Fail("واحد کالا را انتخاب کنید.", "INVALID_UNIT");

        // یکتایی کد
        if (await _repository.CodeExistsAsync(product.Code))
            return ServiceResult<Product>.Fail($"کد کالا '{product.Code}' قبلاً استفاده شده است.", "DUPLICATE_CODE");

        // یکتایی نام (اختیاری — هشدار)
        var existingWithName = await _repository.Query()
            .Where(p => p.Name == product.Name && p.IsActive)
            .FirstOrDefaultAsync();
        if (existingWithName != null)
        {
            _logger.LogWarning("Product created with duplicate name '{Name}' (existing ID: {ExistingId})",
                product.Name, existingWithName.Id);
        }

        // تنظیم فیلدها
        var now = _calendar.FormatDateTime(DateTime.Now);
        product.CreatedAt = now;
        product.UpdatedAt = now;
        product.IsActive = true;
        product.CurrentStock = 0; // همیشه از صفر شروع
        product.MinStock = Math.Max(0, product.MinStock);
        product.PurchasePrice = Math.Max(0, product.PurchasePrice);
        product.SalePrice = Math.Max(0, product.SalePrice);

        await _repository.AddAsync(product);
        await _repository.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"افزودن کالای جدید: کد='{product.Code}' نام='{product.Name}'");

        _logger.LogInformation("Product created: ID={Id} Code={Code} Name={Name}",
            product.Id, product.Code, product.Name);

        return ServiceResult<Product>.Ok(product);
    }

    /// <summary>
    /// ویرایش کالا
    /// - کد قابل تغییر نیست (مگر با حذف و افزودن مجدد)
    /// - موجودی فعلی از طریق AdjustStock تغییر می‌کند
    /// </summary>
    public async Task<ServiceResult> UpdateAsync(int userId, Product product)
    {
        var existing = await _repository.GetByIdAsync(product.Id);
        if (existing == null)
            return ServiceResult.Fail("کالا یافت نشد.", "NOT_FOUND");

        // اعتبارسنجی
        if (string.IsNullOrWhiteSpace(product.Name))
            return ServiceResult.Fail("نام کالا الزامی است.", "INVALID_NAME");

        if (product.UnitId <= 0)
            return ServiceResult.Fail("واحد کالا را انتخاب کنید.", "INVALID_UNIT");

        // به‌روزرسانی فیلدها
        existing.Name = product.Name;
        existing.UnitId = product.UnitId;
        existing.PurchasePrice = Math.Max(0, product.PurchasePrice);
        existing.SalePrice = Math.Max(0, product.SalePrice);
        existing.MinStock = Math.Max(0, product.MinStock);
        existing.Description = product.Description;
        existing.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);

        _repository.Update(existing);
        await _repository.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"ویرایش کالا: ID={existing.Id} نام='{existing.Name}'");

        return ServiceResult.Ok();
    }

    /// <summary>
    /// حذف نرم کالا (Soft Delete)
    /// - فقط IsActive = false می‌شود
    /// - رکوردهای تاریخی (فاکتورها) به آن ارجاع دارند
    /// </summary>
    public async Task<ServiceResult> DeleteAsync(int userId, int id)
    {
        var product = await _repository.GetByIdAsync(id);
        if (product == null)
            return ServiceResult.Fail("کالا یافت نشد.", "NOT_FOUND");

        // بررسی اینکه کالا در فاکتورهای فعال استفاده نشده
        // (در فاز ۴ با InvoiceRepository چک می‌شود)

        product.IsActive = false;
        product.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);
        _repository.Update(product);
        await _repository.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"حذف (غیرفعال‌سازی) کالا: ID={id} نام='{product.Name}' کد='{product.Code}'");

        return ServiceResult.Ok();
    }

    /// <summary>
    /// تغییر دستی موجودی کالا
    /// - ثبت تراکنش در InventoryTransactions
    /// - موجودی هرگز منفی نمی‌شود
    /// - گزارش تغییر در AuditLogger
    /// </summary>
    public async Task<bool> AdjustStockAsync(int userId, int productId, double newStock, string reason)
    {
        var product = await _repository.GetByIdAsync(productId);
        if (product == null)
        {
            _logger.LogWarning("AdjustStock: Product {ProductId} not found", productId);
            return false;
        }

        if (newStock < 0)
        {
            _logger.LogWarning("AdjustStock: Attempt to set negative stock for Product {ProductId}", productId);
            return false;
        }

        var previousStock = product.CurrentStock;

        if (Math.Abs(previousStock - newStock) < 0.001)
        {
            // بدون تغییر
            return true;
        }

        var transactionType = newStock > previousStock
            ? InventoryTransactionType.IN
            : InventoryTransactionType.OUT;

        var quantity = Math.Abs(newStock - previousStock);

        // ایجاد تراکنش انبار
        var transaction = new InventoryTransaction
        {
            ProductId = productId,
            TransactionType = transactionType,
            Reason = InventoryReason.Adjustment,
            Quantity = quantity,
            PreviousStock = previousStock,
            NewStock = newStock,
            Description = reason,
            CreatedBy = userId,
            CreatedAt = _calendar.FormatDateTime(DateTime.Now)
        };

        _dbContext.InventoryTransactions.Add(transaction);

        // به‌روزرسانی موجودی
        product.CurrentStock = newStock;
        product.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);
        _repository.Update(product);

        await _repository.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.AdjustInventory,
            $"تغییر موجودی کالا '{product.Name}' (کد '{product.Code}') از {previousStock} به {newStock}. علت: {reason}");

        _logger.LogInformation("Stock adjusted for product {ProductId}: {Previous} -> {New}",
            productId, previousStock, newStock);

        return true;
    }
}

/// <summary>
/// پیاده‌سازی کامل سرویس واحدها
/// </summary>
public class UnitService : IUnitService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<UnitService> _logger;

    public UnitService(
        Data.Context.KakhDbContext dbContext,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<UnitService> logger)
    {
        _dbContext = dbContext;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public async Task<IEnumerable<Unit>> GetAllAsync()
    {
        return await _dbContext.Units
            .OrderBy(u => u.Name)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<ServiceResult<Unit>> CreateAsync(int userId, Unit unit)
    {
        if (string.IsNullOrWhiteSpace(unit.Name))
            return ServiceResult<Unit>.Fail("نام واحد الزامی است.", "INVALID_NAME");

        // یکتایی نام
        var existing = await _dbContext.Units
            .FirstOrDefaultAsync(u => u.Name == unit.Name);
        if (existing != null)
            return ServiceResult<Unit>.Fail($"واحد '{unit.Name}' قبلاً تعریف شده است.", "DUPLICATE");

        await _dbContext.Units.AddAsync(unit);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"افزودن واحد جدید: '{unit.Name}'");

        _logger.LogInformation("Unit created: ID={Id} Name={Name}", unit.Id, unit.Name);

        return ServiceResult<Unit>.Ok(unit);
    }

    public async Task<ServiceResult> UpdateAsync(int userId, Unit unit)
    {
        var existing = await _dbContext.Units.FindAsync(unit.Id);
        if (existing == null)
            return ServiceResult.Fail("واحد یافت نشد.", "NOT_FOUND");

        if (string.IsNullOrWhiteSpace(unit.Name))
            return ServiceResult.Fail("نام واحد الزامی است.", "INVALID_NAME");

        // یکتایی نام (با استثنای خود رکورد)
        var duplicate = await _dbContext.Units
            .AnyAsync(u => u.Name == unit.Name && u.Id != unit.Id);
        if (duplicate)
            return ServiceResult.Fail($"نام واحد '{unit.Name}' قبلاً استفاده شده است.", "DUPLICATE");

        existing.Name = unit.Name;
        existing.Symbol = unit.Symbol;

        _dbContext.Units.Update(existing);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"ویرایش واحد: ID={existing.Id} نام='{existing.Name}'");

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> DeleteAsync(int userId, int id)
    {
        var unit = await _dbContext.Units.FindAsync(id);
        if (unit == null)
            return ServiceResult.Fail("واحد یافت نشد.", "NOT_FOUND");

        // بررسی استفاده در کالاها
        var productsUsingUnit = await _dbContext.Products
            .CountAsync(p => p.UnitId == id && p.IsActive);
        if (productsUsingUnit > 0)
        {
            return ServiceResult.Fail(
                $"این واحد در {productsUsingUnit} کالای فعال استفاده شده و قابل حذف نیست.",
                "IN_USE");
        }

        _dbContext.Units.Remove(unit);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"حذف واحد: ID={id} نام='{unit.Name}'");

        return ServiceResult.Ok();
    }
}
