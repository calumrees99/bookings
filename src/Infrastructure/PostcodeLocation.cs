using System.ComponentModel.DataAnnotations;

namespace Infrastructure;

/// <summary>Where a postcode is. Only invented postcodes are loaded until the licence for real ones is checked.</summary>
public sealed class PostcodeLocation
{
    /// <summary>In standard form, such as "ZZ1 1AB".</summary>
    [Key]
    [MaxLength(8)]
    public required string Postcode { get; init; }

    public required double Latitude { get; init; }

    public required double Longitude { get; init; }
}
