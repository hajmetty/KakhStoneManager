using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kakh.Data.Repositories;

public interface IProductRepository : IRepository<Product>
{
    Task<Product?> GetByCodeAsync(string code);
    Task<Product?> GetByIdWithUnitAsync(int id);
    Task<IEnumerable<Product>> SearchAsync(string keyword);
    Task<IEnumerable<Product>> GetLowStockAsync();
    Task<IEnumerable<Product>> GetActiveAsync();
    Task<bool> CodeExistsAsync(string code, int? excludeId = null);
    Task<(double totalStockValue, int activeCount)> GetStockSummaryAsync();
}

public class ProductRepository : Repository<Product>, IProductRepository
{
    public ProductRepository(DbContext context) : base(context) { }

    public async Task<Product?> GetByCodeAsync(string code)
    {
        return await DbSet.FirstOrDefaultAsync(p => p.Code == code);
    }

    public async Task<Product?> GetByIdWithUnitAsync(int id)
    {
        return await DbSet.Include(p => p.Unit).FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<IEnumerable<Product>> SearchAsync(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return await GetActiveAsync();

        var lowerKeyword = keyword.Trim().ToLower();
        return await DbSet
            .Include(p => p.Unit)
            .Where(p => p.IsActive &&
                       (p.Name.ToLower().Contains(lowerKeyword) ||
                        p.Code.ToLower().Contains(lowerKeyword)))
            .OrderBy(p => p.Name)
            .ToListAsync();
    }

    public async Task<IEnumerable<Product>> GetLowStockAsync()
    {
        return await DbSet
            .Include(p => p.Unit)
            .Where(p => p.IsActive && p.MinStock > 0 && p.CurrentStock <= p.MinStock)
            .OrderBy(p => p.Name)
            .ToListAsync();
    }

    public async Task<IEnumerable<Product>> GetActiveAsync()
    {
        return await DbSet
            .Include(p => p.Unit)
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .ToListAsync();
    }

    public async Task<bool> CodeExistsAsync(string code, int? excludeId = null)
    {
        return await DbSet.AnyAsync(p => p.Code == code && (excludeId == null || p.Id != excludeId));
    }

    public async Task<(double totalStockValue, int activeCount)> GetStockSummaryAsync()
    {
        var products = await DbSet.Where(p => p.IsActive).ToListAsync();
        var totalValue = products.Sum(p => p.CurrentStock * p.PurchasePrice);
        var count = products.Count;
        return (totalValue, count);
    }
}
