using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Modules.Dashboard;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using SkiaSharp;

namespace Kakh.App.Views.Dashboard;

/// <summary>
/// داشبورد اصلی
/// - کارت‌های خلاصه (تراز، فروش امروز، بدهکاران، چک‌های در جریان)
/// - نمودار دایره‌ای توزیع فروش بر اساس کالا
/// - هشدارها: بدهکاران، کمبود موجودی، پرفروش‌ترین، چک‌های سررسید، آخرین حرکت‌ها
/// - انتخاب بازه: روزانه/هفتگی/ماهانه/سالیانه
///
/// هر هشدار حداکثر ۳ مورد نشان می‌دهد.
/// با کلیک روی «مشاهده بیشتر»، صفحه مربوطه باز می‌شود.
/// </summary>
public partial class DashboardView : UserControl
{
    private readonly IDashboardService? _dashboardService;
    private readonly IPersianCalendarService _calendar;

    public DashboardView() : this(null, new PersianCalendarService())
    {
    }

    public DashboardView(IDashboardService? dashboardService, IPersianCalendarService calendar)
    {
        InitializeComponent();
        _dashboardService = dashboardService;
        _calendar = calendar;
        Loaded += DashboardView_Loaded;
    }

    private async void DashboardView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            await LoadStatsAsync();
            await LoadChartAsync();
            await LoadAlertsAsync();
        }
        catch (Exception ex)
        {
            // در صورت خطا، نمونه اولیه نمایش داده می‌شود
            System.Diagnostics.Debug.WriteLine($"Dashboard load error: {ex.Message}");
        }
    }

    private async Task LoadStatsAsync()
    {
        if (_dashboardService == null)
        {
            // نمونه اولیه
            BalanceAmountText.Text = AmountFormatter.FormatWithCurrency(4_300_000);
            BalanceStatusText.Text = "مثبت (سبز)";
            TodaySalesText.Text = AmountFormatter.FormatWithCurrency(2_500_000);
            TodayInvoicesCountText.Text = $"{PersianDate.ToPersianDigits(3)} فاکتور";
            DebtorsCountText.Text = $"{PersianDate.ToPersianDigits(2)} مشتری";
            TotalDebtText.Text = AmountFormatter.FormatWithCurrency(17_500_000);
            PendingChecksCountText.Text = $"{PersianDate.ToPersianDigits(4)} چک";
            PendingChecksAmountText.Text = AmountFormatter.FormatWithCurrency(8_200_000);
            return;
        }

        var stats = await _dashboardService.GetStatsAsync();
        var balance = await _dashboardService.GetTodayBalanceAsync();

        BalanceAmountText.Text = AmountFormatter.FormatWithCurrency((long)balance);
        BalanceStatusText.Text = balance > 0 ? "مثبت" : balance < 0 ? "منفی" : "صفر";
        TodaySalesText.Text = AmountFormatter.FormatWithCurrency(stats.TodaySales);
        TodayInvoicesCountText.Text = $"{PersianDate.ToPersianDigits(stats.TotalInvoicesToday)} فاکتور";
        DebtorsCountText.Text = $"{PersianDate.ToPersianDigits(stats.TotalDebtors)} مشتری";
        TotalDebtText.Text = AmountFormatter.FormatWithCurrency(stats.TotalDebt);
        PendingChecksCountText.Text = $"{PersianDate.ToPersianDigits(stats.PendingChecks)} چک";
        PendingChecksAmountText.Text = AmountFormatter.FormatWithCurrency(stats.PendingChecksAmount);
    }

    /// <summary>
    /// بارگذاری نمودار دایره‌ای توزیع فروش بر اساس کالا
    /// </summary>
    private async Task LoadChartAsync()
    {
        var today = _calendar.NowInTehranAsPersianDate();

        List<PieChartSegment> segments;

        if (_dashboardService == null)
        {
            segments = new List<PieChartSegment>
            {
                new() { Label = "سنگ تراورتن", Value = 12000000, Color = "#D4AF37" },
                new() { Label = "سنگ گرانیت", Value = 8500000, Color = "#B8860B" },
                new() { Label = "سنگ مرمر", Value = 5800000, Color = "#CD7F32" },
                new() { Label = "گلدانی سنگی", Value = 2200000, Color = "#8B7355" }
            };
        }
        else
        {
            var data = await _dashboardService.GetSalesByProductCategoryAsync(today.Year, today.Month);
            segments = data.ToList();
            if (segments.Count == 0)
            {
                // اگر داده‌ای نبود، نمودار خالی
                SalesPieChart.Series = Array.Empty<ISeries>();
                return;
            }
        }

        // ساخت series برای LiveCharts2
        var series = segments.Select(s => new PieSeries<double>
        {
            Values = new[] { s.Value },
            Name = s.Label,
            Fill = new SkiaSharp.SolidColorBrush(ParseColor(s.Color)),
            Stroke = new SkiaSharp.SolidColorBrush(SKColors.Transparent),
            StrokeThickness = 0,
            DataLabelsPaint = new SkiaSharp.SolidColorBrush(SKColors.White),
            DataLabelsSize = 12,
            DataLabelsPosition = LiveChartsCore.Measure.PolarLabelsPosition.Middle,
            DataLabelsFormatter = point => $"{s.Label}: {AmountFormatter.Format((long)s.Value)}"
        }).ToArray();

        SalesPieChart.Series = series;
    }

    private static SKColor ParseColor(string hex)
    {
        try
        {
            var cleaned = hex.TrimStart('#');
            byte r = byte.Parse(cleaned.Substring(0, 2), System.Globalization.NumberStyles.HexNumber);
            byte g = byte.Parse(cleaned.Substring(2, 2), System.Globalization.NumberStyles.HexNumber);
            byte b = byte.Parse(cleaned.Substring(4, 2), System.Globalization.NumberStyles.HexNumber);
            return new SKColor(r, g, b);
        }
        catch
        {
            return new SKColor(0xD4, 0xAF, 0x37); // طلایی پیش‌فرض
        }
    }

    private async Task LoadAlertsAsync()
    {
        List<DashboardAlert> alerts;

        if (_dashboardService == null)
        {
            alerts = GetSampleAlerts();
        }
        else
        {
            alerts = await _dashboardService.GetAllAlertsAsync(3);
        }

        AlertsContainer.ItemsSource = alerts;
    }

    private void PeriodCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        LoadAsync();
    }

    private void ViewMoreBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var alertType = btn.Tag?.ToString();

        // هدایت به صفحه مربوطه
        var mainWindow = Window.GetWindow(this) as MainWindow;
        if (mainWindow == null) return;

        switch (alertType)
        {
            case "debtors":
                // هدایت به منوی گزارش بدهکاران
                MessageBox.Show("هدایت به منوی «گزارش بدهکاران»", "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);
                break;
            case "low_stock":
                MessageBox.Show("هدایت به منوی «کالاها و واحدها»", "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);
                break;
            case "top_selling":
            case "least_selling":
                MessageBox.Show("نمایش همه پرفروش‌ترین/کم‌فروش‌ترین محصولات", "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);
                break;
            case "preorder":
                MessageBox.Show("هدایت به منوی «فاکتورها» (فیلتر پیش‌خرید)", "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);
                break;
            case "upcoming_checks":
                MessageBox.Show("نمایش همه چک‌های سررسید نزدیک", "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);
                break;
            case "latest_movements":
                MessageBox.Show("هدایت به منوی «ورود و خروج انبار»", "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);
                break;
        }
    }

    private List<DashboardAlert> GetSampleAlerts()
    {
        return new List<DashboardAlert>
        {
            new()
            {
                AlertType = "debtors",
                Title = "آخرین مشتریان بدهکار",
                Color = "#FFC107",
                Icon = "💰",
                TotalCount = 5,
                Items = new List<AlertItem>
                {
                    new() { Id = 1, DisplayText = "حسین رضایی", AmountDisplay = "۱۲٬۵۰۰٬۰۰۰ ریال", Details = "۵ فاکتور" },
                    new() { Id = 2, DisplayText = "علی محمدی", AmountDisplay = "۵٬۰۰۰٬۰۰۰ ریال", Details = "۳ فاکتور" },
                    new() { Id = 3, DisplayText = "محمد حسینی", AmountDisplay = "۱٬۸۰۰٬۰۰۰ ریال", Details = "۱ فاکتور" }
                }
            },
            new()
            {
                AlertType = "low_stock",
                Title = "کمبود موجودی کالاها",
                Color = "#D32F2F",
                Icon = "📦",
                TotalCount = 3,
                Items = new List<AlertItem>
                {
                    new() { Id = 2, DisplayText = "سنگ گرانیت خراسانی", AmountDisplay = "موجودی: ۸", Details = "حداقل: ۱۵ متر مربع" },
                    new() { Id = 3, DisplayText = "سنگ مرمر نیشابور", AmountDisplay = "موجودی: ۰", Details = "حداقل: ۱۰ متر مربع" }
                }
            },
            new()
            {
                AlertType = "top_selling",
                Title = "پرفروش‌ترین محصولات ماه",
                Color = "#4CAF50",
                Icon = "🏆",
                TotalCount = 3,
                Items = new List<AlertItem>
                {
                    new() { Id = 1, DisplayText = "سنگ تراورتن عباس‌آبادی", AmountDisplay = "۲۵۰ متر مربع", Details = "" },
                    new() { Id = 2, DisplayText = "گلدانی سنگی بزرگ", AmountDisplay = "۴۵ عدد", Details = "" }
                }
            },
            new()
            {
                AlertType = "latest_movements",
                Title = "آخرین ورود و خروج اقلام (امروز)",
                Color = "#607D8B",
                Icon = "🔄",
                TotalCount = 3,
                Items = new List<AlertItem>
                {
                    new() { Id = 1, DisplayText = "سنگ تراورتن", AmountDisplay = "۲۰ متر", Details = "↑ خروج — فاکتور 001-..." },
                    new() { Id = 2, DisplayText = "سنگ گرانیت", AmountDisplay = "۸ متر", Details = "↓ ورود — برگشت فاکتور" }
                }
            }
        };
    }
}
