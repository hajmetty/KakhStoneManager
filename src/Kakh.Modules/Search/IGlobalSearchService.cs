using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Search;

/// <summary>
/// مدل نتیجه جستجوی سراسری
/// </summary>
public class SearchResultItem
{
    public SearchEntityType EntityType { get; set; }
    public string EntityTypeDisplay => EntityType switch
    {
        SearchEntityType.Product => "کالا",
        SearchEntityType.Customer => "مشتری",
        SearchEntityType.Invoice => "فاکتور",
        SearchEntityType.Check => "چک",
        SearchEntityType.Income => "درآمد",
        SearchEntityType.Expense => "هزینه",
        _ => "—"
    };
    public string Icon => EntityType switch
    {
        SearchEntityType.Product => "📦",
        SearchEntityType.Customer => "👤",
        SearchEntityType.Invoice => "📄",
        SearchEntityType.Check => "📝",
        SearchEntityType.Income => "🟢",
        SearchEntityType.Expense => "🔴",
        _ => "🔍"
    };
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
}

public enum SearchEntityType
{
    Product,
    Customer,
    Invoice,
    Check,
    Income,
    Expense
}

/// <summary>
/// سرویس جستجوی سراسری
/// با تایپ هر کلمه/حرف/عدد، نتایج مرتبط در همه ماژول‌ها نمایش داده می‌شوند.
/// </summary>
public interface IGlobalSearchService
{
    Task<IEnumerable<SearchResultItem>> SearchAsync(string keyword, int maxResultsPerType = 5);
    Task<IEnumerable<SearchResultItem>> SearchProductsAsync(string keyword, int max = 5);
    Task<IEnumerable<SearchResultItem>> SearchCustomersAsync(string keyword, int max = 5);
    Task<IEnumerable<SearchResultItem>> SearchInvoicesAsync(string keyword, int max = 5);
}

public class GlobalSearchService : IGlobalSearchService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IProductRepository _productRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ILogger<GlobalSearchService> _logger;

    public GlobalSearchService(
        Data.Context.KakhDbContext dbContext,
        IProductRepository productRepository,
        ICustomerRepository customerRepository,
        IInvoiceRepository invoiceRepository,
        ILogger<GlobalSearchService> logger)
    {
        _dbContext = dbContext;
        _productRepository = productRepository;
        _customerRepository = customerRepository;
        _invoiceRepository = invoiceRepository;
        _logger = logger;
    }

    public async Task<IEnumerable<SearchResultItem>> SearchAsync(string keyword, int maxResultsPerType = 5)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Enumerable.Empty<SearchResultItem>();

        var results = new List<SearchResultItem>();

        try
        {
            var productsTask = SearchProductsAsync(keyword, maxResultsPerType);
            var customersTask = SearchCustomersAsync(keyword, maxResultsPerType);
            var invoicesTask = SearchInvoicesAsync(keyword, maxResultsPerType);
            var checksTask = SearchChecksAsync(keyword, maxResultsPerType);
            var incomeTask = SearchIncomeAsync(keyword, maxResultsPerType);
            var expenseTask = SearchExpenseAsync(keyword, maxResultsPerType);

            await Task.WhenAll(productsTask, customersTask, invoicesTask, checksTask, incomeTask, expenseTask);

            results.AddRange(productsTask.Result);
            results.AddRange(customersTask.Result);
            results.AddRange(invoicesTask.Result);
            results.AddRange(checksTask.Result);
            results.AddRange(incomeTask.Result);
            results.AddRange(expenseTask.Result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Global search failed for keyword: {Keyword}", keyword);
        }

        return results;
    }

    public async Task<IEnumerable<SearchResultItem>> SearchProductsAsync(string keyword, int max = 5)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Enumerable.Empty<SearchResultItem>();

        var products = await _productRepository.SearchAsync(keyword);
        return products.Take(max).Select(p => new SearchResultItem
        {
            EntityType = SearchEntityType.Product,
            Id = p.Id,
            Title = p.Name,
            Subtitle = $"کد: {p.Code}",
            Details = $"موجودی: {p.CurrentStock:0.##} {p.Unit?.Name ?? ""}"
        });
    }

    public async Task<IEnumerable<SearchResultItem>> SearchCustomersAsync(string keyword, int max = 5)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Enumerable.Empty<SearchResultItem>();

        var customers = await _customerRepository.SearchAsync(keyword);
        return customers.Take(max).Select(c => new SearchResultItem
        {
            EntityType = SearchEntityType.Customer,
            Id = c.Id,
            Title = $"{c.FirstName} {c.LastName}",
            Subtitle = c.Mobile ?? "—",
            Details = c.DebtAmount > 0 ? $"بدهی: {c.DebtAmount:N0} ریال" : "تسویه"
        });
    }

    public async Task<IEnumerable<SearchResultItem>> SearchInvoicesAsync(string keyword, int max = 5)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Enumerable.Empty<SearchResultItem>();

        var invoices = await _invoiceRepository.SearchAsync(keyword);
        return invoices.Take(max).Select(i => new SearchResultItem
        {
            EntityType = SearchEntityType.Invoice,
            Id = i.Id,
            Title = i.InvoiceNumber,
            Subtitle = i.Customer != null ? $"{i.Customer.FirstName} {i.Customer.LastName}" : "—",
            Details = $"مبلغ: {i.TotalAmount:N0} ریال — {i.PersianYear}/{i.PersianMonth:00}/{i.PersianDay:00}"
        });
    }

    private async Task<IEnumerable<SearchResultItem>> SearchChecksAsync(string keyword, int max = 5)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Enumerable.Empty<SearchResultItem>();

        var checks = await _dbContext.Checks
            .Include(c => c.Customer)
            .Where(c => c.CheckNumber.Contains(keyword) || c.BankName.Contains(keyword))
            .Take(max)
            .AsNoTracking()
            .ToListAsync();

        return checks.Select(c => new SearchResultItem
        {
            EntityType = SearchEntityType.Check,
            Id = c.Id,
            Title = $"چک {c.CheckNumber}",
            Subtitle = c.BankName,
            Details = $"مبلغ: {c.Amount:N0} ریال — سررسید: {c.DueDate}"
        });
    }

    private async Task<IEnumerable<SearchResultItem>> SearchIncomeAsync(string keyword, int max = 5)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Enumerable.Empty<SearchResultItem>();

        var lower = keyword.ToLower();
        var incomes = await _dbContext.Incomes
            .Where(i => i.Title.ToLower().Contains(lower))
            .Take(max)
            .AsNoTracking()
            .ToListAsync();

        return incomes.Select(i => new SearchResultItem
        {
            EntityType = SearchEntityType.Income,
            Id = i.Id,
            Title = i.Title,
            Subtitle = $"{i.Amount:N0} ریال",
            Details = i.CreatedAt
        });
    }

    private async Task<IEnumerable<SearchResultItem>> SearchExpenseAsync(string keyword, int max = 5)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Enumerable.Empty<SearchResultItem>();

        var lower = keyword.ToLower();
        var expenses = await _dbContext.Expenses
            .Where(e => e.Title.ToLower().Contains(lower))
            .Take(max)
            .AsNoTracking()
            .ToListAsync();

        return expenses.Select(e => new SearchResultItem
        {
            EntityType = SearchEntityType.Expense,
            Id = e.Id,
            Title = e.Title,
            Subtitle = $"{e.Amount:N0} ریال",
            Details = e.CreatedAt
        });
    }
}
