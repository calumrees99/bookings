using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Domain;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>
/// One version of the price list, with the rules for every job. The website uses the highest version, so new prices
/// or limits need a new row, not a new release. Durations are whole minutes and amounts are whole pence.
/// </summary>
public sealed class StoredPriceList
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Version { get; init; }

    public required long MinimumChargePence { get; init; }

    [Precision(6, 4)]
    public required decimal OldPropertyMultiplier { get; init; }

    public required long HighCeilingExtraLowPence { get; init; }

    public required long HighCeilingExtraHighPence { get; init; }

    public required int HighCeilingExtraVisitMinutes { get; init; }

    public required int LongDriveOverMinutes { get; init; }

    public required long LongDriveExtraPence { get; init; }

    /// <summary>The longest drive that can be estimated online.</summary>
    public required int ServiceAreaLimitMinutes { get; init; }

    [Precision(6, 4)]
    public required decimal VatMultiplier { get; init; }

    public List<StoredPricedJob> Jobs { get; init; } = [];

    /// <summary>The rules only. The jobs come from <see cref="StoredPricedJob.From"/>.</summary>
    public static StoredPriceList From(int version, PriceList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        PriceRules rules = list.Rules;
        return new StoredPriceList
        {
            Version = version,
            MinimumChargePence = rules.MinimumCharge.Pence,
            OldPropertyMultiplier = rules.OldPropertyMultiplier,
            HighCeilingExtraLowPence = rules.HighCeilingExtra.Low.Pence,
            HighCeilingExtraHighPence = rules.HighCeilingExtra.High.Pence,
            HighCeilingExtraVisitMinutes = (int)rules.HighCeilingExtraVisit.TotalMinutes,
            LongDriveOverMinutes = (int)rules.LongDriveOver.TotalMinutes,
            LongDriveExtraPence = rules.LongDriveExtra.Pence,
            ServiceAreaLimitMinutes = (int)rules.ServiceAreaLimit.TotalMinutes,
            VatMultiplier = rules.VatMultiplier,
        };
    }

    public PriceList ToPriceList() => new()
    {
        Rules = new PriceRules
        {
            MinimumCharge = new Money(MinimumChargePence),
            OldPropertyMultiplier = OldPropertyMultiplier,
            HighCeilingExtra = new PriceRange(new Money(HighCeilingExtraLowPence), new Money(HighCeilingExtraHighPence)),
            HighCeilingExtraVisit = TimeSpan.FromMinutes(HighCeilingExtraVisitMinutes),
            LongDriveOver = TimeSpan.FromMinutes(LongDriveOverMinutes),
            LongDriveExtra = new Money(LongDriveExtraPence),
            ServiceAreaLimit = TimeSpan.FromMinutes(ServiceAreaLimitMinutes),
            VatMultiplier = VatMultiplier,
        },
        Jobs = [.. Jobs.OrderBy(job => job.Position).Select(job => job.ToPricedJob())],
    };
}
