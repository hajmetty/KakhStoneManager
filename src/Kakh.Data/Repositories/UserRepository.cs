using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kakh.Data.Repositories;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByUsernameAsync(string username);
    Task<User?> GetByIdWithPermissionsAsync(int id);
    Task<IEnumerable<User>> GetActiveUsersAsync();
    Task<bool> UsernameExistsAsync(string username, int? excludeId = null);
    Task<(int admins, int users)> CountByRoleAsync();
}

public class UserRepository : Repository<User>, IUserRepository
{
    public UserRepository(DbContext context) : base(context) { }

    public async Task<User?> GetByUsernameAsync(string username)
    {
        return await DbSet.FirstOrDefaultAsync(u => u.Username == username);
    }

    public async Task<User?> GetByIdWithPermissionsAsync(int id)
    {
        return await DbSet
            .Include(u => u.Permissions)
            .FirstOrDefaultAsync(u => u.Id == id);
    }

    public async Task<IEnumerable<User>> GetActiveUsersAsync()
    {
        return await DbSet.Where(u => u.IsActive).OrderBy(u => u.Username).ToListAsync();
    }

    public async Task<bool> UsernameExistsAsync(string username, int? excludeId = null)
    {
        return await DbSet.AnyAsync(u => u.Username == username && (excludeId == null || u.Id != excludeId));
    }

    public async Task<(int admins, int users)> CountByRoleAsync()
    {
        var admins = await DbSet.CountAsync(u => u.Role == UserRole.Admin && u.IsActive);
        var users = await DbSet.CountAsync(u => u.Role == UserRole.User && u.IsActive);
        return (admins, users);
    }
}
