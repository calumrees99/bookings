using System.ComponentModel.DataAnnotations;
using Domain;

namespace Infrastructure;

/// <summary>
/// An estimate as the customer was shown it, with the answers it came from. It holds no name or contact details.
/// It is never changed: <see cref="AppDbContext"/> refuses to save a change. Amounts are whole pence.
/// </summary>
public sealed class StoredEstimate
{
    public Guid Id { get; init; }

    [MaxLength(10)]
    public required string JobCode { get; init; }

    /// <summary>As shown, so that a later price list cannot change it.</summary>
    [MaxLength(200)]
    public required string JobDescription { get; init; }

    /// <summary>Such as "lights", or null when the job did not ask how many.</summary>
    [MaxLength(50)]
    public string? UnitName { get; init; }

    public required int Units { get; init; }

    public required bool InBathOrShowerRoom { get; init; }

    public required bool CeilingOver3Metres { get; init; }

    /// <summary>Stored as its name, such as "NotKnown".</summary>
    public required PropertyAge PropertyAge { get; init; }

    /// <summary>In standard form, such as "ZZ1 1AB".</summary>
    [MaxLength(8)]
    public required string Postcode { get; init; }

    public required long LowPence { get; init; }

    public required long HighPence { get; init; }

    public required int VisitMinutes { get; init; }

    public required bool VatIncluded { get; init; }

    public required int PriceListVersion { get; init; }

    /// <summary>In UTC.</summary>
    public required DateTimeOffset MadeAt { get; init; }

    public Money Low => new(LowPence);

    public Money High => new(HighPence);

    public TimeSpan Visit => TimeSpan.FromMinutes(VisitMinutes);
}
