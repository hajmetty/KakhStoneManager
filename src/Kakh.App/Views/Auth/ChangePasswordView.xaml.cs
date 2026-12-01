using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Kakh.Modules.Auth;

namespace Kakh.App.Views.Auth;

/// <summary>
/// صفحه تغییر رمز عبور
/// - تأیید دو مرحله‌ای: رمز جدید و تکرار باید یکسان باشند (مانند تغییر رمز ویندوز)
/// - هشدار زبان فارسی: اگر زبان کیبورد FA باشد، پیام هشدار نمایش داده می‌شود
///   و دکمه «تغییر رمز» غیرفعال می‌ماند تا زمانی که زبان به EN تغییر کند
/// - شاخص قدرت رمز
/// - نشانگر تطابق رمز جدید و تأیید
/// </summary>
public partial class ChangePasswordView : Window
{
    private readonly IUserService? _userService;
    private readonly IPasswordValidator? _passwordValidator;
    private readonly int _userId;
    private readonly DispatcherTimer _languageCheckTimer;

    public bool PasswordChanged { get; private set; } = false;

    /// <summary>
    /// برای حالت بدون کاربر واردشده (نمونه اولیه)
    /// </summary>
    public ChangePasswordView() : this(null, null, 0)
    {
    }

    public ChangePasswordView(IUserService? userService, IPasswordValidator? passwordValidator, int userId)
    {
        InitializeComponent();
        _userService = userService;
        _passwordValidator = passwordValidator;
        _userId = userId;

        // تایمر بررسی زبان کیبورد — هر ۵۰۰ میلی‌ثانیه
        _languageCheckTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _languageCheckTimer.Tick += CheckKeyboardLanguage;
        _languageCheckTimer.Start();

        Loaded += (s, e) => CurrentPasswordBox.Focus();
        Unloaded += (s, e) => _languageCheckTimer.Stop();
    }

    /// <summary>
    /// بررسی زبان کیبورد فعلی
    /// اگر فارسی باشد، هشدار نمایش داده می‌شود و دکمه غیرفعال می‌شود
    /// </summary>
    private void CheckKeyboardLanguage(object? sender, EventArgs e)
    {
        // در WPF، از InputLanguageManager برای تشخیص زبان کیبورد استفاده می‌شود
        var currentLanguage = System.Windows.Input.InputLanguageManager.Current?.CurrentInputLanguage;
        var isPersian = currentLanguage != null &&
                       (currentLanguage.Name.StartsWith("fa", StringComparison.OrdinalIgnoreCase) ||
                        currentLanguage.Name.StartsWith("fa-IR", StringComparison.OrdinalIgnoreCase));

        if (isPersian)
        {
            PersianLanguageWarning.Visibility = Visibility.Visible;
            ChangeButton.IsEnabled = false;
        }
        else
        {
            PersianLanguageWarning.Visibility = Visibility.Collapsed;
            // فعال‌سازی دکمه فقط اگر همه فیلدها پر شده باشند و تطابق داشته باشند
            UpdateChangeButtonState();
        }
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        UpdatePasswordStrength();
        UpdateMatchIndicator();
        UpdateChangeButtonState();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && ChangeButton.IsEnabled)
        {
            ChangeButton_Click(sender, e);
        }
        else if (e.Key == Key.Escape)
        {
            CancelButton_Click(sender, e);
        }
    }

    /// <summary>
    /// شاخص قدرت رمز (weak/medium/strong)
    /// </summary>
    private void UpdatePasswordStrength()
    {
        var password = NewPasswordBox.Password;
        if (string.IsNullOrEmpty(password))
        {
            PasswordStrengthFill.Width = 0;
            PasswordStrengthText.Text = string.Empty;
            return;
        }

        int score = 0;
        if (password.Length >= 8) score++;
        if (password.Length >= 12) score++;
        if (password.Any(char.IsLetter)) score++;
        if (password.Any(char.IsDigit)) score++;
        if (password.Any(c => !char.IsLetterOrDigit(c))) score++;

        var (color, label, width) = score switch
        {
            0 or 1 => ("#D32F2F", "بسیار ضعیف", 30.0),
            2 => ("#FFC107", "ضعیف", 60.0),
            3 => ("#FFEB3B", "متوسط", 120.0),
            4 => ("#8BC34A", "خوب", 180.0),
            _ => ("#4CAF50", "قوی", 240.0)
        };

        PasswordStrengthFill.Width = width;
        PasswordStrengthFill.Background = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom(color);
        PasswordStrengthText.Text = label;
    }

    /// <summary>
    /// نشانگر تطابق رمز جدید و تأیید
    /// </summary>
    private void UpdateMatchIndicator()
    {
        var newPwd = NewPasswordBox.Password;
        var confirmPwd = ConfirmPasswordBox.Password;

        if (string.IsNullOrEmpty(confirmPwd))
        {
            MatchIndicator.Text = string.Empty;
            return;
        }

        if (newPwd == confirmPwd)
        {
            MatchIndicator.Text = "✓ رمزها یکسان هستند";
            MatchIndicator.Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom("#4CAF50");
        }
        else
        {
            MatchIndicator.Text = "✗ رمزها یکسان نیستند";
            MatchIndicator.Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom("#D32F2F");
        }
    }

    /// <summary>
    /// فعال/غیرفعال کردن دکمه تغییر رمز بر اساس وضعیت فرم
    /// </summary>
    private void UpdateChangeButtonState()
    {
        // اگر هشدار زبان فارسی فعال است، دکمه غیرفعال می‌ماند
        if (PersianLanguageWarning.Visibility == Visibility.Visible)
        {
            ChangeButton.IsEnabled = false;
            return;
        }

        var allFilled = !string.IsNullOrEmpty(CurrentPasswordBox.Password) &&
                        !string.IsNullOrEmpty(NewPasswordBox.Password) &&
                        !string.IsNullOrEmpty(ConfirmPasswordBox.Password);

        var passwordsMatch = NewPasswordBox.Password == ConfirmPasswordBox.Password;

        ChangeButton.IsEnabled = allFilled && passwordsMatch;
    }

    private async void ChangeButton_Click(object sender, RoutedEventArgs e)
    {
        var currentPwd = CurrentPasswordBox.Password;
        var newPwd = NewPasswordBox.Password;
        var confirmPwd = ConfirmPasswordBox.Password;

        // اعتبارسنجی نهایی
        if (newPwd != confirmPwd)
        {
            ShowError("رمز جدید و تأیید یکسان نیستند.");
            return;
        }

        // اعتبارسنجی رمز با IPasswordValidator
        if (_passwordValidator != null)
        {
            var validation = _passwordValidator.Validate(newPwd);
            if (!validation.IsValid)
            {
                ShowError(string.Join(" ", validation.Errors));
                return;
            }
        }

        ChangeButton.IsEnabled = false;
        ChangeButton.Content = "در حال تغییر...";

        try
        {
            if (_userService == null)
            {
                ShowError("در پیاده‌سازی نهایی، تغییر رمز در اینجا انجام می‌شود.");
                return;
            }

            var result = await _userService.ChangePasswordAsync(_userId, currentPwd, newPwd, confirmPwd);

            if (result.IsSuccessful)
            {
                ShowSuccess("رمز عبور با موفقیت تغییر یافت.");
                PasswordChanged = true;

                // پس از ۲ ثانیه، پنجره بسته می‌شود
                await Task.Delay(2000);
                DialogResult = true;
                Close();
            }
            else
            {
                ShowError(result.ErrorMessage ?? "تغییر رمز ناموفق بود.");
                CurrentPasswordBox.Clear();
                CurrentPasswordBox.Focus();
            }
        }
        catch (Exception ex)
        {
            ShowError($"خطای غیرمنتظره: {ex.Message}");
        }
        finally
        {
            ChangeButton.IsEnabled = true;
            ChangeButton.Content = "تغییر رمز";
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
        SuccessBorder.Visibility = Visibility.Collapsed;
    }

    private void ShowSuccess(string message)
    {
        SuccessText.Text = message;
        SuccessBorder.Visibility = Visibility.Visible;
        ErrorBorder.Visibility = Visibility.Collapsed;
    }
}
