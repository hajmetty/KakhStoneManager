using System.Windows;
using Kakh.Core.Crypto;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Modules.Auth;

namespace Kakh.App.Views.Auth;

/// <summary>
/// مودال افزودن کاربر جدید توسط ادمین
/// </summary>
public partial class AddUserDialog : Window
{
    private readonly IUserService? _userService;
    private readonly IPasswordValidator? _passwordValidator;
    private readonly CurrentUser? _currentUser;

    public int? CreatedUserId { get; private set; }

    public AddUserDialog() : this(null, null, null)
    {
    }

    public AddUserDialog(
        IUserService? userService,
        IPasswordValidator? passwordValidator,
        CurrentUser? currentUser)
    {
        InitializeComponent();
        _userService = userService;
        _passwordValidator = passwordValidator;
        _currentUser = currentUser;
        Loaded += (s, e) => UsernameBox.Focus();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var username = UsernameBox.Text.Trim();
        var password = PasswordBox.Password;
        var confirmPassword = ConfirmPasswordBox.Password;
        var isAdmin = RoleCombo.SelectedIndex == 0;

        // اعتبارسنجی ورودی‌ها
        if (string.IsNullOrEmpty(username))
        {
            ShowError("نام کاربری را وارد کنید.");
            return;
        }

        if (string.IsNullOrEmpty(password))
        {
            ShowError("رمز عبور را وارد کنید.");
            return;
        }

        if (password != confirmPassword)
        {
            ShowError("رمز عبور و تأییدیه یکسان نیستند.");
            return;
        }

        // اعتبارسنجی رمز
        if (_passwordValidator != null)
        {
            var validation = _passwordValidator.Validate(password);
            if (!validation.IsValid)
            {
                ShowError(string.Join(" ", validation.Errors));
                return;
            }
        }

        // در فاز بعدی: فراخوانی UserService برای افزودن کاربر
        // فعلاً نمایش موفقیت
        MessageBox.Show(
            $"کاربر '{username}' با نقش {(isAdmin ? "ادمین" : "کاربر")} ایجاد شد.\n\nدر فاز بعدی، این عملیات در دیتابیس ثبت خواهد شد.",
            "موفق",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

        DialogResult = true;
        Close();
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
