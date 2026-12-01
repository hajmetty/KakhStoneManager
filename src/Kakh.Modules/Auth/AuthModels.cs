using Kakh.Data.Entities;

namespace Kakh.Modules.Auth;

/// <summary>
/// مدل کاربر فعلی در Session
/// </summary>
public class CurrentUser
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool MustChangePassword { get; set; }
    public bool IsAdmin => Role == UserRole.Admin;
    public string DisplayName => Role == UserRole.Admin ? "ادمین" : "کاربر";
}

/// <summary>
/// نتیجه فرایند ورود
/// </summary>
public enum LoginOutcome
{
    Success,
    UserNotFound,
    InvalidPassword,
    UserInactive,
    AccountLocked,
    MustChangePassword,
    TrialExpired,
    UnknownError
}

public class LoginResult
{
    public LoginOutcome Outcome { get; set; }
    public CurrentUser? User { get; set; }
    public string? ErrorMessage { get; set; }
    public int? RemainingLockMinutes { get; set; }

    public bool IsSuccessful => Outcome == LoginOutcome.Success || Outcome == LoginOutcome.MustChangePassword;

    public static LoginResult Success(CurrentUser user) => new() { Outcome = LoginOutcome.Success, User = user };
    public static LoginResult MustChangePassword(CurrentUser user) => new() { Outcome = LoginOutcome.MustChangePassword, User = user };
    public static LoginResult Fail(LoginOutcome outcome, string message, int? lockMinutes = null) =>
        new() { Outcome = outcome, ErrorMessage = message, RemainingLockMinutes = lockMinutes };
}

/// <summary>
/// نتیجه فرایند تغییر رمز
/// </summary>
public enum ChangePasswordOutcome
{
    Success,
    UserNotFound,
    CurrentPasswordIncorrect,
    NewPasswordInvalid,
    NewPasswordSameAsCurrent,
    PasswordsDoNotMatch,
    PersianKeyboardWarning,
    UnknownError
}

public class ChangePasswordResult
{
    public ChangePasswordOutcome Outcome { get; set; }
    public string? ErrorMessage { get; set; }

    public bool IsSuccessful => Outcome == ChangePasswordOutcome.Success;

    public static ChangePasswordResult Success() => new() { Outcome = ChangePasswordOutcome.Success };
    public static ChangePasswordResult Fail(ChangePasswordOutcome outcome, string message) =>
        new() { Outcome = outcome, ErrorMessage = message };
}
