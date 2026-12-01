using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Kakh.Core.Crypto;

/// <summary>
/// پیاده‌سازی رمزنگاری AES-256-GCM
/// GCM (Galois/Counter Mode) هم محرمانگی و هم یکپارچگی (authentication) را تضمین می‌کند.
/// </summary>
public class AesCryptoProvider : IAesCryptoProvider
{
    private const int KeySize = 32;        // 256 بیت
    private const int NonceSize = 12;      // 96 بیت برای GCM
    private const int TagSize = 16;        // 128 بیت

    /// <summary>
    /// رمزنگاری رشته با AES-256-GCM
    /// خروجی: Base64(Nonce || Tag || Ciphertext)
    /// </summary>
    public string EncryptString(string plainText, string key, string salt)
    {
        if (string.IsNullOrEmpty(plainText))
            throw new ArgumentNullException(nameof(plainText));

        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        return EncryptBytes(plainBytes, key, salt);
    }

    public string DecryptString(string cipherText, string key, string salt)
    {
        if (string.IsNullOrEmpty(cipherText))
            throw new ArgumentNullException(nameof(cipherText));

        var plainBytes = DecryptBytes(cipherText, key, salt);
        return Encoding.UTF8.GetString(plainBytes);
    }

    public string EncryptBytes(byte[] plainBytes, string key, string salt)
    {
        if (plainBytes == null || plainBytes.Length == 0)
            throw new ArgumentNullException(nameof(plainBytes));

        var (keyBytes, nonceBytes) = DeriveKeyAndNonce(key, salt);

        var cipherBytes = new byte[plainBytes.Length];
        var tagBytes = new byte[TagSize];

        using var aes = new AesGcm(keyBytes, TagSize);
        aes.Encrypt(nonceBytes, plainBytes, cipherBytes, tagBytes);

        // ترکیب nonce || tag || ciphertext
        var result = new byte[NonceSize + TagSize + cipherBytes.Length];
        Buffer.BlockCopy(nonceBytes, 0, result, 0, NonceSize);
        Buffer.BlockCopy(tagBytes, 0, result, NonceSize, TagSize);
        Buffer.BlockCopy(cipherBytes, 0, result, NonceSize + TagSize, cipherBytes.Length);

        return Convert.ToBase64String(result);
    }

    public byte[] DecryptBytes(string cipherBase64, string key, string salt)
    {
        if (string.IsNullOrEmpty(cipherBase64))
            throw new ArgumentNullException(nameof(cipherBase64));

        var allBytes = Convert.FromBase64String(cipherBase64);
        if (allBytes.Length < NonceSize + TagSize)
            throw new CryptographicException("Invalid cipher data length");

        var (keyBytes, _) = DeriveKeyAndNonce(key, salt);

        var nonceBytes = new byte[NonceSize];
        var tagBytes = new byte[TagSize];
        var cipherBytes = new byte[allBytes.Length - NonceSize - TagSize];

        Buffer.BlockCopy(allBytes, 0, nonceBytes, 0, NonceSize);
        Buffer.BlockCopy(allBytes, NonceSize, tagBytes, 0, TagSize);
        Buffer.BlockCopy(allBytes, NonceSize + TagSize, cipherBytes, 0, cipherBytes.Length);

        var plainBytes = new byte[cipherBytes.Length];

        using var aes = new AesGcm(keyBytes, TagSize);
        aes.Decrypt(nonceBytes, cipherBytes, tagBytes, plainBytes);

        return plainBytes;
    }

    public void EncryptFile(string sourcePath, string destinationPath, string key, string salt)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException($"Source file not found: {sourcePath}");

        var plainBytes = File.ReadAllBytes(sourcePath);
        var cipherBase64 = EncryptBytes(plainBytes, key, salt);
        File.WriteAllText(destinationPath, cipherBase64);
    }

    public void DecryptFile(string sourcePath, string destinationPath, string key, string salt)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException($"Source file not found: {sourcePath}");

        var cipherBase64 = File.ReadAllText(sourcePath);
        var plainBytes = DecryptBytes(cipherBase64, key, salt);
        File.WriteAllBytes(destinationPath, plainBytes);
    }

    /// <summary>
    /// استخراج کلید ۲۵۶ بیتی و nonce ۹۶ بیتی از passphrase و salt با PBKDF2
    /// </summary>
    private static (byte[] key, byte[] nonce) DeriveKeyAndNonce(string key, string salt)
    {
        if (string.IsNullOrEmpty(key))
            throw new ArgumentNullException(nameof(key));
        if (string.IsNullOrEmpty(salt))
            throw new ArgumentNullException(nameof(salt));

        // PBKDF2 با SHA-256، 100,000 تکرار
        using var deriveBytes = new Rfc2898DeriveBytes(
            key,
            Encoding.UTF8.GetBytes(salt),
            100_000,
            HashAlgorithmName.SHA256);

        var keyBytes = deriveBytes.GetBytes(KeySize);
        var nonceBytes = deriveBytes.GetBytes(NonceSize);

        return (keyBytes, nonceBytes);
    }
}
