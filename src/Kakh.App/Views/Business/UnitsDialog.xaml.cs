using System.Windows;
using System.Windows.Controls;
using Kakh.Data.Entities;
using Kakh.Modules.Products;

namespace Kakh.App.Views.Business;

/// <summary>
/// مودال مدیریت واحدها (افزودن/حذف)
/// </summary>
public partial class UnitsDialog : Window
{
    private readonly IUnitService? _unitService;
    private readonly int _currentUserId;

    public UnitsDialog() : this(null, 0)
    {
    }

    public UnitsDialog(IUnitService? unitService, int currentUserId)
    {
        InitializeComponent();
        _unitService = unitService;
        _currentUserId = currentUserId;
        Loaded += UnitsDialog_Loaded;
    }

    private async void UnitsDialog_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadUnitsAsync();
    }

    private async Task LoadUnitsAsync()
    {
        try
        {
            if (_unitService == null)
            {
                UnitsDataGrid.ItemsSource = new[]
                {
                    new { Name = "متر", Symbol = "m" },
                    new { Name = "متر مربع", Symbol = "m²" },
                    new { Name = "عدد", Symbol = "—" },
                    new { Name = "کیلوگرم", Symbol = "kg" }
                };
                return;
            }

            var units = await _unitService.GetAllAsync();
            UnitsDataGrid.ItemsSource = units;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"خطا در بارگذاری واحدها: {ex.Message}",
                "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void AddUnitButton_Click(object sender, RoutedEventArgs e)
    {
        var name = NewUnitNameBox.Text.Trim();
        if (string.IsNullOrEmpty(name))
        {
            MessageBox.Show("نام واحد را وارد کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var symbol = NewUnitSymbolBox.Text.Trim();

        if (_unitService == null)
        {
            MessageBox.Show($"واحد '{name}' ایجاد شد (نمونه اولیه).",
                "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
            NewUnitNameBox.Clear();
            NewUnitSymbolBox.Clear();
            await LoadUnitsAsync();
            return;
        }

        try
        {
            var unit = new Unit { Name = name, Symbol = string.IsNullOrEmpty(symbol) ? null : symbol };
            var result = await _unitService.CreateAsync(_currentUserId, unit);
            if (result.IsSuccessful)
            {
                NewUnitNameBox.Clear();
                NewUnitSymbolBox.Clear();
                await LoadUnitsAsync();
            }
            else
            {
                MessageBox.Show(result.ErrorMessage ?? "خطا در افزودن واحد.",
                    "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"خطا: {ex.Message}",
                "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
