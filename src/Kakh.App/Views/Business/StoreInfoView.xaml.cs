using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Kakh.Modules.StoreInfo;

namespace Kakh.App.Views.Business;

/// <summary>
/// فرم ویرایش اطلاعات فروشگاه
/// - نام فروشگاه، موبایل مدیر، آدرس، شماره تماس، ارزش افزوده
/// - شماره کارت‌ها (لیست)
/// - شماره موبایل مدیر در گزارش‌های عمومی نمایش داده نمی‌شود
/// </summary>
public partial class StoreInfoView : UserControl
{
    private readonly IStoreInfoService? _storeInfoService;
    private readonly int _currentUserId;

    public StoreInfoView() : this(null, 0)
    {
    }

    public StoreInfoView(IStoreInfoService? storeInfoService, int currentUserId)
    {
        InitializeComponent();
        _storeInfoService = storeInfoService;
        _currentUserId = currentUserId;
        Loaded += StoreInfoView_Loaded;
    }

    private async void StoreInfoView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_storeInfoService == null)
        {
            // نمونه اولیه — خالی
            return;
        }

        try
        {
            var info = await _storeInfoService.GetAsync();
            NameBox.Text = info.Name;
            ManagerPhoneBox.Text = info.ManagerPhone;
            AddressBox.Text = info.Address;
            LandlinePhoneBox.Text = info.LandlinePhone;
            VatPercentBox.Text = info.DefaultVatPercent.ToString("0.##");
            CardsBox.Text = string.Join("\n", info.Cards);
        }
        catch (Exception ex)
        {
            ShowMessage($"خطا در بارگذاری: {ex.Message}", false);
        }
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_storeInfoService == null)
        {
            ShowMessage("در پیاده‌سازی نهایی، اطلاعات در دیتابیس ذخیره می‌شوند.", true);
            return;
        }

        // اعتبارسنجی
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            ShowMessage("نام فروشگاه را وارد کنید.", false);
            return;
        }

        if (!double.TryParse(VatPercentBox.Text, out var vatPercent) || vatPercent < 0 || vatPercent > 100)
        {
            ShowMessage("درصد ارزش افزوده باید عددی بین ۰ تا ۱۰۰ باشد.", false);
            return;
        }

        // اعتبارسنجی موبایل (در صورت ورود)
        var managerPhone = ManagerPhoneBox.Text.Trim();
        if (!string.IsNullOrEmpty(managerPhone))
        {
            var normalized = managerPhone.Replace(" ", "").Replace("-", "");
            if (!normalized.StartsWith("09") || normalized.Length != 11 || !normalized.All(char.IsDigit))
            {
                ShowMessage("شماره موبایل مدیر باید با ۰۹ شروع و ۱۱ رقم باشد.", false);
                return;
            }
        }

        try
        {
            var model = new StoreInfoModel
            {
                Name = NameBox.Text.Trim(),
                ManagerPhone = managerPhone,
                Address = AddressBox.Text,
                LandlinePhone = LandlinePhoneBox.Text.Trim(),
                DefaultVatPercent = vatPercent,
                Cards = CardsBox.Text
                    .Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => !string.IsNullOrEmpty(s))
                    .ToList()
            };

            var success = await _storeInfoService.UpdateAsync(_currentUserId, model);
            if (success)
            {
                ShowMessage("اطلاعات فروشگاه با موفقیت ذخیره شد.", true);
            }
            else
            {
                ShowMessage("خطا در ذخیره اطلاعات.", false);
            }
        }
        catch (Exception ex)
        {
            ShowMessage($"خطا: {ex.Message}", false);
        }
    }

    private void ReloadButton_Click(object sender, RoutedEventArgs e)
    {
        LoadAsync();
    }

    private void ShowMessage(string message, bool isSuccess)
    {
        MessageText.Text = message;
        MessageText.Foreground = isSuccess
            ? new SolidColorBrush(Color.FromRgb(0xC8, 0xE6, 0xC9))
            : new SolidColorBrush(Color.FromRgb(0xFF, 0xCD, 0xD2));

        MessageBorder.Background = isSuccess
            ? new SolidColorBrush(Color.FromRgb(0x1B, 0x33, 0x00))
            : new SolidColorBrush(Color.FromRgb(0x33, 0x0D, 0x0D));

        MessageBorder.BorderBrush = isSuccess
            ? new SolidColorBrush(Color.FromRgb(0x4C, 0xAF, 0x50))
            : new SolidColorBrush(Color.FromRgb(0xD3, 0x2F, 0x2F));

        MessageBorder.BorderThickness = new Thickness(1);
        MessageBorder.Visibility = Visibility.Visible;
    }
}
