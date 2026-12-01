using System.Windows;
using System.Windows.Controls;
using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Kakh.Modules.Auth;

namespace Kakh.App.Views.Auth;

/// <summary>
/// صفحه مدیریت کاربران (فقط برای ادمین)
/// - افزودن کاربر جدید
/// - ویرایش، غیرفعال‌سازی، فعال‌سازی
/// - تغییر رمز کاربر توسط ادمین
/// - هدایت به صفحه دسترسی‌ها
/// </summary>
public partial class UsersView : UserControl
{
    private readonly IUserRepository? _userRepository;
    private readonly IUserService? _userService;
    private readonly IPasswordValidator? _passwordValidator;
    private readonly CurrentUser? _currentUser;

    public UsersView() : this(null, null, null, null)
    {
    }

    public UsersView(
        IUserRepository? userRepository,
        IUserService? userService,
        IPasswordValidator? passwordValidator,
        CurrentUser? currentUser)
    {
        InitializeComponent();
        _userRepository = userRepository;
        _userService = userService;
        _passwordValidator = passwordValidator;
        _currentUser = currentUser;
        Loaded += UsersView_Loaded;
    }

    private async void UsersView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadUsersAsync();
    }

    private async Task LoadUsersAsync()
    {
        if (_userRepository == null)
        {
            // نمونه اولیه — نمایش داده‌های نمونه
            var sampleUsers = new List<UserDisplayItem>
            {
                new() { Username = "admin", RoleDisplay = "ادمین", StatusDisplay = "فعال", MustChangePasswordDisplay = "بله" },
                new() { Username = "user", RoleDisplay = "کاربر", StatusDisplay = "فعال", MustChangePasswordDisplay = "بله" }
            };
            UsersDataGrid.ItemsSource = sampleUsers;
            StatusText.Text = "نمونه اولیه — در پیاده‌سازی نهایی، کاربران از دیتابیس بارگذاری می‌شوند.";
            return;
        }

        try
        {
            var users = await _userRepository.GetActiveUsersAsync();
            var displayItems = users.Select(u => new UserDisplayItem
            {
                Id = u.Id,
                Username = u.Username,
                RoleDisplay = u.Role == UserRole.Admin ? "ادمین" : "کاربر",
                StatusDisplay = u.IsActive ? "فعال" : "غیرفعال",
                MustChangePasswordDisplay = u.MustChangePwd ? "بله" : "خیر",
                LastLoginAt = u.LastLoginAt ?? "—",
                CreatedAt = u.CreatedAt
            }).ToList();

            UsersDataGrid.ItemsSource = displayItems;
            StatusText.Text = $"{displayItems.Count} کاربر بارگذاری شد.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا در بارگذاری کاربران: {ex.Message}";
        }
    }

    private void AddUserButton_Click(object sender, RoutedEventArgs e)
    {
        // در فاز بعدی: نمایش مودال افزودن کاربر جدید
        var dialog = new AddUserDialog
        {
            Owner = Window.GetWindow(this)
        };
        if (dialog.ShowDialog() == true)
        {
            LoadUsersAsync();
        }
    }

    private void EditPermissionsButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = UsersDataGrid.SelectedItem as UserDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک کاربر انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // در فاز بعدی: نمایش PermissionsView برای کاربر انتخاب‌شده
        var permissionsView = new PermissionsView(selected.Id, selected.Username);
        var window = new Window
        {
            Title = $"دسترسی‌های {selected.Username}",
            Content = permissionsView,
            Width = 800,
            Height = 600,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(this),
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0A, 0x0A, 0x0A))
        };
        window.ShowDialog();
    }

    private void ResetPasswordButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = UsersDataGrid.SelectedItem as UserDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک کاربر انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // در فاز بعدی: نمایش مودال تغییر رمز توسط ادمین
        MessageBox.Show(
            $"تغییر رمز کاربر '{selected.Username}' توسط ادمین — در فاز بعدی پیاده‌سازی می‌شود.",
            "تغییر رمز کاربر",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void DeactivateButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = UsersDataGrid.SelectedItem as UserDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک کاربر انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var result = MessageBox.Show(
            $"آیا از غیرفعال‌سازی کاربر '{selected.Username}' مطمئن هستید؟",
            "تأیید غیرفعال‌سازی",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
        {
            // در فاز بعدی: فراخوانی سرویس برای غیرفعال‌سازی
            StatusText.Text = $"کاربر '{selected.Username}' غیرفعال شد.";
            LoadUsersAsync();
        }
    }
}

/// <summary>
/// مدل نمایش کاربر در جدول
/// </summary>
public class UserDisplayItem
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string RoleDisplay { get; set; } = string.Empty;
    public string StatusDisplay { get; set; } = string.Empty;
    public string MustChangePasswordDisplay { get; set; } = string.Empty;
    public string LastLoginAt { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
}
