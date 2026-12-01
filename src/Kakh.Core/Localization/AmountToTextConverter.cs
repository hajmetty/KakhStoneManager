using System.Globalization;
using System.Text;

namespace Kakh.Core.Localization;

/// <summary>
/// تبدیل مبلغ عددی به حروف فارسی
/// مثال: 125000000 → «یکصد و بیست و پنج میلیون ریال»
/// </summary>
public static class AmountToTextConverter
{
    private static readonly string[] Ones =
    {
        "", "یک", "دو", "سه", "چهار", "پنج", "شش", "هفت", "هشت", "نه",
        "ده", "یازده", "دوازده", "سیزده", "چهارده", "پانزده", "شانزده", "هفده", "هجده", "نوزده"
    };

    private static readonly string[] Tens =
    {
        "", "", "بیست", "سی", "چهل", "پنجاه", "شصت", "هفتاد", "هشتاد", "نود"
    };

    private static readonly string[] Hundreds =
    {
        "", "یکصد", "دویست", "سیصد", "چهارصد", "پانصد", "ششصد", "هفتصد", "هشتصد", "نهصد"
    };

    private static readonly (long divisor, string name)[] Scales =
    {
        (1_000_000_000_000_000L, "تریلیون"),
        (1_000_000_000_000L, "بیلیون"),
        (1_000_000_000L, "میلیارد"),
        (1_000_000L, "میلیون"),
        (1_000L, "هزار")
    };

    /// <summary>تبدیل عدد به حروف فارسی</summary>
    public static string Convert(long amount)
    {
        if (amount == 0)
            return "صفر";
        if (amount < 0)
            return "منفی " + Convert(-amount);

        var parts = new List<string>();

        foreach (var (divisor, name) in Scales)
        {
            if (amount >= divisor)
            {
                var segment = amount / divisor;
                amount %= divisor;
                parts.Add(ConvertUnder1000(segment) + " " + name);
            }
        }

        if (amount > 0)
        {
            parts.Add(ConvertUnder1000(amount));
        }

        return JoinParts(parts);
    }

    /// <summary>تبدیل به همراه واحد پولی</summary>
    public static string ConvertWithCurrency(long amount, string currencyName = "ریال")
    {
        return Convert(amount) + " " + currencyName;
    }

    /// <summary>تبدیل مبلغ اعشاری (برای مبالغ با هلر/سنت)</summary>
    public static string ConvertDecimal(decimal amount, string currencyName = "ریال", string fractionName = "")
    {
        var integerPart = (long)Math.Truncate(amount);
        var fractionPart = (long)Math.Round((amount - integerPart) * 100);

        if (fractionPart == 0)
            return ConvertWithCurrency(integerPart, currencyName);

        return $"{Convert(integerPart)} {currencyName} و {Convert(fractionPart)} {fractionName}";
    }

    private static string ConvertUnder1000(long n)
    {
        if (n == 0)
            return string.Empty;
        if (n < 0 || n >= 1000)
            throw new ArgumentOutOfRangeException(nameof(n), "Must be between 0 and 999");

        var parts = new List<string>();

        var hundreds = n / 100;
        var remainder = n % 100;

        if (hundreds > 0)
            parts.Add(Hundreds[hundreds]);

        if (remainder > 0)
        {
            if (remainder < 20)
            {
                parts.Add(Ones[remainder]);
            }
            else
            {
                var tens = remainder / 10;
                var ones = remainder % 10;
                parts.Add(Tens[tens]);
                if (ones > 0)
                    parts.Add(Ones[ones]);
            }
        }

        return JoinParts(parts);
    }

    private static string JoinParts(List<string> parts)
    {
        return parts.Where(p => !string.IsNullOrEmpty(p)).Aggregate((a, b) => $"{a} و {b}");
    }
}
