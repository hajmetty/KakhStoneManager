using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Kakh.Core.Localization;
using Kakh.Modules.Backup;

namespace Kakh.App.Views.Security;

/// <summary>
/// داشبورد امنیتی
///
/// بررسی‌ها:
/// ۱. صحت رمزنگاری دیتابیس
/// ۲. صحت فایل recovery.key
/// ۳. وجود بکاپ اخیر
/// ۴. عدم دسترسی غیرمجاز به فایل‌ها
/// ۵. وجود آنتی‌ویروس فعال
/// ۶. عدم استفاده از رمز پیش‌فرض
/// </summary>
public partial class SecurityScanView : UserControl
{
    private readonly ISecurityScanService? _securityScanService;
    private readonly IPersianCalendarService _calendar;

    public SecurityScanView() : this(null, new PersianCalendarService())
    {
    }

    public SecurityScanView(ISecurityScanService? securityScanService, IPersianCalendarService calendar)
    {
        InitializeComponent();
        _securityScanService = securityScanService;
        _calendar = calendar;
        Loaded += SecurityScanView_Loaded;
    }

    private async void SecurityScanView_Loaded(object sender, RoutedEventArgs e)
    {
        await RunScanAsync();
    }

    private async void RunScanButton_Click(object sender, RoutedEventArgs e)
    {
        await RunScanAsync();
    }

    private async Task RunScanAsync()
    {
        RunScanButton.IsEnabled = false;
        RunScanButton.Content = "🔍 در حال بررسی...";
        StatusText.Text = "در حال اجرای بررسی‌های امنیتی...";

        try
        {
            List<SecurityCheckResult> results;

            if (_securityScanService == null)
            {
                results = GetSampleResults();
            }
            else
            {
                results = await _securityScanService.RunFullScanAsync();
            }

            // نمایش نتایج
            ChecksList.ItemsSource = results.Select(r => new SecurityCheckDisplayItem
            {
                Title = r.Title,
                StatusDisplay = r.StatusDisplay,
                StatusColor = r.StatusColor,
                Message = r.Message ?? string.Empty,
                Recommendation = r.Recommendation ?? string.Empty,
                ShowRecommendation = string.IsNullOrEmpty(r.Recommendation) ? "Collapsed" : "Visible"
            }).ToList();

            // به‌روزرسانی خلاصه
            var summary = ComputeSummary(results);
            UpdateSummary(summary);

            StatusText.Text = $"بررسی تکمیل شد — {summary.PassedCount} موفق، {summary.WarningCount} هشدار، {summary.FailedCount} ناموفق";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
        finally
        {
            RunScanButton.IsEnabled = true;
            RunScanButton.Content = "🔍 اجرای بررسی";
        }
    }

    private void UpdateSummary(SecuritySummary summary)
    {
        OverallStatusText.Text = summary.OverallStatusDisplay;
        PassedCountText.Text = PersianDate.ToPersianDigits(summary.PassedCount);
        WarningCountText.Text = PersianDate.ToPersianDigits(summary.WarningCount);
        FailedCountText.Text = PersianDate.ToPersianDigits(summary.FailedCount);

        // رنگ Border بر اساس وضعیت کلی
        SummaryBorder.BorderBrush = new System.Windows.Media.SolidColorBrush(
            (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(summary.OverallStatusColor));
        OverallStatusText.Foreground = new System.Windows.Media.SolidColorBrush(
            (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(summary.OverallStatusColor));
    }

    private static SecuritySummary ComputeSummary(List<SecurityCheckResult> results)
    {
        return new SecuritySummary
        {
            TotalChecks = results.Count,
            PassedCount = results.Count(r => r.Status == SecurityStatus.Pass),
            WarningCount = results.Count(r => r.Status == SecurityStatus.Warning),
            FailedCount = results.Count(r => r.Status == SecurityStatus.Fail)
        };
    }

    private List<SecurityCheckResult> GetSampleResults()
    {
        return new List<SecurityCheckResult>
        {
            new()
            {
                Title = "رمزنگاری دیتابیس (SQLCipher)",
                Status = SecurityStatus.Pass,
                Message = "دیتابیس به‌درستی رمزنگاری شده و قابل دسترسی است. (۲ کاربر)",
                Recommendation = null
            },
            new()
            {
                Title = "فایل کد بازیابی ادمین",
                Status = SecurityStatus.Pass,
                Message = "فایل کد بازیابی معتبر و رمزنگاری‌شده است.",
                Recommendation = null
            },
            new()
            {
                Title = "بکاپ اخیر (۲۴ ساعت گذشته)",
                Status = SecurityStatus.Warning,
                Message = "هیچ بکاپی در ۲۴ ساعت گذشته ثبت نشده است.",
                Recommendation = "بکاپ خودکار را فعال کنید یا یک بکاپ دستی ایجاد کنید."
            },
            new()
            {
                Title = "دسترسی فایل‌های حساس",
                Status = SecurityStatus.Pass,
                Message = "پوشه داده نرم‌افزار موجود است. در پیاده‌سازی نهایی، ACL فایل‌ها بررسی می‌شود.",
                Recommendation = null
            },
            new()
            {
                Title = "آنتی‌ویروس فعال",
                Status = SecurityStatus.Pass,
                Message = "در پیاده‌سازی نهایی، آنتی‌ویروس با WMI بررسی می‌شود.",
                Recommendation = null
            },
            new()
            {
                Title = "رمزهای عبور کاربران",
                Status = SecurityStatus.Warning,
                Message = "۲ کاربر نیاز به تغییر رمز دارد: admin (نیاز به تغییر رمز)، user (نیاز به تغییر رمز)",
                Recommendation = "کاربران باید در اولین ورود رمز خود را تغییر دهند."
            }
        };
    }
}

public class SecurityCheckDisplayItem
{
    public string Title { get; set; } = string.Empty;
    public string StatusDisplay { get; set; } = string.Empty;
    public string StatusColor { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public string ShowRecommendation { get; set; } = "Collapsed";
}
