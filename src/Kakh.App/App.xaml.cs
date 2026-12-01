using System.IO;
using System.Windows;
using Kakh.App.Views.Splash;
using Kakh.Core.Configuration;
using Kakh.Core.Crypto;
using Kakh.Core.Licensing;
using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Context;
using Kakh.Data.Repositories;
using Kakh.Modules;
using Kakh.Modules.Auth;
using Kakh.Modules.Search;
using Kakh.Modules.Splash;
using Kakh.UI.Themes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace Kakh.App;

/// <summary>
/// نقطه ورود برنامه
/// - بارگذاری store.config.json
/// - تنظیم DI container با همه ماژول‌ها
/// - راه‌اندازی SQLCipher
/// - اجرای اسپلش (ویدیو + انیمیشن لوگو)
/// - بررسی وضعیت لایسنس
/// - ثبت SessionEnding برای تشخیص خروج غیرعادی ویندوز
/// - نمایش صفحه ورود
/// </summary>
public partial class App : Application
{
    private IServiceProvider? _services;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            await InitializeApplicationAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"خطا در راه‌اندازی نرم‌افزار:\n\n{ex.Message}\n\n{ex.StackTrace}",
                "خطای راه‌اندازی",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(1);
        }
    }

    private async Task InitializeApplicationAsync()
    {

        var appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "KakhStoneManager");
        Directory.CreateDirectory(appDataDir);

        var configPath = Path.Combine(AppContext.BaseDirectory, "store.config.json");
        var dbPath = Path.Combine(appDataDir, "data.kakh.db");
        var stateFilePath = Path.Combine(appDataDir, "license.state");
        var recoveryKeyFile = Path.Combine(appDataDir, "recovery.key");
        var auditLogFile = Path.Combine(appDataDir, "audit.log.enc");
        var lastSessionFile = Path.Combine(appDataDir, "last-session.json");

        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddDebug();
            builder.SetMinimumLevel(LogLevel.Information);
        });

        // Core services
        services.AddSingleton<IPersianCalendarService, PersianCalendarService>();
        services.AddSingleton<IAesCryptoProvider, AesCryptoProvider>();
        services.AddSingleton<ISha256Hasher, Sha256Hasher>();
        services.AddSingleton<IStoreConfigLoader>(sp =>
            new StoreConfigLoader(
                sp.GetRequiredService<ILogger<StoreConfigLoader>>(),
                configPath));

        // Load config
        var configLoader = new StoreConfigLoader(
            LoggerFactory.Create(b => b.AddConsole()).CreateLogger<StoreConfigLoader>(),
            configPath);
        var storeConfig = configLoader.Load();
        services.AddSingleton(storeConfig);

        // Licensing
        var licenseConfig = new LicenseConfig
        {
            TrialDays = storeConfig.License.TrialDays,
            ActivationCodeHash = storeConfig.License.ActivationCodeHash,
            RecoveryKeyFilePath = recoveryKeyFile
        };
        services.AddSingleton(licenseConfig);
        services.AddSingleton<ILicenseService>(sp => new LicenseService(
            sp.GetRequiredService<ISha256Hasher>(),
            sp.GetRequiredService<IAesCryptoProvider>(),
            sp.GetRequiredService<IPersianCalendarService>(),
            licenseConfig,
            stateFilePath));

        services.AddSingleton<IExitStatusReporter>(_ => new ExitStatusReporter(lastSessionFile));

        // Audit logging
        services.AddSingleton<IAuditLogger>(sp => new AuditLogger(
            sp.GetRequiredService<IAesCryptoProvider>(),
            sp.GetRequiredService<IPersianCalendarService>(),
            sp.GetRequiredService<ILogger<AuditLogger>>(),
            auditLogFile,
            "kakh-audit-key-2026",
            "audit-salt"));
        services.AddSingleton<IActivityLogger, ActivityLogger>();

        // Database
        var dbEncryptionKey = "kakh-db-encryption-key-2026";
        var connectionString = $"Data Source={dbPath};Password={dbEncryptionKey};";
        services.AddSingleton(dbPath);
        services.AddDbContext<KakhDbContext>(options => options.UseSqlite(connectionString));

        // Repositories
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();

        // ===== فاز ۲: ماژول‌ها =====
        services.AddKakhModules();

        // ===== فاز ۸: سرویس‌های UI =====
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddScoped<IGlobalSearchService, GlobalSearchService>();
        services.AddSingleton<ISplashService, SplashService>();

        _services = services.BuildServiceProvider();

        // ===== اجرای اسپلش (قبل از فرم ورود) =====
        // اسپلش شامل: ویدیوی ۴ ثانیه‌ای + انیمیشن لوگو + مهر لوکیشن
        // حداکثر مدت ۱۰ ثانیه
        try
        {
            var splashService = _services.GetRequiredService<ISplashService>();
            var splashConfig = splashService.GetConfig();
            var assetsValid = await Task.Run(() => splashService.ValidateAssetsAsync().Result);

            if (assetsValid)
            {
                var splashCompleted = false;
                var splashTcs = new TaskCompletionSource<bool>();

                // اجرای اسپلش در UI thread
                Dispatcher.Invoke(() =>
                {
                    splashService.ExecuteSplashAsync(null!, () =>
                    {
                        splashTcs.SetResult(true);
                        splashCompleted = true;
                    });
                });

                // انتظار برای تکمیل اسپلش (حداکثر ۱۲ ثانیه — ۲ ثانیه buffer)
                await Task.WhenAny(splashTcs.Task, Task.Delay(splashConfig.TotalDurationSeconds * 1000 + 2000));
            }
        }
        catch (Exception ex)
        {
            // اگر اسپلش خطا داد، ادامه می‌دهیم
            System.Diagnostics.Debug.WriteLine($"Splash error: {ex.Message}");
        }

        // بررسی خروج غیرعادی قبلی
        var exitReporter = _services.GetRequiredService<IExitStatusReporter>();
        var previousExit = exitReporter.CheckPreviousExit();
        if (previousExit != null && previousExit.LastExitMode != ExitType.Normal)
        {
            ShowAbnormalExitWarning(previousExit);
        }

        // راه‌اندازی دیتابیس
        using (var scope = _services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<KakhDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<ISha256Hasher>();
            var calendar = scope.ServiceProvider.GetRequiredService<IPersianCalendarService>();
            await DbSeeder.SeedAsync(db, hasher, calendar);
        }

        // ===== درخواست مسیر بکاپ در اولین اجرا =====
        // اگر مسیر بکاپ در store.config.json خالی است یا در درایو ویندوز، از کاربر بپرس
        await PromptForBackupPathIfNeededAsync();

        // ===== ثبت SessionEnding برای تشخیص خروج غیرعادی ویندوز =====
        // این رویداد وقتی ویندوز Shut down یا Restart می‌شود، فراخوانی می‌گردد
        SystemEvents.SessionEnding += OnSessionEnding;

        // نمایش صفحه ورود
        using (var scope = _services.CreateScope())
        {
            var userService = scope.ServiceProvider.GetRequiredService<IUserService>();
            var loginView = new Views.Auth.LoginView(userService);
            if (loginView.ShowDialog() != true)
            {
                // اگر ورود ناموفق یا انصراف، خروج از برنامه
                Shutdown(0);
                return;
            }

            // بررسی آیا کاربر مجبور به تغییر رمز است
            var currentUser = userService.CurrentUser;
            if (currentUser != null && currentUser.MustChangePassword)
            {
                var passwordValidator = scope.ServiceProvider.GetRequiredService<IPasswordValidator>();
                var changePwdView = new Views.Auth.ChangePasswordView(userService, passwordValidator, currentUser.Id);
                if (changePwdView.ShowDialog() != true)
                {
                    Shutdown(0);
                    return;
                }
            }
        }

        // نمایش پنجره اصلی
        var mainWindow = new Views.MainWindow();

        // تزریق سرویس‌های تم، جستجوی سراسری و لایسنس
        using (var scope = _services.CreateScope())
        {
            var themeService = scope.ServiceProvider.GetRequiredService<IThemeService>();
            var searchService = scope.ServiceProvider.GetRequiredService<IGlobalSearchService>();
            var licenseService = scope.ServiceProvider.GetRequiredService<ILicenseService>();
            mainWindow.InitializeServices(themeService, searchService, licenseService);
        }

        mainWindow.Show();
    }

    /// <summary>
    /// هنگام Shut down یا Restart ویندوز، این رویداد فراخوانی می‌شود
    /// خروج را به‌عنوان غیرنرمال ثبت می‌کنیم تا در اجرای بعدی گزارش نمایش داده شود
    /// </summary>
    private void OnSessionEnding(object sender, SessionEndingEventArgs e)
    {
        if (_services == null) return;

        var exitReporter = _services.GetRequiredService<IExitStatusReporter>();
        var exitType = e.Reason switch
        {
            SessionEndReasons.Logoff => ExitType.Unknown,
            SessionEndReasons.SessionLock => ExitType.Unknown,
            SessionEndReasons.SessionLogoff => ExitType.Unknown,
            SessionEndReasons.SystemShutdown => ExitType.Shutdown,
            _ => ExitType.Unknown
        };
        exitReporter.MarkAbnormalExit(exitType);
    }

    private void ShowAbnormalExitWarning(ExitReport report)
    {
        var messageText = report.LastExitMode switch
        {
            ExitType.Shutdown => "خاموش شدن سیستم (Shut down)",
            ExitType.Restart => "ری‌استارت سیستم",
            ExitType.PowerOutage => "قطعی ناگهانی برق",
            ExitType.ProcessKilled => "بسته شدن اجباری نرم‌افزار",
            ExitType.ApplicationCrash => "خطای نرم‌افزار",
            ExitType.AntivirusInterrupted => "تداخل آنتی‌ویروس",
            ExitType.WindowsUpdate => "به‌روزرسانی ویندوز",
            _ => "علت نامشخص"
        };

        var lastExit = report.LastExitAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "نامشخص";

        // ۱. نمایش مودال تأیید
        var result = MessageBox.Show(
            $"نرم‌افزار در اجرای قبلی به‌صورت غیرعادی بسته شده است.\n\n" +
            $"علت: {messageText}\n" +
            $"زمان: {lastExit}\n\n" +
            $"همه اطلاعات به‌صورت خودکار در لحظه ذخیره شده‌اند.\n\n" +
            "آیا می‌خواهید گزارش فعالیت‌های اخیر را مشاهده کنید؟",
            "گزارش خروج غیرعادی",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information);

        // ۲. نمایش نوتیفیکیشن (غیر تهاجمی)
        // پس از بستن مودال، یک نوتیفیکیشن نیز نمایش داده می‌شود
        if (result == MessageBoxResult.Yes)
        {
            // در پیاده‌سازی نهایی: هدایت به منوی «گزارش فعالیت‌ها»
            NotificationService.Info(
                "گزارش خروج غیرعادی",
                $"علت: {messageText} — زمان: {lastExit}");
        }
        else
        {
            NotificationService.Info(
                "اطلاع",
                "خروج غیرعادی قبلی ثبت شد. همه اطلاعات امن هستند.");
        }
    }

    /// <summary>
    /// در اولین اجرا، اگر مسیر بکاپ خالی است یا در درایو ویندوز، از کاربر می‌پرسد
    /// </summary>
    private async Task PromptForBackupPathIfNeededAsync()
    {
        if (_services == null) return;

        using var scope = _services.CreateScope();
        var backupService = scope.ServiceProvider.GetRequiredService<Kakh.Modules.Backup.IBackupService>();
        var settings = await backupService.GetSettingsAsync();

        bool needsPrompt = false;
        string reason = "";

        if (string.IsNullOrWhiteSpace(settings.BackupPath))
        {
            needsPrompt = true;
            reason = "مسیر بکاپ هنوز تنظیم نشده است.";
        }
        else if (!await backupService.IsPathSafeAsync(settings.BackupPath))
        {
            needsPrompt = true;
            reason = "مسیر بکاپ فعلی در درایو ویندوز است که ناامن است.";
        }

        if (!needsPrompt) return;

        // نمایش مودال به کاربر
        await System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeAsync(() =>
        {
            var result = MessageBox.Show(
                $"{reason}\n\n" +
                "برای حفظ اطلاعات، لطفاً یک مسیر برای ذخیره بکاپ‌های روزانه انتخاب کنید.\n" +
                "⚠ این مسیر نباید در درایو ویندوز (معمولاً C:) باشد.\n" +
                "توصیه: یک درایو دیگر (مثل D:) یا یک فلش مموری.\n\n" +
                "آیا می‌خواهید اکنون مسیر را انتخاب کنید؟",
                "انتخاب مسیر بکاپ",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes) return;

            // باز کردن Folder Browser Dialog
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "انتخاب پوشه ذخیره بکاپ‌ها",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyComputer)
            };

            if (dialog.ShowDialog() == true)
            {
                var selectedPath = dialog.FolderName;

                // بررسی امن بودن مسیر
                var isSafe = backupService.IsPathSafeAsync(selectedPath).GetAwaiter().GetResult();
                if (!isSafe)
                {
                    MessageBox.Show(
                        "این مسیر در درایو ویندوز است و ناامن است.\n" +
                        "لطفاً مسیر دیگری انتخاب کنید.",
                        "خطا",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                // بررسی فضای کافی
                var (hasSpace, availableMB, message) = backupService.CheckDiskSpaceAsync(selectedPath).GetAwaiter().GetResult();
                if (!hasSpace)
                {
                    MessageBox.Show(message, "فضای کافی نیست", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // ذخیره مسیر
                settings.BackupPath = selectedPath;
                settings.AutoBackupEnabled = true;
                backupService.SaveSettingsAsync(0, settings).GetAwaiter().GetResult();

                MessageBox.Show(
                    $"مسیر بکاپ با موفقیت تنظیم شد:\n{selectedPath}\n\n" +
                    $"فضای موجود: {availableMB} MB\n" +
                    "بکاپ خودکار روزانه فعال شد.",
                    "موفق",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(
                    "می‌توانید بعداً از منوی «پشتیبان‌گیری» مسیر را تنظیم کنید.\n" +
                    "تا آن زمان، بکاپ در مسیر پیش‌فرض AppData ذخیره می‌شود (ناامن).",
                    "اطلاع",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // ثبت خروج نرمال
        if (_services != null)
        {
            var exitReporter = _services.GetRequiredService<IExitStatusReporter>();
            exitReporter.MarkNormalExit();
        }

        // حذف ثبت SessionEnding
        SystemEvents.SessionEnding -= OnSessionEnding;

        base.OnExit(e);
    }
}
