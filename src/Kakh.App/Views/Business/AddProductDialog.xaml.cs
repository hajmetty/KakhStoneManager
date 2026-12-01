using System.Windows;
using System.Windows.Input;
using Kakh.Data.Entities;
using Kakh.Modules.Products;

namespace Kakh.App.Views.Business;

/// <summary>
/// مودال افزودن کالای جدید
/// </summary>
public partial class AddProductDialog : Window
{
    private readonly IUnitService? _unitService;
    private readonly IProductService? _productService;
    private readonly int _currentUserId;

    public int? CreatedProductId { get; private set; }

    public AddProductDialog() : this(null, null, 0)
    {
    }

    public AddProductDialog(IUnitService? unitService, IProductService? productService = null, int currentUserId = 0)
    {
        InitializeComponent();
        _unitService = unitService;
        _productService = productService;
        _currentUserId = currentUserId;
        Loaded += AddProductDialog_Loaded;
    }

    private async void AddProductDialog_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadUnitsAsync();
        CodeBox.Focus();
    }

    private async Task LoadUnitsAsync()
    {
        if (_unitService == null)
        {
            // نمونه اولیه
            UnitCombo.ItemsSource = new[]
            {
                new { Id = 1, Name = "متر" },
                new { Id = 2, Name = "متر مربع" },
                new { Id = 3, Name = "عدد" },
                new { Id = 4, Name = "کیلوگرم" }
            };
            UnitCombo.SelectedIndex = 1;
            return;
        }

        try
        {
            var units = await _unitService.GetAllAsync();
            UnitCombo.ItemsSource = units;
            UnitCombo.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            ShowError($"خطا در بارگذاری واحدها: {ex.Message}");
        }
    }

    private void OnNumberInput(object sender, TextCompositionEventArgs e)
    {
        // فقط اعداد مجاز هستند
        e.Handled = !e.Text.All(c => char.IsDigit(c) || c == ',');
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var code = CodeBox.Text.Trim();
        var name = NameBox.Text.Trim();

        if (string.IsNullOrEmpty(code))
        {
            ShowError("کد کالا را وارد کنید.");
            return;
        }

        if (string.IsNullOrEmpty(name))
        {
            ShowError("نام کالا را وارد کنید.");
            return;
        }

        if (UnitCombo.SelectedValue == null)
        {
            ShowError("واحد کالا را انتخاب کنید.");
            return;
        }

        var unitId = (int)UnitCombo.SelectedValue;

        if (!TryParseAmount(PurchasePriceBox.Text, out var purchasePrice))
        {
            ShowError("قیمت خرید را به‌درستی وارد کنید.");
            return;
        }

        if (!TryParseAmount(SalePriceBox.Text, out var salePrice))
        {
            ShowError("قیمت فروش را به‌درستی وارد کنید.");
            return;
        }

        if (!double.TryParse(MinStockBox.Text, out var minStock) || minStock < 0)
        {
            ShowError("حداقل موجودی را به‌درستی وارد کنید.");
            return;
        }

        if (_productService == null)
        {
            MessageBox.Show(
                $"کالای جدید با مشخصات زیر ایجاد شد:\n\nکد: {code}\nنام: {name}\nواحد ID: {unitId}\n" +
                $"قیمت خرید: {purchasePrice:N0} ریال\nقیمت فروش: {salePrice:N0} ریال\n" +
                $"حداقل موجودی: {minStock}\n\nدر پیاده‌سازی نهایی، در دیتابیس ذخیره می‌شود.",
                "موفق",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            DialogResult = true;
            Close();
            return;
        }

        try
        {
            var product = new Product
            {
                Code = code,
                Name = name,
                UnitId = unitId,
                PurchasePrice = purchasePrice,
                SalePrice = salePrice,
                MinStock = minStock,
                Description = DescriptionBox.Text
            };

            var result = await _productService.CreateAsync(_currentUserId, product);
            if (result.IsSuccessful && result.Data != null)
            {
                CreatedProductId = result.Data.Id;
                DialogResult = true;
                Close();
            }
            else
            {
                ShowError(result.ErrorMessage ?? "خطا در افزودن کالا.");
            }
        }
        catch (Exception ex)
        {
            ShowError($"خطا: {ex.Message}");
        }
    }

    private static bool TryParseAmount(string text, out long amount)
    {
        var normalized = text.Replace(",", "").Replace("٬", "").Replace(" ", "").Trim();
        return long.TryParse(normalized, out amount);
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorBorder.Visibility = Visibility.Visible;
    }
}
