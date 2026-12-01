using Kakh.Core.Crypto;
using Kakh.Core.Localization;

namespace Kakh.Core.Licensing;

/// <summary>
/// سرویس مدیریت لایسنس نرم‌افزار
/// - آزمایشی ۷ روزه با دسترسی کامل
/// - پس از انقضا: حالت فقط-خواندنی (فقط مشاهده)
/// - فعال‌سازی با کد فعال‌سازی (هش SHA-256 در باینری)
/// - کد بازیابی ۱۲ رقلی برای ادمین در صورت فراموشی رمز
/// </summary>
public interface ILicenseService
{
    LicenseStatus GetCurrentStatus();
    bool IsTrialExpired { get; }
    bool IsReadOnly { get; }
    DateTime TrialStartDate { get; }
    DateTime TrialEndDate { get; }
    DateTime? ActivatedAt { get; }
    bool ActivateWithCode(string code);
    bool RecoverAdminWithRecoveryKey(string recoveryKey);
    LicenseValidationError LastError { get; }
    string GetStatusMessage();
}

public class LicenseService : ILicenseService
{
    private readonly ISha256Hasher _hasher;
    private readonly IAesCryptoProvider _crypto;
    private readonly IPersianCalendarService _calendar;
    private readonly LicenseConfig _config;
    private readonly string _stateFilePath;

    private LicenseState _state;
    private LicenseValidationError _lastError = LicenseValidationError.None;

    public LicenseService(
        ISha256Hasher hasher,
        IAesCryptoProvider crypto,
        IPersianCalendarService calendar,
        LicenseConfig config,
        string stateFilePath)
    {
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _crypto = crypto ?? throw new ArgumentNullException(nameof(crypto));
        _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _stateFilePath = stateFilePath ?? throw new ArgumentNullException(nameof(stateFilePath));

        _state = LoadState();
    }

    public LicenseStatus GetCurrentStatus()
    {
        if (_state.IsActivated)
            return LicenseStatus.Activated;

        var now = _calendar.NowInTehran();
        if (_state.TrialStartDate == default)
            return LicenseStatus.Invalid;

        var trialEnd = _state.TrialStartDate.AddDays(_config.TrialDays);
        return now > trialEnd ? LicenseStatus.TrialExpired : LicenseStatus.Trial;
    }

    public bool IsTrialExpired => GetCurrentStatus() == LicenseStatus.TrialExpired;

    public bool IsReadOnly
    {
        get
        {
            var status = GetCurrentStatus();
            return status == LicenseStatus.TrialExpired;
        }
    }

    public DateTime TrialStartDate => _state.TrialStartDate;

    public DateTime TrialEndDate => _state.TrialStartDate == default
        ? default
        : _state.TrialStartDate.AddDays(_config.TrialDays);

    public DateTime? ActivatedAt => _state.ActivatedAt;

    public LicenseValidationError LastError => _lastError;

    public bool ActivateWithCode(string code)
    {
        _lastError = LicenseValidationError.None;

        if (string.IsNullOrWhiteSpace(code))
        {
            _lastError = LicenseValidationError.EmptyCode;
            return false;
        }

        if (_state.IsActivated)
        {
            _lastError = LicenseValidationError.CodeAlreadyUsed;
            return false;
        }

        // تطابق هش SHA-256 کد واردشده با هش ذخیره‌شده
        var codeHash = _hasher.HashFixed(code);
        if (!string.Equals(codeHash, _config.ActivationCodeHash, StringComparison.Ordinal))
        {
            _lastError = LicenseValidationError.CodeHashMismatch;
            return false;
        }

        _state.IsActivated = true;
        _state.ActivatedAt = _calendar.NowInTehran();
        _state.ActivationCode = code; // در state رمزنگاری‌شده ذخیره می‌شود
        SaveState();

        return true;
    }

    public bool RecoverAdminWithRecoveryKey(string recoveryKey)
    {
        _lastError = LicenseValidationError.None;

        if (string.IsNullOrWhiteSpace(recoveryKey) || recoveryKey.Length != 12)
        {
            _lastError = LicenseValidationError.RecoveryKeyInvalid;
            return false;
        }

        if (!File.Exists(_config.RecoveryKeyFilePath))
        {
            _lastError = LicenseValidationError.RecoveryKeyFileMissing;
            return false;
        }

        try
        {
            var fileContent = File.ReadAllText(_config.RecoveryKeyFilePath);
            var storedHash = _crypto.DecryptString(fileContent, _config.RecoveryKeyEncryptionKey, "recovery-salt");

            var inputHash = _hasher.HashFixed(recoveryKey);
            if (!string.Equals(inputHash, storedHash, StringComparison.Ordinal))
            {
                _lastError = LicenseValidationError.RecoveryKeyInvalid;
                return false;
            }

            return true;
        }
        catch
        {
            _lastError = LicenseValidationError.RecoveryKeyFileCorrupt;
            return false;
        }
    }

    public string GetStatusMessage()
    {
        return GetCurrentStatus() switch
        {
            LicenseStatus.Trial => $"دوره آزمایشی فعال — تا {_calendar.FormatDate(TrialEndDate)} باقی مانده است.",
            LicenseStatus.TrialExpired => "دوره آزمایشی به پایان رسیده است. لطفاً نرم‌افزار را فعال‌سازی کنید.",
            LicenseStatus.Activated => $"نرم‌افزار فعال شده است (تاریخ فعال‌سازی: {_calendar.FormatDate(ActivatedAt ?? DateTime.Now)}).",
            LicenseStatus.Invalid => "وضعیت لایسنس نامعتبر است.",
            _ => string.Empty
        };
    }

    private LicenseState LoadState()
    {
        if (!File.Exists(_stateFilePath))
        {
            // اولین اجرا — تولید تاریخ شروع trial
            var newState = new LicenseState
            {
                TrialStartDate = _calendar.NowInTehran(),
                IsActivated = false
            };
            SaveState(newState);
            return newState;
        }

        try
        {
            var content = File.ReadAllText(_stateFilePath);
            var json = _crypto.DecryptString(content, _config.StateEncryptionKey, "state-salt");
            return System.Text.Json.JsonSerializer.Deserialize<LicenseState>(json) ?? new LicenseState();
        }
        catch
        {
            // فایل خراب است — شروع trial جدید
            var newState = new LicenseState
            {
                TrialStartDate = _calendar.NowInTehran(),
                IsActivated = false
            };
            SaveState(newState);
            return newState;
        }
    }

    private void SaveState() => SaveState(_state);

    private void SaveState(LicenseState state)
    {
        var directory = Path.GetDirectoryName(_stateFilePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = System.Text.Json.JsonSerializer.Serialize(state);
        var encrypted = _crypto.EncryptString(json, _config.StateEncryptionKey, "state-salt");
        File.WriteAllText(_stateFilePath, encrypted);
    }
}

public class LicenseConfig
{
    public int TrialDays { get; set; } = 7;
    public string ActivationCodeHash { get; set; } = string.Empty;
    public string RecoveryKeyFilePath { get; set; } = "recovery.key";
    public string RecoveryKeyEncryptionKey { get; set; } = "kakh-recovery-key-2026";
    public string StateEncryptionKey { get; set; } = "kakh-license-state-2026";
}

public class LicenseState
{
    public DateTime TrialStartDate { get; set; }
    public bool IsActivated { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public string? ActivationCode { get; set; }
}
