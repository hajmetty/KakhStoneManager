using Kakh.Core.Crypto;

namespace Kakh.Core.Licensing;

/// <summary>
/// ابزار تولید کد بازیابی ۱۲ رقلی ادمین
/// این ابزار در زمان نصب نرم‌افزار اجرا می‌شود و فایل recovery.key تولید می‌کند.
/// </summary>
public static class RecoveryKeyGenerator
{
    private const int KeyLength = 12;
    private const string Digits = "0123456789";

    /// <summary>تولید کد ۱۲ رقلی تصادفی</summary>
    public static string Generate()
    {
        var bytes = new byte[KeyLength];
        using var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
        rng.GetBytes(bytes);

        var chars = new char[KeyLength];
        for (var i = 0; i < KeyLength; i++)
        {
            chars[i] = Digits[bytes[i] % Digits.Length];
        }
        return new string(chars);
    }

    /// <summary>
    /// تولید کد بازیابی و ذخیره رمزنگاری‌شده در فایل
    /// خروجی: کد بازیابی (برای تحویل به ادمین)
    /// </summary>
    public static string GenerateAndSaveToFile(
        string filePath,
        IAesCryptoProvider crypto,
        string encryptionKey,
        string salt = "recovery-salt")
    {
        var recoveryKey = Generate();
        var hasher = new Sha256Hasher();
        var hash = hasher.HashFixed(recoveryKey);

        var encrypted = crypto.EncryptString(hash, encryptionKey, salt);

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(filePath, encrypted);
        return recoveryKey;
    }
}
