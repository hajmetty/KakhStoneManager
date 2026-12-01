using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

/// <summary>
/// لاگ فعالیت‌های کاربر (در منوی «گزارش فعالیت‌ها» نمایش داده می‌شود)
/// </summary>
public class ActivityLog
{
    public int Id { get; set; }

    public int UserId { get; set; }

    [Required]
    [MaxLength(50)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? EntityType { get; set; }

    public int? EntityId { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    public string CreatedAt { get; set; } = string.Empty;

    // Navigation
    public User User { get; set; } = null!;
}
