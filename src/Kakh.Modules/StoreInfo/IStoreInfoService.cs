using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Context;
using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace Kakh.Modules.StoreInfo;

/// <summary>
/// مدل اطلاعات فروشگاه برای انتقال بین لایه‌ها
/// </summary>
public class StoreInfoModel
{
    public int Id { get; set; } = 1;
    public string Name { get; set; } = string.Empty;
    public string ManagerPhone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string LandlinePhone { get; set; } = string.Empty;
    public List<string> Cards { get; set; } = new();
    public List<string> BankAccounts { get; set; } = new();
    public List<string> Ibans { get; set; } = new();
    public double DefaultVatPercent { get; set; } = 9.0;
    public string? LogoPath { get; set; }
    public string UpdatedAt { get; set; } = string.Empty;
}

/// <summary>
/// سرویس مدیریت اطلاعات فروشگاه
/// - دریافت و ذخیره اطلاعات پایه فروشگاه
/// - مدیریت لیست کارت‌ها، حساب‌ها و شباها
/// - شماره موبایل مدیر در گزارش‌های عمومی نمایش داده نمی‌شود
/// </summary>
public interface IStoreInfoService
{
    Task<StoreInfoModel> GetAsync();
    Task<bool> UpdateAsync(int userId, StoreInfoModel model);
    Task<bool> IsStoreInfoCompleteAsync();
    Task<string> GetStoreNameAsync();
}

public class StoreInfoService : IStoreInfoService
{
    private readonly KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<StoreInfoService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public StoreInfoService(
        KakhDbContext dbContext,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        ILogger<StoreInfoService> logger)
    {
        _dbContext = dbContext;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    public async Task<StoreInfoModel> GetAsync()
    {
        var entity = await _dbContext.StoreInfo.FirstOrDefaultAsync(s => s.Id == 1)
                    ?? new StoreInfo { Id = 1 };

        return MapToModel(entity);
    }

    public async Task<bool> UpdateAsync(int userId, StoreInfoModel model)
    {
        try
        {
            var entity = await _dbContext.StoreInfo.FirstOrDefaultAsync(s => s.Id == 1);
            if (entity == null)
            {
                entity = new StoreInfo { Id = 1 };
                _dbContext.StoreInfo.Add(entity);
            }

            entity.Name = model.Name;
            entity.ManagerPhone = model.ManagerPhone;
            entity.Address = model.Address;
            entity.LandlinePhone = model.LandlinePhone;
            entity.Cards = JsonSerializer.Serialize(model.Cards, JsonOptions);
            entity.BankAccounts = JsonSerializer.Serialize(model.BankAccounts, JsonOptions);
            entity.Ibans = JsonSerializer.Serialize(model.Ibans, JsonOptions);
            entity.DefaultVatPercent = model.DefaultVatPercent;
            entity.LogoPath = model.LogoPath;
            entity.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);

            await _dbContext.SaveChangesAsync();

            _auditLogger.Log(userId, AuditAction.ChangeSettings,
                $"به‌روزرسانی اطلاعات فروشگاه: {model.Name}");
            _logger.LogInformation("Store info updated by user {UserId}", userId);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update store info");
            return false;
        }
    }

    public async Task<bool> IsStoreInfoCompleteAsync()
    {
        var info = await GetAsync();
        return !string.IsNullOrWhiteSpace(info.Name) &&
               !string.IsNullOrWhiteSpace(info.ManagerPhone) &&
               !string.IsNullOrWhiteSpace(info.Address) &&
               !string.IsNullOrWhiteSpace(info.LandlinePhone);
    }

    public async Task<string> GetStoreNameAsync()
    {
        var info = await GetAsync();
        return info.Name;
    }

    private static StoreInfoModel MapToModel(StoreInfo entity)
    {
        return new StoreInfoModel
        {
            Id = entity.Id,
            Name = entity.Name ?? string.Empty,
            ManagerPhone = entity.ManagerPhone ?? string.Empty,
            Address = entity.Address ?? string.Empty,
            LandlinePhone = entity.LandlinePhone ?? string.Empty,
            Cards = DeserializeList(entity.Cards),
            BankAccounts = DeserializeList(entity.BankAccounts),
            Ibans = DeserializeList(entity.Ibans),
            DefaultVatPercent = entity.DefaultVatPercent,
            LogoPath = entity.LogoPath,
            UpdatedAt = entity.UpdatedAt
        };
    }

    private static List<string> DeserializeList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new List<string>();

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }
}
