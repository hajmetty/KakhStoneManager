using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

public enum BackupType
{
    Auto,
    Manual
}

public enum BackupStatus
{
    Success,
    Failed
}

/// <summary>
/// تاریخچه فایل‌های بکاپ
/// </summary>
public class BackupHistory
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    public string FilePath { get; set; } = string.Empty;

    /// <summary>حجم فایل به KB</summary>
    public double FileSizeKB { get; set; }

    public BackupType BackupType { get; set; }

    public BackupStatus Status { get; set; }

    [MaxLength(500)]
    public string? ErrorMessage { get; set; }

    public string CreatedAt { get; set; } = string.Empty;
}
