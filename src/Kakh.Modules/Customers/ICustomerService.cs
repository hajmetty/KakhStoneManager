using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Customers;

/// <summary>
/// سرویس مدیریت مشتریان
/// - افزودن/ویرایش/حذف
/// - جستجوی عمیق (نام، نام خانوادگی، موبایل)
/// - مدیریت بدهی (محاسبه خودکار از فاکتورها)
/// - صورتحساب کامل مشتری (لیست فاکتورها)
/// - انتقال خودکار از فاکتور
/// </summary>
public interface ICustomerService
{
    Task<IEnumerable<Customer>> GetAllAsync();
    Task<Customer?> GetByIdAsync(int id);
    Task<Customer?> GetByIdWithInvoicesAsync(int id);
    Task<IEnumerable<Customer>> SearchAsync(string keyword);
    Task<IEnumerable<Customer>> GetDebtorsAsync();
    Task<ServiceResult<Customer>> CreateAsync(int userId, Customer customer);
    Task<ServiceResult> UpdateAsync(int userId, Customer customer);
    Task<ServiceResult> DeleteAsync(int userId, int id);
    Task<decimal> GetTotalDebtAsync();
    /// <summary>به‌روزرسانی بدهی مشتری — فراخوانی داخلی پس از تغییر فاکتور یا چک</summary>
    Task UpdateDebtAsync(int customerId);
}

/// <summary>
/// پیاده‌سازی کامل سرویس مشتریان
/// </summary>
public class CustomerService : ICustomerService
{
    private readonly ICustomerRepository _repository;
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<CustomerService> _logger;

    public CustomerService(
        ICustomerRepository repository,
        Data.Context.KakhDbContext dbContext,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<CustomerService> logger)
    {
        _repository = repository;
        _dbContext = dbContext;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public Task<IEnumerable<Customer>> GetAllAsync() => _repository.GetAllAsync();
    public Task<Customer?> GetByIdAsync(int id) => _repository.GetByIdAsync(id);
    public Task<Customer?> GetByIdWithInvoicesAsync(int id) => _repository.GetByIdWithInvoicesAsync(id);
    public Task<IEnumerable<Customer>> SearchAsync(string keyword) => _repository.SearchAsync(keyword);
    public Task<IEnumerable<Customer>> GetDebtorsAsync() => _repository.GetDebtorsAsync();
    public Task<decimal> GetTotalDebtAsync() => _repository.GetTotalDebtAsync();

    /// <summary>
    /// افزودن مشتری جدید
    /// - نام و نام خانوادگی الزامی
    /// - کدملی اختیاری
    /// - شماره تماس (موبایل)
    /// </summary>
    public async Task<ServiceResult<Customer>> CreateAsync(int userId, Customer customer)
    {
        // اعتبارسنجی
        if (string.IsNullOrWhiteSpace(customer.FirstName))
            return ServiceResult<Customer>.Fail("نام مشتری الزامی است.", "INVALID_FIRST_NAME");

        if (string.IsNullOrWhiteSpace(customer.LastName))
            return ServiceResult<Customer>.Fail("نام خانوادگی مشتری الزامی است.", "INVALID_LAST_NAME");

        // اعتبارسنجی کدملی (در صورت ورود)
        if (!string.IsNullOrWhiteSpace(customer.NationalId))
        {
            if (customer.NationalId.Length != 10 || !customer.NationalId.All(char.IsDigit))
                return ServiceResult<Customer>.Fail("کد ملی باید ۱۰ رقم باشد.", "INVALID_NATIONAL_ID");
        }

        // اعتبارسنجی موبایل (در صورت ورود)
        if (!string.IsNullOrWhiteSpace(customer.Mobile))
        {
            var normalized = customer.Mobile.Replace(" ", "").Replace("-", "");
            if (!normalized.StartsWith("09") || normalized.Length != 11 || !normalized.All(char.IsDigit))
                return ServiceResult<Customer>.Fail("شماره موبایل باید با ۰۹ شروع و ۱۱ رقم باشد.", "INVALID_MOBILE");

            customer.Mobile = normalized;

            // یکتایی موبایل
            if (await _repository.MobileExistsAsync(customer.Mobile))
                return ServiceResult<Customer>.Fail($"مشتری با موبایل '{customer.Mobile}' قبلاً ثبت شده است.", "DUPLICATE_MOBILE");
        }

        var now = _calendar.FormatDateTime(DateTime.Now);
        customer.CreatedAt = now;
        customer.UpdatedAt = now;
        customer.DebtAmount = 0; // اولیه — با صدور فاکتور به‌روز می‌شود

        await _repository.AddAsync(customer);
        await _repository.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"افزودن مشتری جدید: {customer.FirstName} {customer.LastName} (ID: {customer.Id})");

        _logger.LogInformation("Customer created: ID={Id} Name={FirstName} {LastName}",
            customer.Id, customer.FirstName, customer.LastName);

        return ServiceResult<Customer>.Ok(customer);
    }

    /// <summary>
    /// ویرایش اطلاعات مشتری
    /// </summary>
    public async Task<ServiceResult> UpdateAsync(int userId, Customer customer)
    {
        var existing = await _repository.GetByIdAsync(customer.Id);
        if (existing == null)
            return ServiceResult.Fail("مشتری یافت نشد.", "NOT_FOUND");

        if (string.IsNullOrWhiteSpace(customer.FirstName))
            return ServiceResult.Fail("نام مشتری الزامی است.", "INVALID_FIRST_NAME");

        if (string.IsNullOrWhiteSpace(customer.LastName))
            return ServiceResult.Fail("نام خانوادگی مشتری الزامی است.", "INVALID_LAST_NAME");

        if (!string.IsNullOrWhiteSpace(customer.NationalId))
        {
            if (customer.NationalId.Length != 10 || !customer.NationalId.All(char.IsDigit))
                return ServiceResult.Fail("کد ملی باید ۱۰ رقم باشد.", "INVALID_NATIONAL_ID");
        }

        if (!string.IsNullOrWhiteSpace(customer.Mobile))
        {
            var normalized = customer.Mobile.Replace(" ", "").Replace("-", "");
            if (!normalized.StartsWith("09") || normalized.Length != 11 || !normalized.All(char.IsDigit))
                return ServiceResult.Fail("شماره موبایل باید با ۰۹ شروع و ۱۱ رقم باشد.", "INVALID_MOBILE");

            if (await _repository.MobileExistsAsync(normalized, customer.Id))
                return ServiceResult.Fail($"مشتری دیگری با موبایل '{normalized}' ثبت شده است.", "DUPLICATE_MOBILE");

            existing.Mobile = normalized;
        }
        else
        {
            existing.Mobile = null;
        }

        existing.FirstName = customer.FirstName;
        existing.LastName = customer.LastName;
        existing.NationalId = customer.NationalId;
        existing.Phone = customer.Phone;
        existing.Address = customer.Address;
        existing.Notes = customer.Notes;
        existing.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);

        _repository.Update(existing);
        await _repository.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"ویرایش مشتری: ID={existing.Id} نام='{existing.FirstName} {existing.LastName}'");

        return ServiceResult.Ok();
    }

    /// <summary>
    /// حذف مشتری
    /// - در صورت داشتن فاکتور، حذف نرم پیشنهاد می‌شود
    /// - در غیر این صورت، حذف کامل
    /// </summary>
    public async Task<ServiceResult> DeleteAsync(int userId, int id)
    {
        var customer = await _repository.GetByIdWithInvoicesAsync(id);
        if (customer == null)
            return ServiceResult.Fail("مشتری یافت نشد.", "NOT_FOUND");

        // بررسی فاکتورها
        var invoiceCount = customer.Invoices?.Count ?? 0;
        if (invoiceCount > 0)
        {
            return ServiceResult.Fail(
                $"این مشتری {invoiceCount} فاکتور ثبت شده دارد و قابل حذف نیست. می‌توانید او را غیرفعال کنید (در فاز بعدی پیاده‌سازی می‌شود).",
                "HAS_INVOICES");
        }

        _repository.Remove(customer);
        await _repository.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"حذف مشتری: ID={id} نام='{customer.FirstName} {customer.LastName}'");

        return ServiceResult.Ok();
    }

    /// <summary>
    /// به‌روزرسانی بدهی مشتری (فراخوانی داخلی پس از صدور فاکتور یا پاس چک)
    /// </summary>
    public async Task UpdateDebtAsync(int customerId)
    {
        // بدهی = مجموع مانده فاکتورهای فعال - مجموع چک‌های پاس‌شده
        // این متد در فاز ۴ با InvoiceService و CheckService هماهنگ می‌شود
        var customer = await _repository.GetByIdAsync(customerId);
        if (customer == null) return;

        var activeInvoices = await _dbContext.Invoices
            .Where(i => i.CustomerId == customerId &&
                        i.Status != InvoiceStatus.Void &&
                        i.Status != InvoiceStatus.Settled)
            .SumAsync(i => (long)i.RemainingAmount);

        var passedChecks = await _dbContext.Checks
            .Where(c => c.CustomerId == customerId && c.Status == CheckStatus.Passed)
            .SumAsync(c => (long)c.Amount);

        customer.DebtAmount = activeInvoices - passedChecks;
        customer.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);

        _repository.Update(customer);
        await _repository.SaveChangesAsync();

        _logger.LogInformation("Debt updated for customer {CustomerId}: {Debt}",
            customerId, customer.DebtAmount);
    }
}
