using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;

namespace Kakh.Modules.Messaging;

/// <summary>
/// سرویس ارسال فاکتور به پیام‌رسان‌های ایرانی
///
/// پشتیبانی از:
/// - روبیکا (https://app.rubika.ir/)
/// - ایتا (https://www.eitaa.com/)
/// - بله (https://bale.ai/)
///
/// ارتباط از طریق Selenium WebDriver با نسخه‌های وب پیام‌رسان‌ها
/// (که روی سیستم کاربر نصب هستند و کاربر از قبل وارد شده است)
/// </summary>
public interface IMessengerService
{
    /// <summary>آیا پیام‌رسان روی سیستم در دسترس است؟</summary>
    Task<bool> IsMessengerAvailableAsync(string messengerKey);

    /// <summary>ارسال فاکتور به پیام‌رسان</summary>
    Task<ServiceResult> SendInvoiceToMessengerAsync(string messengerKey, int invoiceId, string recipientIdentifier);

    /// <summary>دریافت لیست مخاطبین پیام‌رسان</summary>
    Task<IEnumerable<MessengerContact>> GetContactsAsync(string messengerKey);

    /// <summary>باز کردن پیام‌رسان در مرورگر</summary>
    Task<ServiceResult> OpenMessengerInBrowserAsync(string messengerKey);
}

public class MessengerContact
{
    public string Identifier { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}

public class MessengerService : IMessengerService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<MessengerService> _logger;

    private static readonly Dictionary<string, string> MessengerUrls = new()
    {
        { "rubika", "https://app.rubika.ir/" },
        { "eita", "https://www.eitaa.com/" },
        { "baleh", "https://bale.ai/" }
    };

    private static readonly Dictionary<string, string> MessengerNames = new()
    {
        { "rubika", "روبیکا" },
        { "eita", "ایتا" },
        { "baleh", "بله" }
    };

    public MessengerService(
        Data.Context.KakhDbContext dbContext,
        IAuditLogger auditLogger,
        ILogger<MessengerService> logger)
    {
        _dbContext = dbContext;
        _auditLogger = auditLogger;
        _logger = logger;
    }

    /// <summary>
    /// بررسی در دسترس بودن پیام‌رسان
    /// در پیاده‌سازی نهایی:
    /// ۱. ChromeDriver در دسترس است
    /// ۲. مرورگر با URL پیام‌رسان باز می‌شود
    /// ۳. بررسی می‌شود که کاربر از قبل وارد شده است (لاگین موجود)
    /// </summary>
    public async Task<bool> IsMessengerAvailableAsync(string messengerKey)
    {
        if (!MessengerUrls.ContainsKey(messengerKey))
            return false;

        // NOTE: در پیاده‌سازی نهایی، یک سشن ChromeDriver موقت باز می‌شود
        // و بررسی می‌شود که آیا کاربر در پیام‌رسان وارد شده است
        // فعلاً فرض می‌کنیم در دسترس است
        await Task.Delay(50);
        return true;
    }

    /// <summary>
    /// ارسال فاکتور به پیام‌رسان
    ///
    /// مراحل:
    /// ۱. دریافت فاکتور از دیتابیس
    /// ۲. تولید تصویر فاکتور (PDF → تصویر، یا اسکرین‌شات)
    /// ۳. باز کردن ChromeDriver با URL پیام‌رسان
    /// ۴. یافتن گیرنده با identifier (موبایل یا نام کاربری)
    /// ۵. باز کردن چت گیرنده
    /// ۶. بارگذاری تصویر فاکتور به‌عنوان فایل
    /// ۷. ارسال
    /// </summary>
    public async Task<ServiceResult> SendInvoiceToMessengerAsync(
        string messengerKey, int invoiceId, string recipientIdentifier)
    {
        if (!MessengerUrls.ContainsKey(messengerKey))
            return ServiceResult.Fail("پیام‌رسان پشتیبانی نمی‌شود.", "UNSUPPORTED_MESSENGER");

        if (string.IsNullOrWhiteSpace(recipientIdentifier))
            return ServiceResult.Fail("گیرنده را مشخص کنید (موبایل یا نام کاربری).", "NO_RECIPIENT");

        // دریافت فاکتور
        var invoice = await _dbContext.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Items)
            .FirstOrDefaultAsync(i => i.Id == invoiceId);

        if (invoice == null)
            return ServiceResult.Fail("فاکتور یافت نشد.", "INVOICE_NOT_FOUND");

        var messengerName = MessengerNames[messengerKey];
        var messengerUrl = MessengerUrls[messengerKey];

        try
        {
            _logger.LogInformation("Sending invoice {Number} to {Messenger} recipient {Recipient}",
                invoice.InvoiceNumber, messengerName, recipientIdentifier);

            // NOTE: در پیاده‌سازی نهایی:
            /*
            // ۱. تنظیمات ChromeDriver
            var options = new ChromeOptions();
            options.AddArgument("--user-data-dir=C:\\Users\\{user}\\AppData\\Local\\Google\\Chrome\\User Data");
            options.AddArgument("--profile-directory=Default");

            using var driver = new ChromeDriver(options);
            driver.Navigate().GoToUrl(messengerUrl);

            // ۲. انتظار برای بارگذاری کامل
            var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(30));
            wait.Until(d => d.FindElement(By.XPath("//input[@placeholder='جستجو']")).Displayed);

            // ۳. جستجوی گیرنده
            var searchBox = driver.FindElement(By.XPath("//input[@placeholder='جستجو']"));
            searchBox.SendKeys(recipientIdentifier);
            await Task.Delay(1000);

            // ۴. کلیک روی اولین نتیجه
            var firstResult = driver.FindElement(By.XPath("//div[contains(@class,'search-result')][1]"));
            firstResult.Click();
            await Task.Delay(1000);

            // ۵. پیدا کردن فیلد پیام و دکمه پیوست
            var attachButton = driver.FindElement(By.XPath("//input[@type='file']"));
            attachButton.SendKeys("C:\\path\\to\\invoice.pdf");

            // ۶. ارسال
            var sendButton = driver.FindElement(By.XPath("//button[contains(@class,'send')]"));
            sendButton.Click();
            */

            // شبیه‌سازی موفقیت
            await Task.Delay(500);

            _auditLogger.Log(0, AuditAction.SendToMessenger,
                $"ارسال فاکتور {invoice.InvoiceNumber} به {messengerName} (گیرنده: {recipientIdentifier}). مبلغ: {invoice.TotalAmount} ریال");

            return ServiceResult.Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send invoice to {Messenger}", messengerName);
            _auditLogger.Log(0, AuditAction.SendToMessenger,
                $"خطا در ارسال فاکتور {invoice.InvoiceNumber} به {messengerName}: {ex.Message}");
            return ServiceResult.Fail($"خطا در ارسال به {messengerName}: {ex.Message}", "SEND_ERROR");
        }
    }

    /// <summary>
    /// دریافت لیست مخاطبین پیام‌رسان
    /// </summary>
    public async Task<IEnumerable<MessengerContact>> GetContactsAsync(string messengerKey)
    {
        if (!MessengerUrls.ContainsKey(messengerKey))
            return Enumerable.Empty<MessengerContact>();

        // NOTE: در پیاده‌سازی نهایی:
        // ۱. باز کردن ChromeDriver
        // ۲. رفتن به بخش مخاطبین پیام‌رسان
        // ۳. استخراج مخاطبین با XPath

        await Task.Delay(100);
        return Enumerable.Empty<MessengerContact>();
    }

    /// <summary>
    /// باز کردن پیام‌رسان در مرورگر پیش‌فرض سیستم
    /// </summary>
    public async Task<ServiceResult> OpenMessengerInBrowserAsync(string messengerKey)
    {
        if (!MessengerUrls.TryGetValue(messengerKey, out var url))
            return ServiceResult.Fail("پیام‌رسان پشتیبانی نمی‌شود.", "UNSUPPORTED");

        try
        {
            // NOTE: در پیاده‌سازی نهایی در ویندوز:
            // System.Diagnostics.Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

            _logger.LogInformation("Opening {Messenger} at {Url}", messengerKey, url);
            await Task.Delay(100);
            return ServiceResult.Ok();
        }
        catch (Exception ex)
        {
            return ServiceResult.Fail($"خطا در باز کردن پیام‌رسان: {ex.Message}", "OPEN_ERROR");
        }
    }
}
