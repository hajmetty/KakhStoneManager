using System.Windows;
using Kakh.Core.Configuration;
using Microsoft.Extensions.Logging;

namespace Kakh.UI.Themes;

/// <summary>
/// سرویس مدیریت تم روز/شب
///
/// - حالت شب: تم مشکی-طلایی (پیش‌فرض)
/// - حالت روز: تم روشن با همان پالت طلایی
/// - ذخیره آخرین حالت در store.config.json
/// </summary>
public interface IThemeService
{
    AppTheme CurrentTheme { get; }
    event EventHandler<AppTheme>? ThemeChanged;
    void ApplyTheme(AppTheme theme);
    void ToggleTheme();
    void Initialize();
}

public enum AppTheme
{
    Dark,
    Light
}

public class ThemeService : IThemeService
{
    private readonly StoreConfig _storeConfig;
    private readonly ILogger<ThemeService> _logger;
    private AppTheme _currentTheme = AppTheme.Dark;

    // مسیر ResourceDictionary‌ها
    private const string DarkThemeSource = "pack://application:,,,/Kakh.UI;component/Themes/BlackGold.xaml";
    private const string LightThemeSource = "pack://application:,,,/Kakh.UI;component/Themes/LightMode.xaml";
    private const string ButtonsStyleSource = "pack://application:,,,/Kakh.UI;component/Styles/Buttons.xaml";
    private const string TextBoxesStyleSource = "pack://application:,,,/Kakh.UI;component/Styles/TextBoxes.xaml";
    private const string DataGridStyleSource = "pack://application:,,,/Kakh.UI;component/Styles/DataGrid.xaml";

    public AppTheme CurrentTheme => _currentTheme;

    public event EventHandler<AppTheme>? ThemeChanged;

    public ThemeService(StoreConfig storeConfig, ILogger<ThemeService> logger)
    {
        _storeConfig = storeConfig;
        _logger = logger;
    }

    /// <summary>
    /// راه‌اندازی با تم پیش‌فرض (شب)
    /// در پیاده‌سازی نهایی، تم ذخیره‌شده در فایل پیکربندی بارگذاری می‌شود
    /// </summary>
    public void Initialize()
    {
        // NOTE: در پیاده‌سازی نهایی، تم از فایل ذخیره‌شده بارگذاری می‌شود
        // اگر brandings.theme == "light" → LightMode در غیر اینصورت Dark
        ApplyTheme(AppTheme.Dark);
    }

    /// <summary>
    /// اعمال تم مشخص
    /// </summary>
    public void ApplyTheme(AppTheme theme)
    {
        try
        {
            _currentTheme = theme;

            var app = Application.Current;
            if (app == null) return;

            var themeSource = theme == AppTheme.Dark ? DarkThemeSource : LightThemeSource;

            // به‌روزرسانی ResourceDictionary اصلی
            var resources = app.Resources;
            var mergedDicts = resources.MergedDictionaries;

            // پاک کردن ResourceDictionary‌های تم قبلی
            var toRemove = mergedDicts
                .Where(d => d.Source != null &&
                           (d.Source.ToString().Contains("BlackGold") ||
                            d.Source.ToString().Contains("LightMode")))
                .ToList();

            foreach (var dict in toRemove)
            {
                mergedDicts.Remove(dict);
            }

            // اضافه کردن تم جدید
            var newThemeDict = new ResourceDictionary
            {
                Source = new Uri(themeSource)
            };
            mergedDicts.Add(newThemeDict);

            _logger.LogInformation("Theme applied: {Theme}", theme);
            ThemeChanged?.Invoke(this, theme);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to apply theme {Theme}", theme);
        }
    }

    /// <summary>
    /// تغییر بین روز و شب
    /// </summary>
    public void ToggleTheme()
    {
        var newTheme = _currentTheme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;
        ApplyTheme(newTheme);

        // NOTE: در پیاده‌سازی نهایی، تم در فایل پیکربندی ذخیره می‌شود
    }
}
