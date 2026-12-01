using System.Windows;
using System.Windows.Input;
using Kakh.Modules.Auth;

namespace Kakh.App.Views.Auth;

/// <summary>
/// مودال بازیابی رمز ادمین با کد ۱۲ رقلی
/// </summary>
public partial class RecoveryDialog : Window
{
    private readonly IUserService? _userService;

    public bool RecoverySucceeded { get; private set; } = false;

    public RecoveryDialog() : this(null)
    {
    }

    public RecoveryDialog(IUserService? userService)
    {
        InitializeComponent();
        _userService = userService;
        RecoveryKeyBox.Focus();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ConfirmButton_Click(sender, e);
        }
        else if (e.Key == Key.Escape)
        {
            CancelButton_Click(sender, e);
        }
    }

    private async void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        var recoveryKey = RecoveryKeyBox.Text.Trim();

        if (string.IsNullOrEmpty(recoveryKey))
        {
            ShowError("کد بازیابی را وارد کنید.");
            return;
        }

        if (recoveryKey.Length != 12 || !recoveryKey.All(char.IsDigit))
        {
            ShowError("کد بازیابی باید دقیقاً ۱۲ رقم باشد.");
            return;
        }

        if (_userService == null)
        {
            ShowError("در پیاده‌سازی نهایی، کد بازیابی در اینجا اعتبارسنجی می‌شود.");
            return;
        }

        try
        {
            var success = await _userService.RecoverAdminAsync(recoveryKey);
            if (success)
            {
                RecoverySucceeded = true;
                DialogResult = true;
                Close();
            }
            else
            {
                ShowError("کد بازیابی اشتباه است.");
                RecoveryKeyBox.Clear();
                RecoveryKeyBox.Focus();
            }
        }
        catch (Exception ex)
        {
            ShowError($"خطای غیرمنتظره: {ex.Message}");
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
