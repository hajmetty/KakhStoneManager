namespace Kakh.Core.Crypto;

/// <summary>
/// سرویس رمزنگاری AES-256-GCM برای فایل‌ها و رشته‌ها
/// استفاده: رمزنگاری فایل بکاپ، فایل recovery.key، توکن‌های API در دیتابیس
/// </summary>
public interface IAesCryptoProvider
{
    /// <summary>رمزنگاری رشته با کلید و salt</summary>
    string EncryptString(string plainText, string key, string salt);

    /// <summary>رمزگشایی رشته با کلید و salt</summary>
    string DecryptString(string cipherText, string key, string salt);

    /// <summary>رمزنگاری فایل</summary>
    void EncryptFile(string sourcePath, string destinationPath, string key, string salt);

    /// <summary>رمزگشایی فایل</summary>
    void DecryptFile(string sourcePath, string destinationPath, string key, string salt);

    /// <summary>رمزنگاری بایت‌ها و برگرداندن نتیجه به‌صورت Base64</summary>
    string EncryptBytes(byte[] plainBytes, string key, string salt);

    /// <summary>رمزگشایی Base64 به بایت‌ها</summary>
    byte[] DecryptBytes(string cipherBase64, string key, string salt);
}
