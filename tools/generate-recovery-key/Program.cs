// پیاده‌سازی ابزار تولید کد بازیابی ۱۲ رقلی ادمین
// استفاده: dotnet run --project tools/generate-recovery-key
// خروجی: تولید recovery.key در مسیر اجرا + نمایش کد بازیابی در کنسول

using Kakh.Core.Crypto;
using Kakh.Core.Licensing;

var crypto = new AesCryptoProvider();
var recoveryKey = RecoveryKeyGenerator.GenerateAndSaveToFile(
    filePath: "recovery.key",
    crypto: crypto,
    encryptionKey: "kakh-recovery-key-2026");

Console.WriteLine("==========================================");
Console.WriteLine("  تولید کد بازیابی ادمین نرم‌افزار کاخ سنگ");
Console.WriteLine("==========================================");
Console.WriteLine();
Console.WriteLine($"کد بازیابی ادمین: {recoveryKey}");
Console.WriteLine();
Console.WriteLine("⚠ این کد را در مکانی امن ذخیره کنید (مانند:");
Console.WriteLine("  - یک فایل PDF رمزگذاری‌شده");
Console.WriteLine("  - یک کاغذ چاپ‌شده در گاوصندوق");
Console.WriteLine("  - یک مدیر فروشگاه دیگری که اعتماد دارید");
Console.WriteLine();
Console.WriteLine($"فایل رمزنگاری‌شده در recovery.key ذخیره شد.");
Console.WriteLine("این فایل باید همراه نرم‌افزار در مسیر نصب قرار گیرد.");
Console.WriteLine();
Console.WriteLine("⚠ توجه: این کد فقط در مواقع اضطراری فراموشی");
Console.WriteLine("  رمز ادمین استفاده می‌شود و هرگز تغییر نمی‌کند.");
Console.WriteLine("==========================================");
