using System.Windows;
using System.Windows.Input;
using Kakh.Data.Entities;
using Kakh.Modules.Customers;

namespace Kakh.App.Views.Business;

/// <summary>
/// مودال افزودن مشتری جدید
/// </summary>
public partial class AddCustomerDialog : Window
{
    private readonly ICustomerService? _customerService;
    private readonly int _currentUserId;

    public int? CreatedCustomerId { get; private set; }

    public AddCustomerDialog() : this(null, 0)
    {
    }

    public AddCustomerDialog(ICustomerService? customerService, int currentUserId = 0)
    {
        InitializeComponent();
        _customerService = customerService;
        _currentUserId = currentUserId;
        Loaded += (s, e) => FirstNameBox.Focus();
    }

    private void OnDigitInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var firstName = FirstNameBox.Text.Trim();
        var lastName = LastNameBox.Text.Trim();

        if (string.IsNullOrEmpty(firstName))
        {
            ShowError("نام مشتری را وارد کنید.");
            return;
        }

        if (string.IsNullOrEmpty(lastName))
        {
            ShowError("نام خانوادگی را وارد کنید.");
            return;
        }

        var mobile = MobileBox.Text.Trim();
        if (!string.IsNullOrEmpty(mobile))
        {
            if (!mobile.StartsWith("09") || mobile.Length != 11 || !mobile.All(char.IsDigit))
            {
                ShowError("شماره موبایل باید با ۰۹ شروع و ۱۱ رقم باشد.");
                return;
            }
        }

        var nationalId = NationalIdBox.Text.Trim();
        if (!string.IsNullOrEmpty(nationalId))
        {
            if (nationalId.Length != 10 || !nationalId.All(char.IsDigit))
            {
                ShowError("کد ملی باید ۱۰ رقم باشد.");
                return;
            }
        }

        if (_customerService == null)
        {
            MessageBox.Show(
                $"مشتری جدید با مشخصات زیر ایجاد شد:\n\nنام: {firstName} {lastName}\nموبایل: {mobile}\n" +
                $"کدملی: {nationalId}\n\nدر پیاده‌سازی نهایی، در دیتابیس ذخیره می‌شود.",
                "موفق",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            DialogResult = true;
            Close();
            return;
        }

        try
        {
            var customer = new Customer
            {
                FirstName = firstName,
                LastName = lastName,
                Mobile = mobile,
                NationalId = nationalId,
                Phone = PhoneBox.Text.Trim(),
                Address = AddressBox.Text
            };

            var result = await _customerService.CreateAsync(_currentUserId, customer);
            if (result.IsSuccessful && result.Data != null)
            {
                CreatedCustomerId = result.Data.Id;
                DialogResult = true;
                Close();
            }
            else
            {
                ShowError(result.ErrorMessage ?? "خطا در افزودن مشتری.");
            }
        }
        catch (Exception ex)
        {
            ShowError($"خطا: {ex.Message}");
        }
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
