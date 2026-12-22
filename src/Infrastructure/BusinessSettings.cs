using System.ComponentModel.DataAnnotations;

namespace Infrastructure;

public sealed class BusinessSettings
{
    public int Id { get; init; }

    [MaxLength(100)]
    public required string BusinessName { get; set; }
}
