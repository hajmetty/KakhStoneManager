using System.ComponentModel.DataAnnotations;

namespace Kakh.Data.Entities;

/// <summary>واحد کالا (متر، عدد، متر مربع، ...)</summary>
public class Unit
{
    public int Id { get; set; }

    [Required]
    [MaxLength(30)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(10)]
    public string? Symbol { get; set; }

    // Navigation
    public ICollection<Product> Products { get; set; } = new List<Product>();
}
