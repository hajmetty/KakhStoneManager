using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Modules.Customers;

namespace Kakh.App.Views.Business;

/// <summary>
/// صفحه مدیریت مشتریان
/// - لیست همه مشتریان با جستجوی عمیق
/// - افزودن/ویرایش/حذف مشتری
/// - صورتحساب کامل (لیست فاکتورها)
/// - بدهکاران به رنگ متمایز
/// </summary>
public partial class CustomersView : UserControl
{
    private readonly ICustomerService? _customerService;
    private readonly IPersianCalendarService _calendar;
    private readonly int _currentUserId;

    private List<CustomerDisplayItem> _allCustomers = new();

    public CustomersView() : this(null, new PersianCalendarService(), 0)
    {
    }

    public CustomersView(ICustomerService? customerService, IPersianCalendarService calendar, int currentUserId)
    {
        InitializeComponent();
        _customerService = customerService;
        _calendar = calendar;
        _currentUserId = currentUserId;
        Loaded += CustomersView_Loaded;
    }

    private async void CustomersView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadCustomersAsync();
    }

    private async Task LoadCustomersAsync()
    {
        try
        {
            if (_customerService == null)
            {
                _allCustomers = GetSampleCustomers();
                CustomersDataGrid.ItemsSource = _allCustomers;
                UpdateSummary();
                StatusText.Text = "نمونه اولیه — در پیاده‌سازی نهایی، مشتریان از دیتابیس بارگذاری می‌شوند.";
                return;
            }

            var customers = await _customerService.GetAllAsync();
            _allCustomers = customers.Select(MapToDisplay).ToList();
            CustomersDataGrid.ItemsSource = _allCustomers;
            UpdateSummary();
            StatusText.Text = $"{_allCustomers.Count} مشتری بارگذاری شد.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا در بارگذاری: {ex.Message}";
        }
    }

    private void UpdateSummary()
    {
        TotalCountText.Text = _allCustomers.Count.ToString();
        DebtorsCountText.Text = _allCustomers.Count(c => c.DebtAmount > 0).ToString();
    }

    private static CustomerDisplayItem MapToDisplay(Customer c)
    {
        var isDebtor = c.DebtAmount > 0;
        return new CustomerDisplayItem
        {
            Id = c.Id,
            FirstName = c.FirstName,
            LastName = c.LastName,
            Mobile = c.Mobile ?? "—",
            NationalIdDisplay = string.IsNullOrEmpty(c.NationalId) ? "—" : c.NationalId,
            DebtAmount = c.DebtAmount,
            DebtDisplay = isDebtor ? AmountFormatter.FormatWithCurrency(c.DebtAmount) : "تسویه",
            StatusDisplay = isDebtor ? "بدهکار" : "تسویه",
            CreatedAt = c.CreatedAt
        };
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var keyword = SearchBox.Text.Trim();
        if (string.IsNullOrEmpty(keyword))
        {
            CustomersDataGrid.ItemsSource = _allCustomers;
            StatusText.Text = $"{_allCustomers.Count} مشتری";
            return;
        }

        var lower = keyword.ToLower();
        var filtered = _allCustomers
            .Where(c => c.FirstName.ToLower().Contains(lower) ||
                        c.LastName.ToLower().Contains(lower) ||
                        (c.Mobile?.Contains(keyword) ?? false))
            .ToList();
        CustomersDataGrid.ItemsSource = filtered;
        StatusText.Text = $"نتایج جستجو: {filtered.Count} مشتری";
    }

    private void AddCustomerButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AddCustomerDialog
        {
            Owner = Window.GetWindow(this)
        };
        if (dialog.ShowDialog() == true)
        {
            LoadCustomersAsync();
        }
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = CustomersDataGrid.SelectedItem as CustomerDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک مشتری انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        MessageBox.Show(
            $"ویرایش مشتری: {selected.FirstName} {selected.LastName}\n\nدر فاز بعدی پیاده‌سازی می‌شود.",
            "ویرایش مشتری",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void StatementButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = CustomersDataGrid.SelectedItem as CustomerDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک مشتری برای مشاهده صورتحساب انتخاب کنید.",
                "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // در فاز بعدی: نمایش صورتحساب کامل با لیست فاکتورها
        MessageBox.Show(
            $"صورتحساب مشتری: {selected.FirstName} {selected.LastName}\n" +
            $"بدهی فعلی: {selected.DebtDisplay}\n\n" +
            "لیست فاکتورها در فاز ۴ (ماژول فاکتورها) پیاده‌سازی خواهد شد.",
            "صورتحساب",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private List<CustomerDisplayItem> GetSampleCustomers()
    {
        return new List<CustomerDisplayItem>
        {
            new() { Id = 1, FirstName = "علی", LastName = "محمدی", Mobile = "09171111111",
                    DebtAmount = 5_000_000, DebtDisplay = "۵٬۰۰۰٬۰۰۰ ریال", StatusDisplay = "بدهکار",
                    CreatedAt = "1405/09/01" },
            new() { Id = 2, FirstName = "فاطمه", LastName = "احمدی", Mobile = "09172222222",
                    DebtAmount = 0, DebtDisplay = "تسویه", StatusDisplay = "تسویه",
                    CreatedAt = "1405/09/02" },
            new() { Id = 3, FirstName = "حسین", LastName = "رضایی", Mobile = "09173333333",
                    DebtAmount = 12_500_000, DebtDisplay = "۱۲٬۵۰۰٬۰۰۰ ریال", StatusDisplay = "بدهکار",
                    CreatedAt = "1405/09/03" },
            new() { Id = 4, FirstName = "مریم", LastName = "کریمی", Mobile = "—",
                    DebtAmount = 0, DebtDisplay = "تسویه", StatusDisplay = "تسویه",
                    CreatedAt = "1405/09/04" }
        };
    }
}

public class CustomerDisplayItem
{
    public int Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public string NationalIdDisplay { get; set; } = string.Empty;
    public long DebtAmount { get; set; }
    public string DebtDisplay { get; set; } = string.Empty;
    public string StatusDisplay { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
}
