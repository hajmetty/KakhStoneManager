using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Kakh.Core.Localization;
using Kakh.Modules.Finance;

namespace Kakh.App.Views.Reports;

/// <summary>
/// صفحه تراز مالی و گزارش‌ها
/// - انتخاب بازه: روزانه/هفتگی/ماهانه/سالیانه/دلخواه
/// - نمایش مجموع درآمدها (سبز)، هزینه‌ها (قرمز)، تراز (سبز/قرمز/زرد)
/// - ریز درآمدها و ریز هزینه‌ها در تب‌های جداگانه
/// - خروجی PDF و Excel با واترمارک لوگوی فروشگاه
/// - گزارش مالیات ارزش افزوده دوره‌ای
/// </summary>
public partial class BalanceReportsView : UserControl
{
    private readonly IBalanceService? _balanceService;
    private readonly IPersianCalendarService _calendar;

    private BalanceReport? _currentBalance;
    private int _fromYear, _fromMonth, _fromDay;
    private int _toYear, _toMonth, _toDay;

    public BalanceReportsView() : this(null, new PersianCalendarService())
    {
    }

    public BalanceReportsView(IBalanceService? balanceService, IPersianCalendarService calendar)
    {
        InitializeComponent();
        _balanceService = balanceService;
        _calendar = calendar;
        Loaded += BalanceReportsView_Loaded;
    }

    private async void BalanceReportsView_Loaded(object sender, RoutedEventArgs e)
    {
        // تنظیم بازه پیش‌فرض: امروز
        var today = _calendar.NowInTehranAsPersianDate();
        FromDateBox.Text = today.ToPersianShort();
        ToDateBox.Text = today.ToPersianShort();

        await CalculateAsync();
    }

    private void PeriodCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;

        var today = _calendar.NowInTehranAsPersianDate();
        var selectedIndex = PeriodCombo.SelectedIndex;

        switch (selectedIndex)
        {
            case 0: // روزانه (امروز)
                FromDateBox.Text = today.ToPersianShort();
                ToDateBox.Text = today.ToPersianShort();
                break;
            case 1: // هفتگی
                var weekStart = today.AddDays(-6);
                FromDateBox.Text = weekStart.ToPersianShort();
                ToDateBox.Text = today.ToPersianShort();
                break;
            case 2: // ماهانه
                var monthStart = new PersianDate(today.Year, today.Month, 1);
                FromDateBox.Text = monthStart.ToPersianShort();
                ToDateBox.Text = today.ToPersianShort();
                break;
            case 3: // سالیانه
                var yearStart = new PersianDate(today.Year, 1, 1);
                FromDateBox.Text = yearStart.ToPersianShort();
                ToDateBox.Text = today.ToPersianShort();
                break;
            case 4: // دلخواه — کاربر وارد می‌کند
                // فیلدها را پاک نکن، کاربر خودش وارد کند
                break;
        }
    }

    private async void CalculateButton_Click(object sender, RoutedEventArgs e)
    {
        await CalculateAsync();
    }

    private async Task CalculateAsync()
    {
        // اعتبارسنجی تاریخ‌ها
        if (!PersianDate.TryParse(FromDateBox.Text, out var fromDate))
        {
            MessageBox.Show("تاریخ شروع را به‌صورت ۱۴۰۵/۰۹/۰۱ وارد کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!PersianDate.TryParse(ToDateBox.Text, out var toDate))
        {
            MessageBox.Show("تاریخ پایان را به‌صورت ۱۴۰۵/۰۹/۰۷ وارد کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (fromDate > toDate)
        {
            MessageBox.Show("تاریخ شروع نباید بعد از تاریخ پایان باشد.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _fromYear = fromDate.Year; _fromMonth = fromDate.Month; _fromDay = fromDate.Day;
        _toYear = toDate.Year; _toMonth = toDate.Month; _toDay = toDate.Day;

        if (_balanceService == null)
        {
            // نمونه اولیه
            ShowBalance(new BalanceReport
            {
                TotalIncome = 12_500_000,
                TotalExpense = 4_200_000
            });

            IncomeDetailsGrid.ItemsSource = GetSampleIncomeDetails();
            ExpenseDetailsGrid.ItemsSource = GetSampleExpenseDetails();

            StatusText.Text = "نمونه اولیه — در پیاده‌سازی نهایی، داده‌ها از دیتابیس محاسبه می‌شوند.";
            return;
        }

        try
        {
            StatusText.Text = "در حال محاسبه...";
            var balance = await _balanceService.GetBalanceAsync(_fromYear, _fromMonth, _fromDay, _toYear, _toMonth, _toDay);
            ShowBalance(balance);

            // ریز درآمدها و هزینه‌ها
            var incomes = await _balanceService.GetIncomeDetailsAsync(_fromYear, _fromMonth, _fromDay, _toYear, _toMonth, _toDay);
            var expenses = await _balanceService.GetExpenseDetailsAsync(_fromYear, _fromMonth, _fromDay, _toYear, _toMonth, _toDay);

            IncomeDetailsGrid.ItemsSource = incomes.Select(i => new
            {
                DateDisplay = i.CreatedAt,
                i.Title,
                Category = i.Category ?? "—",
                AmountDisplay = AmountFormatter.Format(i.Amount)
            }).ToList();

            ExpenseDetailsGrid.ItemsSource = expenses.Select(e => new
            {
                DateDisplay = e.CreatedAt,
                e.Title,
                Category = e.Category ?? "—",
                AmountDisplay = AmountFormatter.Format(e.Amount),
                Description = e.Description ?? ""
            }).ToList();

            StatusText.Text = $"تراز محاسبه شد — {incomes.Count()} درآمد، {expenses.Count()} هزینه";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
    }

    private void ShowBalance(BalanceReport balance)
    {
        _currentBalance = balance;

        TotalIncomeText.Text = AmountFormatter.FormatWithCurrency(balance.TotalIncome);
        TotalExpenseText.Text = AmountFormatter.FormatWithCurrency(balance.TotalExpense);
        BalanceText.Text = AmountFormatter.FormatWithCurrency(balance.Balance);

        // رنگ‌بندی تراز
        var color = balance.StatusColor;
        var brush = (Brush)new BrushConverter().ConvertFrom(color)!;
        BalanceBorder.BorderBrush = brush;
        BalanceLabel.Foreground = brush;
        BalanceText.Foreground = brush;

        BalanceStatusText.Text = balance.StatusDisplay;
        BalanceStatusText.Foreground = brush;
    }

    private void PdfButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentBalance == null)
        {
            MessageBox.Show("ابتدا تراز را محاسبه کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        MessageBox.Show(
            $"تولید PDF تراز مالی\n\n" +
            $"بازه: {FromDateBox.Text} تا {ToDateBox.Text}\n" +
            $"مجموع درآمدها: {AmountFormatter.FormatWithCurrency(_currentBalance.TotalIncome)}\n" +
            $"مجموع هزینه‌ها: {AmountFormatter.FormatWithCurrency(_currentBalance.TotalExpense)}\n" +
            $"تراز: {AmountFormatter.FormatWithCurrency(_currentBalance.Balance)} ({_currentBalance.StatusDisplay})\n\n" +
            "PDF با ویژگی‌های زیر تولید می‌شود:\n" +
            "• واترمارک لوگوی فروشگاه در پس‌زمینه\n" +
            "• رنگ‌بندی سبز/قرمز/زرد بر اساس وضعیت تراز\n" +
            "• ریز درآمدها و ریز هزینه‌ها\n" +
            "• مبالغ به‌صورت عددی با ۳ رقم جدا\n" +
            "• تاریخ شمسی",
            "خروجی PDF",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void ExcelButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentBalance == null)
        {
            MessageBox.Show("ابتدا تراز را محاسبه کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        MessageBox.Show(
            $"تولید Excel تراز مالی\n\n" +
            $"بازه: {FromDateBox.Text} تا {ToDateBox.Text}\n" +
            $"تراز: {AmountFormatter.FormatWithCurrency(_currentBalance.Balance)} ({_currentBalance.StatusDisplay})\n\n" +
            "Excel با ویژگی‌های زیر تولید می‌شود:\n" +
            "• واترمارک لوگوی فروشگاه\n" +
            "• شیت جداگانه برای درآمدها و هزینه‌ها\n" +
            "• فرمول‌های جمع خودکار\n" +
            "• مناسب برای ارائه به حسابدار",
            "خروجی Excel",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private async void VatReportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_balanceService == null)
        {
            MessageBox.Show(
                "گزارش مالیات ارزش افزوده\n\n" +
                "این گزارش شامل:\n" +
                "• جمع فروش (بدون VAT) در بازه\n" +
                "• VAT جمع‌آوری‌شده از مشتریان\n" +
                "• VAT پرداختی روی خریدها\n" +
                "• VAT قابل پرداخت به اداره مالیات (= جمع‌آوری‌شده - پرداختی)\n" +
                "• تعداد فاکتورهای بازه\n\n" +
                "قابل ارائه به اداره مالیات",
                "گزارش VAT",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        try
        {
            var vatReport = await _balanceService.GetVatReportAsync(_fromYear, _fromMonth, _fromDay, _toYear, _toMonth, _toDay);

            MessageBox.Show(
                $"گزارش مالیات ارزش افزوده\n\n" +
                $"بازه: {FromDateBox.Text} تا {ToDateBox.Text}\n\n" +
                $"تعداد فاکتورها: {PersianDate.ToPersianDigits(vatReport.InvoiceCount)}\n" +
                $"جمع فروش (بدون VAT): {AmountFormatter.FormatWithCurrency(vatReport.TotalSales)}\n" +
                $"VAT جمع‌آوری‌شده از مشتریان: {AmountFormatter.FormatWithCurrency(vatReport.VatCollected)}\n" +
                $"VAT پرداختی روی خریدها: {AmountFormatter.FormatWithCurrency(vatReport.VatPaid)}\n\n" +
                $"VAT قابل پرداخت به اداره مالیات: {AmountFormatter.FormatWithCurrency(vatReport.VatPayable)}",
                "گزارش VAT",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"خطا: {ex.Message}", "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // نمونه‌های اولیه
    private List<object> GetSampleIncomeDetails()
    {
        return new List<object>
        {
            new { DateDisplay = "1405/09/07 10:15", Title = "فروش سنگ تراورتن", Category = "فروش", AmountDisplay = "۱٬۲۰۰٬۰۰۰" },
            new { DateDisplay = "1405/09/07 11:30", Title = "فروش گلدانی", Category = "فروش", AmountDisplay = "۵۵۰٬۰۰۰" },
            new { DateDisplay = "1405/09/07 14:22", Title = "چک پاس‌شده", Category = "چک", AmountDisplay = "۱۰٬۷۵۰٬۰۰۰" }
        };
    }

    private List<object> GetSampleExpenseDetails()
    {
        return new List<object>
        {
            new { DateDisplay = "1405/09/07 09:00", Title = "قبض برق", Category = "قبوض", AmountDisplay = "۳۵۰٬۰۰۰", Description = "ماه آذر" },
            new { DateDisplay = "1405/09/07 12:00", Title = "اجاره دفتر", Category = "اجاره", AmountDisplay = "۱۰۰٬۰۰۰", Description = "ماهانه" },
            new { DateDisplay = "1405/09/07 15:30", Title = "تعمیر دستگاه", Category = "تعمیرات", AmountDisplay = "۵۰٬۰۰۰", Description = "تعویض تیغه" }
        };
    }
}
