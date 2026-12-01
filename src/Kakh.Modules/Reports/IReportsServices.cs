using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Reports;

/// <summary>
/// گزارش بدهکاران
/// - نام مشتری
/// - شماره موبایل
/// - تعداد فاکتورها برای هر مشتری
/// - مبلغ کل بدهی هر مشتری
/// - جمع کل بدهکاران
/// </summary>
public interface IDebtorsReportService
{
    Task<IEnumerable<DebtorReportItem>> GetDebtorsAsync();
    Task<int> GetDebtorsCountAsync();
    Task<long> GetTotalDebtAsync();
    Task<byte[]> GeneratePdfAsync();
    Task<byte[]> GenerateExcelAsync();
}

public class DebtorReportItem
{
    public int CustomerId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName => $"{FirstName} {LastName}";
    public string? Mobile { get; set; }
    public int InvoiceCount { get; set; }
    public long DebtAmount { get; set; }
    public string DebtDisplay { get; set; } = string.Empty;
}

public class DebtorsReportService : IDebtorsReportService
{
    private readonly ICustomerRepository _customerRepository;
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly ILogger<DebtorsReportService> _logger;

    public DebtorsReportService(
        ICustomerRepository customerRepository,
        Data.Context.KakhDbContext dbContext,
        IPersianCalendarService calendar,
        ILogger<DebtorsReportService> logger)
    {
        _customerRepository = customerRepository;
        _dbContext = dbContext;
        _calendar = calendar;
        _logger = logger;
    }

    public async Task<IEnumerable<DebtorReportItem>> GetDebtorsAsync()
    {
        // کوئری تجمعی: مشتریان بدهکار + تعداد فاکتورهای فعال + مبلغ بدهی
        var query = from customer in _dbContext.Customers
                    where customer.DebtAmount > 0
                    select new
                    {
                        Customer = customer,
                        InvoiceCount = (from inv in _dbContext.Invoices
                                        where inv.CustomerId == customer.Id &&
                                              inv.Status != InvoiceStatus.Void
                                        select inv).Count()
                    };

        var results = await query.OrderByDescending(x => x.Customer.DebtAmount).ToListAsync();

        return results.Select(x => new DebtorReportItem
        {
            CustomerId = x.Customer.Id,
            FirstName = x.Customer.FirstName,
            LastName = x.Customer.LastName,
            Mobile = x.Customer.Mobile,
            InvoiceCount = x.InvoiceCount,
            DebtAmount = x.Customer.DebtAmount,
            DebtDisplay = FormatAmount(x.Customer.DebtAmount)
        }).ToList();
    }

    public async Task<int> GetDebtorsCountAsync()
        => await _dbContext.Customers.CountAsync(c => c.DebtAmount > 0);

    public async Task<long> GetTotalDebtAsync()
        => await _dbContext.Customers.Where(c => c.DebtAmount > 0).SumAsync(c => (long)c.DebtAmount);

    public Task<byte[]> GeneratePdfAsync()
    {
        // NOTE: در پیاده‌سازی نهایی با QuestPDF تولید می‌شود
        _logger.LogInformation("Debtors PDF requested (placeholder)");
        return Task.FromResult(Array.Empty<byte>());
    }

    public Task<byte[]> GenerateExcelAsync()
    {
        // NOTE: در پیاده‌سازی نهایی با ClosedXML تولید می‌شود
        _logger.LogInformation("Debtors Excel requested (placeholder)");
        return Task.FromResult(Array.Empty<byte>());
    }

    private static string FormatAmount(long amount)
        => $"{Core.Localization.PersianDate.ToPersianDigits(amount.ToString("N0"))} ریال";
}

/// <summary>
/// گزارش فعالیت‌های کاربران
/// - تاریخ و ساعت
/// - نام کاربر (ادمین یا یوزر)
/// - عملیات انجام‌شده (شرح)
/// </summary>
public interface IActivityReportService
{
    Task<IEnumerable<ActivityLogDisplayItem>> GetActivitiesAsync(DateTime? from = null, DateTime? to = null, int? userId = null);
    Task<IEnumerable<ActivityLogDisplayItem>> GetByUserAsync(int userId);
    Task<IEnumerable<ActivityLogDisplayItem>> GetRecentAsync(int count = 50);
    Task<byte[]> GeneratePdfAsync(DateTime? from, DateTime? to);
    Task<byte[]> GenerateExcelAsync(DateTime? from, DateTime? to);
}

public class ActivityLogDisplayItem
{
    public int Id { get; set; }
    public DateTime Timestamp { get; set; }
    public string TimestampDisplay { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string UserRole { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public int? EntityId { get; set; }
    public string? Description { get; set; }
}

public class ActivityReportService : IActivityReportService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly ILogger<ActivityReportService> _logger;

    public ActivityReportService(
        Data.Context.KakhDbContext dbContext,
        IPersianCalendarService calendar,
        ILogger<ActivityReportService> logger)
    {
        _dbContext = dbContext;
        _calendar = calendar;
        _logger = logger;
    }

    public async Task<IEnumerable<ActivityLogDisplayItem>> GetActivitiesAsync(DateTime? from = null, DateTime? to = null, int? userId = null)
    {
        var query = from log in _dbContext.ActivityLogs
                    join user in _dbContext.Users on log.UserId equals user.Id into userGroup
                    from u in userGroup.DefaultIfEmpty()
                    select new { Log = log, User = u };

        if (userId.HasValue)
            query = query.Where(x => x.Log.UserId == userId.Value);

        var results = await query
            .OrderByDescending(x => x.Log.CreatedAt)
            .Take(1000) // محدودیت برای جلوگیری از حمله
            .AsNoTracking()
            .ToListAsync();

        return results.Select(x => MapToDisplay(x.Log, x.User)).ToList();
    }

    public async Task<IEnumerable<ActivityLogDisplayItem>> GetByUserAsync(int userId)
        => await GetActivitiesAsync(null, null, userId);

    public async Task<IEnumerable<ActivityLogDisplayItem>> GetRecentAsync(int count = 50)
    {
        var query = from log in _dbContext.ActivityLogs
                    join user in _dbContext.Users on log.UserId equals user.Id into userGroup
                    from u in userGroup.DefaultIfEmpty()
                    select new { Log = log, User = u };

        var results = await query
            .OrderByDescending(x => x.Log.CreatedAt)
            .Take(count)
            .AsNoTracking()
            .ToListAsync();

        return results.Select(x => MapToDisplay(x.Log, x.User)).ToList();
    }

    public Task<byte[]> GeneratePdfAsync(DateTime? from, DateTime? to)
    {
        _logger.LogInformation("Activity PDF requested (placeholder)");
        return Task.FromResult(Array.Empty<byte>());
    }

    public Task<byte[]> GenerateExcelAsync(DateTime? from, DateTime? to)
    {
        _logger.LogInformation("Activity Excel requested (placeholder)");
        return Task.FromResult(Array.Empty<byte>());
    }

    private ActivityLogDisplayItem MapToDisplay(ActivityLog log, Data.Entities.User? user)
    {
        return new ActivityLogDisplayItem
        {
            Id = log.Id,
            Timestamp = DateTime.TryParse(log.CreatedAt, out var dt) ? dt : DateTime.Now,
            TimestampDisplay = log.CreatedAt,
            UserId = log.UserId,
            Username = user?.Username ?? $"User#{log.UserId}",
            UserRole = user?.Role == Data.Entities.UserRole.Admin ? "ادمین" : "کاربر",
            Action = log.Action,
            EntityType = log.EntityType,
            EntityId = log.EntityId,
            Description = log.Description
        };
    }
}
