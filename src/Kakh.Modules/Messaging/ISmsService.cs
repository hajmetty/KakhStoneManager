using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using Kakh.Core.Crypto;
using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Messaging;

/// <summary>
/// سرویس ارسال پیامک
/// پشتیبانی از دو سرویس:
/// - ملی پیامک (melipayamak)
/// - کاوه‌نگار (kavehnegar)
///
/// تنظیمات (API token, username, password) به‌صورت رمزنگاری‌شده AES-256 در دیتابیس ذخیره می‌شوند.
/// کاربر بعداً در فرم تنظیمات وارد می‌کند.
/// </summary>
public interface ISmsService
{
    Task<SmsSetting?> GetSettingsAsync();
    Task<bool> UpdateSettingsAsync(int userId, SmsSetting settings);
    Task<ServiceResult> SendSmsAsync(string mobile, string message);
    Task<ServiceResult> SendBulkSmsAsync(List<string> mobiles, string message);
    Task<bool> TestConnectionAsync();
}

public class SmsService : ISmsService
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IAesCryptoProvider _crypto;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<SmsService> _logger;
    private readonly HttpClient _httpClient;
    private const string EncryptionKey = "kakh-sms-keys-2026";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public SmsService(
        Data.Context.KakhDbContext dbContext,
        IAesCryptoProvider crypto,
        IAuditLogger auditLogger,
        ILogger<SmsService> logger)
    {
        _dbContext = dbContext;
        _crypto = crypto;
        _auditLogger = auditLogger;
        _logger = logger;
        _httpClient = new HttpClient();
    }

    public async Task<SmsSetting?> GetSettingsAsync()
    {
        var settings = await _dbContext.SmsSettings.FirstOrDefaultAsync(s => s.Id == 1);
        if (settings == null) return null;

        // رمزگشایی توکن‌ها
        return DecryptSettings(settings);
    }

    /// <summary>
    /// به‌روزرسانی تنظیمات با رمزنگاری توکن‌ها
    /// </summary>
    public async Task<bool> UpdateSettingsAsync(int userId, SmsSetting settings)
    {
        try
        {
            var existing = await _dbContext.SmsSettings.FirstOrDefaultAsync(s => s.Id == 1);
            if (existing == null)
            {
                existing = new SmsSetting { Id = 1 };
                _dbContext.SmsSettings.Add(existing);
            }

            existing.Provider = settings.Provider;
            existing.SenderNumber = settings.SenderNumber;
            existing.DefaultText = settings.DefaultText;

            // رمزنگاری توکن‌ها
            existing.ApiToken = !string.IsNullOrEmpty(settings.ApiToken)
                ? _crypto.EncryptString(settings.ApiToken, EncryptionKey, "sms-salt")
                : null;
            existing.Username = !string.IsNullOrEmpty(settings.Username)
                ? _crypto.EncryptString(settings.Username, EncryptionKey, "sms-salt")
                : null;
            existing.Password = !string.IsNullOrEmpty(settings.Password)
                ? _crypto.EncryptString(settings.Password, EncryptionKey, "sms-salt")
                : null;

            existing.UpdatedAt = DateTime.Now.ToString("o");
            await _dbContext.SaveChangesAsync();

            _auditLogger.Log(userId, AuditAction.ChangeSettings,
                $"به‌روزرسانی تنظیمات پنل پیامک (سرویس: {existing.Provider})");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update SMS settings");
            return false;
        }
    }

    /// <summary>
    /// ارسال پیامک به یک شماره
    /// </summary>
    public async Task<ServiceResult> SendSmsAsync(string mobile, string message)
    {
        if (string.IsNullOrWhiteSpace(mobile) || string.IsNullOrWhiteSpace(message))
            return ServiceResult.Fail("شماره موبایل و متن پیام الزامی است.", "INVALID_INPUT");

        var settings = await GetSettingsAsync();
        if (settings == null || string.IsNullOrEmpty(settings.ApiToken))
        {
            return ServiceResult.Fail(
                "تنظیمات پنل پیامک کامل نیست. ابتدا از منوی پنل پیامکی، تنظیمات را وارد کنید.",
                "NOT_CONFIGURED");
        }

        try
        {
            var result = settings.Provider switch
            {
                SmsProvider.Melipayamak => await SendViaMelipayamakAsync(settings, mobile, message),
                SmsProvider.Kavehnegar => await SendViaKavehnegarAsync(settings, mobile, message),
                _ => ServiceResult.Fail("سرویس پشتیبانی نمی‌شود.", "UNSUPPORTED_PROVIDER")
            };

            if (result.IsSuccessful)
            {
                _auditLogger.Log(0, AuditAction.SendSms,
                    $"ارسال پیامک به {mobile}. متن: {message.Substring(0, Math.Min(50, message.Length))}...");
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMS to {Mobile}", mobile);
            return ServiceResult.Fail($"خطا در ارسال پیامک: {ex.Message}", "SEND_ERROR");
        }
    }

    /// <summary>
    /// ارسال گروهی پیامک
    /// </summary>
    public async Task<ServiceResult> SendBulkSmsAsync(List<string> mobiles, string message)
    {
        if (mobiles == null || mobiles.Count == 0)
            return ServiceResult.Fail("حداقل یک شماره انتخاب کنید.", "NO_RECIPIENTS");

        if (string.IsNullOrWhiteSpace(message))
            return ServiceResult.Fail("متن پیام الزامی است.", "INVALID_MESSAGE");

        _logger.LogInformation("Sending bulk SMS to {Count} recipients", mobiles.Count);

        var successCount = 0;
        var failureCount = 0;
        var errors = new List<string>();

        foreach (var mobile in mobiles)
        {
            var result = await SendSmsAsync(mobile, message);
            if (result.IsSuccessful)
                successCount++;
            else
            {
                failureCount++;
                errors.Add($"{mobile}: {result.ErrorMessage}");
            }
        }

        _auditLogger.Log(0, AuditAction.SendSms,
            $"ارسال گروهی پیامک به {mobiles.Count} شماره. موفق: {successCount}، ناموفق: {failureCount}");

        if (failureCount == 0)
            return ServiceResult.Ok();

        return ServiceResult.Fail(
            $"ارسال با {successCount} موفق و {failureCount} ناموفق انجام شد. خطاها: {string.Join("; ", errors.Take(3))}",
            "PARTIAL_FAILURE");
    }

    public async Task<bool> TestConnectionAsync()
    {
        var settings = await GetSettingsAsync();
        if (settings == null || string.IsNullOrEmpty(settings.ApiToken))
            return false;

        // NOTE: در پیاده‌سازی نهایی، یک درخواست تست به API ارسال می‌شود
        // فعلاً فقط بررسی می‌کنیم که توکن موجود است
        return true;
    }

    /// <summary>
    /// ارسال پیامک از طریق ملی پیامک
    /// API: https://rest.payamak-panel.com/api/SendSMS/SendSMS
    /// </summary>
    private async Task<ServiceResult> SendViaMelipayamakAsync(SmsSetting settings, string mobile, string message)
    {
        // NOTE: در پیاده‌سازی نهایی با HttpClient واقعی ارسال می‌شود
        // فعلاً شبیه‌سازی موفقیت

        var requestBody = new
        {
            username = settings.Username,
            password = settings.Password,
            from = settings.SenderNumber,
            to = mobile,
            text = message,
            isFlash = false
        };

        _logger.LogInformation("Simulating Melipayamak SMS to {Mobile}", mobile);
        await Task.Delay(100); // شبیه‌سازی تأخیر شبکه

        return ServiceResult.Ok();
    }

    /// <summary>
    /// ارسال پیامک از طریق کاوه‌نگار
    /// API: https://api.kavenegar.com/v1/{apiKey}/sms/send.json
    /// </summary>
    private async Task<ServiceResult> SendViaKavehnegarAsync(SmsSetting settings, string mobile, string message)
    {
        // NOTE: در پیاده‌سازی نهایی:
        // var url = $"https://api.kavenegar.com/v1/{settings.ApiToken}/sms/send.json";
        // var response = await _httpClient.PostAsJsonAsync(url, new { receptor = mobile, message = message, sender = settings.SenderNumber });

        _logger.LogInformation("Simulating Kavehnegar SMS to {Mobile}", mobile);
        await Task.Delay(100);

        return ServiceResult.Ok();
    }

    /// <summary>
    /// رمزگشایی تنظیمات
    /// </summary>
    private SmsSetting DecryptSettings(SmsSetting settings)
    {
        var decrypted = new SmsSetting
        {
            Id = settings.Id,
            Provider = settings.Provider,
            SenderNumber = settings.SenderNumber,
            DefaultText = settings.DefaultText,
            UpdatedAt = settings.UpdatedAt
        };

        try
        {
            decrypted.ApiToken = !string.IsNullOrEmpty(settings.ApiToken)
                ? _crypto.DecryptString(settings.ApiToken, EncryptionKey, "sms-salt")
                : null;
            decrypted.Username = !string.IsNullOrEmpty(settings.Username)
                ? _crypto.DecryptString(settings.Username, EncryptionKey, "sms-salt")
                : null;
            decrypted.Password = !string.IsNullOrEmpty(settings.Password)
                ? _crypto.DecryptString(settings.Password, EncryptionKey, "sms-salt")
                : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to decrypt SMS settings");
        }

        return decrypted;
    }
}
