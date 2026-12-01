using System.Windows;
using System.Windows.Input;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Modules.Finance;

namespace Kakh.App.Views.Finance;

/// <summary>
/// مودال افزودن درآمد یا هزینه
/// </summary>
public partial class AddFinanceDialog : Window
{
    private readonly bool _isIncome;
    private readonly IIncomeService? _incomeService;
    private readonly IExpenseService? _expenseService;
    private readonly int _currentUserId;

    public AddFinanceDialog(bool isIncome) : this(isIncome, null, null, 0)
    {
    }

    public AddFinanceDialog(
        bool isIncome,
        IIncomeService? incomeService,
        IExpenseService? expenseService,
        int currentUserId)
    {
        InitializeComponent();
        _isIncome = isIncome;
        _incomeService = incomeService;
        _expenseService = expenseService;
        _currentUserId = currentUserId;

        TitleText.Text = isIncome ? "افزودن درآمد" : "افزودن هزینه";
        LoadCategories();
        Loaded += (s, e) => TitleBox.Focus();
    }

    private void LoadCategories()
    {
        if (_isIncome)
        {
            CategoryCombo.ItemsSource = new[]
            {
                "فروش",
                "پیش‌خرید",
                "چک پاس‌شده",
                "سایر"
            };
        }
        else
        {
            CategoryCombo.ItemsSource = new[]
            {
                "قبوض",
                "اجاره",
                "تعمیرات",
                "کرایه",
                "انعام",
                "حقوق",
                "تامین اقلام",
                "برگشت فاکتور",
                "سایر"
            };
        }
        CategoryCombo.SelectedIndex = 0;
    }

    private void OnAmountInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(c => char.IsDigit(c) || c == ',');
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var title = TitleBox.Text.Trim();
        if (string.IsNullOrEmpty(title))
        {
            MessageBox.Show("عنوان را وارد کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseAmount(AmountBox.Text, out var amount) || amount <= 0)
        {
            MessageBox.Show("مبلغ را به‌درستی وارد کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var description = DescriptionBox.Text;
        var category = CategoryCombo.SelectedItem?.ToString() ?? "سایر";

        if (_isIncome)
        {
            if (_incomeService == null)
            {
                MessageBox.Show($"درآمد '{title}' به مبلغ {AmountFormatter.FormatWithCurrency(amount)} ثبت شد (نمونه اولیه).",
                    "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
                return;
            }

            var income = new Income
            {
                Title = title,
                Amount = amount,
                Category = MapIncomeCategory(category),
                Description = description
            };

            var result = await _incomeService.CreateAsync(_currentUserId, income);
            if (result.IsSuccessful)
            {
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show(result.ErrorMessage ?? "خطا در ثبت درآمد.",
                    "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        else
        {
            if (_expenseService == null)
            {
                MessageBox.Show($"هزینه '{title}' به مبلغ {AmountFormatter.FormatWithCurrency(amount)} ثبت شد (نمونه اولیه).",
                    "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
                return;
            }

            var expense = new Expense
            {
                Title = title,
                Amount = amount,
                Category = MapExpenseCategory(category),
                Description = description
            };

            var result = await _expenseService.CreateAsync(_currentUserId, expense);
            if (result.IsSuccessful)
            {
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show(result.ErrorMessage ?? "خطا در ثبت هزینه.",
                    "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private static string? MapIncomeCategory(string display) => display switch
    {
        "فروش" => "sale",
        "پیش‌خرید" => "preorder",
        "چک پاس‌شده" => "check_cleared",
        "سایر" => "other",
        _ => null
    };

    private static string? MapExpenseCategory(string display) => display switch
    {
        "قبوض" => "Utility",
        "اجاره" => "Rent",
        "تعمیرات" => "Repair",
        "کرایه" => "Transport",
        "انعام" => "Tip",
        "حقوق" => "Salary",
        "تامین اقلام" => "Purchase",
        "برگشت فاکتور" => "Refund",
        "سایر" => "Other",
        _ => null
    };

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
