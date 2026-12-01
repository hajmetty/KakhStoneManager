using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Kakh.Core.Configuration;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Splash;

/// <summary>
/// پیاده‌سازی سرویس اسپلش
///
/// ویژگی‌ها:
/// - پخش ویدیوی ۴ ثانیه‌ای (آب پخش هوایی.mp4)
/// - انیمیشن تکه‌تکه شدن لوگوی کاخ (۱۲ قطعه)
/// - مهر تصویر لوکیشن فروشگاه در ثانیه ۴
/// - حداکثر مدت کل ۱۰ ثانیه
/// - overlay برای پوشاندن لوگوی «آب‌پخش بوشهر» روی ویدیو
/// </summary>
public class SplashService : ISplashService
{
    private readonly StoreConfig _storeConfig;
    private readonly ILogger<SplashService> _logger;

    public SplashService(StoreConfig storeConfig, ILogger<SplashService> logger)
    {
        _storeConfig = storeConfig;
        _logger = logger;
    }

    public SplashConfig GetConfig()
    {
        var s = _storeConfig.Splash;
        return new SplashConfig
        {
            VideoPath = s.VideoPath,
            LocationImagePath = s.LocationImagePath,
            LogoImagePath = s.LogoImagePath,
            TotalDurationSeconds = s.TotalDurationSeconds,
            StampAtSecond = s.StampAtSecond,
            LogoPiecesCount = s.LogoPiecesCount,
            OverlayExistingLogo = s.OverlayExistingLogo
        };
    }

    public Task<bool> ValidateAssetsAsync()
    {
        var config = GetConfig();
        var basePath = AppContext.BaseDirectory;

        bool videoOk = File.Exists(Path.Combine(basePath, config.VideoPath));
        bool locationOk = File.Exists(Path.Combine(basePath, config.LocationImagePath));
        bool logoOk = File.Exists(Path.Combine(basePath, config.LogoImagePath));

        if (!videoOk)
            _logger.LogWarning("Splash video not found: {Path}", config.VideoPath);
        if (!locationOk)
            _logger.LogWarning("Splash location image not found: {Path}", config.LocationImagePath);
        if (!logoOk)
            _logger.LogWarning("Splash logo image not found: {Path}", config.LogoImagePath);

        return Task.FromResult(videoOk && locationOk && logoOk);
    }

    /// <summary>
    /// اجرای اسپلش کامل
    ///
    /// مراحل:
    /// ۱. نمایش SplashView با ویدیو در پس‌زمینه
    /// ۲. شروع انیمیشن تکه‌تکه شدن لوگو (در طول ۴-۶ ثانیه)
    /// ۳. در ثانیه ۴، نمایش مهر تصویر لوکیشن
    /// ۴. در ثانیه ۱۰ (حداکثر)، بستن خودکار
    /// ۵. فراخوانی onComplete
    /// </summary>
    public async Task ExecuteSplashAsync(Window parent, Action onComplete)
    {
        var config = GetConfig();
        var assetsValid = await ValidateAssetsAsync();

        if (!assetsValid)
        {
            _logger.LogWarning("Splash assets not valid — skipping splash");
            onComplete?.Invoke();
            return;
        }

        // ایجاد SplashView
        var splashView = new SplashView(config);

        // قرار دادن به‌عنوان پنجره تمام‌صفحه
        splashView.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        splashView.WindowStyle = WindowStyle.None;
        splashView.ResizeMode = ResizeMode.NoResize;
        splashView.Topmost = true;

        try
        {
            splashView.Show();

            // شروع انیمیشن
            splashView.StartAnimation();

            // انتظار برای تکمیل انیمیشن (حداکثر TotalDurationSeconds ثانیه)
            await Task.Delay(config.TotalDurationSeconds * 1000);

            // بستن با fade out
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(500));
            fadeOut.Completed += (s, e) =>
            {
                splashView.Close();
                onComplete?.Invoke();
            };
            splashView.BeginAnimation(OpacityProperty, fadeOut);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Splash execution failed");
            splashView.Close();
            onComplete?.Invoke();
        }
    }
}
