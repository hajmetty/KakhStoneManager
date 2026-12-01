using Kakh.Core.Configuration;
using Kakh.Core.Localization;
using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Kakh.Modules.Auth;

/// <summary>
/// ردیاب تلاش‌های ورود ناموفق
/// - ۵ تلاش در دقیقه (مطابق تنظیمات)
/// - پس از تجاوز از حد، حساب کاربر به مدت ۵ دقیقه قفل می‌شود
/// </summary>
public interface ILoginAttemptTracker
{
    /// <summary>ثبت یک تلاش ناموفق</summary>
    Task RecordFailedAttemptAsync(string username);

    /// <summary>پاک کردن تلاش‌ها پس از ورود موفق</summary>
    Task ClearAttemptsAsync(string username);

    /// <summary>آیا کاربر قفل است؟</summary>
    Task<bool> IsLockedAsync(string username);

    /// <summary>زمان باقی‌مانده تا رفع قفل (دقیقه)</summary>
    Task<int> GetRemainingLockMinutesAsync(string username);

    /// <summary>تعداد تلاش‌های ناموفق اخیر</summary>
    Task<int> GetRecentFailedAttemptsAsync(string username);
}

public class LoginAttemptTracker : ILoginAttemptTracker
{
    private readonly IUserRepository _userRepository;
    private readonly IPersianCalendarService _calendar;
    private readonly AuthSection _config;

    public LoginAttemptTracker(
        IUserRepository userRepository,
        IPersianCalendarService calendar,
        StoreConfig storeConfig)
    {
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        _config = storeConfig?.Auth ?? throw new ArgumentNullException(nameof(storeConfig));
    }

    public async Task RecordFailedAttemptAsync(string username)
    {
        var user = await _userRepository.GetByUsernameAsync(username);
        if (user == null) return;

        user.FailedLoginAttempts++;

        // اگر به حد مجاز رسیده، حساب را قفل کن
        if (user.FailedLoginAttempts >= _config.RateLimitMaxAttempts)
        {
            var lockUntil = _calendar.NowInTehran().AddMinutes(_config.RateLockoutMinutes);
            user.LockedUntil = lockUntil.ToString("o"); // ISO 8601
        }

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();
    }

    public async Task ClearAttemptsAsync(string username)
    {
        var user = await _userRepository.GetByUsernameAsync(username);
        if (user == null) return;

        user.FailedLoginAttempts = 0;
        user.LockedUntil = null;
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();
    }

    public async Task<bool> IsLockedAsync(string username)
    {
        var user = await _userRepository.GetByUsernameAsync(username);
        if (user == null) return false;
        if (string.IsNullOrEmpty(user.LockedUntil)) return false;

        if (DateTime.TryParse(user.LockedUntil, out var lockUntil))
        {
            return _calendar.NowInTehran() < lockUntil;
        }

        // اگر تاریخ قابل تجزیه نبود، قفل را پاک کن
        user.LockedUntil = null;
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();
        return false;
    }

    public async Task<int> GetRemainingLockMinutesAsync(string username)
    {
        var user = await _userRepository.GetByUsernameAsync(username);
        if (user == null || string.IsNullOrEmpty(user.LockedUntil)) return 0;

        if (DateTime.TryParse(user.LockedUntil, out var lockUntil))
        {
            var remaining = (lockUntil - _calendar.NowInTehran()).TotalMinutes;
            return remaining > 0 ? (int)Math.Ceiling(remaining) : 0;
        }

        return 0;
    }

    public async Task<int> GetRecentFailedAttemptsAsync(string username)
    {
        var user = await _userRepository.GetByUsernameAsync(username);
        return user?.FailedLoginAttempts ?? 0;
    }
}
