using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Modules.Reports;

namespace Kakh.App.Views.Reports;

/// <summary>
/// صفحه گزارش فعالیت‌ها
/// - تاریخ و ساعت
/// - نام کاربر (ادمین یا یوزر)
/// - عملیات انجام‌شده (شرح)
/// - فیلتر بر اساس کاربر
/// - جستجو در فعالیت‌ها
/// </summary>
public partial class ActivityLogView : UserControl
{
    private readonly IActivityReportService? _activityReportService;
    private readonly IPersianCalendarService _calendar;

    private List<ActivityDisplayItem> _allActivities = new();

    public ActivityLogView() : this(null, new PersianCalendarService())
    {
    }

    public ActivityLogView(IActivityReportService? activityReportService, IPersianCalendarService calendar)
    {
        InitializeComponent();
        _activityReportService = activityReportService;
        _calendar = calendar;
        Loaded += ActivityLogView_Loaded;
    }

    private async void ActivityLogView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            if (_activityReportService == null)
            {
                _allActivities = GetSampleActivities();
                ActivityDataGrid.ItemsSource = _allActivities;
                StatusText.Text = "نمونه اولیه — در پیاده‌سازی نهایی، فعالیت‌ها از AuditLogger بارگذاری می‌شوند.";
                return;
            }

            var activities = await _activityReportService.GetRecentAsync(500);
            _allActivities = activities.Select(MapToDisplay).ToList();
            ActivityDataGrid.ItemsSource = _allActivities;
            StatusText.Text = $"{_allActivities.Count} فعالیت بارگذاری شد.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
    }

    private static ActivityDisplayItem MapToDisplay(ActivityLogDisplayItem a)
    {
        return new ActivityDisplayItem
        {
            TimestampDisplay = a.TimestampDisplay,
            Username = a.Username,
            UserRole = a.UserRole,
            Action = GetActionDisplay(a.Action),
            Description = a.Description ?? string.Empty
        };
    }

    private static string GetActionDisplay(string action) => action switch
    {
        "Login" => "ورود",
        "Logout" => "خروج",
        "CreateInvoice" => "صدور فاکتور",
        "EditInvoice" => "ویرایش فاکتور",
        "VoidInvoice" => "ابطال فاکتور",
        "ReturnInvoice" => "برگشت از فروش",
        "CreateUser" => "ایجاد کاربر",
        "EditUser" => "ویرایش کاربر",
        "DeleteUser" => "حذف کاربر",
        "ChangePassword" => "تغییر رمز",
        "ResetUserPassword" => "تغییر رمز توسط ادمین",
        "ChangePermission" => "تغییر دسترسی",
        "AdjustInventory" => "تغییر موجودی",
        "BackupNow" => "بکاپ‌گیری",
        "Restore" => "بازگردانی",
        "ChangeSettings" => "تغییر تنظیمات",
        "ActivateLicense" => "فعال‌سازی لایسنس",
        "SendSms" => "ارسال پیامک",
        "SendToMessenger" => "ارسال به پیام‌رسان",
        "Other" => "سایر",
        _ => action
    };

    private void UserFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        ApplyFilter();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var keyword = SearchBox.Text.Trim();
        var selectedUserIndex = UserFilterCombo.SelectedIndex;

        var filtered = _allActivities.AsEnumerable();

        // فیلتر کاربر (در پیاده‌سازی نهایی)
        // اگر "همه کاربران" انتخاب شده باشد، فیلتر نمی‌شود

        if (!string.IsNullOrEmpty(keyword))
        {
            var lower = keyword.ToLower();
            filtered = filtered.Where(a => a.Action.ToLower().Contains(lower) ||
                                           a.Description.ToLower().Contains(lower) ||
                                           a.Username.ToLower().Contains(lower));
        }

        ActivityDataGrid.ItemsSource = filtered.ToList();
        StatusText.Text = $"{filtered.Count()} فعالیت نشان داده می‌شود.";
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        LoadAsync();
    }

    private List<ActivityDisplayItem> GetSampleActivities()
    {
        return new List<ActivityDisplayItem>
        {
            new() { TimestampDisplay = "1405/09/07 09:15:30", Username = "admin", UserRole = "ادمین",
                    Action = "ورود", Description = "ورود موفق" },
            new() { TimestampDisplay = "1405/09/07 10:15:00", Username = "admin", UserRole = "ادمین",
                    Action = "صدور فاکتور", Description = "صدور فاکتور 001-07-09-1405 برای مشتری علی محمدی" },
            new() { TimestampDisplay = "1405/09/07 10:16:00", Username = "admin", UserRole = "ادمین",
                    Action = "تغییر موجودی", Description = "خروج انبار: کالا='سنگ تراورتن' تعداد=20. موجودی: 150 → 130" },
            new() { TimestampDisplay = "1405/09/07 11:30:00", Username = "user", UserRole = "کاربر",
                    Action = "صدور فاکتور", Description = "صدور فاکتور 002-07-09-1405" },
            new() { TimestampDisplay = "1405/09/07 14:22:10", Username = "admin", UserRole = "ادمین",
                    Action = "ویرایش فاکتور", Description = "چک شماره 123456 پاس شد" },
            new() { TimestampDisplay = "1405/09/07 16:00:00", Username = "admin", UserRole = "ادمین",
                    Action = "تغییر تنظیمات", Description = "به‌روزرسانی اطلاعات فروشگاه" },
            new() { TimestampDisplay = "1405/09/07 18:30:00", Username = "admin", UserRole = "ادمین",
                    Action = "خروج", Description = "خروج از نرم‌افزار" }
        };
    }
}

public class ActivityDisplayItem
{
    public string TimestampDisplay { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string UserRole { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}
