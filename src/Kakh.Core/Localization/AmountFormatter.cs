using System.Globalization;
using System.Text;

namespace Kakh.Core.Localization;

/// <summary>
/// فرمت‌کننده مبالغ با جداکننده سه‌رقمی و ارقام فارسی
/// </summary>
public static class AmountFormatter
{
    /// <summary>فرمت مبلغ به‌صورت عددی با جداکننده (مثلاً ۱٬۲۳۴٬۵۶۷)</summary>
    public static string Format(long amount, bool usePersianDigits = true)
    {
        // n0 در CultureInfo فارسی از جداکننده ',' استفاده می‌کند
        var formatted = amount.ToString("n0", CultureInfo.InvariantCulture);
        // جایگزینی ',' با کاراکتر جداکننده فارسی (،) یا همان
        formatted = formatted.Replace(",", "٬");

        return usePersianDigits ? PersianDate.ToPersianDigits(formatted) : formatted;
    }

    public static string Format(decimal amount, bool usePersianDigits = true)
    {
        var formatted = ((long)Math.Truncate(amount)).ToString("n0", CultureInfo.InvariantCulture);
        formatted = formatted.Replace(",", "٬");
        return usePersianDigits ? PersianDate.ToPersianDigits(formatted) : formatted;
    }

    public static string Format(double amount, bool usePersianDigits = true)
    {
        var formatted = ((long)Math.Truncate(amount)).ToString("n0", CultureInfo.InvariantCulture);
        formatted = formatted.Replace(",", "٬");
        return usePersianDigits ? PersianDate.ToPersianDigits(formatted) : formatted;
    }

    /// <summary>اضافه کردن واحد پولی</summary>
    public static string FormatWithCurrency(long amount, string currencyName = "ریال", bool usePersianDigits = true)
    {
        return $"{Format(amount, usePersianDigits)} {currencyName}";
    }

    /// <summary>تجزیه مبلغ واردشده کاربر به long</summary>
    public static bool TryParse(string input, out long amount)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            amount = 0;
            return false;
        }

        // حذف جداکننده‌ها، ارقام فارسی→انگلیسی، فاصله‌ها
        var normalized = PersianDate.FromPersianDigits(input)
            .Replace("٬", "")
            .Replace(",", "")
            .Replace(" ", "")
            .Trim();

        return long.TryParse(normalized, out amount);
    }
}
