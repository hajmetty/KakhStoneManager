using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Kakh.Modules.Customers;

namespace Kakh.Modules.Invoices;

/// <summary>
/// سرویس مدیریت چک‌های بانکی
///
/// سه وضعیت:
/// - Pending (پاس نشده) — پیش‌فرض تا تاریخ وصول
/// - Passed (پاس شده) — مبلغ از بدهی مشتری کسر و به درآمد فروشگاه اضافه می‌شود
/// - Bounced (برگشتی) — همچنان بدهی منظور می‌شود
/// </summary>
public interface ICheckService
{
    Task<BankCheck?> GetByIdAsync(int id);
    Task<IEnumerable<BankCheck>> GetAllAsync();
    Task<IEnumerable<BankCheck>> GetByCustomerAsync(int customerId);
    Task<IEnumerable<BankCheck>> GetByStatusAsync(CheckStatus status);
    Task<IEnumerable<BankCheck>> GetByInvoiceAsync(int invoiceId);
    Task<IEnumerable<BankCheck>> GetUpcomingDueAsync(int daysAhead);
    Task<IEnumerable<BankCheck>> GetDueTodayAsync();

    /// <summary>ثبت چک جدید برای یک فاکتور/مشتری</summary>
    Task<ServiceResult<BankCheck>> CreateAsync(int userId, BankCheck check);

    /// <summary>تغییر وضعیت چک به پاس شده — کسر از بدهی + اضافه به درآمد</summary>
    Task<ServiceResult> MarkAsPassedAsync(int userId, int checkId);

    /// <summary>تغییر وضعیت چک به برگشتی — بدهی همچنان باقی می‌ماند</summary>
    Task<ServiceResult> MarkAsBouncedAsync(int userId, int checkId);

    /// <summary>بازگرداندن به وضعیت پاس نشده</summary>
    Task<ServiceResult> RevertToPendingAsync(int userId, int checkId);
}

public class CheckService : ICheckService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly ICustomerService _customerService;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<CheckService> _logger;

    public CheckService(
        Data.Context.KakhDbContext dbContext,
        ICustomerService customerService,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<CheckService> logger)
    {
        _dbContext = dbContext;
        _customerService = customerService;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public async Task<BankCheck?> GetByIdAsync(int id)
        => await _dbContext.Checks
            .Include(c => c.Customer)
            .Include(c => c.Invoice)
            .FirstOrDefaultAsync(c => c.Id == id);

    public async Task<IEnumerable<BankCheck>> GetAllAsync()
        => await _dbContext.Checks
            .Include(c => c.Customer)
            .OrderByDescending(c => c.CreatedAt)
            .AsNoTracking()
            .ToListAsync();

    public async Task<IEnumerable<BankCheck>> GetByCustomerAsync(int customerId)
        => await _dbContext.Checks
            .Where(c => c.CustomerId == customerId)
            .OrderBy(c => c.DueDate)
            .AsNoTracking()
            .ToListAsync();

    public async Task<IEnumerable<BankCheck>> GetByStatusAsync(CheckStatus status)
        => await _dbContext.Checks
            .Where(c => c.Status == status)
            .Include(c => c.Customer)
            .OrderBy(c => c.DueDate)
            .AsNoTracking()
            .ToListAsync();

    public async Task<IEnumerable<BankCheck>> GetByInvoiceAsync(int invoiceId)
        => await _dbContext.Checks
            .Where(c => c.InvoiceId == invoiceId)
            .OrderBy(c => c.DueDate)
            .AsNoTracking()
            .ToListAsync();

    public async Task<IEnumerable<BankCheck>> GetUpcomingDueAsync(int daysAhead)
    {
        // NOTE: چون DueDate به‌صورت تاریخ شمسی (ISO) ذخیره می‌شود
        // در پیاده‌سازی نهایی باید با مبدل شمسی مقایسه شود
        var allPending = await _dbContext.Checks
            .Include(c => c.Customer)
            .Where(c => c.Status == CheckStatus.Pending)
            .OrderBy(c => c.DueDate)
            .AsNoTracking()
            .ToListAsync();

        // فیلتر بر اساس روزهای آینده — فعلاً همه را برمی‌گردانیم
        return allPending;
    }

    public async Task<IEnumerable<BankCheck>> GetDueTodayAsync()
    {
        var today = _calendar.NowInTehranAsPersianDate().ToIso();
        return await _dbContext.Checks
            .Include(c => c.Customer)
            .Where(c => c.Status == CheckStatus.Pending && c.DueDate == today)
            .AsNoTracking()
            .ToListAsync();
    }

    /// <summary>
    /// ثبت چک جدید
    /// </summary>
    public async Task<ServiceResult<BankCheck>> CreateAsync(int userId, BankCheck check)
    {
        // اعتبارسنجی
        if (check.CustomerId <= 0)
            return ServiceResult<BankCheck>.Fail("مشتری را انتخاب کنید.", "INVALID_CUSTOMER");

        if (string.IsNullOrWhiteSpace(check.CheckNumber))
            return ServiceResult<BankCheck>.Fail("شماره چک الزامی است.", "INVALID_NUMBER");

        if (string.IsNullOrWhiteSpace(check.BankName))
            return ServiceResult<BankCheck>.Fail("نام بانک صادرکننده الزامی است.", "INVALID_BANK");

        if (check.Amount <= 0)
            return ServiceResult<BankCheck>.Fail("مبلغ چک باید مثبت باشد.", "INVALID_AMOUNT");

        if (string.IsNullOrWhiteSpace(check.IssueDate))
            return ServiceResult<BankCheck>.Fail("تاریخ صدور چک الزامی است.", "INVALID_ISSUE_DATE");

        if (string.IsNullOrWhiteSpace(check.DueDate))
            return ServiceResult<BankCheck>.Fail("تاریخ وصول چک الزامی است.", "INVALID_DUE_DATE");

        // تنظیم فیلدها
        check.Status = CheckStatus.Pending; // پیش‌فرض
        check.CreatedAt = _calendar.FormatDateTime(DateTime.Now);

        await _dbContext.Checks.AddAsync(check);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.CreateInvoice,
            $"ثبت چک جدید شماره {check.CheckNumber} بانک '{check.BankName}' مبلغ {check.Amount} ریال " +
            $"برای مشتری #{check.CustomerId}. تاریخ وصول: {check.DueDate}");

        _logger.LogInformation("Check created: ID={Id} Number={Number} Amount={Amount}",
            check.Id, check.CheckNumber, check.Amount);

        return ServiceResult<BankCheck>.Ok(check);
    }

    /// <summary>
    /// پاس شدن چک
    /// - مبلغ چک به درآمد فروشگاه اضافه می‌شود
    /// - مبلغ چک از بدهی مشتری کسر می‌شود
    /// </summary>
    public async Task<ServiceResult> MarkAsPassedAsync(int userId, int checkId)
    {
        var check = await _dbContext.Checks
            .Include(c => c.Customer)
            .FirstOrDefaultAsync(c => c.Id == checkId);

        if (check == null)
            return ServiceResult.Fail("چک یافت نشد.", "NOT_FOUND");

        if (check.Status == CheckStatus.Passed)
            return ServiceResult.Fail("چک قبلاً پاس شده است.", "ALREADY_PASSED");

        var previousStatus = check.Status;

        check.Status = CheckStatus.Passed;
        check.StatusChangedAt = _calendar.FormatDateTime(DateTime.Now);
        check.StatusChangedBy = userId;

        _dbContext.Checks.Update(check);

        // ثبت درآمد
        _dbContext.Incomes.Add(new Income
        {
            Title = $"چک پاس‌شده شماره {check.CheckNumber}",
            Amount = check.Amount,
            Category = "check_cleared",
            ReferenceInvoiceId = check.InvoiceId,
            Description = $"بانک {check.BankName}، مشتری: {check.Customer?.FirstName} {check.Customer?.LastName}",
            CreatedBy = userId,
            CreatedAt = _calendar.FormatDateTime(DateTime.Now)
        });

        await _dbContext.SaveChangesAsync();

        // به‌روزرسانی بدهی مشتری
        await _customerService.UpdateDebtAsync(check.CustomerId);

        _auditLogger.Log(userId, AuditAction.EditInvoice,
            $"چک شماره {check.CheckNumber} (مبلغ {check.Amount} ریال) پاس شد. مشتری: {check.Customer?.FirstName} {check.Customer?.LastName}");

        _logger.LogInformation("Check passed: ID={Id} Number={Number}", checkId, check.CheckNumber);

        return ServiceResult.Ok();
    }

    /// <summary>
    /// برگشت چک
    /// - بدهی مشتری همچنان باقی می‌ماند
    /// - اگر چک قبلاً پاس شده بود، درآمد معکوس می‌شود
    /// </summary>
    public async Task<ServiceResult> MarkAsBouncedAsync(int userId, int checkId)
    {
        var check = await _dbContext.Checks
            .Include(c => c.Customer)
            .FirstOrDefaultAsync(c => c.Id == checkId);

        if (check == null)
            return ServiceResult.Fail("چک یافت نشد.", "NOT_FOUND");

        if (check.Status == CheckStatus.Bounced)
            return ServiceResult.Fail("چک قبلاً برگشتی شده است.", "ALREADY_BOUNCED");

        var wasPassed = check.Status == CheckStatus.Passed;

        check.Status = CheckStatus.Bounced;
        check.StatusChangedAt = _calendar.FormatDateTime(DateTime.Now);
        check.StatusChangedBy = userId;

        _dbContext.Checks.Update(check);

        // اگر قبلاً پاس شده بود، درآمد معکوس می‌شود (ثبت هزینه)
        if (wasPassed)
        {
            _dbContext.Expenses.Add(new Expense
            {
                Title = $"برگشت چک پاس‌شده شماره {check.CheckNumber}",
                Amount = check.Amount,
                Category = "refund",
                ReferenceInvoiceId = check.InvoiceId,
                Description = $"چک برگشتی — بانک {check.BankName}، مشتری: {check.Customer?.FirstName} {check.Customer?.LastName}",
                CreatedBy = userId,
                CreatedAt = _calendar.FormatDateTime(DateTime.Now)
            });
        }

        await _dbContext.SaveChangesAsync();

        // به‌روزرسانی بدهی مشتری
        await _customerService.UpdateDebtAsync(check.CustomerId);

        _auditLogger.Log(userId, AuditAction.EditInvoice,
            $"چک شماره {check.CheckNumber} (مبلغ {check.Amount} ریال) برگشت خورد. مشتری: {check.Customer?.FirstName} {check.Customer?.LastName}");

        _logger.LogInformation("Check bounced: ID={Id} Number={Number}", checkId, check.CheckNumber);

        return ServiceResult.Ok();
    }

    /// <summary>
    /// بازگرداندن چک به وضعیت پاس نشده
    /// </summary>
    public async Task<ServiceResult> RevertToPendingAsync(int userId, int checkId)
    {
        var check = await _dbContext.Checks.FindAsync(checkId);
        if (check == null)
            return ServiceResult.Fail("چک یافت نشد.", "NOT_FOUND");

        if (check.Status == CheckStatus.Pending)
            return ServiceResult.Fail("چک قبلاً در وضعیت پاس‌نشده است.", "ALREADY_PENDING");

        var previousStatus = check.Status;

        check.Status = CheckStatus.Pending;
        check.StatusChangedAt = _calendar.FormatDateTime(DateTime.Now);
        check.StatusChangedBy = userId;

        _dbContext.Checks.Update(check);

        // اگر قبلاً پاس شده بود، درآمد معکوس می‌شود
        if (previousStatus == CheckStatus.Passed)
        {
            _dbContext.Expenses.Add(new Expense
            {
                Title = $"سلب درآمد چک شماره {check.CheckNumber} (بازگشت به پاس‌نشده)",
                Amount = check.Amount,
                Category = "refund",
                ReferenceInvoiceId = check.InvoiceId,
                Description = "بازگرداندن چک به وضعیت پاس‌نشده",
                CreatedBy = userId,
                CreatedAt = _calendar.FormatDateTime(DateTime.Now)
            });
        }

        await _dbContext.SaveChangesAsync();

        await _customerService.UpdateDebtAsync(check.CustomerId);

        _auditLogger.Log(userId, AuditAction.EditInvoice,
            $"چک شماره {check.CheckNumber} به وضعیت پاس‌نشده بازگردانده شد.");

        return ServiceResult.Ok();
    }
}
