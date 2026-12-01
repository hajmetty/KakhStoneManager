using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Kakh.App.Views.Business;
using Kakh.App.Views.Common;
using Kakh.App.Views.Dashboard;
using Kakh.App.Views.Invoices;
using Kakh.App.Views.Finance;
using Kakh.App.Views.Reports;
using Kakh.App.Views.Security;
using Kakh.App.Views.Sms;
using Kakh.Core.Licensing;
using Kakh.Core.Localization;
using Kakh.Modules.Search;
using Kakh.UI.Themes;

namespace Kakh.App.Views;

/// <summary>
/// پنجره اصلی برنامه
/// - نوار بالا: تاریخ/ساعت، جستجوی سراسری، حالت روز/شب، نوع کاربری، خروج
/// - منوی عمودی سمت راست با ۱۴ منو و آیکون
/// - جستجوی سراسری با Popup نتایج
/// - پشتیبانی از حالت read-only (trial expired)
/// </summary>
public partial class MainWindow : Window
{
    private readonly IPersianCalendarService _calendar;
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _searchDebounceTimer;

    // View‌های ماژول‌ها
    private ProductsView? _productsView;
    private CustomersView? _customersView;
    private InventoryView? _inventoryView;
    private StoreInfoView? _storeInfoView;
    private InvoicesView? _invoicesView;
    private ReturnsView? _returnsView;
    private FinanceView? _financeView;
    private BalanceReportsView? _balanceReportsView;
    private DebtorsReportView? _debtorsReportView;
    private ActivityLogView? _activityLogView;
    private DashboardView? _dashboardView;
    private SmsPanelView? _smsPanelView;
    private BackupView? _backupView;

    // سرویس‌ها
    private IThemeService? _themeService;
    private IGlobalSearchService? _searchService;
    private ILicenseService? _licenseService;

    private string _currentSearchKeyword = string.Empty;
    private bool _isReadOnlyMode = false;

    public MainWindow()
    {
        InitializeComponent();
        _calendar = new PersianCalendarService();

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += UpdateClock;
        _clockTimer.Start();

        _searchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _searchDebounceTimer.Tick += async (s, e) =>
        {
            _searchDebounceTimer.Stop();
            await PerformSearchAsync(_currentSearchKeyword);
        };

        UpdateClock(null, EventArgs.Empty);
        Loaded += MainWindow_Loaded;
    }

    /// <summary>
    /// تزریق سرویس‌ها از خارج (در پیاده‌سازی نهایی از DI)
    /// </summary>
    public void InitializeServices(
        IThemeService themeService,
        IGlobalSearchService searchService,
        ILicenseService? licenseService = null)
    {
        _themeService = themeService;
        _searchService = searchService;
        _licenseService = licenseService;
        _themeService.Initialize();
        UpdateThemeButton();

        // بررسی وضعیت لایسنس
        if (_licenseService != null)
        {
            _isReadOnlyMode = _licenseService.IsReadOnly;

            if (_isReadOnlyMode)
            {
                // نمایش هشدار در لود
                Loaded += (s, e) =>
                {
                    NotificationService.Warning(
                        "دوره آزمایشی به پایان رسیده",
                        "فقط مشاهده امکان‌پذیر است. برای فعال‌سازی دائمی، با پشتیبانی تماس بگیرید.");
                };
            }
        }
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // راه‌اندازی سیستم نوتیفیکیشن
        if (Content is Panel rootPanel)
        {
            NotificationService.Initialize(rootPanel);
        }

        // اگر سرویس‌ها تزریق نشده‌اند، حالت نمونه اولیه
        if (_themeService == null)
        {
            // حالت نمونه اولیه — بدون تم پویا
        }

        ShowDashboard();
    }

    private void UpdateClock(object? sender, EventArgs e)
    {
        var now = _calendar.NowInTehran();
        var pdate = _calendar.NowInTehranAsPersianDate();
        DateText.Text = pdate.ToPersianLong();
        TimeText.Text = $"{_calendar.FormatTime(now)}";
    }

    private void ExitButton_Click(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown();
    }

    // ===== تم روز/شب =====

    private void ThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        _themeService?.ToggleTheme();
        UpdateThemeButton();
    }

    private void UpdateThemeButton()
    {
        if (_themeService == null) return;
        ThemeToggle.Content = _themeService.CurrentTheme == AppTheme.Dark ? "🌙" : "☀";
        ThemeToggle.ToolTip = _themeService.CurrentTheme == AppTheme.Dark
            ? "حالت شب فعال — برای تغییر به حالت روز کلیک کنید"
            : "حالت روز فعال — برای تغییر به حالت شب کلیک کنید";
    }

    // ===== جستجوی سراسری =====

    private void GlobalSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var keyword = GlobalSearchBox.Text.Trim();
        _currentSearchKeyword = keyword;

        if (string.IsNullOrEmpty(keyword))
        {
            SearchPopup.IsOpen = false;
            return;
        }

        _searchDebounceTimer.Stop();
        _searchDebounceTimer.Start();
    }

    private void GlobalSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            GlobalSearchBox.Clear();
            SearchPopup.IsOpen = false;
        }
    }

    private async Task PerformSearchAsync(string keyword)
    {
        if (string.IsNullOrEmpty(keyword) || _searchService == null)
        {
            if (string.IsNullOrEmpty(keyword))
            {
                SearchPopup.IsOpen = false;
                return;
            }

            var sampleResults = GetSampleSearchResults(keyword);
            ShowSearchResults(sampleResults);
            return;
        }

        try
        {
            var results = await _searchService.SearchAsync(keyword, maxResultsPerType: 5);
            ShowSearchResults(results.ToList());
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا در جستجو: {ex.Message}";
        }
    }

    private void ShowSearchResults(List<SearchResultItem> results)
    {
        if (results.Count == 0)
        {
            SearchResultsList.ItemsSource = null;
            SearchNoResults.Visibility = Visibility.Visible;
            SearchResultsHeader.Visibility = Visibility.Collapsed;
        }
        else
        {
            SearchResultsList.ItemsSource = results;
            SearchNoResults.Visibility = Visibility.Collapsed;
            SearchResultsHeader.Text = $"نتایج جستجو ({results.Count} مورد)";
            SearchResultsHeader.Visibility = Visibility.Visible;
        }

        SearchPopup.IsOpen = true;
    }

    private void SearchResult_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border border) return;
        if (border.DataContext is not SearchResultItem result) return;

        SearchPopup.IsOpen = false;
        GlobalSearchBox.Clear();

        // هدایت به ماژول مربوطه — با متدهای مستقل (باگ ۴ اصلاح شد)
        switch (result.EntityType)
        {
            case SearchEntityType.Product:
                ShowProductsView();
                break;
            case SearchEntityType.Customer:
                ShowCustomersView();
                break;
            case SearchEntityType.Invoice:
                ShowInvoicesView();
                break;
            case SearchEntityType.Check:
                ShowInvoicesView();
                break;
            case SearchEntityType.Income:
            case SearchEntityType.Expense:
                ShowFinanceView();
                break;
        }

        StatusText.Text = $"رفت به: {result.EntityTypeDisplay} — {result.Title}";
    }

    private List<SearchResultItem> GetSampleSearchResults(string keyword)
    {
        var lower = keyword.ToLower();
        var results = new List<SearchResultItem>();

        if ("سنگ تراورتن".Contains(keyword) || "travertine".Contains(lower))
        {
            results.Add(new SearchResultItem
            {
                EntityType = SearchEntityType.Product, Id = 1,
                Title = "سنگ تراورتن عباس‌آبادی",
                Subtitle = "کد: TRV-001",
                Details = "موجودی: 150 متر مربع"
            });
        }

        if ("محمدی".Contains(keyword) || "علی".Contains(keyword))
        {
            results.Add(new SearchResultItem
            {
                EntityType = SearchEntityType.Customer, Id = 1,
                Title = "علی محمدی",
                Subtitle = "09171111111",
                Details = "بدهی: 5,000,000 ریال"
            });
        }

        if ("فاکتور".Contains(keyword) || keyword.Any(char.IsDigit))
        {
            results.Add(new SearchResultItem
            {
                EntityType = SearchEntityType.Invoice, Id = 1,
                Title = "001-20-09-1405",
                Subtitle = "علی محمدی",
                Details = "مبلغ: 12,000,000 ریال — 1405/09/20"
            });
        }

        return results;
    }

    // ===== متدهای مستقل نمایش View (باگ ۴ اصلاح شد) =====
    // این متدها از SearchResult_Click و منوها فراخوانی می‌شوند

    private void ShowDashboard()
    {
        _dashboardView ??= new DashboardView();
        MainContent.Content = _dashboardView;
        StatusText.Text = "منوی فعلی: داشبورد";
    }

    private void ShowInvoicesView()
    {
        _invoicesView ??= new InvoicesView();
        MainContent.Content = _invoicesView;
        StatusText.Text = "منوی فعلی: فاکتورها";
    }

    private void ShowProductsView()
    {
        _productsView ??= new ProductsView();
        MainContent.Content = _productsView;
        StatusText.Text = "منوی فعلی: کالاها و واحدها";
    }

    private void ShowCustomersView()
    {
        _customersView ??= new CustomersView();
        MainContent.Content = _customersView;
        StatusText.Text = "منوی فعلی: مشتریان";
    }

    private void ShowSmsPanelView()
    {
        _smsPanelView ??= new SmsPanelView();
        MainContent.Content = _smsPanelView;
        StatusText.Text = "منوی فعلی: پنل پیامکی";
    }

    private void ShowReturnsView()
    {
        _returnsView ??= new ReturnsView();
        MainContent.Content = _returnsView;
        StatusText.Text = "منوی فعلی: برگشت از فروش";
    }

    private void ShowInventoryView()
    {
        _inventoryView ??= new InventoryView();
        MainContent.Content = _inventoryView;
        StatusText.Text = "منوی فعلی: ورود و خروج انبار";
    }

    private void ShowFinanceView()
    {
        _financeView ??= new FinanceView();
        MainContent.Content = _financeView;
        StatusText.Text = "منوی فعلی: درآمد و هزینه";
    }

    private void ShowBalanceReportsView()
    {
        _balanceReportsView ??= new BalanceReportsView();
        MainContent.Content = _balanceReportsView;
        StatusText.Text = "منوی فعلی: تراز مالی و گزارش‌ها";
    }

    private void ShowDebtorsReportView()
    {
        _debtorsReportView ??= new DebtorsReportView();
        MainContent.Content = _debtorsReportView;
        StatusText.Text = "منوی فعلی: گزارش بدهکاران";
    }

    private void ShowActivityLogView()
    {
        _activityLogView ??= new ActivityLogView();
        MainContent.Content = _activityLogView;
        StatusText.Text = "منوی فعلی: گزارش فعالیت‌ها";
    }

    private void ShowBackupView()
    {
        _backupView ??= new BackupView();
        MainContent.Content = _backupView;
        StatusText.Text = "منوی فعلی: پشتیبان‌گیری";
    }

    // ===== مدیریت کلیک منوها =====

    private void DashboardMenu_Click(object sender, RoutedEventArgs e) => ShowDashboard();
    private void InvoicesMenu_Click(object sender, RoutedEventArgs e) => ShowInvoicesView();
    private void ProductsMenu_Click(object sender, RoutedEventArgs e) => ShowProductsView();
    private void CustomersMenu_Click(object sender, RoutedEventArgs e) => ShowCustomersView();
    private void SmsPanelMenu_Click(object sender, RoutedEventArgs e) => ShowSmsPanelView();
    private void ReturnsMenu_Click(object sender, RoutedEventArgs e) => ShowReturnsView();
    private void InventoryMenu_Click(object sender, RoutedEventArgs e) => ShowInventoryView();
    private void FinanceMenu_Click(object sender, RoutedEventArgs e) => ShowFinanceView();
    private void ReportsMenu_Click(object sender, RoutedEventArgs e) => ShowBalanceReportsView();
    private void DebtorsMenu_Click(object sender, RoutedEventArgs e) => ShowDebtorsReportView();
    private void ActivityLogMenu_Click(object sender, RoutedEventArgs e) => ShowActivityLogView();
    private void BackupMenu_Click(object sender, RoutedEventArgs e) => ShowBackupView();

    private void UsersMenu_Click(object sender, RoutedEventArgs e)
    {
        var usersView = new Views.Auth.UsersView();
        MainContent.Content = usersView;
        StatusText.Text = "منوی فعلی: کاربران و دسترسی‌ها";
    }

    private void SettingsMenu_Click(object sender, RoutedEventArgs e)
    {
        _storeInfoView ??= new StoreInfoView();
        MainContent.Content = _storeInfoView;
        StatusText.Text = "منوی فعلی: تنظیمات (اطلاعات فروشگاه)";
    }
}
