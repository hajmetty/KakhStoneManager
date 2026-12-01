using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Kakh.Modules.Products;

namespace Kakh.App.Views.Business;

/// <summary>
/// صفحه مدیریت کالاها و واحدها
/// - لیست همه کالاها با جستجوی عمیق
/// - افزودن/ویرایش/حذف کالا
/// - اصلاح دستی موجودی
/// - مدیریت واحدها (در مودال جدا)
/// - هشدار کاهش موجودی (رنگ زرد)
/// </summary>
public partial class ProductsView : UserControl
{
    private readonly IProductService? _productService;
    private readonly IUnitService? _unitService;
    private readonly IPersianCalendarService _calendar;
    private readonly int _currentUserId;

    private List<ProductDisplayItem> _allProducts = new();

    public ProductsView() : this(null, null, new PersianCalendarService(), 0)
    {
    }

    public ProductsView(
        IProductService? productService,
        IUnitService? unitService,
        IPersianCalendarService calendar,
        int currentUserId)
    {
        InitializeComponent();
        _productService = productService;
        _unitService = unitService;
        _calendar = calendar;
        _currentUserId = currentUserId;
        Loaded += ProductsView_Loaded;
    }

    private async void ProductsView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadProductsAsync();
    }

    private async Task LoadProductsAsync()
    {
        try
        {
            if (_productService == null)
            {
                // نمونه اولیه
                _allProducts = GetSampleProducts();
                ProductsDataGrid.ItemsSource = _allProducts;
                UpdateSummary();
                StatusText.Text = "نمونه اولیه — در پیاده‌سازی نهایی، کالاها از دیتابیس بارگذاری می‌شوند.";
                return;
            }

            var products = await _productService.GetAllAsync();
            _allProducts = products.Select(MapToDisplay).ToList();
            ProductsDataGrid.ItemsSource = _allProducts;
            UpdateSummary();
            StatusText.Text = $"{_allProducts.Count} کالا بارگذاری شد.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا در بارگذاری: {ex.Message}";
        }
    }

    private void UpdateSummary()
    {
        TotalCountText.Text = _allProducts.Count.ToString();
        LowStockCountText.Text = _allProducts.Count(p => p.IsLowStock).ToString();
    }

    private ProductDisplayItem MapToDisplay(Product p)
    {
        var isLowStock = p.MinStock > 0 && p.CurrentStock <= p.MinStock;
        return new ProductDisplayItem
        {
            Id = p.Id,
            Code = p.Code,
            Name = p.Name,
            UnitName = p.Unit?.Name ?? "—",
            PurchasePriceDisplay = AmountFormatter.FormatWithCurrency(p.PurchasePrice),
            SalePriceDisplay = AmountFormatter.FormatWithCurrency(p.SalePrice),
            MinStockDisplay = $"{p.MinStock:0.##}",
            CurrentStockDisplay = $"{p.CurrentStock:0.##}",
            CurrentStock = p.CurrentStock,
            MinStock = p.MinStock,
            IsLowStock = isLowStock,
            StatusDisplay = isLowStock ? "⚠ کمبود" : "نرمال"
        };
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var keyword = SearchBox.Text.Trim();
        if (string.IsNullOrEmpty(keyword))
        {
            ProductsDataGrid.ItemsSource = _allProducts;
        }
        else
        {
            var lower = keyword.ToLower();
            var filtered = _allProducts
                .Where(p => p.Name.ToLower().Contains(lower) || p.Code.ToLower().Contains(lower))
                .ToList();
            ProductsDataGrid.ItemsSource = filtered;
            StatusText.Text = $"نتایج جستجو: {filtered.Count} کالا";
        }
    }

    private void AddProductButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AddProductDialog(_unitService)
        {
            Owner = Window.GetWindow(this)
        };
        if (dialog.ShowDialog() == true)
        {
            LoadProductsAsync();
        }
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = ProductsDataGrid.SelectedItem as ProductDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک کالا انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // در فاز بعدی: نمایش مودال ویرایش کالا
        MessageBox.Show(
            $"ویرایش کالا: {selected.Name} (کد: {selected.Code})\n\nدر فاز بعدی پیاده‌سازی می‌شود.",
            "ویرایش کالا",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void UnitsButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new UnitsDialog(_unitService, _currentUserId)
        {
            Owner = Window.GetWindow(this)
        };
        dialog.ShowDialog();
    }

    private void AdjustStockButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = ProductsDataGrid.SelectedItem as ProductDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک کالا انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // در فاز بعدی: نمایش مودال اصلاح موجودی
        MessageBox.Show(
            $"اصلاح موجودی کالا: {selected.Name}\nموجودی فعلی: {selected.CurrentStockDisplay}\n\n" +
            "در فاز بعدی پیاده‌سازی می‌شود. تغییرات در InventoryTransactions ثبت خواهد شد.",
            "اصلاح موجودی",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private List<ProductDisplayItem> GetSampleProducts()
    {
        return new List<ProductDisplayItem>
        {
            new() { Id = 1, Code = "TRV-001", Name = "سنگ تراورتن عباس‌آبادی", UnitName = "متر مربع",
                    PurchasePriceDisplay = "۸۵۰٬۰۰۰ ریال", SalePriceDisplay = "۱٬۲۰۰٬۰۰۰ ریال",
                    MinStockDisplay = "20", CurrentStockDisplay = "150", IsLowStock = false, StatusDisplay = "نرمال" },
            new() { Id = 2, Code = "GRN-002", Name = "سنگ گرانیت خراسانی", UnitName = "متر مربع",
                    PurchasePriceDisplay = "۱٬۵۰۰٬۰۰۰ ریال", SalePriceDisplay = "۲٬۱۰۰٬۰۰۰ ریال",
                    MinStockDisplay = "15", CurrentStockDisplay = "8", IsLowStock = true, StatusDisplay = "⚠ کمبود" },
            new() { Id = 3, Code = "MARB-003", Name = "سنگ مرمر نیشابور", UnitName = "متر مربع",
                    PurchasePriceDisplay = "۲٬۰۰۰٬۰۰۰ ریال", SalePriceDisplay = "۲٬۸۰۰٬۰۰۰ ریال",
                    MinStockDisplay = "10", CurrentStockDisplay = "0", IsLowStock = true, StatusDisplay = "⚠ کمبود" },
            new() { Id = 4, Code = "POT-004", Name = "گلدانی سنگی بزرگ", UnitName = "عدد",
                    PurchasePriceDisplay = "۳۵۰٬۰۰۰ ریال", SalePriceDisplay = "۵۵۰٬۰۰۰ ریال",
                    MinStockDisplay = "5", CurrentStockDisplay = "30", IsLowStock = false, StatusDisplay = "نرمال" }
        };
    }
}

public class ProductDisplayItem
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string PurchasePriceDisplay { get; set; } = string.Empty;
    public string SalePriceDisplay { get; set; } = string.Empty;
    public string MinStockDisplay { get; set; } = string.Empty;
    public string CurrentStockDisplay { get; set; } = string.Empty;
    public double CurrentStock { get; set; }
    public double MinStock { get; set; }
    public bool IsLowStock { get; set; }
    public string StatusDisplay { get; set; } = string.Empty;
}
