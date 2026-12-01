using Kakh.Core.Crypto;
using Kakh.Core.Licensing;
using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Auth;

/// <summary>
/// سرویس احراز هویت — ورود، خروج، تغییر رمز، بازیابی رمز ادمین
/// </summary>
public interface IUserService
{
    Task<LoginResult> LoginAsync(string username, string password);
    Task LogoutAsync();
    Task<ChangePasswordResult> ChangePasswordAsync(int userId, string currentPassword, string newPassword, string confirmPassword);
    Task<ChangePasswordResult> AdminResetUserPasswordAsync(int adminId, int userId, string newPassword);
    Task<bool> RecoverAdminAsync(string recoveryKey);
    CurrentUser? CurrentUser { get; }
    event EventHandler<CurrentUser>? UserLoggedIn;
    event EventHandler? UserLoggedOut;
}

public class UserService : IUserService
{
    private readonly IUserRepository _userRepository;
    private readonly ISha256Hasher _hasher;
    private readonly IPersianCalendarService _calendar;
    private readonly IAuditLogger _auditLogger;
    private readonly IPasswordValidator _passwordValidator;
    private readonly ILoginAttemptTracker _attemptTracker;
    private readonly ILicenseService _licenseService;
    private readonly ILogger<UserService> _logger;

    private CurrentUser? _currentUser;

    public UserService(
        IUserRepository userRepository,
        ISha256Hasher hasher,
        IPersianCalendarService calendar,
        IAuditLogger auditLogger,
        IPasswordValidator passwordValidator,
        ILoginAttemptTracker attemptTracker,
        ILicenseService licenseService,
        ILogger<UserService> logger)
    {
        _userRepository = userRepository;
        _hasher = hasher;
        _calendar = calendar;
        _auditLogger = auditLogger;
        _passwordValidator = passwordValidator;
        _attemptTracker = attemptTracker;
        _licenseService = licenseService;
        _logger = logger;
    }

    public CurrentUser? CurrentUser => _currentUser;

    public event EventHandler<CurrentUser>? UserLoggedIn;
    public event EventHandler? UserLoggedOut;

    public async Task<LoginResult> LoginAsync(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return LoginResult.Fail(LoginOutcome.UserNotFound, "نام کاربری یا رمز عبور خالی است.");

        // بررسی قفل بودن حساب
        if (await _attemptTracker.IsLockedAsync(username))
        {
            var minutes = await _attemptTracker.GetRemainingLockMinutesAsync(username);
            return LoginResult.Fail(
                LoginOutcome.AccountLocked,
                $"حساب کاربری به دلیل تلاش‌های ناموفق متعدد قفل شده است. {minutes} دقیقه دیگر دوباره تلاش کنید.",
                minutes);
        }

        var user = await _userRepository.GetByUsernameAsync(username);
        if (user == null)
        {
            await _attemptTracker.RecordFailedAttemptAsync(username);
            _logger.LogWarning("Login failed: user '{Username}' not found", username);
            return LoginResult.Fail(LoginOutcome.UserNotFound, "نام کاربری یا رمز عبور اشتباه است.");
        }

        if (!user.IsActive)
        {
            _logger.LogWarning("Login failed: user '{Username}' is inactive", username);
            return LoginResult.Fail(LoginOutcome.UserInactive, "این حساب کاربری غیرفعال است.");
        }

        // تطابق رمز
        if (!_hasher.Verify(password, user.PasswordHash, user.PasswordSalt))
        {
            await _attemptTracker.RecordFailedAttemptAsync(username);
            _auditLogger.Log(user.Id, AuditAction.Login, $"تلاش ورود ناموفق با رمز اشتباه (کاربر: {username})");
            _logger.LogWarning("Login failed: invalid password for '{Username}'", username);
            return LoginResult.Fail(LoginOutcome.InvalidPassword, "نام کاربری یا رمز عبور اشتباه است.");
        }

        // ورود موفق — پاک کردن تلاش‌ها
        await _attemptTracker.ClearAttemptsAsync(username);

        // به‌روزرسانی آخرین ورود
        user.LastLoginAt = _calendar.FormatDateTime(DateTime.Now);
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        _currentUser = new CurrentUser
        {
            Id = user.Id,
            Username = user.Username,
            Role = user.Role,
            MustChangePassword = user.MustChangePwd
        };

        _auditLogger.Log(user.Id, AuditAction.Login, $"ورود موفق (نقش: {user.Role})");
        _logger.LogInformation("User '{Username}' logged in successfully", username);

        UserLoggedIn?.Invoke(this, _currentUser);

        if (user.MustChangePwd)
        {
            return LoginResult.MustChangePassword(_currentUser);
        }

        // بررسی وضعیت trial — اگر trial expired باشد، حالت فقط-خواندنی است
        // اما ورود همچنان ممکن است (طبق ماده ۱ مشخصات)
        if (_licenseService.IsTrialExpired)
        {
            _logger.LogInformation("User '{Username}' logged in but app is in read-only mode", username);
        }

        return LoginResult.Success(_currentUser);
    }

    public Task LogoutAsync()
    {
        if (_currentUser != null)
        {
            _auditLogger.Log(_currentUser.Id, AuditAction.Logout, "خروج از نرم‌افزار");
            _logger.LogInformation("User '{Username}' logged out", _currentUser.Username);
            UserLoggedOut?.Invoke(this, EventArgs.Empty);
            _currentUser = null;
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// تغییر رمز با تأیید دو مرحله‌ای (مطابق ماده ۱۶)
    /// - رمز فعلی باید درست باشد
    /// - رمز جدید باید معتبر باشد (حداقل ۸ کاراکتر، حرف+عدد)
    /// - رمز جدید و تأیید باید یکسان باشند (مانند تغییر رمز ویندوز)
    /// - اگر رمز جدید با رمز فعلی یکسان باشد، رد شود
    /// </summary>
    public async Task<ChangePasswordResult> ChangePasswordAsync(
        int userId,
        string currentPassword,
        string newPassword,
        string confirmPassword)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
            return ChangePasswordResult.Fail(ChangePasswordOutcome.UserNotFound, "کاربر یافت نشد.");

        // ۱. تطابق رمز فعلی
        if (!_hasher.Verify(currentPassword, user.PasswordHash, user.PasswordSalt))
        {
            _auditLogger.Log(userId, AuditAction.ChangePassword, "تلاش ناموفق تغییر رمز — رمز فعلی اشتباه");
            return ChangePasswordResult.Fail(ChangePasswordOutcome.CurrentPasswordIncorrect, "رمز فعلی اشتباه است.");
        }

        // ۲. تطابق رمز جدید و تأییدیه (تأیید دو مرحله‌ای)
        if (newPassword != confirmPassword)
        {
            return ChangePasswordResult.Fail(ChangePasswordOutcome.PasswordsDoNotMatch, "رمز جدید و تأییدیه یکسان نیستند. لطفاً دوباره وارد کنید.");
        }

        // ۳. رمز جدید نباید با رمز فعلی یکسان باشد
        if (_hasher.Verify(newPassword, user.PasswordHash, user.PasswordSalt))
        {
            return ChangePasswordResult.Fail(ChangePasswordOutcome.NewPasswordSameAsCurrent, "رمز جدید نباید با رمز فعلی یکسان باشد.");
        }

        // ۴. اعتبارسنجی رمز جدید
        var validation = _passwordValidator.Validate(newPassword);
        if (!validation.IsValid)
        {
            return ChangePasswordResult.Fail(ChangePasswordOutcome.NewPasswordInvalid, string.Join(" ", validation.Errors));
        }

        // ۵. ذخیره رمز جدید
        var (hash, salt) = _hasher.Hash(newPassword);
        user.PasswordHash = hash;
        user.PasswordSalt = salt;
        user.MustChangePwd = false;
        user.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        _auditLogger.Log(userId, AuditAction.ChangePassword, "تغییر رمز موفق");
        return ChangePasswordResult.Success();
    }

    /// <summary>
    /// ادمین می‌تواند رمز یوزر را تغییر دهد (حتی اگر خود یوزر تعیین کرده باشد)
    /// </summary>
    public async Task<ChangePasswordResult> AdminResetUserPasswordAsync(
        int adminId, int userId, string newPassword)
    {
        var admin = await _userRepository.GetByIdAsync(adminId);
        if (admin == null || admin.Role != UserRole.Admin)
            return ChangePasswordResult.Fail(ChangePasswordOutcome.UserNotFound, "ادمین یافت نشد.");

        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
            return ChangePasswordResult.Fail(ChangePasswordOutcome.UserNotFound, "کاربر یافت نشد.");

        // اعتبارسنجی رمز جدید
        var validation = _passwordValidator.Validate(newPassword);
        if (!validation.IsValid)
        {
            return ChangePasswordResult.Fail(ChangePasswordOutcome.NewPasswordInvalid, string.Join(" ", validation.Errors));
        }

        var (hash, salt) = _hasher.Hash(newPassword);
        user.PasswordHash = hash;
        user.PasswordSalt = salt;
        user.MustChangePwd = true; // کاربر در ورود بعدی مجبور به تغییر رمز
        user.UpdatedAt = _calendar.FormatDateTime(DateTime.Now);

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        _auditLogger.Log(adminId, AuditAction.ResetUserPassword, $"ادمین رمز کاربر '{user.Username}' را تغییر داد. کاربر مجبور به تغییر در ورود بعدی است.");
        return ChangePasswordResult.Success();
    }

    /// <summary>
    /// بازیابی رمز ادمین با کد بازیابی ۱۲ رقلی
    /// پس از تأیید، ادمین وارد شده و مجبور به تغییر رمز می‌شود.
    /// </summary>
    public async Task<bool> RecoverAdminAsync(string recoveryKey)
    {
        if (!_licenseService.RecoverAdminWithRecoveryKey(recoveryKey))
        {
            _logger.LogWarning("Recovery attempt failed: invalid recovery key");
            _auditLogger.Log(0, AuditAction.Login, "تلاش ناموفق بازیابی ادمین — کد بازیابی اشتباه");
            return false;
        }

        // پیدا کردن کاربر ادمین
        var admins = await _userRepository.Query()
            .Where(u => u.Role == UserRole.Admin && u.IsActive)
            .ToListAsync();

        var admin = admins.FirstOrDefault();
        if (admin == null)
        {
            _logger.LogError("Recovery: no active admin user found in database");
            return false;
        }

        // ورود به‌عنوان ادمین با اجبار تغییر رمز
        admin.MustChangePwd = true;
        admin.LastLoginAt = _calendar.FormatDateTime(DateTime.Now);
        _userRepository.Update(admin);
        await _userRepository.SaveChangesAsync();

        _currentUser = new CurrentUser
        {
            Id = admin.Id,
            Username = admin.Username,
            Role = admin.Role,
            MustChangePassword = true
        };

        _auditLogger.Log(admin.Id, AuditAction.Login, "ورود با کد بازیابی — مجبور به تغییر رمز");
        UserLoggedIn?.Invoke(this, _currentUser);

        return true;
    }
}
