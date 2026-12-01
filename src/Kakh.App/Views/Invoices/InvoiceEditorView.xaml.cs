using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Modules.Invoices;

namespace Kakh.App.Views.Invoices;

/// <summary>
/// فرم صدور فاکتور جدید
///
/// ویژگی‌ها:
/// - انتخاب مشتری از لیست (یا افزودن سریع)
/// - انتخاب تاریخ شمسی (دستی یا خودکار)
/// - افزودن اقلام با جستجوی عمیق کالا (با تایپ بخشی از نام/کد)
/// - محاسبه خودکار جمع کل، ارزش افزوده، مبلغ نهایی
/// - نمایش مبلغ به حروف فارسی به‌صورت زنده
/// - گزینه پیش‌خرید سفارشی (مهر سبز)
/// - توضیحات پرداخت
/// </summary>
public partial class InvoiceEditorView : Window
{
    private readonly IInvoiceService? _invoiceService;
    private readonly IPersianCalendarService _calendar;
    private readonly int _currentUserId;

    private List<InvoiceItemDisplayItem> _items = new();
    private List<ProductComboItem> _products = new();
    private List<CustomerComboItem> _customers = new();
    private const double DefaultVatPercent = 9.0;

    public int? CreatedInvoiceId { get; private set; }

    public InvoiceEditorView() : this(null, new PersianCalendarService(), 0)
    {
    }

    public InvoiceEditorView(IInvoiceService? invoiceService, IPersianCalendarService calendar, int currentUserId)
    {
        InitializeComponent();
        _invoiceService = invoiceService;
        _calendar = calendar;
        _currentUserId = currentUserId;
        Loaded += InvoiceEditorView_Loaded;
    }

    private async void InvoiceEditorView_Loaded(object sender, RoutedEventArgs e)
    {
        // تاریخ پیش‌فرض امروز شمسی
        DateBox.Text = _calendar.NowInTehranAsPersianDate().ToPersianShort();

        await LoadCustomersAsync();
        await LoadProductsAsync();
        UpdateTotals();
    }

    private async Task LoadCustomersAsync()
    {
        // در پیاده‌سازی نهایی از سرویس بارگذاری می‌شود
        _customers = new List<CustomerComboItem>
        {
            new() { Id = 1, DisplayText = "علی محمدی - 09171111111" },
            new() { Id = 2, DisplayText = "فاطمه احمدی - 09172222222" },
            new() { Id = 3, DisplayText = "حسین رضایی - 09173333333" },
            new() { Id = 4, DisplayText = "مریم کریمی" }
        };
        CustomerCombo.ItemsSource = _customers;
    }

    private async Task LoadProductsAsync()
    {
        _products = new List<ProductComboItem>
        {
            new() { Id = 1, Code = "TRV-001", Name = "سنگ تراورتن عباس‌آبادی", UnitName = "متر مربع", DefaultPrice = 1_200_000 },
            new() { Id = 2, Code = "GRN-002", Name = "سنگ گرانیت خراسانی", UnitName = "متر مربع", DefaultPrice = 2_100_000 },
            new() { Id = 3, Code = "MARB-003", Name = "سنگ مرمر نیشابور", UnitName = "متر مربع", DefaultPrice = 2_800_000 },
            new() { Id = 4, Code = "POT-004", Name = "گلدانی سنگی بزرگ", UnitName = "عدد", DefaultPrice = 550_000 }
        };
        ProductCombo.ItemsSource = _products;
    }

    private void OnAmountInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(c => char.IsDigit(c) || c == ',');
    }

    private void AddItemButton_Click(object sender, RoutedEventArgs e)
    {
        var selectedProduct = ProductCombo.SelectedItem as ProductComboItem;
        if (selectedProduct == null)
        {
            MessageBox.Show("یک کالا انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!double.TryParse(QuantityBox.Text, out var quantity) || quantity <= 0)
        {
            MessageBox.Show("تعداد را به‌درستی وارد کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseAmount(UnitPriceBox.Text, out var unitPrice) || unitPrice <= 0)
        {
            MessageBox.Show("قیمت واحد را به‌درستی وارد کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var lineTotal = (long)(quantity * unitPrice);

        var item = new InvoiceItemDisplayItem
        {
            ProductId = selectedProduct.Id,
            ProductCode = selectedProduct.Code,
            ProductName = selectedProduct.Name,
            UnitName = selectedProduct.UnitName,
            Quantity = quantity,
            UnitPrice = unitPrice,
            LineTotal = lineTotal,
            QuantityDisplay = $"{quantity:0.##}",
            UnitPriceDisplay = AmountFormatter.Format(unitPrice),
            LineTotalDisplay = AmountFormatter.Format(lineTotal)
        };

        _items.Add(item);
        ItemsDataGrid.ItemsSource = null;
        ItemsDataGrid.ItemsSource = _items;

        UpdateTotals();

        // پاک کردن فیلدها برای قلم بعدی
        QuantityBox.Text = "1";
        UnitPriceBox.Text = "0";
        ProductCombo.SelectedIndex = -1;
        ProductCombo.Focus();
    }

    private void UpdateTotals()
    {
        long subTotal = _items.Sum(i => i.LineTotal);
        long vatAmount = (long)(subTotal * DefaultVatPercent / 100.0);
        long total = subTotal + vatAmount;

        SubTotalText.Text = AmountFormatter.FormatWithCurrency(subTotal);
        VatText.Text = AmountFormatter.FormatWithCurrency(vatAmount);
        TotalText.Text = AmountFormatter.FormatWithCurrency(total);

        // مبلغ به حروف
        TotalTextWords.Text = AmountToTextConverter.ConvertWithCurrency(total);
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        // اعتبارسنجی
        if (CustomerCombo.SelectedValue == null)
        {
            MessageBox.Show("مشتری را انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_items.Count == 0)
        {
            MessageBox.Show("حداقل یک قلم به فاکتور اضافه کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // اعتبارسنجی تاریخ شمسی
        if (!PersianDate.TryParse(DateBox.Text, out var persianDate))
        {
            MessageBox.Show("تاریخ شمسی را به‌صورت ۱۴۰۵/۰۹/۰۷ وارد کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseAmount(ReceivedAmountBox.Text, out var receivedAmount))
        {
            receivedAmount = 0;
        }

        var customerId = (int)CustomerCombo.SelectedValue;
        var isPreorder = IsPreorderCheckBox.IsChecked == true;

        var request = new InvoiceCreateRequest
        {
            CustomerId = customerId,
            PersianYear = persianDate.Year,
            PersianMonth = persianDate.Month,
            PersianDay = persianDate.Day,
            IssueTime = _calendar.FormatTime(DateTime.Now),
            PaperSize = PaperSize.A4,
            PaymentMethod = (PaymentMethod)PaymentMethodCombo.SelectedIndex,
            PaymentDescription = PaymentDescriptionBox.Text,
            ReceivedAmount = receivedAmount,
            IsPreorder = isPreorder,
            Items = _items.Select(i => new InvoiceItemCreateRequest
            {
                ProductId = i.ProductId,
                ProductCode = i.ProductCode,
                ProductName = i.ProductName,
                UnitName = i.UnitName,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList()
        };

        if (_invoiceService == null)
        {
            // نمونه اولیه
            var (number, seq) = await new InvoiceNumberGenerator(null!).GenerateNextAsync(persianDate.Year, persianDate.Month, persianDate.Day);

            long subTotal = _items.Sum(i => i.LineTotal);
            long vatAmount = (long)(subTotal * DefaultVatPercent / 100.0);
            long total = subTotal + vatAmount;

            MessageBox.Show(
                $"فاکتور با موفقیت صادر شد!\n\n" +
                $"شماره فاکتور: {number}\n" +
                $"مشتری: {((CustomerCombo.SelectedItem as CustomerComboItem)?.DisplayText ?? "—")}\n" +
                $"تعداد اقلام: {_items.Count}\n" +
                $"مبلغ نهایی: {AmountFormatter.FormatWithCurrency(total)}\n" +
                $"مبلغ به حروف: {AmountToTextConverter.ConvertWithCurrency(total)}\n\n" +
                (isPreorder ? "این فاکتور به‌عنوان پیش‌خرید سفارشی با مهر سبز ثبت شد.\n" : "") +
                "در پیاده‌سازی نهایی:\n" +
                "• موجودی انبار به‌صورت خودکار کاهش می‌یابد (به‌جز پیش‌خرید)\n" +
                "• بدهی مشتری به‌صورت خودکار به‌روز می‌شود\n" +
                "• بیت شعر یا جمله اخلاقی تصادفی انتخاب می‌شود\n" +
                "• همه در AuditLogger ثبت می‌شود",
                "موفق",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            DialogResult = true;
            Close();
            return;
        }

        try
        {
            SaveButton.IsEnabled = false;
            SaveButton.Content = "در حال ثبت...";

            var result = await _invoiceService.CreateAsync(_currentUserId, request);
            if (result.IsSuccessful && result.Data != null)
            {
                CreatedInvoiceId = result.Data.Id;
                MessageBox.Show(
                    $"فاکتور با شماره {result.Data.InvoiceNumber} با موفقیت صادر شد.",
                    "موفق",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show(result.ErrorMessage ?? "خطا در صدور فاکتور.",
                    "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"خطا: {ex.Message}",
                "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SaveButton.IsEnabled = true;
            SaveButton.Content = "ثبت فاکتور";
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private static bool TryParseAmount(string text, out long amount)
    {
        var normalized = text.Replace(",", "").Replace("٬", "").Replace(" ", "").Trim();
        return long.TryParse(normalized, out amount);
    }
}

public class ProductComboItem
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public long DefaultPrice { get; set; }
    public string DisplayText => $"[{Code}] {Name} ({UnitName}) — {AmountFormatter.Format(DefaultPrice)} ریال";
}

public class CustomerComboItem
{
    public int Id { get; set; }
    public string DisplayText { get; set; } = string.Empty;
}

public class InvoiceItemDisplayItem
{
    public int? ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public long UnitPrice { get; set; }
    public long LineTotal { get; set; }
    public string QuantityDisplay { get; set; } = string.Empty;
    public string UnitPriceDisplay { get; set; } = string.Empty;
    public string LineTotalDisplay { get; set; } = string.Empty;
}
