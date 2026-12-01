using System.Windows;
using System.Windows.Controls;
using Kakh.Modules.Auth;

namespace Kakh.App.Views.Auth;

/// <summary>
/// صفحه تخصیص دسترسی‌های کاربر به ماژول‌ها
/// ادمین می‌تواند برای هر کاربر User، دسترسی‌های View/Add/Edit/Delete/Print
/// هر ماژول را به‌صورت جداگانه تنظیم کند.
/// </summary>
public partial class PermissionsView : UserControl
{
    private readonly IPermissionService? _permissionService;
    private readonly CurrentUser? _currentUser;
    private readonly int _userId;

    public PermissionsView() : this(0, "—")
    {
    }

    public PermissionsView(int userId, string username) : this(null, null, userId, username)
    {
    }

    public PermissionsView(IPermissionService? permissionService, CurrentUser? currentUser, int userId, string username)
    {
        InitializeComponent();
        _permissionService = permissionService;
        _currentUser = currentUser;
        _userId = userId;
        UsernameText.Text = username;
        Loaded += PermissionsView_Loaded;
    }

    private async void PermissionsView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadPermissionsAsync();
    }

    private async Task LoadPermissionsAsync()
    {
        // همه ماژول‌های موجود
        var allModules = new[]
        {
            ("dashboard", "داشبورد"),
            ("invoices", "فاکتورها"),
            ("products", "کالاها و واحدها"),
            ("customers", "مشتریان"),
            ("sms-panel", "پنل پیامکی"),
            ("returns", "برگشت از فروش"),
            ("inventory", "ورود و خروج انبار"),
            ("income-expense", "درآمد و هزینه"),
            ("balance-reports", "تراز مالی و گزارش‌ها"),
            ("debtors", "گزارش بدهکاران"),
            ("activity-log", "گزارش فعالیت‌ها"),
            ("backup", "پشتیبان‌گیری"),
            ("users-permissions", "کاربران و دسترسی‌ها"),
            ("settings", "تنظیمات")
        };

        var displayItems = new List<PermissionDisplayItem>();

        if (_permissionService == null)
        {
            // نمونه اولیه — همه دسترسی‌ها خالی
            foreach (var (key, name) in allModules)
            {
                displayItems.Add(new PermissionDisplayItem
                {
                    ModuleKey = key,
                    ModuleName = name,
                    CanView = false,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanPrint = false
                });
            }
        }
        else
        {
            // بارگذاری از سرویس
            var permissions = await _permissionService.GetUserPermissionsAsync(_userId);
            var permissionsDict = permissions.ToDictionary(p => p.ModuleKey);

            foreach (var (key, name) in allModules)
            {
                if (permissionsDict.TryGetValue(key, out var p))
                {
                    displayItems.Add(new PermissionDisplayItem
                    {
                        ModuleKey = key,
                        ModuleName = name,
                        CanView = p.CanView,
                        CanAdd = p.CanAdd,
                        CanEdit = p.CanEdit,
                        CanDelete = p.CanDelete,
                        CanPrint = p.CanPrint
                    });
                }
                else
                {
                    displayItems.Add(new PermissionDisplayItem
                    {
                        ModuleKey = key,
                        ModuleName = name,
                        CanView = false,
                        CanAdd = false,
                        CanEdit = false,
                        CanDelete = false,
                        CanPrint = false
                    });
                }
            }
        }

        PermissionsDataGrid.ItemsSource = displayItems;
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_permissionService == null || _currentUser == null)
        {
            MessageBox.Show("در پیاده‌سازی نهایی، دسترسی‌ها در اینجا ذخیره می‌شوند.",
                "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var items = PermissionsDataGrid.ItemsSource as IEnumerable<PermissionDisplayItem>;
        if (items == null) return;

        try
        {
            foreach (var item in items)
            {
                await _permissionService.SetModulePermissionAsync(_currentUser.Id, _userId, new ModulePermission
                {
                    UserId = _userId,
                    ModuleKey = item.ModuleKey,
                    CanView = item.CanView,
                    CanAdd = item.CanAdd,
                    CanEdit = item.CanEdit,
                    CanDelete = item.CanDelete,
                    CanPrint = item.CanPrint
                });
            }

            MessageBox.Show("دسترسی‌ها با موفقیت ذخیره شدند.",
                "موفق", MessageBoxButton.OK, MessageBoxImage.Information);

            var parentWindow = Window.GetWindow(this);
            parentWindow?.Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"خطا در ذخیره دسترسی‌ها: {ex.Message}",
                "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        var parentWindow = Window.GetWindow(this);
        parentWindow?.Close();
    }
}

public class PermissionDisplayItem
{
    public string ModuleKey { get; set; } = string.Empty;
    public string ModuleName { get; set; } = string.Empty;
    public bool CanView { get; set; }
    public bool CanAdd { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanPrint { get; set; }
}
