using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Modules.Messaging;

namespace Kakh.App.Views.Sms;

/// <summary>
/// پنل پیامکی
/// - تنظیمات سرویس (ملی پیامک / کاوه‌نگار)
/// - شماره فرستنده (قابل ویرایش)
/// - کلید API / توکن (رمزنگاری‌شده AES-256)
/// - نام کاربری و رمز (فقط ملی پیامک)
/// - متن پیام قابل ویرایش
/// - لیست شماره موبایل مشتریان (قابل انتخاب جداگانه یا همه)
/// - ارسال گروهی
/// </summary>
public partial class SmsPanelView : UserControl
{
    private readonly ISmsService? _smsService;
    private readonly IPersianCalendarService _calendar;
    private readonly int _currentUserId;

    private List<RecipientItem> _recipients = new();

    public SmsPanelView() : this(null, new PersianCalendarService(), 0)
    {
    }

    public SmsPanelView(ISmsService? smsService, IPersianCalendarService calendar, int currentUserId)
    {
        InitializeComponent();
        _smsService = smsService;
        _calendar = calendar;
        _currentUserId = currentUserId;
        Loaded += SmsPanelView_Loaded;
    }

    private async void SmsPanelView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadSettingsAsync();
        await LoadRecipientsAsync();
        UpdateSelectedCount();
    }

    private async Task LoadSettingsAsync()
    {
        if (_smsService == null)
        {
            // نمونه اولیه — خالی
            return;
        }

        try
        {
            var settings = await _smsService.GetSettingsAsync();
            if (settings != null)
            {
                ProviderCombo.SelectedIndex = settings.Provider == SmsProvider.Melipayamak ? 0 : 1;
                SenderNumberBox.Text = settings.SenderNumber ?? string.Empty;
                ApiTokenBox.Text = settings.ApiToken ?? string.Empty;
                UsernameBox.Text = settings.Username ?? string.Empty;
                PasswordBox.Password = settings.Password ?? string.Empty;
                MessageBox.Text = settings.DefaultText ?? string.Empty;
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا در بارگذاری تنظیمات: {ex.Message}";
        }
    }

    private async Task LoadRecipientsAsync()
    {
        // نمونه اولیه از مشتریان
        _recipients = new List<RecipientItem>
        {
            new() { CustomerId = 1, Name = "علی محمدی", Mobile = "09171111111", IsSelected = false },
            new() { CustomerId = 2, Name = "فاطمه احمدی", Mobile = "09172222222", IsSelected = false },
            new() { CustomerId = 3, Name = "حسین رضایی", Mobile = "09173333333", IsSelected = false },
            new() { CustomerId = 4, Name = "مریم کریمی", Mobile = "09175555555", IsSelected = false }
        };

        RenderRecipients();
    }

    private void RenderRecipients()
    {
        RecipientsList.Children.Clear();

        foreach (var r in _recipients)
        {
            var checkbox = new CheckBox
            {
                Content = $"{r.Name} — {PersianDate.ToPersianDigits(r.Mobile)}",
                Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0xF5, 0xE6, 0xC8)),
                FontSize = 13,
                Margin = new Thickness(0, 4),
                IsChecked = r.IsSelected
            };

            checkbox.Checked += (s, e) => { r.IsSelected = true; UpdateSelectedCount(); };
            checkbox.Unchecked += (s, e) => { r.IsSelected = false; UpdateSelectedCount(); };

            RecipientsList.Children.Add(checkbox);
        }
    }

    private void UpdateSelectedCount()
    {
        var count = _recipients.Count(r => r.IsSelected);
        SelectedCountText.Text = $"{PersianDate.ToPersianDigits(count)} انتخاب شده";
    }

    private void SelectAllButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in _recipients)
            r.IsSelected = true;
        RenderRecipients();
        UpdateSelectedCount();
    }

    private void DeselectAllButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in _recipients)
            r.IsSelected = false;
        RenderRecipients();
        UpdateSelectedCount();
    }

    private async void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var settings = new SmsSetting
        {
            Id = 1,
            Provider = ProviderCombo.SelectedIndex == 0 ? SmsProvider.Melipayamak : SmsProvider.Kavehnegar,
            SenderNumber = SenderNumberBox.Text.Trim(),
            ApiToken = ApiTokenBox.Text.Trim(),
            Username = UsernameBox.Text.Trim(),
            Password = PasswordBox.Password,
            DefaultText = MessageBox.Text
        };

        if (_smsService == null)
        {
            ShowStatus(
                $"تنظیمات ذخیره شد (نمونه اولیه):\n" +
                $"سرویس: {settings.Provider}\n" +
                $"شماره فرستنده: {settings.SenderNumber}\n" +
                $"توکن: {settings.ApiToken?.Substring(0, Math.Min(10, settings.ApiToken?.Length ?? 0))}...\n\n" +
                "در پیاده‌سازی نهایی:\n" +
                "• توکن و رمزها با AES-256 رمزنگاری می‌شوند\n" +
                "• در دیتابیس ذخیره می‌شوند",
                true);
            return;
        }

        try
        {
            var success = await _smsService.UpdateSettingsAsync(_currentUserId, settings);
            if (success)
                ShowStatus("تنظیمات با موفقیت ذخیره شد. توکن‌ها با AES-256 رمزنگاری شدند.", true);
            else
                ShowStatus("خطا در ذخیره تنظیمات.", false);
        }
        catch (Exception ex)
        {
            ShowStatus($"خطا: {ex.Message}", false);
        }
    }

    private async void TestConnectionButton_Click(object sender, RoutedEventArgs e)
    {
        if (_smsService == null)
        {
            ShowStatus("تست اتصال: سرویس در دسترس است (نمونه اولیه).", true);
            return;
        }

        try
        {
            StatusText.Text = "در حال تست اتصال...";
            var result = await _smsService.TestConnectionAsync();
            if (result)
                ShowStatus("اتصال به سرویس پیامک برقرار است.", true);
            else
                ShowStatus("اتصال برقرار نشد. تنظیمات را بررسی کنید.", false);
        }
        catch (Exception ex)
        {
            ShowStatus($"خطا در تست: {ex.Message}", false);
        }
    }

    private async void SendButton_Click(object sender, RoutedEventArgs e)
    {
        var selectedMobiles = _recipients.Where(r => r.IsSelected).Select(r => r.Mobile).ToList();
        var message = MessageBox.Text.Trim();

        if (selectedMobiles.Count == 0)
        {
            ShowStatus("حداقل یک گیرنده انتخاب کنید.", false);
            return;
        }

        if (string.IsNullOrEmpty(message))
        {
            ShowStatus("متن پیام را وارد کنید.", false);
            return;
        }

        SendButton.IsEnabled = false;
        SendButton.Content = "📨 در حال ارسال...";

        try
        {
            if (_smsService == null)
            {
                ShowStatus(
                    $"ارسال پیامک به {selectedMobiles.Count} گیرنده (نمونه اولیه):\n" +
                    $"گیرندگان: {string.Join(", ", selectedMobiles)}\n" +
                    $"متن: {message.Substring(0, Math.Min(50, message.Length))}...",
                    true);
                return;
            }

            var result = await _smsService.SendBulkSmsAsync(selectedMobiles, message);
            if (result.IsSuccessful)
            {
                ShowStatus($"پیامک به‌طور موفق به {selectedMobiles.Count} گیرنده ارسال شد.", true);
            }
            else
            {
                ShowStatus(result.ErrorMessage ?? "خطا در ارسال.", false);
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"خطا: {ex.Message}", false);
        }
        finally
        {
            SendButton.IsEnabled = true;
            SendButton.Content = "📨 ارسال پیامک به انتخاب‌شده‌ها";
        }
    }

    private void ShowStatus(string message, bool isSuccess)
    {
        StatusText.Text = message;
        StatusText.Foreground = isSuccess
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xC8, 0xE6, 0xC9))
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0xCD, 0xD2));

        StatusBorder.BorderBrush = isSuccess
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x4C, 0xAF, 0x50))
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xD3, 0x2F, 0x2F));
    }
}

public class RecipientItem
{
    public int CustomerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public bool IsSelected { get; set; }
}
