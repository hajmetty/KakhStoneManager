using System.Globalization;

namespace Kakh.Core.Localization;

/// <summary>
/// سرویس تقویم شمسی و منطقه زمانی Asia/Tehran
/// </summary>
public interface IPersianCalendarService
{
    PersianDate Today();
    PersianDate FromDateTime(DateTime dateTime);
    DateTime ToDateTime(PersianDate date, int hour = 0, int minute = 0, int second = 0);
    DateTime NowInTehran();
    PersianDate NowInTehranAsPersianDate();
    string FormatDateTime(DateTime dateTime);
    string FormatDate(DateTime dateTime);
    string FormatTime(DateTime dateTime);
    int GetDaysInMonth(int year, int month);
    bool IsLeapYear(int year);
}

public class PersianCalendarService : IPersianCalendarService
{
    private static readonly TimeZoneInfo TehranTimeZone =
        TryCreateTehranTimeZone();

    private readonly CultureInfo _persianCulture;
    private readonly PersianCalendar _persianCalendar;

    public PersianCalendarService()
    {
        _persianCalendar = new PersianCalendar();
        _persianCulture = CreatePersianCulture();
    }

    public PersianDate Today() => PersianDate.FromDateTime(DateTime.Now);

    public PersianDate FromDateTime(DateTime dateTime) => PersianDate.FromDateTime(dateTime);

    public DateTime ToDateTime(PersianDate date, int hour = 0, int minute = 0, int second = 0) =>
        date.ToDateTime(hour, minute, second);

    public DateTime NowInTehran()
    {
        return TehranTimeZone != null
            ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TehranTimeZone)
            : DateTime.Now;
    }

    public PersianDate NowInTehranAsPersianDate() => PersianDate.FromDateTime(NowInTehran());

    public string FormatDateTime(DateTime dateTime)
    {
        var tehranTime = TimeZoneInfo.ConvertTimeFromUtc(
            dateTime.Kind == DateTimeKind.Utc ? dateTime : dateTime.ToUniversalTime(),
            TehranTimeZone ?? TimeZoneInfo.Local);
        var pdate = PersianDate.FromDateTime(tehranTime);
        var time = $"{PersianDate.ToPersianDigits(tehranTime.Hour):00}:{PersianDate.ToPersianDigits(tehranTime.Minute):00}:{PersianDate.ToPersianDigits(tehranTime.Second):00}";
        return $"{pdate.ToPersianLong()} - {time}";
    }

    public string FormatDate(DateTime dateTime)
    {
        var tehranTime = TimeZoneInfo.ConvertTimeFromUtc(
            dateTime.Kind == DateTimeKind.Utc ? dateTime : dateTime.ToUniversalTime(),
            TehranTimeZone ?? TimeZoneInfo.Local);
        return PersianDate.FromDateTime(tehranTime).ToPersianLong();
    }

    public string FormatTime(DateTime dateTime)
    {
        var tehranTime = TimeZoneInfo.ConvertTimeFromUtc(
            dateTime.Kind == DateTimeKind.Utc ? dateTime : dateTime.ToUniversalTime(),
            TehranTimeZone ?? TimeZoneInfo.Local);
        return $"{PersianDate.ToPersianDigits(tehranTime.Hour):00}:{PersianDate.ToPersianDigits(tehranTime.Minute):00}:{PersianDate.ToPersianDigits(tehranTime.Second):00}";
    }

    public int GetDaysInMonth(int year, int month) => _persianCalendar.GetDaysInMonth(year, month);

    public bool IsLeapYear(int year) => _persianCalendar.IsLeapYear(year);

    private static TimeZoneInfo? TryCreateTehranTimeZone()
    {
        try
        {
            // تلاش برای یافتن از طریق Id استاندارد
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
        }
        catch
        {
            try
            {
                // در ویندوز ممکن است این Id متفاوت باشد
                return TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
            }
            catch
            {
                return null;
            }
        }
    }

    private static CultureInfo CreatePersianCulture()
    {
        try
        {
            // .NET 8 از فرهنگ fa-IR با تقویم شمسی پشتیبانی می‌کند
            var culture = new CultureInfo("fa-IR");
            culture.DateTimeFormat.Calendar = new PersianCalendar();
            return culture;
        }
        catch
        {
            return CultureInfo.InvariantCulture;
        }
    }
}
