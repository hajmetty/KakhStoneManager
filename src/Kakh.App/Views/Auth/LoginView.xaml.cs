using System.Windows;
using System.Windows.Input;
using Kakh.Modules.Auth;

namespace Kakh.App.Views.Auth;

/// <summary>
/// صفحه ورود کاربر
/// - نام کاربری و رمز عبور
/// - دکمه بازیابی رمز ادمین
/// - پیام خطا
/// </summary>
public partial class LoginView : Window
{
    private readonly IUserService? _userService;

    public LoginView() : this(null)
    {
    }

    public LoginView(IUserService? userService)
    {
        InitializeComponent();
        _userService = userService;
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            LoginButton_Click(sender, e);
        }
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        var username = UsernameBox.Text.Trim();
        var password = PasswordBox.Password;

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            ShowError("نام کاربری و رمز عبور را وارد کنید.");
            return;
        }

        LoginButton.IsEnabled = false;
        LoginButton.Content = "در حال ورود...";
        HideError();

        try
        {
            if (_userService == null)
            {
                ShowError("در پیاده‌سازی نهایی با دیتابیس متصل، ورود در اینجا انجام می‌شود.");
                return;
            }

            var result = await _userService.LoginAsync(username, password);

            if (result.IsSuccessful)
            {
                DialogResult = true;
                Close();
            }
            else
            {
                ShowError(result.ErrorMessage ?? "ورود ناموفق بود.");
                PasswordBox.Clear();
                PasswordBox.Focus();
            }
        }
        catch (Exception ex)
        {
            ShowError($"خطای غیرمنتظره: {ex.Message}");
        }
        finally
        {
            LoginButton.IsEnabled = true;
            LoginButton.Content = "ورود";
        }
    }

    private void RecoverButton_Click(object sender, RoutedEventArgs e)
    {
        var recoveryDialog = new RecoveryDialog
        {
            Owner = this
        };
        recoveryDialog.ShowDialog();
    }

    public void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorBorder.Visibility = Visibility.Visible;
    }

    public void HideError()
    {
        ErrorBorder.Visibility = Visibility.Collapsed;
    }
}
