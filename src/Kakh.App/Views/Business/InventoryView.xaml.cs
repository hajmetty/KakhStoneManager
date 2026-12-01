using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Modules.Inventory;

namespace Kakh.App.Views.Business;

/// <summary>
/// صفحه ورود و خروج انبار
/// - بخش بالایی: موجودی فعلی همه کالاها (به‌روزرسانی خودکار)
/// - بخش پایینی: تاریخچه کامل ورود و خروج
/// - دکمه ورود (سبز، فلش پایین) و خروج (قرمز، فلش بالا)
/// - جستجوی عمیق در تاریخچه
/// - در هر تراکنش: تاریخ، نوع، کالا، تعداد، موجودی قبل/بعد، علت، کاربر، توضیحات
/// </summary>
public partial class InventoryView : UserControl
{
    private readonly IInventoryService? _inventoryService;
    private readonly IPersianCalendarService _calendar;
    private readonly int _currentUserId;

    private List<InventoryTransactionDisplayItem> _allTransactions = new();

    public InventoryView() : this(null, new PersianCalendarService(), 0)
    {
    }

    public InventoryView(IInventoryService? inventoryService, IPersianCalendarService calendar, int currentUserId)
    {
        InitializeComponent();
        _inventoryService = inventoryService;
        _calendar = calendar;
        _currentUserId = currentUserId;
        Loaded += InventoryView_Loaded;
    }

    private async void InventoryView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadCurrentStockAsync();
        await LoadHistoryAsync();
    }

    private async Task LoadCurrentStockAsync()
    {
        try
        {
            if (_inventoryService == null)
            {
                // نمونه اولیه
                CurrentStockDataGrid.ItemsSource = GetSampleStock();
                return;
            }

            var stocks = await _inventoryService.GetCurrentStockAsync();
            CurrentStockDataGrid.ItemsSource = stocks.Select(MapToStockDisplay).ToList();
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
    }

    private async Task LoadHistoryAsync()
    {
        try
        {
            if (_inventoryService == null)
            {
                _allTransactions = GetSampleTransactions();
                HistoryDataGrid.ItemsSource = _allTransactions;
                StatusText.Text = "نمونه اولیه — در پیاده‌سازی نهایی، تاریخچه از دیتابیس بارگذاری می‌شود.";
                return;
            }

            var transactions = await _inventoryService.GetAllAsync();
            _allTransactions = transactions.Select(MapToTransactionDisplay).ToList();
            HistoryDataGrid.ItemsSource = _allTransactions;
            StatusText.Text = $"{_allTransactions.Count} تراکنش بارگذاری شد.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
    }

    private static ProductStockDisplayItem MapToStockDisplay(ProductStockInfo s)
    {
        return new ProductStockDisplayItem
        {
            ProductId = s.ProductId,
            ProductCode = s.ProductCode,
            ProductName = s.ProductName,
            UnitName = s.UnitName,
            CurrentStockDisplay = $"{s.CurrentStock:0.##}",
            MinStockDisplay = $"{s.MinStock:0.##}",
            StatusDisplay = s.IsLowStock ? "⚠ کمبود" : "نرمال"
        };
    }

    private static InventoryTransactionDisplayItem MapToTransactionDisplay(InventoryTransaction t)
    {
        var isIn = t.TransactionType == InventoryTransactionType.IN;
        return new InventoryTransactionDisplayItem
        {
            Id = t.Id,
            TypeDisplay = isIn ? "↓ ورود" : "↑ خروج",
            CreatedAt = t.CreatedAt,
            ProductName = t.Product?.Name ?? "—",
            QuantityDisplay = $"{t.Quantity:0.##}",
            PreviousStockDisplay = $"{t.PreviousStock:0.##}",
            NewStockDisplay = $"{t.NewStock:0.##}",
            ReasonDisplay = InventoryService.GetReasonDisplay(t.Reason),
            CreatedByDisplay = $"کاربر #{t.CreatedBy}",
            Description = t.Description ?? string.Empty
        };
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var keyword = SearchBox.Text.Trim();
        if (string.IsNullOrEmpty(keyword))
        {
            HistoryDataGrid.ItemsSource = _allTransactions;
            return;
        }

        var lower = keyword.ToLower();
        var filtered = _allTransactions
            .Where(t => t.ProductName.ToLower().Contains(lower) ||
                        t.ReasonDisplay.Contains(keyword) ||
                        t.Description.ToLower().Contains(lower))
            .ToList();
        HistoryDataGrid.ItemsSource = filtered;
        StatusText.Text = $"نتایج جستجو: {filtered.Count} تراکنش";
    }

    private void RecordInButton_Click(object sender, RoutedEventArgs e)
    {
        // در فاز بعدی: نمایش مودال انتخاب کالا و تعداد برای ورود
        MessageBox.Show(
            "ثبت ورود به انبار:\n\n" +
            "• انتخاب کالا از لیست\n" +
            "• وارد کردن تعداد\n" +
            "• انتخاب علت (خرید/برگشت/ثبت دستی/پیش‌خرید)\n" +
            "• توضیحات اختیاری\n\n" +
            "پس از ثبت:\n" +
            "• موجودی کالا به‌صورت خودکار افزایش می‌یابد\n" +
            "• تراکنش در تاریخچه با رنگ سبز و فلش پایین ثبت می‌شود",
            "ثبت ورود",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void RecordOutButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "ثبت خروج از انبار:\n\n" +
            "• انتخاب کالا از لیست\n" +
            "• وارد کردن تعداد\n" +
            "• انتخاب علت (فاکتور/اصلاح موجودی)\n" +
            "• توضیحات اختیاری\n\n" +
            "پس از ثبت:\n" +
            "• موجودی کالا به‌صورت خودکار کاهش می‌یابد\n" +
            "• اگر موجودی کافی نباشد، خطا نمایش داده می‌شود\n" +
            "• تراکنش در تاریخچه با رنگ قرمز و فلش بالا ثبت می‌شود",
            "ثبت خروج",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    // ===== نمونه‌های اولیه =====

    private List<ProductStockDisplayItem> GetSampleStock()
    {
        return new List<ProductStockDisplayItem>
        {
            new() { ProductCode = "TRV-001", ProductName = "سنگ تراورتن عباس‌آبادی", UnitName = "متر مربع",
                    CurrentStockDisplay = "150", MinStockDisplay = "20", StatusDisplay = "نرمال" },
            new() { ProductCode = "GRN-002", ProductName = "سنگ گرانیت خراسانی", UnitName = "متر مربع",
                    CurrentStockDisplay = "8", MinStockDisplay = "15", StatusDisplay = "⚠ کمبود" },
            new() { ProductCode = "MARB-003", ProductName = "سنگ مرمر نیشابور", UnitName = "متر مربع",
                    CurrentStockDisplay = "0", MinStockDisplay = "10", StatusDisplay = "⚠ کمبود" }
        };
    }

    private List<InventoryTransactionDisplayItem> GetSampleTransactions()
    {
        return new List<InventoryTransactionDisplayItem>
        {
            new() { Id = 1, TypeDisplay = "↓ ورود", CreatedAt = "1405/09/07 10:15",
                    ProductName = "سنگ تراورتن عباس‌آبادی", QuantityDisplay = "100",
                    PreviousStockDisplay = "50", NewStockDisplay = "150",
                    ReasonDisplay = "خرید و تامین کالا",
                    CreatedByDisplay = "ادمین",
                    Description = "خرید از کارگاه عباس‌آباد" },
            new() { Id = 2, TypeDisplay = "↑ خروج", CreatedAt = "1405/09/07 11:30",
                    ProductName = "سنگ تراورتن عباس‌آبادی", QuantityDisplay = "20",
                    PreviousStockDisplay = "150", NewStockDisplay = "130",
                    ReasonDisplay = "فاکتور فروش",
                    CreatedByDisplay = "ادمین",
                    Description = "فاکتور شماره 001-07-09-1405" },
            new() { Id = 3, TypeDisplay = "↓ ورود", CreatedAt = "1405/09/07 14:22",
                    ProductName = "سنگ گرانیت خراسانی", QuantityDisplay = "8",
                    PreviousStockDisplay = "0", NewStockDisplay = "8",
                    ReasonDisplay = "برگشت از فروش",
                    CreatedByDisplay = "یوزر",
                    Description = "برگشت فاکتور شماره 002-07-09-1405" }
        };
    }
}

public class ProductStockDisplayItem
{
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string CurrentStockDisplay { get; set; } = string.Empty;
    public string MinStockDisplay { get; set; } = string.Empty;
    public string StatusDisplay { get; set; } = string.Empty;
}

public class InventoryTransactionDisplayItem
{
    public int Id { get; set; }
    public string TypeDisplay { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string QuantityDisplay { get; set; } = string.Empty;
    public string PreviousStockDisplay { get; set; } = string.Empty;
    public string NewStockDisplay { get; set; } = string.Empty;
    public string ReasonDisplay { get; set; } = string.Empty;
    public string CreatedByDisplay { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}
