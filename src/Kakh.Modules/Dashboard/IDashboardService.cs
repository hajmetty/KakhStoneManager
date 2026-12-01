using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Dashboard;

/// <summary>
/// مدل داده‌های نمودار دایره‌ای
/// </summary>
public class PieChartSegment
{
    public string Label { get; set; } = string.Empty;
    public double Value { get; set; }
    public string Color { get; set; } = "#D4AF37";
}

/// <summary>
/// مدل هشدار داشبورد
/// </summary>
public class DashboardAlert
{
    public string AlertType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Color { get; set; } = "#D4AF37";
    public string Icon { get; set; } = "⚠";
    public List<AlertItem> Items { get; set; } = new();
    public int TotalCount { get; set; }
}

public class AlertItem
{
    public int Id { get; set; }
    public string DisplayText { get; set; } = string.Empty;
    public string AmountDisplay { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
}

/// <summary>
/// سرویس داشبورد
/// - تراز مالی با بازه‌های مختلف
/// - نمودار دایره‌ای تم مشکی-طلایی
/// - هشدارها (بدهکاران، کمبود موجودی، پرفروش‌ترین، چک سررسید)
/// - آخرین ورود/خروج اقلام
/// </summary>
public interface IDashboardService
{
    Task<decimal> GetTodayBalanceAsync();
    Task<decimal> GetWeeklyBalanceAsync();
    Task<decimal> GetMonthlyBalanceAsync();
    Task<decimal> GetYearlyBalanceAsync();
    Task<decimal> GetCustomRangeBalanceAsync(DateTime from, DateTime to);

    /// <summary>دریافت داده‌های نمودار دایره‌ای (توزیع روش‌های پرداخت)</summary>
    Task<IEnumerable<PieChartSegment>> GetPaymentMethodDistributionAsync(int persianYear, int persianMonth);

    /// <summary>دریافت داده‌های نمودار دایره‌ای (سهم فروش هر دسته کالا)</summary>
    Task<IEnumerable<PieChartSegment>> GetSalesByProductCategoryAsync(int persianYear, int persianMonth);

    /// <summary>هشدار بدهکاران</summary>
    Task<DashboardAlert> GetDebtorsAlertAsync(int maxItems = 3);

    /// <summary>هشدار کمبود موجودی</summary>
    Task<DashboardAlert> GetLowStockAlertAsync(int maxItems = 3);

    /// <summary>هشدار پرفروش‌ترین محصول ماه</summary>
    Task<DashboardAlert> GetTopSellingAlertAsync(int persianYear, int persianMonth, int maxItems = 3);

    /// <summary>هشدار کم‌فروش‌ترین محصول ماه</summary>
    Task<DashboardAlert> GetLeastSellingAlertAsync(int persianYear, int persianMonth, int maxItems = 3);

    /// <summary>هشدار مشتریان دارای فاکتور پیش‌خرید</summary>
    Task<DashboardAlert> GetPreorderCustomersAlertAsync(int maxItems = 3);

    /// <summary>هشدار چک‌های سررسید نزدیک</summary>
    Task<DashboardAlert> GetUpcomingChecksAlertAsync(int daysAhead = 7, int maxItems = 3);

    /// <summary>آخرین حرکت‌های ورود/خروج انبار امروز</summary>
    Task<DashboardAlert> GetLatestInventoryMovementsAlertAsync(int maxItems = 3);

    /// <summary>همه هشدارها در یک فراخوانی</summary>
    Task<List<DashboardAlert>> GetAllAlertsAsync(int maxItemsPerAlert = 3);

    /// <summary>آمار کلی داشبورد</summary>
    Task<DashboardStats> GetStatsAsync();
}

public class DashboardStats
{
    public int TotalProducts { get; set; }
    public int LowStockProducts { get; set; }
    public int TotalCustomers { get; set; }
    public int TotalDebtors { get; set; }
    public long TotalDebt { get; set; }
    public int TotalInvoicesToday { get; set; }
    public long TodaySales { get; set; }
    public int PendingChecks { get; set; }
    public long PendingChecksAmount { get; set; }
}

public class DashboardService : IDashboardService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IProductRepository _productRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly Kakh.Modules.Finance.IBalanceService _balanceService;
    private readonly Kakh.Core.Localization.IPersianCalendarService _calendar;
    private readonly ILogger<DashboardService> _logger;

    // پالت رنگ تم مشکی-طلایی برای نمودار
    private static readonly string[] ChartColors =
    {
        "#D4AF37", // طلایی
        "#B8860B", // طلایی پررنگ
        "#FFD700", // زرد طلایی
        "#CD7F32", // برنزی
        "#8B7355", // طلایی مات
        "#F5E6C8", // کرم
        "#E5C07B", // طلایی روشن
        "#A67C00"  // طلایی تیره
    };

    public DashboardService(
        Data.Context.KakhDbContext dbContext,
        IProductRepository productRepository,
        ICustomerRepository customerRepository,
        IInvoiceRepository invoiceRepository,
        Kakh.Modules.Finance.IBalanceService balanceService,
        Kakh.Core.Localization.IPersianCalendarService calendar,
        ILogger<DashboardService> logger)
    {
        _dbContext = dbContext;
        _productRepository = productRepository;
        _customerRepository = customerRepository;
        _invoiceRepository = invoiceRepository;
        _balanceService = balanceService;
        _calendar = calendar;
        _logger = logger;
    }

    public async Task<decimal> GetTodayBalanceAsync()
    {
        var balance = await _balanceService.GetTodayBalanceAsync();
        return balance.Balance;
    }

    public async Task<decimal> GetWeeklyBalanceAsync()
    {
        var balance = await _balanceService.GetWeeklyBalanceAsync();
        return balance.Balance;
    }

    public async Task<decimal> GetMonthlyBalanceAsync()
    {
        var balance = await _balanceService.GetMonthlyBalanceAsync();
        return balance.Balance;
    }

    public async Task<decimal> GetYearlyBalanceAsync()
    {
        var balance = await _balanceService.GetYearlyBalanceAsync();
        return balance.Balance;
    }

    public async Task<decimal> GetCustomRangeBalanceAsync(DateTime from, DateTime to)
    {
        var fromPdate = Kakh.Core.Localization.PersianDate.FromDateTime(from);
        var toPdate = Kakh.Core.Localization.PersianDate.FromDateTime(to);
        var balance = await _balanceService.GetBalanceAsync(
            fromPdate.Year, fromPdate.Month, fromPdate.Day,
            toPdate.Year, toPdate.Month, toPdate.Day);
        return balance.Balance;
    }

    /// <summary>
    /// توزیع روش‌های پرداخت برای نمودار دایره‌ای
    /// </summary>
    public async Task<IEnumerable<PieChartSegment>> GetPaymentMethodDistributionAsync(int persianYear, int persianMonth)
    {
        var invoices = await _dbContext.Invoices
            .Where(i => i.PersianYear == persianYear && i.PersianMonth == persianMonth && !i.IsVoided)
            .ToListAsync();

        if (!invoices.Any())
            return Enumerable.Empty<PieChartSegment>();

        var groups = invoices
            .GroupBy(i => i.PaymentMethod)
            .Select((g, idx) => new PieChartSegment
            {
                Label = GetPaymentMethodLabel(g.Key),
                Value = g.Sum(i => i.TotalAmount),
                Color = ChartColors[idx % ChartColors.Length]
            })
            .ToList();

        return groups;
    }

    /// <summary>
    /// سهم فروش هر کالا برای نمودار دایره‌ای
    /// </summary>
    public async Task<IEnumerable<PieChartSegment>> GetSalesByProductCategoryAsync(int persianYear, int persianMonth)
    {
        var query = from invoice in _dbContext.Invoices
                    join item in _dbContext.InvoiceItems on invoice.Id equals item.InvoiceId
                    where invoice.PersianYear == persianYear && invoice.PersianMonth == persianMonth
                            && !invoice.IsVoided
                    group item by item.ProductName into g
                    orderby g.Sum(x => x.LineTotal) descending
                    select new { ProductName = g.Key, Total = (long)g.Sum(x => x.LineTotal) };

        var results = await query.Take(8).ToListAsync();

        if (!results.Any())
            return Enumerable.Empty<PieChartSegment>();

        return results.Select((r, idx) => new PieChartSegment
        {
            Label = r.ProductName,
            Value = r.Total,
            Color = ChartColors[idx % ChartColors.Length]
        }).ToList();
    }

    public async Task<DashboardAlert> GetDebtorsAlertAsync(int maxItems = 3)
    {
        var debtors = await _customerRepository.GetDebtorsAsync();
        var topDebtors = debtors.Take(maxItems).ToList();

        return new DashboardAlert
        {
            AlertType = "debtors",
            Title = "آخرین مشتریان بدهکار",
            Color = "#FFC107",
            Icon = "💰",
            TotalCount = debtors.Count(),
            Items = topDebtors.Select(c => new AlertItem
            {
                Id = c.Id,
                DisplayText = $"{c.FirstName} {c.LastName}",
                AmountDisplay = Kakh.Core.Localization.AmountFormatter.FormatWithCurrency(c.DebtAmount),
                Details = c.Mobile ?? "—"
            }).ToList()
        };
    }

    public async Task<DashboardAlert> GetLowStockAlertAsync(int maxItems = 3)
    {
        var lowStockProducts = await _productRepository.GetLowStockAsync();
        var topLow = lowStockProducts.Take(maxItems).ToList();

        return new DashboardAlert
        {
            AlertType = "low_stock",
            Title = "کمبود موجودی کالاها",
            Color = "#D32F2F",
            Icon = "📦",
            TotalCount = lowStockProducts.Count(),
            Items = topLow.Select(p => new AlertItem
            {
                Id = p.Id,
                DisplayText = p.Name,
                AmountDisplay = $"موجودی: {Kakh.Core.Localization.PersianDate.ToPersianDigits(p.CurrentStock:0.##)}",
                Details = $"حداقل: {Kakh.Core.Localization.PersianDate.ToPersianDigits(p.MinStock:0.##)} {p.Unit?.Name}"
            }).ToList()
        };
    }

    public async Task<DashboardAlert> GetTopSellingAlertAsync(int persianYear, int persianMonth, int maxItems = 3)
    {
        var topProducts = await _invoiceRepository.GetTopSellingProductsAsync(persianYear, persianMonth, maxItems);

        return new DashboardAlert
        {
            AlertType = "top_selling",
            Title = $"پرفروش‌ترین محصولات ماه {persianYear}/{persianMonth:00}",
            Color = "#4CAF50",
            Icon = "🏆",
            TotalCount = topProducts.Count(),
            Items = topProducts.Select((p, idx) => new AlertItem
            {
                Id = idx + 1,
                DisplayText = p.productName,
                AmountDisplay = $"{Kakh.Core.Localization.PersianDate.ToPersianDigits(p.totalQuantity:0.##)} عدد",
                Details = ""
            }).ToList()
        };
    }

    public async Task<DashboardAlert> GetLeastSellingAlertAsync(int persianYear, int persianMonth, int maxItems = 3)
    {
        var leastProducts = await _invoiceRepository.GetLeastSellingProductsAsync(persianYear, persianMonth, maxItems);

        return new DashboardAlert
        {
            AlertType = "least_selling",
            Title = $"کم‌فروش‌ترین محصولات ماه {persianYear}/{persianMonth:00}",
            Color = "#FF9800",
            Icon = "📉",
            TotalCount = leastProducts.Count(),
            Items = leastProducts.Select((p, idx) => new AlertItem
            {
                Id = idx + 1,
                DisplayText = p.productName,
                AmountDisplay = $"{Kakh.Core.Localization.PersianDate.ToPersianDigits(p.totalQuantity:0.##)} عدد",
                Details = ""
            }).ToList()
        };
    }

    public async Task<DashboardAlert> GetPreorderCustomersAlertAsync(int maxItems = 3)
    {
        var preorders = await _invoiceRepository.GetPreorderInvoicesAsync();
        var top = preorders.Take(maxItems).ToList();

        return new DashboardAlert
        {
            AlertType = "preorder",
            Title = "فاکتورهای پیش‌خرید تسویه‌نشده",
            Color = "#2196F3",
            Icon = "📋",
            TotalCount = preorders.Count(),
            Items = top.Select(i => new AlertItem
            {
                Id = i.Id,
                DisplayText = i.Customer != null ? $"{i.Customer.FirstName} {i.Customer.LastName}" : "—",
                AmountDisplay = Kakh.Core.Localization.AmountFormatter.FormatWithCurrency(i.TotalAmount),
                Details = i.InvoiceNumber
            }).ToList()
        };
    }

    public async Task<DashboardAlert> GetUpcomingChecksAlertAsync(int daysAhead = 7, int maxItems = 3)
    {
        // چک‌های Pending با تاریخ وصول در N روز آینده
        var today = _calendar.NowInTehranAsPersianDate();
        var futureDate = today.AddDays(daysAhead);

        var pendingChecks = await _dbContext.Checks
            .Include(c => c.Customer)
            .Where(c => c.Status == CheckStatus.Pending)
            .OrderBy(c => c.DueDate)
            .Take(50) // محدودیت اولیه
            .AsNoTracking()
            .ToListAsync();

        // فیلتر نهایی بر اساس تطبیق تاریخ شمسی
        var upcoming = pendingChecks
            .Where(c =>
            {
                if (Kakh.Core.Localization.PersianDate.TryParse(c.DueDate, out var due))
                {
                    return due >= today && due <= futureDate;
                }
                return false;
            })
            .Take(maxItems)
            .ToList();

        return new DashboardAlert
        {
            AlertType = "upcoming_checks",
            Title = $"چک‌های سررسید نزدیک (۷ روز آینده)",
            Color = "#9C27B0",
            Icon = "📝",
            TotalCount = upcoming.Count,
            Items = upcoming.Select(c => new AlertItem
            {
                Id = c.Id,
                DisplayText = c.Customer != null ? $"{c.Customer.FirstName} {c.Customer.LastName}" : "—",
                AmountDisplay = Kakh.Core.Localization.AmountFormatter.FormatWithCurrency(c.Amount),
                Details = $"سررسید: {c.DueDate} — {c.BankName}"
            }).ToList()
        };
    }

    public async Task<DashboardAlert> GetLatestInventoryMovementsAlertAsync(int maxItems = 3)
    {
        var today = _calendar.NowInTehranAsPersianDate().ToIso();
        var movements = await _dbContext.InventoryTransactions
            .Include(t => t.Product)
                .ThenInclude(p => p!.Unit)
            .Where(t => !t.IsDeleted && t.CreatedAt.Substring(0, 10) == today)
            .OrderByDescending(t => t.CreatedAt)
            .Take(maxItems)
            .AsNoTracking()
            .ToListAsync();

        return new DashboardAlert
        {
            AlertType = "latest_movements",
            Title = "آخرین ورود و خروج اقلام (امروز)",
            Color = "#607D8B",
            Icon = "🔄",
            TotalCount = movements.Count,
            Items = movements.Select(t => new AlertItem
            {
                Id = t.Id,
                DisplayText = t.Product?.Name ?? "—",
                AmountDisplay = $"{Kakh.Core.Localization.PersianDate.ToPersianDigits(t.Quantity:0.##)} {t.Product?.Unit?.Name}",
                Details = t.TransactionType == InventoryTransactionType.IN ? "↓ ورود" : "↑ خروج"
            }).ToList()
        };
    }

    public async Task<List<DashboardAlert>> GetAllAlertsAsync(int maxItemsPerAlert = 3)
    {
        var today = _calendar.NowInTehranAsPersianDate();
        var alerts = new List<DashboardAlert>
        {
            await GetDebtorsAlertAsync(maxItemsPerAlert),
            await GetLowStockAlertAsync(maxItemsPerAlert),
            await GetTopSellingAlertAsync(today.Year, today.Month, maxItemsPerAlert),
            await GetPreorderCustomersAlertAsync(maxItemsPerAlert),
            await GetUpcomingChecksAlertAsync(7, maxItemsPerAlert),
            await GetLatestInventoryMovementsAlertAsync(maxItemsPerAlert)
        };

        // فقط هشدارهایی که اقلام دارند
        return alerts.Where(a => a.Items.Any()).ToList();
    }

    public async Task<DashboardStats> GetStatsAsync()
    {
        var today = _calendar.NowInTehranAsPersianDate();
        var todayIso = today.ToIso();

        var totalProducts = await _dbContext.Products.CountAsync(p => p.IsActive);
        var lowStockProducts = await _dbContext.Products
            .CountAsync(p => p.IsActive && p.MinStock > 0 && p.CurrentStock <= p.MinStock);
        var totalCustomers = await _dbContext.Customers.CountAsync();
        var totalDebtors = await _dbContext.Customers.CountAsync(c => c.DebtAmount > 0);
        var totalDebt = await _dbContext.Customers
            .Where(c => c.DebtAmount > 0)
            .SumAsync(c => (long)c.DebtAmount);

        var todayInvoices = await _dbContext.Invoices
            .CountAsync(i => !i.IsVoided &&
                            $"{i.PersianYear:0000}-{i.PersianMonth:00}-{i.PersianDay:00}" == todayIso);

        var todaySales = await _dbContext.Invoices
            .Where(i => !i.IsVoided &&
                        $"{i.PersianYear:0000}-{i.PersianMonth:00}-{i.PersianDay:00}" == todayIso)
            .SumAsync(i => (long)i.TotalAmount);

        var pendingChecks = await _dbContext.Checks.CountAsync(c => c.Status == CheckStatus.Pending);
        var pendingChecksAmount = await _dbContext.Checks
            .Where(c => c.Status == CheckStatus.Pending)
            .SumAsync(c => (long)c.Amount);

        return new DashboardStats
        {
            TotalProducts = totalProducts,
            LowStockProducts = lowStockProducts,
            TotalCustomers = totalCustomers,
            TotalDebtors = totalDebtors,
            TotalDebt = totalDebt,
            TotalInvoicesToday = todayInvoices,
            TodaySales = todaySales,
            PendingChecks = pendingChecks,
            PendingChecksAmount = pendingChecksAmount
        };
    }

    private static string GetPaymentMethodLabel(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "نقدی",
        PaymentMethod.Installments => "نقد و اقساط",
        PaymentMethod.Preorder => "پیش‌خرید سفارشی",
        _ => method.ToString()
    };
}
