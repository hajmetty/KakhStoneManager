using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Modules.Returns;

namespace Kakh.App.Views.Invoices;

/// <summary>
/// صفحه برگشت از فروش
/// - لیست همه برگشت‌ها
/// - ثبت برگشت جدید (انتخاب فاکتور + اقلام برگشتی + علت)
/// - مشاهده جزئیات برگشت
///
/// نکات:
/// - ثبت برگشت باعث افزایش خودکار موجودی انبار می‌شود
/// - مبلغ برگشتی به‌عنوان هزینه (refund) ثبت می‌شود
/// - بدهی مشتری در صورت لزوم به‌روز می‌شود
/// </summary>
public partial class ReturnsView : UserControl
{
    private readonly IReturnService? _returnService;
    private readonly IPersianCalendarService _calendar;
    private readonly int _currentUserId;

    private List<ReturnDisplayItem> _allReturns = new();

    public ReturnsView() : this(null, new PersianCalendarService(), 0)
    {
    }

    public ReturnsView(IReturnService? returnService, IPersianCalendarService calendar, int currentUserId)
    {
        InitializeComponent();
        _returnService = returnService;
        _calendar = calendar;
        _currentUserId = currentUserId;
        Loaded += ReturnsView_Loaded;
    }

    private async void ReturnsView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadReturnsAsync();
    }

    private async Task LoadReturnsAsync()
    {
        try
        {
            if (_returnService == null)
            {
                _allReturns = GetSampleReturns();
                ReturnsDataGrid.ItemsSource = _allReturns;
                StatusText.Text = "نمونه اولیه — در پیاده‌سازی نهایی، برگشت‌ها از دیتابیس بارگذاری می‌شوند.";
                return;
            }

            var returns = await _returnService.GetAllAsync();
            _allReturns = returns.Select(MapToDisplay).ToList();
            ReturnsDataGrid.ItemsSource = _allReturns;
            StatusText.Text = $"{_allReturns.Count} برگشت بارگذاری شد.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
    }

    private static ReturnDisplayItem MapToDisplay(Kakh.Data.Entities.Return r)
    {
        return new ReturnDisplayItem
        {
            Id = r.Id,
            ReturnNumber = r.ReturnNumber,
            OriginalInvoiceNumber = r.OriginalInvoice?.InvoiceNumber ?? "—",
            CustomerName = r.Customer != null ? $"{r.Customer.FirstName} {r.Customer.LastName}" : "—",
            ReturnDate = r.ReturnDate,
            TotalAmount = r.TotalAmount,
            TotalDisplay = AmountFormatter.FormatWithCurrency(r.TotalAmount),
            Reason = r.Reason ?? string.Empty
        };
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var keyword = SearchBox.Text.Trim();
        if (string.IsNullOrEmpty(keyword))
        {
            ReturnsDataGrid.ItemsSource = _allReturns;
            return;
        }

        var lower = keyword.ToLower();
        var filtered = _allReturns
            .Where(r => r.ReturnNumber.ToLower().Contains(lower) ||
                        r.OriginalInvoiceNumber.ToLower().Contains(lower) ||
                        r.CustomerName.ToLower().Contains(lower) ||
                        r.Reason.ToLower().Contains(lower))
            .ToList();
        ReturnsDataGrid.ItemsSource = filtered;
        StatusText.Text = $"نتایج جستجو: {filtered.Count} برگشت";
    }

    private void NewReturnButton_Click(object sender, RoutedEventArgs e)
    {
        // در فاز بعدی: نمایش فرم انتخاب فاکتور و اقلام برگشتی
        MessageBox.Show(
            "ثبت برگشت جدید:\n\n" +
            "۱. انتخاب فاکتور اصلی از لیست\n" +
            "۲. انتخاب اقلام برگشتی و تعداد هر کدام\n" +
            "۳. وارد کردن علت برگشت\n\n" +
            "پس از ثبت:\n" +
            "• موجودی انبار به‌صورت خودکار به تعداد برگشتی افزایش می‌یابد\n" +
            "• تراکنش IN در انبار با علت «برگشت از فروش» ثبت می‌شود\n" +
            "• مبلغ برگشتی به‌عنوان هزینه (refund) در جدول Expenses ثبت می‌شود\n" +
            "• بدهی مشتری در صورت لزوم به‌روز می‌شود",
            "ثبت برگشت",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void ViewButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = ReturnsDataGrid.SelectedItem as ReturnDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک برگشت برای مشاهده انتخاب کنید.",
                "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        MessageBox.Show(
            $"جزئیات برگشت:\n\n" +
            $"شماره: {selected.ReturnNumber}\n" +
            $"فاکتور اصلی: {selected.OriginalInvoiceNumber}\n" +
            $"مشتری: {selected.CustomerName}\n" +
            $"تاریخ: {selected.ReturnDate}\n" +
            $"مبلغ برگشتی: {selected.TotalDisplay}\n" +
            $"علت: {selected.Reason}",
            "مشاهده برگشت",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private List<ReturnDisplayItem> GetSampleReturns()
    {
        return new List<ReturnDisplayItem>
        {
            new() { Id = 1, ReturnNumber = "RET-002-20-09-1405-1430",
                    OriginalInvoiceNumber = "002-20-09-1405",
                    CustomerName = "فاطمه احمدی",
                    ReturnDate = "1405/09/22",
                    TotalDisplay = "۲٬۰۰۰٬۰۰۰ ریال",
                    Reason = "انصراف مشتری از بخشی از خرید" },
            new() { Id = 2, ReturnNumber = "RET-001-20-09-1405-1130",
                    OriginalInvoiceNumber = "001-20-09-1405",
                    CustomerName = "علی محمدی",
                    ReturnDate = "1405/09/21",
                    TotalDisplay = "۱٬۲۰۰٬۰۰۰ ریال",
                    Reason = "کالای معیوب" }
        };
    }
}

public class ReturnDisplayItem
{
    public int Id { get; set; }
    public string ReturnNumber { get; set; } = string.Empty;
    public string OriginalInvoiceNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string ReturnDate { get; set; } = string.Empty;
    public long TotalAmount { get; set; }
    public string TotalDisplay { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}
