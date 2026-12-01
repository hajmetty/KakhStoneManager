using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Modules.Invoices;

namespace Kakh.App.Views.Invoices;

/// <summary>
/// صفحه لیست فاکتورها
/// - نمایش به ترتیب شماره
/// - درج تاریخ، نام مشتری، مبلغ نهایی، دریافتی، مانده، وضعیت
/// - رنگ‌بندی وضعیت: تسویه (سبز)، بدهکار (سفید)، ابطال (قرمز)
/// - آیکون‌های عملیات: مشاهده، ویرایش، ابطال، چاپ
/// - جستجوی عمیق با شماره، نام مشتری، موبایل
/// </summary>
public partial class InvoicesView : UserControl
{
    private readonly IInvoiceService? _invoiceService;
    private readonly IPersianCalendarService _calendar;
    private readonly int _currentUserId;

    private List<InvoiceDisplayItem> _allInvoices = new();

    public InvoicesView() : this(null, new PersianCalendarService(), 0)
    {
    }

    public InvoicesView(IInvoiceService? invoiceService, IPersianCalendarService calendar, int currentUserId)
    {
        InitializeComponent();
        _invoiceService = invoiceService;
        _calendar = calendar;
        _currentUserId = currentUserId;
        Loaded += InvoicesView_Loaded;
    }

    private async void InvoicesView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadInvoicesAsync();
    }

    private async Task LoadInvoicesAsync()
    {
        try
        {
            if (_invoiceService == null)
            {
                _allInvoices = GetSampleInvoices();
                InvoicesDataGrid.ItemsSource = _allInvoices;
                UpdateSummary();
                StatusText.Text = "نمونه اولیه — در پیاده‌سازی نهایی، فاکتورها از دیتابیس بارگذاری می‌شوند.";
                return;
            }

            var invoices = await _invoiceService.GetAllAsync();
            _allInvoices = invoices.Select(MapToDisplay).ToList();
            InvoicesDataGrid.ItemsSource = _allInvoices;
            UpdateSummary();
            StatusText.Text = $"{_allInvoices.Count} فاکتور بارگذاری شد.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
    }

    private void UpdateSummary()
    {
        SettledCountText.Text = _allInvoices.Count(i => i.Status == InvoiceStatus.Settled).ToString();
        DebtorCountText.Text = _allInvoices.Count(i => i.Status == InvoiceStatus.Debtor).ToString();
        VoidedCountText.Text = _allInvoices.Count(i => i.IsVoided).ToString();
    }

    private static InvoiceDisplayItem MapToDisplay(Invoice inv)
    {
        return new InvoiceDisplayItem
        {
            Id = inv.Id,
            InvoiceNumber = inv.InvoiceNumber,
            DateDisplay = $"{inv.PersianYear}/{inv.PersianMonth:00}/{inv.PersianDay:00}",
            CustomerName = inv.Customer != null ? $"{inv.Customer.FirstName} {inv.Customer.LastName}" : "—",
            TotalDisplay = AmountFormatter.Format(inv.TotalAmount),
            ReceivedDisplay = AmountFormatter.Format(inv.ReceivedAmount),
            RemainingDisplay = AmountFormatter.Format(inv.RemainingAmount),
            Status = inv.Status,
            IsVoided = inv.IsVoided,
            StatusDisplay = inv.IsVoided ? "🚫 ابطالی" :
                            inv.Status == InvoiceStatus.Settled ? "✓ تسویه" :
                            inv.Status == InvoiceStatus.Preorder ? "📦 پیش‌خرید" :
                            inv.Status == InvoiceStatus.Debtor ? "بدهکار" : "—"
        };
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var keyword = SearchBox.Text.Trim();
        if (string.IsNullOrEmpty(keyword))
        {
            InvoicesDataGrid.ItemsSource = _allInvoices;
            return;
        }

        var lower = keyword.ToLower();
        var filtered = _allInvoices
            .Where(i => i.InvoiceNumber.ToLower().Contains(lower) ||
                        i.CustomerName.ToLower().Contains(lower))
            .ToList();
        InvoicesDataGrid.ItemsSource = filtered;
        StatusText.Text = $"نتایج جستجو: {filtered.Count} فاکتور";
    }

    private void NewInvoiceButton_Click(object sender, RoutedEventArgs e)
    {
        var editor = new InvoiceEditorView
        {
            Owner = Window.GetWindow(this)
        };
        if (editor.ShowDialog() == true)
        {
            LoadInvoicesAsync();
        }
    }

    private void ViewButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = InvoicesDataGrid.SelectedItem as InvoiceDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک فاکتور انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // در فاز بعدی: نمایش فرم مشاهده کامل فاکتور
        MessageBox.Show(
            $"مشاهده فاکتور: {selected.InvoiceNumber}\n" +
            $"مشتری: {selected.CustomerName}\n" +
            $"مبلغ: {selected.TotalDisplay} ریال\n" +
            $"وضعیت: {selected.StatusDisplay}\n\n" +
            "در فرم کامل، اقلام، چک‌ها و توضیحات نمایش داده می‌شود.",
            "مشاهده فاکتور",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = InvoicesDataGrid.SelectedItem as InvoiceDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک فاکتور انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (selected.IsVoided)
        {
            MessageBox.Show("فاکتور ابطال‌شده قابل ویرایش نیست.",
                "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // در فاز بعدی: نمایش فرم ویرایش
        MessageBox.Show($"ویرایش فاکتور {selected.InvoiceNumber} — در فاز بعدی پیاده‌سازی می‌شود.",
            "ویرایش", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void VoidButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = InvoicesDataGrid.SelectedItem as InvoiceDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک فاکتور برای ابطال انتخاب کنید.",
                "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (selected.IsVoided)
        {
            MessageBox.Show("این فاکتور قبلاً ابطال شده است.",
                "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var reason = ShowInputDialog("ابطال فاکتور",
            $"علت ابطال فاکتور {selected.InvoiceNumber} را وارد کنید:");

        if (string.IsNullOrEmpty(reason)) return;

        if (_invoiceService != null)
        {
            var result = await _invoiceService.VoidAsync(_currentUserId, selected.Id, reason);
            if (result.IsSuccessful)
            {
                MessageBox.Show("فاکتور با موفقیت ابطال شد. مهر قرمز ابطال روی فاکتور درج می‌شود.",
                    "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadInvoicesAsync();
            }
            else
            {
                MessageBox.Show(result.ErrorMessage ?? "خطا در ابطال فاکتور.",
                    "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        else
        {
            MessageBox.Show("فاکتور با موفقیت ابطال شد (نمونه اولیه).",
                "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void PrintButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = InvoicesDataGrid.SelectedItem as InvoiceDisplayItem;
        if (selected == null)
        {
            MessageBox.Show("یک فاکتور برای چاپ انتخاب کنید.",
                "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // در فاز بعدی: تولید PDF با QuestPDF و نمایش در پیش‌نمایش
        MessageBox.Show(
            $"چاپ فاکتور: {selected.InvoiceNumber}\n\n" +
            "PDF با ویژگی‌های زیر تولید می‌شود:\n" +
            "• واترمارک لوگوی فروشگاه در پس‌زمینه\n" +
            "• مبلغ به حروف فارسی\n" +
            "• بیت شعر یا جمله اخلاقی تصادفی\n" +
            "• آدرس فروشگاه در پاورقی\n" +
            "• مهر ابطال (در صورت ابطال)\n" +
            "• مهر پیش‌خرید (در صورت پیش‌خرید)",
            "چاپ فاکتور",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private string? ShowInputDialog(string title, string prompt)
    {
        // مودال ساده برای ورود متن
        var window = new Window
        {
            Title = title,
            Width = 400,
            Height = 200,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(this),
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0A, 0x0A, 0x0A)),
            FontFamily = new System.Windows.Media.FontFamily("Vazirmatn")
        };

        var stack = new StackPanel { Margin = new Thickness(20) };
        var label = new TextBlock
        {
            Text = prompt,
            Foreground = System.Windows.Media.Brushes.Gold,
            Margin = new Thickness(0, 0, 0, 10)
        };
        var textBox = new TextBox
        {
            FontSize = 14,
            Padding = new Thickness(8),
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1A, 0x1A, 0x1A)),
            Foreground = System.Windows.Media.Brushes.White
        };
        var btnPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 15, 0, 0)
        };
        var okBtn = new Button { Content = "تأیید", Width = 100, Padding = new Thickness(0, 8), Margin = new Thickness(0, 0, 10, 0) };
        var cancelBtn = new Button { Content = "انصراف", Width = 100, Padding = new Thickness(0, 8) };
        btnPanel.Children.Add(okBtn);
        btnPanel.Children.Add(cancelBtn);
        stack.Children.Add(label);
        stack.Children.Add(textBox);
        stack.Children.Add(btnPanel);
        window.Content = stack;

        okBtn.Click += (s, e) => { window.DialogResult = true; window.Close(); };
        cancelBtn.Click += (s, e) => { window.DialogResult = false; window.Close(); };

        return window.ShowDialog() == true ? textBox.Text : null;
    }

    private List<InvoiceDisplayItem> GetSampleInvoices()
    {
        return new List<InvoiceDisplayItem>
        {
            new() { Id = 1, InvoiceNumber = "001-20-09-1405", DateDisplay = "1405/09/20",
                    CustomerName = "علی محمدی", TotalDisplay = "۱۲٬۰۰۰٬۰۰۰",
                    ReceivedDisplay = "۱۲٬۰۰۰٬۰۰۰", RemainingDisplay = "۰",
                    Status = InvoiceStatus.Settled, IsVoided = false, StatusDisplay = "✓ تسویه" },
            new() { Id = 2, InvoiceNumber = "002-20-09-1405", DateDisplay = "1405/09/20",
                    CustomerName = "فاطمه احمدی", TotalDisplay = "۸٬۵۰۰٬۰۰۰",
                    ReceivedDisplay = "۳٬۵۰۰٬۰۰۰", RemainingDisplay = "۵٬۰۰۰٬۰۰۰",
                    Status = InvoiceStatus.Debtor, IsVoided = false, StatusDisplay = "بدهکار" },
            new() { Id = 3, InvoiceNumber = "003-21-09-1405", DateDisplay = "1405/09/21",
                    CustomerName = "حسین رضایی", TotalDisplay = "۱۵٬۰۰۰٬۰۰۰",
                    ReceivedDisplay = "۰", RemainingDisplay = "۱۵٬۰۰۰٬۰۰۰",
                    Status = InvoiceStatus.Preorder, IsVoided = false, StatusDisplay = "📦 پیش‌خرید" },
            new() { Id = 4, InvoiceNumber = "004-22-09-1405", DateDisplay = "1405/09/22",
                    CustomerName = "مریم کریمی", TotalDisplay = "۶٬۰۰۰٬۰۰۰",
                    ReceivedDisplay = "۶٬۰۰۰٬۰۰۰", RemainingDisplay = "۰",
                    Status = InvoiceStatus.Void, IsVoided = true, StatusDisplay = "🚫 ابطالی" }
        };
    }
}

public class InvoiceDisplayItem
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string DateDisplay { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string TotalDisplay { get; set; } = string.Empty;
    public string ReceivedDisplay { get; set; } = string.Empty;
    public string RemainingDisplay { get; set; } = string.Empty;
    public InvoiceStatus Status { get; set; }
    public bool IsVoided { get; set; }
    public string StatusDisplay { get; set; } = string.Empty;
}
