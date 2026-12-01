using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kakh.Data.Repositories;

public interface IInvoiceRepository : IRepository<Invoice>
{
    Task<Invoice?> GetByNumberAsync(string invoiceNumber);
    Task<Invoice?> GetByIdWithDetailsAsync(int id);
    Task<int> GetLastSequentialNumberAsync(int persianYear);
    Task<IEnumerable<Invoice>> GetByCustomerAsync(int customerId);
    Task<IEnumerable<Invoice>> GetByDateRangeAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);
    Task<IEnumerable<Invoice>> SearchAsync(string keyword);
    Task<decimal> GetTotalSalesByDateRangeAsync(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay);
    Task<IEnumerable<Invoice>> GetPreorderInvoicesAsync();
    Task<IEnumerable<(string productName, double totalQuantity)>> GetTopSellingProductsAsync(int persianYear, int persianMonth, int top);
    Task<IEnumerable<(string productName, double totalQuantity)>> GetLeastSellingProductsAsync(int persianYear, int persianMonth, int bottom);
}

public class InvoiceRepository : Repository<Invoice>, IInvoiceRepository
{
    public InvoiceRepository(DbContext context) : base(context) { }

    public async Task<Invoice?> GetByNumberAsync(string invoiceNumber)
    {
        return await DbSet.FirstOrDefaultAsync(i => i.InvoiceNumber == invoiceNumber);
    }

    public async Task<Invoice?> GetByIdWithDetailsAsync(int id)
    {
        return await DbSet
            .Include(i => i.Customer)
            .Include(i => i.Items)
            .Include(i => i.Checks)
            .FirstOrDefaultAsync(i => i.Id == id);
    }

    public async Task<int> GetLastSequentialNumberAsync(int persianYear)
    {
        var maxSeq = await DbSet
            .Where(i => i.PersianYear == persianYear)
            .MaxAsync(i => (int?)i.SequentialNumber);
        return maxSeq ?? 0;
    }

    public async Task<IEnumerable<Invoice>> GetByCustomerAsync(int customerId)
    {
        return await DbSet
            .Include(i => i.Items)
            .Where(i => i.CustomerId == customerId)
            .OrderByDescending(i => i.PersianYear)
            .ThenByDescending(i => i.SequentialNumber)
            .ToListAsync();
    }

    public async Task<IEnumerable<Invoice>> GetByDateRangeAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
    {
        return await DbSet
            .Include(i => i.Customer)
            .Where(i =>
                (i.PersianYear > fromYear || (i.PersianYear == fromYear && (i.PersianMonth > fromMonth || (i.PersianMonth == fromMonth && i.PersianDay >= fromDay)))) &&
                (i.PersianYear < toYear || (i.PersianYear == toYear && (i.PersianMonth < toMonth || (i.PersianMonth == toMonth && i.PersianDay <= toDay)))))
            .OrderByDescending(i => i.PersianYear)
            .ThenByDescending(i => i.SequentialNumber)
            .ToListAsync();
    }

    public async Task<IEnumerable<Invoice>> SearchAsync(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Enumerable.Empty<Invoice>();

        var lowerKeyword = keyword.Trim().ToLower();
        return await DbSet
            .Include(i => i.Customer)
            .Where(i =>
                i.InvoiceNumber.ToLower().Contains(lowerKeyword) ||
                i.Customer.FirstName.ToLower().Contains(lowerKeyword) ||
                i.Customer.LastName.ToLower().Contains(lowerKeyword) ||
                i.Customer.Mobile!.Contains(keyword))
            .OrderByDescending(i => i.PersianYear)
            .ThenByDescending(i => i.SequentialNumber)
            .ToListAsync();
    }

    public async Task<decimal> GetTotalSalesByDateRangeAsync(
        int fromYear, int fromMonth, int fromDay,
        int toYear, int toMonth, int toDay)
    {
        return await DbSet
            .Where(i =>
                i.Status != InvoiceStatus.Void &&
                (i.PersianYear > fromYear || (i.PersianYear == fromYear && (i.PersianMonth > fromMonth || (i.PersianMonth == fromMonth && i.PersianDay >= fromDay)))) &&
                (i.PersianYear < toYear || (i.PersianYear == toYear && (i.PersianMonth < toMonth || (i.PersianMonth == toMonth && i.PersianDay <= toDay)))))
            .SumAsync(i => (decimal)i.TotalAmount);
    }

    public async Task<IEnumerable<Invoice>> GetPreorderInvoicesAsync()
    {
        return await DbSet
            .Include(i => i.Customer)
            .Where(i => i.Status == InvoiceStatus.Preorder)
            .OrderBy(i => i.PersianYear)
            .ThenBy(i => i.SequentialNumber)
            .ToListAsync();
    }

    public async Task<IEnumerable<(string productName, double totalQuantity)>> GetTopSellingProductsAsync(int persianYear, int persianMonth, int top)
    {
        var query = from invoice in DbSet
                    join item in Context.Set<InvoiceItem>() on invoice.Id equals item.InvoiceId
                    where invoice.PersianYear == persianYear && invoice.PersianMonth == persianMonth
                            && invoice.Status != InvoiceStatus.Void
                    group item by item.ProductName into g
                    orderby g.Sum(x => x.Quantity) descending
                    select new { ProductName = g.Key, TotalQuantity = g.Sum(x => x.Quantity) };

        var result = await query.Take(top).ToListAsync();
        return result.Select(r => (r.ProductName, r.TotalQuantity));
    }

    public async Task<IEnumerable<(string productName, double totalQuantity)>> GetLeastSellingProductsAsync(int persianYear, int persianMonth, int bottom)
    {
        var query = from invoice in DbSet
                    join item in Context.Set<InvoiceItem>() on invoice.Id equals item.InvoiceId
                    where invoice.PersianYear == persianYear && invoice.PersianMonth == persianMonth
                            && invoice.Status != InvoiceStatus.Void
                    group item by item.ProductName into g
                    orderby g.Sum(x => x.Quantity) ascending
                    select new { ProductName = g.Key, TotalQuantity = g.Sum(x => x.Quantity) };

        var result = await query.Take(bottom).ToListAsync();
        return result.Select(r => (r.ProductName, r.TotalQuantity));
    }
}
