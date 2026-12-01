using System.Windows;
using System.Windows.Controls;
using Kakh.Core.Localization;
using Kakh.Modules.Backup;
using Microsoft.Win32;

namespace Kakh.App.Views.Security;

/// <summary>
/// صفحه پشتیبان‌گیری
/// - تنظیمات بکاپ خودکار روزانه
/// - انتخاب مسیر ذخیره (غیر از درایو ویندوز)
/// - بکاپ‌گیری هم‌اکنون
/// - بازگردانی از فایل بکاپ
/// - تاریخچه فایل‌های بکاپ با نام و حجم
/// - پیام دائمی درباره فلش/هارد قابل حمل
/// </summary>
public partial class BackupView : UserControl
{
    private readonly IBackupService? _backupService;
    private readonly IPersianCalendarService _calendar;
    private readonly int _currentUserId;

    public BackupView() : this(null, new PersianCalendarService(), 0)
    {
    }

    public BackupView(IBackupService? backupService, IPersianCalendarService calendar, int currentUserId)
    {
        InitializeComponent();
        _backupService = backupService;
        _calendar = calendar;
        _currentUserId = currentUserId;
        Loaded += BackupView_Loaded;
    }

    private async void BackupView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadSettingsAsync();
        await LoadHistoryAsync();
    }

    private async Task LoadSettingsAsync()
    {
        if (_backupService == null)
        {
            // نمونه اولیه
            BackupPathBox.Text = @"D:\KakhBackups";
            return;
        }

        try
        {
            var settings = await _backupService.GetSettingsAsync();
            AutoBackupCheckBox.IsChecked = settings.AutoBackupEnabled;
            BackupTimeBox.Text = $"{settings.BackupTime.Hours:00}:{settings.BackupTime.Minutes:00}";
            BackupPathBox.Text = settings.BackupPath;
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا: {ex.Message}";
        }
    }

    private async Task LoadHistoryAsync()
    {
        try
        {
            if (_backupService == null)
            {
                // نمونه اولیه
                var sampleHistory = new[]
                {
                    new { FileName = "backup_1405-09-07_02-00.json", SizeDisplay = "۲۵۶ KB", CreatedAt = "1405/09/07 02:00", TypeDisplay = "خودکار", StatusDisplay = "موفق" },
                    new { FileName = "backup_1405-09-06_02-00.json", SizeDisplay = "۲۵۲ KB", CreatedAt = "1405/09/06 02:00", TypeDisplay = "خودکار", StatusDisplay = "موفق" },
                    new { FileName = "backup_1405-09-05_14-30.json", SizeDisplay = "۲۴۸ KB", CreatedAt = "1405/09/05 14:30", TypeDisplay = "دستی", StatusDisplay = "موفق" }
                };
                BackupHistoryGrid.ItemsSource = sampleHistory;
                return;
            }

            var history = await _backupService.GetHistoryAsync();
            BackupHistoryGrid.ItemsSource = history;
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا در بارگذاری تاریخچه: {ex.Message}";
        }
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "انتخاب پوشه ذخیره بکاپ‌ها",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyComputer)
        };

        if (dialog.ShowDialog() == true)
        {
            BackupPathBox.Text = dialog.FolderName;
            ValidatePathAsync();
        }
    }

    private async void ValidatePathAsync()
    {
        if (_backupService == null)
        {
            // بررسی ساده — مسیر درایو C نباشد
            var pathRoot = System.IO.Path.GetPathRoot(BackupPathBox.Text);
            var windowsRoot = System.IO.Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            if (string.Equals(pathRoot, windowsRoot, StringComparison.OrdinalIgnoreCase))
            {
                ShowPathWarning("این مسیر در درایو ویندوز است. لطفاً مسیر دیگری انتخاب کنید.");
            }
            else
            {
                HidePathWarning();
            }
            return;
        }

        try
        {
            var isSafe = await _backupService.IsPathSafeAsync(BackupPathBox.Text);
            if (!isSafe)
            {
                ShowPathWarning("این مسیر در درایو ویندوز است. لطفاً مسیر دیگری انتخاب کنید.");
                return;
            }

            var (hasSpace, availableMB, message) = await _backupService.CheckDiskSpaceAsync(BackupPathBox.Text);
            if (!hasSpace)
            {
                ShowPathWarning(message);
            }
            else
            {
                HidePathWarning();
                StatusText.Text = $"مسیر معتبر. {message}";
            }
        }
        catch (Exception ex)
        {
            ShowPathWarning($"خطا: {ex.Message}");
        }
    }

    private void ShowPathWarning(string message)
    {
        PathWarningText.Text = message;
        PathWarningBorder.Visibility = Visibility.Visible;
    }

    private void HidePathWarning()
    {
        PathWarningBorder.Visibility = Visibility.Collapsed;
    }

    private async void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var settings = new BackupSettings
        {
            AutoBackupEnabled = AutoBackupCheckBox.IsChecked == true,
            BackupPath = BackupPathBox.Text,
            EncryptionEnabled = true
        };

        if (TimeSpan.TryParse(BackupTimeBox.Text, out var time))
        {
            settings.BackupTime = time;
        }
        else
        {
            ShowStatus("ساعت بکاپ را به‌صورت HH:MM وارد کنید (مثلاً 02:00).", false);
            return;
        }

        if (string.IsNullOrWhiteSpace(settings.BackupPath))
        {
            ShowStatus("مسیر ذخیره بکاپ را انتخاب کنید.", false);
            return;
        }

        if (_backupService == null)
        {
            ShowStatus(
                $"تنظیمات ذخیره شد (نمونه اولیه):\n" +
                $"بکاپ خودکار: {settings.AutoBackupEnabled}\n" +
                $"ساعت: {settings.BackupTime}\n" +
                $"مسیر: {settings.BackupPath}\n\n" +
                "در پیاده‌سازی نهایی، این تنظیمات در فایل پیکربندی ذخیره می‌شوند.",
                true);
            return;
        }

        try
        {
            var success = await _backupService.SaveSettingsAsync(_currentUserId, settings);
            if (success)
                ShowStatus("تنظیمات با موفقیت ذخیره شد.", true);
            else
                ShowStatus("خطا در ذخیره تنظیمات.", false);
        }
        catch (Exception ex)
        {
            ShowStatus($"خطا: {ex.Message}", false);
        }
    }

    private async void BackupNowButton_Click(object sender, RoutedEventArgs e)
    {
        BackupNowButton.IsEnabled = false;
        BackupNowButton.Content = "💾 در حال بکاپ...";

        try
        {
            if (_backupService == null)
            {
                await Task.Delay(500);
                ShowStatus(
                    "بکاپ ایجاد شد (نمونه اولیه):\n" +
                    $"نام فایل: backup_{_calendar.NowInTehranAsPersianDate().ToIso()}_{"HH-mm"}.json\n" +
                    "حجم: ۲۵۶ KB\n" +
                    "رمزنگاری: AES-256 فعال\n" +
                    "checksum: محاسبه شد",
                    true);
                await LoadHistoryAsync();
                return;
            }

            var history = await _backupService.CreateBackupAsync(_currentUserId, isAuto: false);
            if (history.Status == Kakh.Data.Entities.BackupStatus.Success)
            {
                ShowStatus($"بکاپ موفق: {history.FileName} — حجم: {history.FileSizeKB} KB", true);
                await LoadHistoryAsync();
            }
            else
            {
                ShowStatus($"بکاپ ناموفق: {history.ErrorMessage}", false);
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"خطا: {ex.Message}", false);
        }
        finally
        {
            BackupNowButton.IsEnabled = true;
            BackupNowButton.Content = "💾 بکاپ‌گیری هم‌اکنون";
        }
    }

    private async void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "انتخاب فایل بکاپ",
            Filter = "فایل بکاپ (*.json)|*.json|همه فایل‌ها (*.*)|*.*",
            InitialDirectory = BackupPathBox.Text
        };

        if (dialog.ShowDialog() != true) return;

        // ابتدا اعتبارسنجی
        if (_backupService == null)
        {
            MessageBox.Show(
                $"فایل انتخاب‌شده: {dialog.FileName}\n\n" +
                "اعتبارسنجی در پیاده‌سازی نهایی:\n" +
                "• رمزگشایی AES-256\n" +
                "• بررسی checksum SHA-256\n" +
                "• نمایش پیش‌نمایش داده‌ها\n" +
                "• بکاپ خودکار از داده‌های فعلی\n" +
                "• تأیید نهایی کاربر\n" +
                "• بازگردانی",
                "بازگردانی",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        try
        {
            // اعتبارسنجی اولیه
            var validation = await _backupService.ValidateBackupFileAsync(dialog.FileName);
            if (!validation.IsValid)
            {
                MessageBox.Show($"فایل بکاپ معتبر نیست:\n{validation.ErrorMessage}",
                    "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // تأیید نهایی کاربر
            var result = MessageBox.Show(
                $"فایل بکاپ معتبر است.\n\n" +
                $"تاریخ بکاپ: {validation.BackupDate:yyyy-MM-dd HH:mm}\n" +
                $"تعداد رکوردها: {validation.RecordCount}\n\n" +
                "⚠ توجه: داده‌های فعلی با این فایل جایگزین خواهد شد.\n" +
                "قبل از بازگردانی، یک بکاپ خودکار از داده‌های فعلی گرفته می‌شود.\n\n" +
                "آیا مطمئن هستید؟",
                "تأیید بازگردانی",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            StatusText.Text = "در حال بازگردانی... (ابتدا بکاپ خودکار از داده‌های فعلی گرفته می‌شود)";
            var restoreResult = await _backupService.RestoreAsync(_currentUserId, dialog.FileName);

            if (restoreResult.IsSuccessful)
            {
                ShowStatus("بازگردانی با موفقیت انجام شد.", true);
                MessageBox.Show("بازگردانی موفق بود. لطفاً نرم‌افزار را مجدداً راه‌اندازی کنید.",
                    "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                ShowStatus($"خطا در بازگردانی: {restoreResult.ErrorMessage}", false);
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"خطا: {ex.Message}", false);
        }
    }

    private void ShowStatus(string message, bool isSuccess)
    {
        StatusText.Text = message;
        StatusText.Foreground = isSuccess
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xC8, 0xE6, 0xC9))
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0xCD, 0xD2));
    }

    private void SecurityScanButton_Click(object sender, RoutedEventArgs e)
    {
        // باز کردن SecurityScanView در یک پنجره جداگانه
        var scanView = new SecurityScanView();
        var window = new Window
        {
            Title = "داشبورد امنیتی",
            Content = scanView,
            Width = 900,
            Height = 700,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(this),
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0A, 0x0A, 0x0A)),
            FontFamily = new System.Windows.Media.FontFamily("Vazirmatn")
        };
        window.ShowDialog();
    }
}
