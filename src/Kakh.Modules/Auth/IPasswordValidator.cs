using Kakh.Core.Configuration;

namespace Kakh.Modules.Auth;

/// <summary>
/// اعتبارسنج رمز عبور با قوانین پیکربندی‌شده
/// </summary>
public interface IPasswordValidator
{
    PasswordValidationResult Validate(string password);
    bool IsPasswordStrong(string password);
}

public class PasswordValidationResult
{
    public bool IsValid { get; set; }
    public List<string> Errors { get; set; } = new();

    public static PasswordValidationResult Success() => new() { IsValid = true };
    public static PasswordValidationResult Failed(params string[] errors) =>
        new() { IsValid = false, Errors = errors.ToList() };
}

public class PasswordValidator : IPasswordValidator
{
    private readonly AuthSection _config;

    public PasswordValidator(StoreConfig storeConfig)
    {
        _config = storeConfig?.Auth ?? throw new ArgumentNullException(nameof(storeConfig));
    }

    public PasswordValidationResult Validate(string password)
    {
        if (string.IsNullOrEmpty(password))
            return PasswordValidationResult.Failed("رمز عبور نمی‌تواند خالی باشد.");

        var errors = new List<string>();

        if (password.Length < _config.MinPasswordLength)
            errors.Add($"رمز عبور باید حداقل {_config.MinPasswordLength} کاراکتر باشد.");

        if (_config.RequireLetter && !password.Any(char.IsLetter))
            errors.Add("رمز عبور باید حداقل یک حرف داشته باشد.");

        if (_config.RequireDigit && !password.Any(char.IsDigit))
            errors.Add("رمز عبور باید حداقل یک عدد داشته باشد.");

        // جلوگیری از رمزهای پیش‌فرض ضعیف
        if (_config.PreventDefaultPasswordUsage == false &&
            (password == _config.DefaultAdminPassword || password == _config.DefaultUserPassword))
        {
            errors.Add("استفاده از رمز پیش‌فرض مجاز نیست. رمز جدید انتخاب کنید.");
        }

        return errors.Count == 0
            ? PasswordValidationResult.Success()
            : PasswordValidationResult.Failed(errors.ToArray());
    }

    public bool IsPasswordStrong(string password)
    {
        return Validate(password).IsValid;
    }
}

/// <summary>
/// Extension static برای جلوگیری از استفاده از رمز پیش‌فرض
/// </summary>
public static class AuthSectionExtensions
{
    /// <summary>
    /// آیا رمز واردشده یکی از رمزهای پیش‌فرض است؟
    /// </summary>
    public static bool IsDefaultPassword(this AuthSection config, string password)
    {
        return password == config.DefaultAdminPassword || password == config.DefaultUserPassword;
    }
}
