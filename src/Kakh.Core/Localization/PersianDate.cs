using System.Globalization;

namespace Kakh.Core.Localization;

/// <summary>
/// ساختار تاریخ شمسی
/// </summary>
public readonly struct PersianDate : IEquatable<PersianDate>, IComparable<PersianDate>
{
    public int Year { get; }
    public int Month { get; }
    public int Day { get; }

    public PersianDate(int year, int month, int day)
    {
        if (year < 1 || year > 9999)
            throw new ArgumentOutOfRangeException(nameof(year));
        if (month < 1 || month > 12)
            throw new ArgumentOutOfRangeException(nameof(month));
        if (day < 1 || day > 31)
            throw new ArgumentOutOfRangeException(nameof(day));

        Year = year;
        Month = month;
        Day = day;
    }

    public static PersianDate Today => FromDateTime(DateTime.Now);

    public static PersianDate FromDateTime(DateTime dateTime)
    {
        var pc = new PersianCalendar();
        return new PersianDate(pc.GetYear(dateTime), pc.GetMonth(dateTime), pc.GetDayOfMonth(dateTime));
    }

    public DateTime ToDateTime(int hour = 0, int minute = 0, int second = 0)
    {
        var pc = new PersianCalendar();
        return pc.ToDateTime(Year, Month, Day, hour, minute, second, 0);
    }

    /// <summary>فرمت ISO: 1405-09-07</summary>
    public string ToIso() => $"{Year:0000}-{Month:00}-{Day:00}";

    /// <summary>فرمت ایرانی: ۱۴۰۵/۰۹/۰۷</summary>
    public string ToPersianShort()
    {
        var pc = new PersianCalendar();
        return $"{ToPersianDigits(Year)}/{ToPersianDigits(Month):00}/{ToPersianDigits(Day):00}";
    }

    /// <summary>فرمت کامل با نام روز و ماه: جمعه ۰۷ آذر ۱۴۰۵</summary>
    public string ToPersianLong()
    {
        var dayName = GetDayName(ToDateTime().DayOfWeek);
        var monthName = GetMonthName(Month);
        return $"{dayName} {ToPersianDigits(Day)} {monthName} {ToPersianDigits(Year)}";
    }

    public static PersianDate Parse(string s)
    {
        if (string.IsNullOrWhiteSpace(s))
            throw new ArgumentNullException(nameof(s));

        // پشتیبانی از جداکننده‌های / و -
        var parts = s.Replace('-', '/').Split('/');
        if (parts.Length != 3)
            throw new FormatException($"Invalid Persian date format: {s}");

        var year = int.Parse(FromPersianDigits(parts[0]));
        var month = int.Parse(FromPersianDigits(parts[1]));
        var day = int.Parse(FromPersianDigits(parts[2]));

        return new PersianDate(year, month, day);
    }

    public static bool TryParse(string s, out PersianDate result)
    {
        try
        {
            result = Parse(s);
            return true;
        }
        catch
        {
            result = default;
            return false;
        }
    }

    public int CompareTo(PersianDate other)
    {
        if (Year != other.Year) return Year.CompareTo(other.Year);
        if (Month != other.Month) return Month.CompareTo(other.Month);
        return Day.CompareTo(other.Day);
    }

    public bool Equals(PersianDate other) => Year == other.Year && Month == other.Month && Day == other.Day;

    public override bool Equals(object? obj) => obj is PersianDate other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Year, Month, Day);
    public override string ToString() => ToPersianShort();

    public static bool operator ==(PersianDate left, PersianDate right) => left.Equals(right);
    public static bool operator !=(PersianDate left, PersianDate right) => !left.Equals(right);
    public static bool operator <(PersianDate left, PersianDate right) => left.CompareTo(right) < 0;
    public static bool operator >(PersianDate left, PersianDate right) => left.CompareTo(right) > 0;
    public static bool operator <=(PersianDate left, PersianDate right) => left.CompareTo(right) <= 0;
    public static bool operator >=(PersianDate left, PersianDate right) => left.CompareTo(right) >= 0;

    /// <summary>تبدیل ارقام انگلیسی به فارسی</summary>
    public static string ToPersianDigits(int value) => ToPersianDigits(value.ToString());

    public static string ToPersianDigits(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var persianDigits = new[] { '۰', '۱', '۲', '۳', '۴', '۵', '۶', '۷', '۸', '۹' };
        var result = new char[value.Length];
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            result[i] = c >= '0' && c <= '9' ? persianDigits[c - '0'] : c;
        }
        return new string(result);
    }

    /// <summary>تبدیل ارقام فارسی/عربی به انگلیسی</summary>
    public static string FromPersianDigits(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var sb = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            int digit = c switch
            {
                '۰' or '٠' => 0,
                '۱' or '١' => 1,
                '۲' or '٢' => 2,
                '۳' or '٣' => 3,
                '۴' or '٤' => 4,
                '۵' or '٥' => 5,
                '۶' or '٦' => 6,
                '۷' or '٧' => 7,
                '۸' or '٨' => 8,
                '۹' or '٩' => 9,
                _ => c >= '0' && c <= '9' ? c - '0' : -1
            };
            sb.Append(digit >= 0 ? digit.ToString() : c.ToString());
        }
        return sb.ToString();
    }

    public static string GetMonthName(int month) => month switch
    {
        1 => "فروردین",
        2 => "اردیبهشت",
        3 => "خرداد",
        4 => "تیر",
        5 => "مرداد",
        6 => "شهریور",
        7 => "مهر",
        8 => "آبان",
        9 => "آذر",
        10 => "دی",
        11 => "بهمن",
        12 => "اسفند",
        _ => throw new ArgumentOutOfRangeException(nameof(month))
    };

    public static string GetDayName(DayOfWeek dayOfWeek) => dayOfWeek switch
    {
        DayOfWeek.Saturday => "شنبه",
        DayOfWeek.Sunday => "یک‌شنبه",
        DayOfWeek.Monday => "دوشنبه",
        DayOfWeek.Tuesday => "سه‌شنبه",
        DayOfWeek.Wednesday => "چهارشنبه",
        DayOfWeek.Thursday => "پنج‌شنبه",
        DayOfWeek.Friday => "جمعه",
        _ => throw new ArgumentOutOfRangeException(nameof(dayOfWeek))
    };

    /// <summary>تعداد روزهای ماه شمسی</summary>
    public static int GetDaysInMonth(int year, int month)
    {
        var pc = new PersianCalendar();
        return pc.GetDaysInMonth(year, month);
    }

    /// <summary>آیا سال کبیسه است؟</summary>
    public static bool IsLeapYear(int year)
    {
        var pc = new PersianCalendar();
        return pc.IsLeapYear(year);
    }
}
