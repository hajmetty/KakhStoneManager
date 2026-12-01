using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Modules.Finance;

namespace Kakh.App.Views.Finance;

/// <summary>
/// صفحه درآمد و هزینه
/// - خلاصه امروز (درآمد، هزینه، تراز)
/// - تب‌های درآمد/هزینه با رنگ متمایز (سبز/قرمز)
/// - افزودن/ویرایش/حذف نامحدود
/// - جستجوی قابل فیلتر
/// </summary>
public partial class FinanceView : UserControl
{
    private readonly IIncomeService? _incomeService;
    private readonly IExpenseService? _expenseService;
    private readonly IBalanceService? _balanceService;
    private readonly IPersianCalendarService _calendar;
    private readonly int _currentUserId;

    private List<FinanceDisplayItem> _currentItems = new();
    private bool _showingIncome = true;

    public FinanceView() : this(null, null, null, new PersianCalendarService(), 0)
    {
    }

    public FinanceView(
        IIncomeService? incomeService,
        IExpenseService? expenseService,
        IBalanceService? balanceService,
        IPersianCalendarService calendar,
        int currentUserId)
    {
        InitializeComponent();
        _incomeService = incomeService;
        _expenseService = expenseService;
        _balanceService = balanceService;
        _calendar = calendar;
        _currentUserId = currentUserId;
        Loaded += FinanceView_Loaded;
    }

    private async void FinanceView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadSummaryAsync();
        await LoadItemsAsync();
    }

    private async Task LoadSummaryAsync()
    {
        if (_balanceService == null)
        {
            // نمونه اولیه
            TodayIncomeText.Text = AmountFormatter.FormatWithCurrency(2_500_000);
            TodayExpenseText.Text = AmountFormatter.FormatWithCurrency(500_000);
            TodayBalanceText.Text = AmountFormatter.FormatWithCurrency(2_000_000);
            return;
        }

        try
        {
            var balance = await _balanceService.GetTodayBalanceAsync();
            TodayIncomeText.Text = AmountFormatter.FormatWithCurrency(balance.TotalIncome);
            TodayExpenseText.Text = AmountFormatter.FormatWithCurrency(balance.TotalExpense);
            TodayBalanceText.Text = AmountFormatter.FormatWithCurrency(balance.Balance);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
    }

    private async Task LoadItemsAsync()
    {
        try
        {
            if (_showingIncome)
            {
                if (_incomeService == null)
                {
                    _currentItems = GetSampleIncome();
                }
                else
                {
                    var items = await _incomeService.GetAllAsync();
                    _currentItems = items.Select(MapIncomeToDisplay).ToList();
                }
            }
            else
            {
                if (_expenseService == null)
                {
                    _currentItems = GetSampleExpense();
                }
                else
                {
                    var items = await _expenseService.GetAllAsync();
                    _currentItems = items.Select(MapExpenseToDisplay).ToList();
                }
            }

            FinanceDataGrid.ItemsSource = _currentItems;
            StatusText.Text = $"{_currentItems.Count} مورد بارگذاری شد.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
    }

    private static FinanceDisplayItem MapIncomeToDisplay(Income i)
    {
        return new FinanceDisplayItem
        {
            Id = i.Id,
            DateDisplay = i.CreatedAt,
            Title = i.Title,
            CategoryDisplay = GetIncomeCategoryDisplay(i.Category),
            AmountDisplay = $"+ {AmountFormatter.Format(i.Amount)}",
            Description = i.Description ?? string.Empty,
            IsIncome = true
        };
    }

    private static FinanceDisplayItem MapExpenseToDisplay(Expense e)
    {
        return new FinanceDisplayItem
        {
            Id = e.Id,
            DateDisplay = e.CreatedAt,
            Title = e.Title,
            CategoryDisplay = GetExpenseCategoryDisplay(e.Category),
            AmountDisplay = $"- {AmountFormatter.Format(e.Amount)}",
            Description = e.Description ?? string.Empty,
            IsIncome = false
        };
    }

    private static string GetIncomeCategoryDisplay(string? category) => category switch
    {
        "sale" => "فروش",
        "preorder" => "پیش‌خرید",
        "check_cleared" => "چک پاس‌شده",
        "other" => "سایر",
        _ => category ?? "—"
    };

    private static string GetExpenseCategoryDisplay(string? category) => category switch
    {
        "Utility" or "utility" => "قبوض",
        "Rent" or "rent" => "اجاره",
        "Repair" or "repair" => "تعمیرات",
        "Transport" or "transport" => "کرایه",
        "Tip" or "tip" => "انعام",
        "Salary" or "salary" => "حقوق",
        "Purchase" or "purchase" => "تامین اقلام",
        "Refund" or "refund" => "برگشت فاکتور",
        "Other" or "other" => "سایر",
        _ => category ?? "—"
    };

    private void IncomeTab_Checked(object sender, RoutedEventArgs e)
    {
        _showingIncome = true;
        LoadItemsAsync();
    }

    private void ExpenseTab_Checked(object sender, RoutedEventArgs e)
    {
        _showingIncome = false;
        LoadItemsAsync();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AddFinanceDialog(_showingIncome)
        {
            Owner = Window.GetWindow(this)
        };
        if (dialog.ShowDialog() == true)
        {
            LoadItemsAsync();
            LoadSummaryAsync();
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var keyword = SearchBox.Text.Trim();
        if (string.IsNullOrEmpty(keyword))
        {
            FinanceDataGrid.ItemsSource = _currentItems;
            return;
        }

        var lower = keyword.ToLower();
        var filtered = _currentItems
            .Where(i => i.Title.ToLower().Contains(lower) ||
                        i.CategoryDisplay.ToLower().Contains(lower) ||
                        i.Description.ToLower().Contains(lower))
            .ToList();
        FinanceDataGrid.ItemsSource = filtered;
        StatusText.Text = $"نتایج جستجو: {filtered.Count} مورد";
    }

    // نمونه‌های اولیه
    private List<FinanceDisplayItem> GetSampleIncome()
    {
        return new List<FinanceDisplayItem>
        {
            new() { Id = 1, DateDisplay = "1405/09/07 10:15:30", Title = "فروش سنگ تراورتن",
                    CategoryDisplay = "فروش", AmountDisplay = "+ ۱٬۲۰۰٬۰۰۰",
                    Description = "فاکتور 001-07-09-1405", IsIncome = true },
            new() { Id = 2, DateDisplay = "1405/09/07 11:30:00", Title = "فروش گلدانی",
                    CategoryDisplay = "فروش", AmountDisplay = "+ ۵۵۰٬۰۰۰",
                    Description = "فاکتور 002-07-09-1405", IsIncome = true },
            new() { Id = 3, DateDisplay = "1405/09/07 14:22:10", Title = "چک پاس‌شده شماره 123456",
                    CategoryDisplay = "چک پاس‌شده", AmountDisplay = "+ 750٬۰۰۰",
                    Description = "بانک ملت", IsIncome = true }
        };
    }

    private List<FinanceDisplayItem> GetSampleExpense()
    {
        return new List<FinanceDisplayItem>
        {
            new() { Id = 1, DateDisplay = "1405/09/07 09:00:00", Title = "قبض برق",
                    CategoryDisplay = "قبوض", AmountDisplay = "- ۳۵۰٬۰۰۰",
                    Description = "قبض برق ماه آذر", IsIncome = false },
            new() { Id = 2, DateDisplay = "1405/09/07 12:00:00", Title = "اجاره دفتر",
                    CategoryDisplay = "اجاره", AmountDisplay = "- ۱۰۰٬۰۰۰",
                    Description = "اجاره ماهانه", IsIncome = false },
            new() { Id = 3, DateDisplay = "1405/09/07 15:30:00", Title = "تعمیر دستگاه برش",
                    CategoryDisplay = "تعمیرات", AmountDisplay = "- ۵۰٬۰۰۰",
                    Description = "تعویض تیغه", IsIncome = false }
        };
    }
}

public class FinanceDisplayItem
{
    public int Id { get; set; }
    public string DateDisplay { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string CategoryDisplay { get; set; } = string.Empty;
    public string AmountDisplay { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsIncome { get; set; }
}
