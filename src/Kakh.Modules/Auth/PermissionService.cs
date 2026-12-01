using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Context;
using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Auth;

public class PermissionService : IPermissionService
{
    private readonly KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<PermissionService> _logger;

    public PermissionService(
        KakhDbContext dbContext,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<PermissionService> logger)
    {
        _dbContext = dbContext;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public async Task<IEnumerable<ModulePermission>> GetUserPermissionsAsync(int userId)
    {
        var permissions = await _dbContext.Permissions
            .Where(p => p.UserId == userId)
            .ToListAsync();

        return permissions.Select(MapToModel);
    }

    public async Task<ModulePermission?> GetUserModulePermissionAsync(int userId, string moduleKey)
    {
        var permission = await _dbContext.Permissions
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ModuleKey == moduleKey);

        return permission != null ? MapToModel(permission) : null;
    }

    public async Task<bool> HasPermissionAsync(int userId, string moduleKey, PermissionAction action)
    {
        // ادمین دسترسی کامل دارد
        var user = await _dbContext.Users.FindAsync(userId);
        if (user == null) return false;
        if (user.Role == UserRole.Admin) return true;

        var permission = await _dbContext.Permissions
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ModuleKey == moduleKey);

        if (permission == null) return false;

        return action switch
        {
            PermissionAction.View => permission.CanView,
            PermissionAction.Add => permission.CanAdd,
            PermissionAction.Edit => permission.CanEdit,
            PermissionAction.Delete => permission.CanDelete,
            PermissionAction.Print => permission.CanPrint,
            PermissionAction.Custom => permission.CustomBits != 0,
            _ => false
        };
    }

    public async Task<bool> SetPermissionAsync(
        int adminId, int userId, string moduleKey, PermissionAction action, bool value)
    {
        // فقط ادمین می‌تواند دسترسی تغییر دهد
        var admin = await _dbContext.Users.FindAsync(adminId);
        if (admin == null || admin.Role != UserRole.Admin)
        {
            _logger.LogWarning("Permission change attempt by non-admin user {AdminId}", adminId);
            return false;
        }

        var permission = await _dbContext.Permissions
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ModuleKey == moduleKey);

        if (permission == null)
        {
            // ایجاد رکورد جدید
            permission = new Permission
            {
                UserId = userId,
                ModuleKey = moduleKey,
                CanView = false,
                CanAdd = false,
                CanEdit = false,
                CanDelete = false,
                CanPrint = false
            };
            await _dbContext.Permissions.AddAsync(permission);
        }

        switch (action)
        {
            case PermissionAction.View: permission.CanView = value; break;
            case PermissionAction.Add: permission.CanAdd = value; break;
            case PermissionAction.Edit: permission.CanEdit = value; break;
            case PermissionAction.Delete: permission.CanDelete = value; break;
            case PermissionAction.Print: permission.CanPrint = value; break;
            case PermissionAction.Custom: permission.CustomBits = value ? 1 : 0; break;
        }

        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(adminId, AuditAction.ChangePermission,
            $"تغییر دسترسی کاربر #{userId} ماژول '{moduleKey}' {action}={value}");

        return true;
    }

    public async Task<bool> SetModulePermissionAsync(int adminId, int userId, ModulePermission model)
    {
        var admin = await _dbContext.Users.FindAsync(adminId);
        if (admin == null || admin.Role != UserRole.Admin) return false;

        var permission = await _dbContext.Permissions
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ModuleKey == model.ModuleKey);

        if (permission == null)
        {
            permission = new Permission
            {
                UserId = userId,
                ModuleKey = model.ModuleKey
            };
            await _dbContext.Permissions.AddAsync(permission);
        }

        permission.CanView = model.CanView;
        permission.CanAdd = model.CanAdd;
        permission.CanEdit = model.CanEdit;
        permission.CanDelete = model.CanDelete;
        permission.CanPrint = model.CanPrint;
        permission.CustomBits = model.CustomBits;

        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(adminId, AuditAction.ChangePermission,
            $"به‌روزرسانی کامل دسترسی کاربر #{userId} ماژول '{model.ModuleKey}'");

        return true;
    }

    public async Task<bool> RemovePermissionAsync(int adminId, int userId, string moduleKey)
    {
        var admin = await _dbContext.Users.FindAsync(adminId);
        if (admin == null || admin.Role != UserRole.Admin) return false;

        var permission = await _dbContext.Permissions
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ModuleKey == moduleKey);

        if (permission == null) return true;

        _dbContext.Permissions.Remove(permission);
        await _dbContext.SaveChangesAsync();

        _auditLogger.Log(adminId, AuditAction.ChangePermission,
            $"حذف دسترسی کاربر #{userId} ماژول '{moduleKey}'");

        return true;
    }

    public async Task InitializeDefaultPermissionsAsync(int userId)
    {
        // برای کاربران User جدید: همه دسترسی‌ها خالی (ادمین بعداً تنظیم می‌کند)
        // فقط دسترسی View به داشبورد به‌عنوان حداقل
        var user = await _dbContext.Users.FindAsync(userId);
        if (user == null) return;

        if (user.Role == UserRole.Admin)
        {
            // ادمین به همه دسترسی کامل دارد — نیازی به رکورد نیست
            return;
        }

        // برای User: دسترسی پایه به داشبورد
        var dashboardPermission = new Permission
        {
            UserId = userId,
            ModuleKey = ModuleKeys.Dashboard,
            CanView = true,
            CanAdd = false,
            CanEdit = false,
            CanDelete = false,
            CanPrint = false
        };
        await _dbContext.Permissions.AddAsync(dashboardPermission);
        await _dbContext.SaveChangesAsync();
    }

    private static ModulePermission MapToModel(Permission p) => new()
    {
        Id = p.Id,
        UserId = p.UserId,
        ModuleKey = p.ModuleKey,
        CanView = p.CanView,
        CanAdd = p.CanAdd,
        CanEdit = p.CanEdit,
        CanDelete = p.CanDelete,
        CanPrint = p.CanPrint,
        CustomBits = p.CustomBits
    };
}
