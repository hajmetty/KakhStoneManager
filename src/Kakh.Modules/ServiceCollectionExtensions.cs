using Microsoft.Extensions.DependencyInjection;

namespace Kakh.Modules;

/// <summary>
/// متدهای توسعه برای ثبت همه ماژول‌ها در DI Container
/// این کلاس نقطه واحد ثبت سرویس‌های همه ماژول‌ها است.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// ثبت همه ماژول‌های نرم‌افزار در DI Container
    /// </summary>
    public static IServiceCollection AddKakhModules(this IServiceCollection services)
    {
        services.AddAuthModule();
        services.AddStoreInfoModule();
        services.AddProductsModule();
        services.AddInventoryModule();
        services.AddInvoicesModule();
        services.AddCustomersModule();
        services.AddReturnsModule();
        services.AddFinanceModule();
        services.AddReportsModule();
        services.AddBackupModule();
        services.AddMessagingModule();
        services.AddDashboardModule();
        services.AddSplashModule();
        services.AddSearchModule();
        return services;
    }

    public static IServiceCollection AddAuthModule(this IServiceCollection services)
    {
        services.AddScoped<Auth.IUserService, Auth.UserService>();
        services.AddScoped<Auth.IPermissionService, Auth.PermissionService>();
        services.AddScoped<Auth.IPasswordValidator, Auth.PasswordValidator>();
        services.AddScoped<Auth.ILoginAttemptTracker, Auth.LoginAttemptTracker>();
        return services;
    }

    // سایر متدهای Add*Module در فازهای بعدی تکمیل می‌شوند
    // فعلاً پیاده‌سازی خالی دارند تا در فازهای بعدی پر شوند

    public static IServiceCollection AddStoreInfoModule(this IServiceCollection services)
    {
        services.AddScoped<StoreInfo.IStoreInfoService, StoreInfo.StoreInfoService>();
        return services;
    }

    public static IServiceCollection AddProductsModule(this IServiceCollection services)
    {
        services.AddScoped<Products.IProductService, Products.ProductService>();
        services.AddScoped<Products.IUnitService, Products.UnitService>();
        return services;
    }

    public static IServiceCollection AddInventoryModule(this IServiceCollection services)
    {
        services.AddScoped<Inventory.IInventoryService, Inventory.InventoryService>();
        return services;
    }

    public static IServiceCollection AddInvoicesModule(this IServiceCollection services)
    {
        services.AddScoped<Invoices.IInvoiceService, Invoices.InvoiceService>();
        services.AddScoped<Invoices.ICheckService, Invoices.CheckService>();
        services.AddScoped<Invoices.IInvoiceNumberGenerator, Invoices.InvoiceNumberGenerator>();
        return services;
    }

    public static IServiceCollection AddCustomersModule(this IServiceCollection services)
    {
        services.AddScoped<Customers.ICustomerService, Customers.CustomerService>();
        return services;
    }

    public static IServiceCollection AddReturnsModule(this IServiceCollection services)
    {
        services.AddScoped<Returns.IReturnService, Returns.ReturnService>();
        return services;
    }

    public static IServiceCollection AddFinanceModule(this IServiceCollection services)
    {
        services.AddScoped<Finance.IIncomeService, Finance.IncomeService>();
        services.AddScoped<Finance.IExpenseService, Finance.ExpenseService>();
        services.AddScoped<Finance.IBalanceService, Finance.BalanceService>();
        return services;
    }

    public static IServiceCollection AddReportsModule(this IServiceCollection services)
    {
        services.AddScoped<Reports.IDebtorsReportService, Reports.DebtorsReportService>();
        services.AddScoped<Reports.IActivityReportService, Reports.ActivityReportService>();
        return services;
    }

    public static IServiceCollection AddBackupModule(this IServiceCollection services)
    {
        services.AddScoped<Backup.IBackupService, Backup.BackupService>();
        return services;
    }

    public static IServiceCollection AddMessagingModule(this IServiceCollection services)
    {
        services.AddScoped<Messaging.ISmsService, Messaging.SmsService>();
        services.AddScoped<Messaging.IMessengerService, Messaging.MessengerService>();
        return services;
    }
    public static IServiceCollection AddDashboardModule(this IServiceCollection services)
    {
        services.AddScoped<Dashboard.IDashboardService, Dashboard.DashboardService>();
        return services;
    }

    public static IServiceCollection AddSplashModule(this IServiceCollection services)
    {
        services.AddSingleton<Splash.ISplashService, Splash.SplashService>();
        return services;
    }

    /// <summary>
    /// ثبت ماژول جستجوی سراسری (فاز ۸)
    /// </summary>
    public static IServiceCollection AddSearchModule(this IServiceCollection services)
    {
        services.AddScoped<Search.IGlobalSearchService, Search.GlobalSearchService>();
        return services;
    }
}
