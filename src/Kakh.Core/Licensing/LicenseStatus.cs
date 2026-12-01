namespace Kakh.Core.Licensing;

public enum LicenseStatus
{
    /// <summary>دوره آزمایشی فعال</summary>
    Trial,
    /// <summary>دوره آزمایشی به پایان رسیده — حالت فقط-خواندنی</summary>
    TrialExpired,
    /// <summary>لایسنس دائمی فعال شده</summary>
    Activated,
    /// <summary>لایسنس نامعتبر</summary>
    Invalid
}

public enum LicenseValidationError
{
    None,
    EmptyCode,
    CodeAlreadyUsed,
    CodeHashMismatch,
    RecoveryKeyInvalid,
    RecoveryKeyFileMissing,
    RecoveryKeyFileCorrupt,
    TrialStartDateMissing,
    TrialStartDateCorrupt,
    SystemTimeTampered
}
