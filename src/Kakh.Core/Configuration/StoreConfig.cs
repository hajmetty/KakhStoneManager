using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kakh.Core.Configuration;

/// <summary>
/// مدل پیکربندی فروشگاه — فایل store.config.json
/// این فایل برای هر فروشگاه قابل ویرایش است و هیچ تغییر کدی لازم ندارد.
/// </summary>
public class StoreConfig
{
    /// <summary>نسخه سند پیکربندی</summary>
    public string Version { get; set; } = "1.0.0";

    /// <summary>اطلاعات پایه فروشگاه (همه فیلدها در پیکربندی پایه خالی هستند — کاربر بعداً پر می‌کند)</summary>
    public StoreSection Store { get; set; } = new();

    /// <summary>پیکربندی برندینگ و تم (مشکی-طلایی به‌صورت پیش‌فرض)</summary>
    public BrandingSection Branding { get; set; } = new();

    /// <summary>پیکربندی صفحه اسپلش (ویدیو + انیمیشن لوگو)</summary>
    public SplashSection Splash { get; set; } = new();

    /// <summary>پیکربندی لایسنس و فعال‌سازی</summary>
    public LicenseSection License { get; set; } = new();

    /// <summary>پیکربندی احراز هویت</summary>
    public AuthSection Auth { get; set; } = new();

    /// <summary>پیکربندی فاکتور</summary>
    public InvoiceSection Invoice { get; set; } = new();

    /// <summary>پیکربندی واحد پولی</summary>
    public CurrencySection Currency { get; set; } = new();

    /// <summary>پیکربندی تقویم و منطقه زمانی</summary>
    public CalendarSection Calendar { get; set; } = new();

    /// <summary>پیکربندی پشتیبان‌گیری</summary>
    public BackupSection Backup { get; set; } = new();

    /// <summary>پیکربندی پنل پیامک</summary>
    public SmsSection Sms { get; set; } = new();

    /// <summary>فهرست پیام‌رسان‌های قابل ارسال فاکتور</summary>
    public List<MessengerConfig> Messengers { get; set; } = new();

    /// <summary>پیکربندی پایگاه داده</summary>
    public DatabaseSection Database { get; set; } = new();

    /// <summary>پیکربندی امنیتی</summary>
    public SecuritySection Security { get; set; } = new();
}

public class StoreSection
{
    public string Name { get; set; } = string.Empty;
    /// <summary>شماره موبایل مدیر (در گزارش‌های عمومی نمایش داده نمی‌شود)</summary>
    public string ManagerPhone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string LandlinePhone { get; set; } = string.Empty;
    public List<string> Cards { get; set; } = new();
    public List<string> BankAccounts { get; set; } = new();
    public List<string> Ibans { get; set; } = new();
    public double DefaultVatPercent { get; set; } = 9.0;
    public string LogoPath { get; set; } = "assets/kakh-logo.jpg";
    public string Instagram { get; set; } = string.Empty;
}

public class BrandingSection
{
    public string Theme { get; set; } = "BlackGold";
    public string PrimaryColor { get; set; } = "#D4AF37";       // طلایی روشن
    public string BackgroundColor { get; set; } = "#0A0A0A";    // مشکی خالص
    public string SecondaryBackgroundColor { get; set; } = "#1A1A1A"; // مشکی تیره
    public string TextColor { get; set; } = "#F5E6C8";          // سفید کرم
    public string AccentColor { get; set; } = "#B8860B";        // طلایی پررنگ
    public string FontFamily { get; set; } = "Vazirmatn";
    public int DefaultFontWeight { get; set; } = 400;
    public int HeadingFontWeight { get; set; } = 700;
    public int AmountFontWeight { get; set; } = 600;
}

public class SplashSection
{
    public string VideoPath { get; set; } = "assets/splash-video.mp4";
    public string LocationImagePath { get; set; } = "assets/store-location.jpg";
    public string LogoImagePath { get; set; } = "assets/kakh-logo.jpg";
    public int TotalDurationSeconds { get; set; } = 10;
    public int StampAtSecond { get; set; } = 4;
    public int LogoPiecesCount { get; set; } = 12;
    /// <summary>فعال‌سازی پوشاندن لوگوی «آب‌پخش بوشهر» روی ویدیو</summary>
    public bool OverlayExistingLogo { get; set; } = true;
}

public class LicenseSection
{
    public int TrialDays { get; set; } = 7;
    /// <summary>هش SHA-256 از کد فعال‌سازی آزمایشی @1234560708@</summary>
    public string ActivationCodeHash { get; set; } = string.Empty;
    public string RecoveryKeyFile { get; set; } = "recovery.key";
}

public class AuthSection
{
    public string DefaultAdminPassword { get; set; } = "admin123";
    public string DefaultUserPassword { get; set; } = "user123";
    public bool ForcePasswordChangeOnFirstLogin { get; set; } = true;
    public int MinPasswordLength { get; set; } = 8;
    public bool RequireDigit { get; set; } = true;
    public bool RequireLetter { get; set; } = true;
    public int RateLimitMaxAttempts { get; set; } = 5;
    public int RateLockoutMinutes { get; set; } = 5;
}

public class InvoiceSection
{
    public string DefaultPaperSize { get; set; } = "A4";
    /// <summary>قالب شماره‌گذاری: {seq:000}-{day:00}-{month:00}-{year:0000}</summary>
    public string NumberFormat { get; set; } = "{seq:000}-{day:00}-{month:00}-{year:0000}";
    public int SeqStartPerYear { get; set; } = 1;
    public bool WatermarkLogo { get; set; } = true;
    public bool ShowAddress { get; set; } = true;
    public bool ShowRandomQuote { get; set; } = true;
    public bool VatEnabled { get; set; } = true;
}

public class CurrencySection
{
    public string Code { get; set; } = "IRR";
    public string Name { get; set; } = "ریال";
    public int DecimalPlaces { get; set; } = 0;
    public string GroupSeparator { get; set; } = ",";
    public bool UsePersianDigits { get; set; } = true;
}

public class CalendarSection
{
    public string Type { get; set; } = "Jalali";
    public string Timezone { get; set; } = "Asia/Tehran";
}

public class BackupSection
{
    public bool AutoBackupEnabled { get; set; } = true;
    public string DefaultTime { get; set; } = "02:00";
    public string FileNameFormat { get; set; } = "backup_{year:0000}-{month:00}-{day:00}_{hour:00}-{minute:00}.json";
    public int WarnMinutesBefore { get; set; } = 10;
    public int WarnDurationSeconds { get; set; } = 15;
    public bool EncryptionEnabled { get; set; } = true;
}

public class SmsSection
{
    public string DefaultProvider { get; set; } = "melipayamak";
    public List<string> Providers { get; set; } = new() { "melipayamak", "kavehnegar" };
}

public class MessengerConfig
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string LogoPath { get; set; } = string.Empty;
    public string WebUrl { get; set; } = string.Empty;
}

public class DatabaseSection
{
    public string Engine { get; set; } = "sqlite";
    public string Encryption { get; set; } = "sqlcipher";
    public string Path { get; set; } = "%APPDATA%/KakhStoneManager/data.kakh.db";
}

public class SecuritySection
{
    public bool AuditLogEncrypted { get; set; } = true;
    public int AutoSecurityScanIntervalHours { get; set; } = 24;
    public bool PreventDefaultPasswordUsage { get; set; } = true;
}
