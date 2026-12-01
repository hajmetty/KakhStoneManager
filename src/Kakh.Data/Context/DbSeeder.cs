using Kakh.Core.Crypto;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kakh.Data.Context;

/// <summary>
/// Seeder اولیه دیتابیس
/// در اولین اجرا اجرا می‌شود و:
/// - رکورد singleton StoreInfo با Id=1 ایجاد می‌کند (با فیلدهای خالی)
/// - رکورد singleton SmsSetting با Id=1 ایجاد می‌کند
/// - کاربر پیش‌فرض Admin و User ایجاد می‌کند (با رمزهای پیش‌فرض و MustChangePwd=true)
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(KakhDbContext context, ISha256Hasher hasher, IPersianCalendarService calendar)
    {
        await context.Database.MigrateAsync();

        // StoreInfo singleton
        if (!await context.StoreInfo.AnyAsync(e => e.Id == 1))
        {
            var now = calendar.FormatDateTime(DateTime.Now);
            context.StoreInfo.Add(new StoreInfo
            {
                Id = 1,
                Name = string.Empty,
                ManagerPhone = string.Empty,
                Address = string.Empty,
                LandlinePhone = string.Empty,
                Cards = "[]",
                BankAccounts = "[]",
                Ibans = "[]",
                DefaultVatPercent = 9.0,
                LogoPath = "assets/kakh-logo.jpg",
                UpdatedAt = now
            });
        }

        // SmsSetting singleton
        if (!await context.SmsSettings.AnyAsync(e => e.Id == 1))
        {
            context.SmsSettings.Add(new SmsSetting
            {
                Id = 1,
                Provider = SmsProvider.Melipayamak,
                SenderNumber = string.Empty,
                ApiToken = string.Empty,
                Username = string.Empty,
                Password = string.Empty,
                DefaultText = "مشتری گرامی، فاکتور شما صادر شد.",
                UpdatedAt = calendar.FormatDateTime(DateTime.Now)
            });
        }

        // Admin پیش‌فرض
        if (!await context.Users.AnyAsync(e => e.Role == UserRole.Admin))
        {
            var (hash, salt) = hasher.Hash("admin123");
            var now = calendar.FormatDateTime(DateTime.Now);
            context.Users.Add(new User
            {
                Username = "admin",
                PasswordHash = hash,
                PasswordSalt = salt,
                Role = UserRole.Admin,
                IsActive = true,
                MustChangePwd = true, // اجبار تغییر رمز در اولین ورود
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        // User پیش‌فرض
        if (!await context.Users.AnyAsync(e => e.Role == UserRole.User))
        {
            var (hash, salt) = hasher.Hash("user123");
            var now = calendar.FormatDateTime(DateTime.Now);
            context.Users.Add(new User
            {
                Username = "user",
                PasswordHash = hash,
                PasswordSalt = salt,
                Role = UserRole.User,
                IsActive = true,
                MustChangePwd = true,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        await context.SaveChangesAsync();
    }
}
