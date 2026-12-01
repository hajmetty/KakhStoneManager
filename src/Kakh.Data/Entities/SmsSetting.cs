using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

public enum SmsProvider
{
    Melipayamak,
    Kavehnegar
}

/// <summary>
/// تنظیمات پنل پیامک (singleton — Id همیشه 1)
/// توکن‌ها و رمزها به‌صورت رمزنگاری‌شده AES-256 در دیتابیس ذخیره می‌شوند.
/// </summary>
public class SmsSetting
{
    public int Id { get; set; } = 1;

    public SmsProvider Provider { get; set; } = SmsProvider.Melipayamak;

    [MaxLength(20)]
    public string? SenderNumber { get; set; }

    /// <summary>توکن API — رمزنگاری‌شده AES-256</summary>
    public string? ApiToken { get; set; }

    /// <summary>نام کاربری — فقط ملی پیامک، رمزنگاری‌شده</summary>
    public string? Username { get; set; }

    /// <summary>رمز — فقط ملی پیامک، رمزنگاری‌شده</summary>
    public string? Password { get; set; }

    [MaxLength(500)]
    public string? DefaultText { get; set; }

    public string UpdatedAt { get; set; } = string.Empty;
}
