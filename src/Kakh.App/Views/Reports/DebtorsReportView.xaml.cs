using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Modules.Reports;

namespace Kakh.App.Views.Reports;

/// <summary>
/// صفحه گزارش بدهکاران
/// - نام مشتری، موبایل، تعداد فاکتور، مبلغ بدهی
/// - جمع کل بدهکاران
/// - خروجی PDF/Excel
/// </summary>
public partial class DebtorsReportView : UserControl
{
    private readonly IDebtorsReportService? _debtorsReportService;
    private readonly IPersianCalendarService _calendar;

    public DebtorsReportView() : this(null, new PersianCalendarService())
    {
    }

    public DebtorsReportView(IDebtorsReportService? debtorsReportService, IPersianCalendarService calendar)
    {
        InitializeComponent();
        _debtorsReportService = debtorsReportService;
        _calendar = calendar;
        Loaded += DebtorsReportView_Loaded;
    }

    private async void DebtorsReportView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            if (_debtorsReportService == null)
            {
                // نمونه اولیه
                var sampleDebtors = new[]
                {
                    new { FirstName = "علی", LastName = "محمدی", Mobile = "09171111111", InvoiceCount = "۳", DebtDisplay = "۵٬۰۰۰٬۰۰۰ ریال" },
                    new { FirstName = "حسین", LastName = "رضایی", Mobile = "09173333333", InvoiceCount = "۵", DebtDisplay = "۱۲٬۵۰۰٬۰۰۰ ریال" },
                    new { FirstName = "محمد", LastName = "حسینی", Mobile = "09175555555", InvoiceCount = "۱", DebtDisplay = "۱٬۸۰۰٬۰۰۰ ریال" }
                };

                DebtorsDataGrid.ItemsSource = sampleDebtors;
                DebtorsCountText.Text = PersianDate.ToPersianDigits(sampleDebtors.Length);
                TotalDebtText.Text = AmountFormatter.FormatWithCurrency(19_300_000);
                StatusText.Text = "نمونه اولیه — در پیاده‌سازی نهایی، داده‌ها از دیتابیس بارگذاری می‌شوند.";
                return;
            }

            var debtors = await _debtorsReportService.GetDebtorsAsync();
            DebtorsDataGrid.ItemsSource = debtors;

            var count = await _debtorsReportService.GetDebtorsCountAsync();
            var totalDebt = await _debtorsReportService.GetTotalDebtAsync();

            DebtorsCountText.Text = PersianDate.ToPersianDigits(count);
            TotalDebtText.Text = AmountFormatter.FormatWithCurrency(totalDebt);

            StatusText.Text = $"{count} بدهکار بارگذاری شد.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        LoadAsync();
    }

    private void PdfButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "تولید PDF گزارش بدهکاران\n\n" +
            "PDF شامل:\n" +
            "• واترمارک لوگوی فروشگاه\n" +
            "• جدول بدهکاران با نام، موبایل، تعداد فاکتور، مبلغ بدهی\n" +
            "• جمع کل بدهکاران در انتها\n" +
            "• تاریخ تولید گزارش",
            "خروجی PDF",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void ExcelButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "تولید Excel گزارش بدهکاران\n\n" +
            "Excel با واترمارک لوگوی فروشگاه — مناسب برای پیگیری و ردیابی.",
            "خروجی Excel",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }
}
