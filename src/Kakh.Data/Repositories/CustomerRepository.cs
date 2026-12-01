using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kakh.Data.Repositories;

public interface ICustomerRepository : IRepository<Customer>
{
    Task<Customer?> GetByIdWithInvoicesAsync(int id);
    Task<IEnumerable<Customer>> SearchAsync(string keyword);
    Task<IEnumerable<Customer>> GetDebtorsAsync();
    Task<decimal> GetTotalDebtAsync();
    Task<bool> MobileExistsAsync(string mobile, int? excludeId = null);
}

public class CustomerRepository : Repository<Customer>, ICustomerRepository
{
    public CustomerRepository(DbContext context) : base(context) { }

    public async Task<Customer?> GetByIdWithInvoicesAsync(int id)
    {
        return await DbSet
            .Include(c => c.Invoices)
            .FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task<IEnumerable<Customer>> SearchAsync(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return await GetAllAsync();

        var lowerKeyword = keyword.Trim().ToLower();
        return await DbSet
            .Where(c =>
                c.FirstName.ToLower().Contains(lowerKeyword) ||
                c.LastName.ToLower().Contains(lowerKeyword) ||
                (c.Mobile != null && c.Mobile.Contains(keyword)) ||
                (c.Phone != null && c.Phone.Contains(keyword)))
            .OrderBy(c => c.LastName)
            .ThenBy(c => c.FirstName)
            .ToListAsync();
    }

    public async Task<IEnumerable<Customer>> GetDebtorsAsync()
    {
        return await DbSet
            .Where(c => c.DebtAmount > 0)
            .OrderByDescending(c => c.DebtAmount)
            .ToListAsync();
    }

    public async Task<decimal> GetTotalDebtAsync()
    {
        return await DbSet.Where(c => c.DebtAmount > 0).SumAsync(c => (decimal)c.DebtAmount);
    }

    public async Task<bool> MobileExistsAsync(string mobile, int? excludeId = null)
    {
        if (string.IsNullOrEmpty(mobile))
            return false;

        return await DbSet.AnyAsync(c => c.Mobile == mobile && (excludeId == null || c.Id != excludeId));
    }
}
