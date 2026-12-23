using System.ComponentModel.DataAnnotations;

namespace Infrastructure;

public sealed class BusinessSettings
{
    public int Id { get; init; }

    [MaxLength(100)]
    public required string BusinessName { get; set; }

    /// <summary>As visitors see it, such as "07700 900000".</summary>
    [MaxLength(20)]
    public required string Phone { get; set; }
}
