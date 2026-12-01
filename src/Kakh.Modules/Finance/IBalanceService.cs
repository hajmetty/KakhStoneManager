using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Finance;

/// <summary>
/// سرویس درآمدها
/// - فروش روزانه + دریافتی‌های چک پاس‌شده + سایر
/// - ثبت نامحدود با جزئیات (تاریخ، ساعت، شرح، مبلغ، جمع)
/// - جستجوی قابل فیلتر
/// </summary>
public interface IIncomeService
{
    Task<IEnumerable<Income>> GetAllAsync();
    Task<Income?> GetByIdAsync(int id);
    Task<IEnumerable<Income>> GetByDateRangeAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);
    Task<IEnumerable<Income>> SearchAsync(string keyword);
    Task<ServiceResult<Income>> CreateAsync(int userId, Income income);
    Task<ServiceResult> UpdateAsync(int userId, Income income);
    Task<ServiceResult> DeleteAsync(int userId, int id);
    Task<long> GetTotalByDateRangeAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);
    Task<long> GetTotalTodayAsync();
}

public class IncomeService : IIncomeService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<IncomeService> _logger;

    public IncomeService(
        Data.Context.KakhDbContext dbContext,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<IncomeService> logger)
    {
        _dbContext = dbContext;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public async Task<IEnumerable<Income>> GetAllAsync()
        => await _dbContext.Incomes
            .Include(i => i.ReferenceInvoice)
            .OrderByDescending(i => i.CreatedAt)
            .AsNoTracking()
            .ToListAsync();

    public async Task<Income?> GetByIdAsync(int id)
        => await _dbContext.Incomes
            .Include(i => i.ReferenceInvoice)
            .FirstOrDefaultAsync(i => i.Id == id);

    /// <summary>
    /// دریافت درآمدها در بازه تاریخ شمسی
    /// CreatedAt به‌صورت ISO 8601 شمسی ذخیره می‌شود (مثلاً "1405-09-07 10:15:00")
    /// </summary>
    public async Task<IEnumerable<Income>> GetByDateRangeAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
    {
        // مبدل تاریخ شمسی به ISO برای مقایسه رشته‌ای
        var fromIso = $"{fromYear:0000}-{fromMonth:00}-{fromDay:00}";
        var toIso = $"{toYear:0000}-{toMonth:00}-{toDay:00}";

        return await _dbContext.Incomes
            .Where(i => i.CreatedAt.Substring(0, 10).CompareTo(fromIso) >= 0 &&
                        i.CreatedAt.Substring(0, 10).CompareTo(toIso) <= 0)
            .OrderByDescending(i => i.CreatedAt)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<IEnumerable<Income>> SearchAsync(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return await GetAllAsync();

        var lower = keyword.ToLower();
        return await _dbContext.Incomes
            .Where(i => i.Title.ToLower().Contains(lower) ||
                        (i.Description != null && i.Description.ToLower().Contains(lower)))
            .OrderByDescending(i => i.CreatedAt)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<ServiceResult<Income>> CreateAsync(int userId, Income income)
    {
        if (string.IsNullOrWhiteSpace(income.Title))
            return ServiceResult<Income>.Fail("عنوان درآمد الزامی است.", "INVALID_TITLE");

        if (income.Amount <= 0)
            return ServiceResult<Income>.Fail("مبلغ باید مثبت باشد.", "INVALID_AMOUNT");

        income.CreatedBy = userId;
        income.CreatedAt = _calendar.FormatDateTime(DateTime.Now);

        await _dbContext.Incomes.AddAsync(income);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"ثبت درآمد: '{income.Title}' مبلغ {income.Amount} ریال");

        _logger.LogInformation("Income created: ID={Id} Title={Title} Amount={Amount}",
            income.Id, income.Title, income.Amount);

        return ServiceResult<Income>.Ok(income);
    }

    public async Task<ServiceResult> UpdateAsync(int userId, Income income)
    {
        var existing = await _dbContext.Incomes.FindAsync(income.Id);
        if (existing == null)
            return ServiceResult.Fail("درآمد یافت نشد.", "NOT_FOUND");

        if (string.IsNullOrWhiteSpace(income.Title))
            return ServiceResult.Fail("عنوان الزامی است.", "INVALID_TITLE");

        if (income.Amount <= 0)
            return ServiceResult.Fail("مبلغ باید مثبت باشد.", "INVALID_AMOUNT");

        existing.Title = income.Title;
        existing.Amount = income.Amount;
        existing.Category = income.Category;
        existing.Description = income.Description;

        _dbContext.Incomes.Update(existing);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"ویرایش درآمد #{existing.Id}: '{existing.Title}' مبلغ {existing.Amount} ریال");

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> DeleteAsync(int userId, int id)
    {
        var income = await _dbContext.Incomes.FindAsync(id);
        if (income == null)
            return ServiceResult.Fail("درآمد یافت نشد.", "NOT_FOUND");

        // اگر درآمد اتوماتیک از چک یا فاکتور ثبت شده، نباید حذف شود
        if (!string.IsNullOrEmpty(income.Category) &&
            (income.Category == "check_cleared" || income.Category == "sale"))
        {
            return ServiceResult.Fail(
                "این درآمد به‌صورت اتوماتیک از فاکتور یا چک ثبت شده و قابل حذف نیست. " +
                "می‌توانید فاکتور/چک مربوطه را اصلاح کنید.",
                "AUTO_GENERATED");
        }

        _dbContext.Incomes.Remove(income);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"حذف درآمد #{id}: '{income.Title}'");

        return ServiceResult.Ok();
    }

    public async Task<long> GetTotalByDateRangeAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
    {
        var fromIso = $"{fromYear:0000}-{fromMonth:00}-{fromDay:00}";
        var toIso = $"{toYear:0000}-{toMonth:00}-{toDay:00}";

        return await _dbContext.Incomes
            .Where(i => i.CreatedAt.Substring(0, 10).CompareTo(fromIso) >= 0 &&
                        i.CreatedAt.Substring(0, 10).CompareTo(toIso) <= 0)
            .SumAsync(i => (long)i.Amount);
    }

    public async Task<long> GetTotalTodayAsync()
    {
        var today = _calendar.NowInTehranAsPersianDate().ToIso();
        return await _dbContext.Incomes
            .Where(i => i.CreatedAt.Substring(0, 10) == today)
            .SumAsync(i => (long)i.Amount);
    }
}

/// <summary>
/// سرویس هزینه‌ها
/// - قبوض، اجاره، تعمیرات، حقوق، تامین اقلام، فاکتور برگشتی
/// - ثبت نامحدود با جزئیات کامل
/// </summary>
public interface IExpenseService
{
    Task<IEnumerable<Expense>> GetAllAsync();
    Task<Expense?> GetByIdAsync(int id);
    Task<IEnumerable<Expense>> GetByDateRangeAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);
    Task<IEnumerable<Expense>> SearchAsync(string keyword);
    Task<ServiceResult<Expense>> CreateAsync(int userId, Expense expense);
    Task<ServiceResult> UpdateAsync(int userId, Expense expense);
    Task<ServiceResult> DeleteAsync(int userId, int id);
    Task<long> GetTotalByDateRangeAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);
    Task<long> GetTotalTodayAsync();
}

public class ExpenseService : IExpenseService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<ExpenseService> _logger;

    public ExpenseService(
        Data.Context.KakhDbContext dbContext,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<ExpenseService> logger)
    {
        _dbContext = dbContext;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public async Task<IEnumerable<Expense>> GetAllAsync()
        => await _dbContext.Expenses
            .Include(e => e.ReferenceInvoice)
            .OrderByDescending(e => e.CreatedAt)
            .AsNoTracking()
            .ToListAsync();

    public async Task<Expense?> GetByIdAsync(int id)
        => await _dbContext.Expenses
            .Include(e => e.ReferenceInvoice)
            .FirstOrDefaultAsync(e => e.Id == id);

    public async Task<IEnumerable<Expense>> GetByDateRangeAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
    {
        var fromIso = $"{fromYear:0000}-{fromMonth:00}-{fromDay:00}";
        var toIso = $"{toYear:0000}-{toMonth:00}-{toDay:00}";

        return await _dbContext.Expenses
            .Where(e => e.CreatedAt.Substring(0, 10).CompareTo(fromIso) >= 0 &&
                        e.CreatedAt.Substring(0, 10).CompareTo(toIso) <= 0)
            .OrderByDescending(e => e.CreatedAt)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<IEnumerable<Expense>> SearchAsync(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return await GetAllAsync();

        var lower = keyword.ToLower();
        return await _dbContext.Expenses
            .Where(e => e.Title.ToLower().Contains(lower) ||
                        (e.Description != null && e.Description.ToLower().Contains(lower)))
            .OrderByDescending(e => e.CreatedAt)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<ServiceResult<Expense>> CreateAsync(int userId, Expense expense)
    {
        if (string.IsNullOrWhiteSpace(expense.Title))
            return ServiceResult<Expense>.Fail("عنوان هزینه الزامی است.", "INVALID_TITLE");

        if (expense.Amount <= 0)
            return ServiceResult<Expense>.Fail("مبلغ باید مثبت باشد.", "INVALID_AMOUNT");

        expense.CreatedBy = userId;
        expense.CreatedAt = _calendar.FormatDateTime(DateTime.Now);

        await _dbContext.Expenses.AddAsync(expense);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"ثبت هزینه: '{expense.Title}' مبلغ {expense.Amount} ریال. دسته: {expense.Category}");

        _logger.LogInformation("Expense created: ID={Id} Title={Title} Amount={Amount} Category={Category}",
            expense.Id, expense.Title, expense.Amount, expense.Category);

        return ServiceResult<Expense>.Ok(expense);
    }

    public async Task<ServiceResult> UpdateAsync(int userId, Expense expense)
    {
        var existing = await _dbContext.Expenses.FindAsync(expense.Id);
        if (existing == null)
            return ServiceResult.Fail("هزینه یافت نشد.", "NOT_FOUND");

        if (string.IsNullOrWhiteSpace(expense.Title))
            return ServiceResult.Fail("عنوان الزامی است.", "INVALID_TITLE");

        if (expense.Amount <= 0)
            return ServiceResult.Fail("مبلغ باید مثبت باشد.", "INVALID_AMOUNT");

        existing.Title = expense.Title;
        existing.Amount = expense.Amount;
        existing.Category = expense.Category;
        existing.Description = expense.Description;

        _dbContext.Expenses.Update(existing);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"ویرایش هزینه #{existing.Id}: '{existing.Title}'");

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> DeleteAsync(int userId, int id)
    {
        var expense = await _dbContext.Expenses.FindAsync(id);
        if (expense == null)
            return ServiceResult.Fail("هزینه یافت نشد.", "NOT_FOUND");

        // اگر هزینه اتوماتیک از برگشت فاکتور یا چک برگشتی ثبت شده، نباید حذف شود
        if (!string.IsNullOrEmpty(expense.Category) && expense.Category == "refund" &&
            expense.ReferenceInvoiceId.HasValue)
        {
            return ServiceResult.Fail(
                "این هزینه به‌صورت اتوماتیک از برگشت فاکتور ثبت شده و قابل حذف نیست. " +
                "می‌توانید برگشت مربوطه را حذف کنید.",
                "AUTO_GENERATED");
        }

        _dbContext.Expenses.Remove(expense);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangeSettings,
            $"حذف هزینه #{id}: '{expense.Title}'");

        return ServiceResult.Ok();
    }

    public async Task<long> GetTotalByDateRangeAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
    {
        var fromIso = $"{fromYear:0000}-{fromMonth:00}-{fromDay:00}";
        var toIso = $"{toYear:0000}-{toMonth:00}-{toDay:00}";

        return await _dbContext.Expenses
            .Where(e => e.CreatedAt.Substring(0, 10).CompareTo(fromIso) >= 0 &&
                        e.CreatedAt.Substring(0, 10).CompareTo(toIso) <= 0)
            .SumAsync(e => (long)e.Amount);
    }

    public async Task<long> GetTotalTodayAsync()
    {
        var today = _calendar.NowInTehranAsPersianDate().ToIso();
        return await _dbContext.Expenses
            .Where(e => e.CreatedAt.Substring(0, 10) == today)
            .SumAsync(e => (long)e.Amount);
    }
}

/// <summary>
/// مدل تراز مالی
/// </summary>
public class BalanceReport
{
    public long TotalIncome { get; set; }
    public long TotalExpense { get; set; }
    public long Balance => TotalIncome - TotalExpense;
    public BalanceStatus Status => Balance > 0 ? BalanceStatus.Positive
                                   : Balance < 0 ? BalanceStatus.Negative
                                   : BalanceStatus.Zero;
    public string StatusDisplay => Status switch
    {
        BalanceStatus.Positive => "مثبت",
        BalanceStatus.Negative => "منفی",
        BalanceStatus.Zero => "صفر",
        _ => "—"
    };
    public string StatusColor => Status switch
    {
        BalanceStatus.Positive => "#4CAF50",  // سبز
        BalanceStatus.Negative => "#D32F2F",  // قرمز
        BalanceStatus.Zero => "#FFC107",     // زرد
        _ => "#999999"
    };
}

public enum BalanceStatus
{
    Positive,
    Negative,
    Zero
}

/// <summary>
/// سرویس تراز مالی
/// تراز = مجموع درآمدها - مجموع هزینه‌ها
/// - مثبت → سبز
/// - منفی → قرمز
/// - صفر → زرد
/// </summary>
public interface IBalanceService
{
    Task<BalanceReport> GetBalanceAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);
    Task<BalanceReport> GetTodayBalanceAsync();
    Task<BalanceReport> GetWeeklyBalanceAsync();
    Task<BalanceReport> GetMonthlyBalanceAsync();
    Task<BalanceReport> GetYearlyBalanceAsync();

    /// <summary>ریز درآمدها در بازه</summary>
    Task<IEnumerable<Income>> GetIncomeDetailsAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);

    /// <summary>ریز هزینه‌ها در بازه</summary>
    Task<IEnumerable<Expense>> GetExpenseDetailsAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);

    /// <summary>گزارش مالیات ارزش افزوده دوره‌ای</summary>
    Task<VatReport> GetVatReportAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);

    /// <summary>تولید PDF با واترمارک لوگو</summary>
    Task<byte[]> GenerateBalanceReportPdfAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);

    /// <summary>تولید Excel با واترمارک لوگو</summary>
    Task<byte[]> GenerateBalanceReportExcelAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);
}

/// <summary>
/// گزارش مالیات ارزش افزوده دوره‌ای
/// </summary>
public class VatReport
{
    public int FromYear { get; set; }
    public int FromMonth { get; set; }
    public int FromDay { get; set; }
    public int ToYear { get; set; }
    public int ToMonth { get; set; }
    public int ToDay { get; set; }

    /// <summary>جمع فروش (بدون VAT)</summary>
    public long TotalSales { get; set; }

    /// <summary>VAT جمع‌آوری‌شده از مشتریان</summary>
    public long VatCollected { get; set; }

    /// <summary>VAT پرداختی روی خریدها (در صورت ثبت)</summary>
    public long VatPaid { get; set; }

    /// <summary>VAT قابل پرداخت به اداره مالیات</summary>
    public long VatPayable => VatCollected - VatPaid;

    public int InvoiceCount { get; set; }
}

public class BalanceService : IBalanceService
{
    private readonly IIncomeService _incomeService;
    private readonly IExpenseService _expenseService;
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly ILogger<BalanceService> _logger;

    public BalanceService(
        IIncomeService incomeService,
        IExpenseService expenseService,
        Data.Context.KakhDbContext dbContext,
        IPersianCalendarService calendar,
        ILogger<BalanceService> logger)
    {
        _incomeService = incomeService;
        _expenseService = expenseService;
        _dbContext = dbContext;
        _calendar = calendar;
        _logger = logger;
    }

    public async Task<BalanceReport> GetBalanceAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
    {
        var income = await _incomeService.GetTotalByDateRangeAsync(fromYear, fromMonth, fromDay, toYear, toMonth, toDay);
        var expense = await _expenseService.GetTotalByDateRangeAsync(fromYear, fromMonth, fromDay, toYear, toMonth, toDay);

        return new BalanceReport
        {
            TotalIncome = income,
            TotalExpense = expense
        };
    }

    public async Task<BalanceReport> GetTodayBalanceAsync()
    {
        var today = _calendar.NowInTehranAsPersianDate();
        return await GetBalanceAsync(today.Year, today.Month, today.Day, today.Year, today.Month, today.Day);
    }

    public async Task<BalanceReport> GetWeeklyBalanceAsync()
    {
        var today = _calendar.NowInTehranAsPersianDate();
        var start = today.AddDays(-6); // ۷ روز اخیر
        return await GetBalanceAsync(start.Year, start.Month, start.Day, today.Year, today.Month, today.Day);
    }

    public async Task<BalanceReport> GetMonthlyBalanceAsync()
    {
        var today = _calendar.NowInTehranAsPersianDate();
        var start = new Core.Localization.PersianDate(today.Year, today.Month, 1);
        return await GetBalanceAsync(start.Year, start.Month, start.Day, today.Year, today.Month, today.Day);
    }

    public async Task<BalanceReport> GetYearlyBalanceAsync()
    {
        var today = _calendar.NowInTehranAsPersianDate();
        var start = new Core.Localization.PersianDate(today.Year, 1, 1);
        return await GetBalanceAsync(start.Year, start.Month, start.Day, today.Year, today.Month, today.Day);
    }

    public Task<IEnumerable<Income>> GetIncomeDetailsAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
        => _incomeService.GetByDateRangeAsync(fromYear, fromMonth, fromDay, toYear, toMonth, toDay);

    public Task<IEnumerable<Expense>> GetExpenseDetailsAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
        => _expenseService.GetByDateRangeAsync(fromYear, fromMonth, fromDay, toYear, toMonth, toDay);

    /// <summary>
    /// تولید گزارش VAT دوره‌ای
    /// VAT جمع‌آوری‌شده = جمع VAT همه فاکتورهای فعال (غیر ابطالی) در بازه
    /// </summary>
    public async Task<VatReport> GetVatReportAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
    {
        var fromIso = $"{fromYear:0000}-{fromMonth:00}-{fromDay:00}";
        var toIso = $"{toYear:0000}-{toMonth:00}-{toDay:00}";

        // ساخت کلید تاریخ شمسی فاکتور برای مقایسه
        var fromInvoiceDate = $"{fromYear:0000}-{fromMonth:00}-{fromDay:00}";
        var toInvoiceDate = $"{toYear:0000}-{toMonth:00}-{toDay:00}";

        var invoicesInPeriod = await _dbContext.Invoices
            .Where(i => !i.IsVoided &&
                        ($"{i.PersianYear:0000}-{i.PersianMonth:00}-{i.PersianDay:00}").CompareTo(fromInvoiceDate) >= 0 &&
                        ($"{i.PersianYear:0000}-{i.PersianMonth:00}-{i.PersianDay:00}").CompareTo(toInvoiceDate) <= 0)
            .ToListAsync();

        var totalSales = invoicesInPeriod.Sum(i => i.SubTotal);
        var vatCollected = invoicesInPeriod.Sum(i => i.VatAmount);

        // VAT پرداختی روی خریدها — در پیاده‌سازی نهایی از تراکنش‌های خرید استخراج می‌شود
        // فعلاً صفر
        var vatPaid = 0L;

        return new VatReport
        {
            FromYear = fromYear, FromMonth = fromMonth, FromDay = fromDay,
            ToYear = toYear, ToMonth = toMonth, ToDay = toDay,
            TotalSales = totalSales,
            VatCollected = vatCollected,
            VatPaid = vatPaid,
            InvoiceCount = invoicesInPeriod.Count
        };
    }

    /// <summary>
    /// تولید PDF گزارش تراز مالی با واترمارک لوگو
    /// در پیاده‌سازی نهایی با QuestPDF تولید می‌شود
    /// </summary>
    public async Task<byte[]> GenerateBalanceReportPdfAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
    {
        _logger.LogInformation("Balance PDF requested for period {From}-{To}", fromYear, toYear);

        var balance = await GetBalanceAsync(fromYear, fromMonth, fromDay, toYear, toMonth, toDay);
        var incomes = await _incomeService.GetByDateRangeAsync(fromYear, fromMonth, fromDay, toYear, toMonth, toDay);
        var expenses = await _expenseService.GetByDateRangeAsync(fromYear, fromMonth, fromDay, toYear, toMonth, toDay);

        // NOTE: در پیاده‌سازی نهایی، QuestPDF با واترمارک لوگو و رنگ‌بندی سبز/قرمز/زرد تولید می‌شود
        return Array.Empty<byte>();
    }

    /// <summary>
    /// تولید Excel گزارش تراز مالی با واترمارک لوگو
    /// در پیاده‌سازی نهایی با ClosedXML تولید می‌شود
    /// </summary>
    public async Task<byte[]> GenerateBalanceReportExcelAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
    {
        _logger.LogInformation("Balance Excel requested for period {From}-{To}", fromYear, toYear);

        var balance = await GetBalanceAsync(fromYear, fromMonth, fromDay, toYear, toMonth, toDay);

        // NOTE: در پیاده‌سازی نهایی، ClosedXML با واترمارک لوگو تولید می‌شود
        return Array.Empty<byte>();
    }
}
