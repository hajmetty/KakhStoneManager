using System.IO;
using Kakh.Core.Configuration;

namespace Kakh.Modules.Splash;

/// <summary>
/// سرویس مدیریت صفحه اسپلش
/// - پخش ویدیوی ۴ ثانیه‌ای
/// - انیمیشن تکه‌تکه شدن لوگوی کاخ
/// - مهر تصویر لوکیشن در ثانیه ۴
/// - حداکثر مدت کل ۱۰ ثانیه
/// </summary>
public interface ISplashService
{
    SplashConfig GetConfig();
    Task<bool> ValidateAssetsAsync();
    Task ExecuteSplashAsync(System.Windows.Window parent, Action onComplete);
}

public class SplashConfig
{
    public string VideoPath { get; set; } = string.Empty;
    public string LocationImagePath { get; set; } = string.Empty;
    public string LogoImagePath { get; set; } = string.Empty;
    public int TotalDurationSeconds { get; set; } = 10;
    public int StampAtSecond { get; set; } = 4;
    public int LogoPiecesCount { get; set; } = 12;
    public bool OverlayExistingLogo { get; set; } = true;
}

public class SplashService : ISplashService
{
    private readonly StoreConfig _storeConfig;

    public SplashService(StoreConfig storeConfig)
    {
        _storeConfig = storeConfig;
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

        return Task.FromResult(videoOk && locationOk && logoOk);
    }

    /// <summary>
    /// در فاز ۸ به‌طور کامل پیاده‌سازی خواهد شد:
    /// - نمایش SplashView با MediaElement برای پخش ویدیو
    /// - انیمیشن لوگوی کاخ تکه‌تکه با WPF Storyboards
    /// - مهر تصویر لوکیشن در ثانیه ۴
    /// - بستن خودکار بعد از حداکثر ۱۰ ثانیه
    /// </summary>
    public Task ExecuteSplashAsync(System.Windows.Window parent, Action onComplete)
    {
        // Stub — در فاز ۸ پیاده‌سازی می‌شود
        onComplete?.Invoke();
        return Task.CompletedTask;
    }
}
