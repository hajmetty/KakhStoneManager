using System.Windows;
using Kakh.Modules.Auth;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Kakh.App.Views.Auth;

/// <summary>
/// ViewModel صفحه ورود
/// </summary>
public partial class LoginViewModel : ObservableObject
{
    private readonly IUserService _userService;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _hasError = false;

    [ObservableProperty]
    private bool _isLoading = false;

    public LoginViewModel(IUserService userService)
    {
        _userService = userService;
    }

    /// <summary>
    /// پیش‌فرض بدون پارامتر — در نسخه نهایی با DI تزریق می‌شود
    /// </summary>
    public LoginViewModel() : this(null!)
    {
        // NOTE: در پیاده‌سازی نهایی، این ViewModel از طریق DI با IUserService پر می‌شود
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            ShowError("نام کاربری و رمز عبور را وارد کنید.");
            return;
        }

        IsLoading = true;
        HasError = false;

        try
        {
            if (_userService == null!)
            {
                await Task.Delay(500);
                ShowError("در پیاده‌سازی نهایی، ورود در اینجا انجام می‌شود.");
                return;
            }

            var result = await _userService.LoginAsync(Username, Password);

            if (result.IsSuccessful)
            {
                ErrorMessage = string.Empty;
                HasError = false;
            }
            else
            {
                ShowError(result.ErrorMessage ?? "ورود ناموفق بود.");
            }
        }
        catch (Exception ex)
        {
            ShowError($"خطای غیرمنتظره: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ShowError(string message)
    {
        ErrorMessage = message;
        HasError = true;
    }
}
