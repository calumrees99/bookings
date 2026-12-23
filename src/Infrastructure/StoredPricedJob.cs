using System.ComponentModel.DataAnnotations;
using Domain;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>One job in a version of the price list, with its prices before VAT.</summary>
[PrimaryKey(nameof(Version), nameof(Code))]
public sealed class StoredPricedJob
{
    public int Version { get; init; }

    [MaxLength(10)]
    public required string Code { get; init; }

    /// <summary>Where the job comes in the list customers choose from.</summary>
    public required int Position { get; init; }

    [MaxLength(200)]
    public required string Description { get; init; }

    [MaxLength(50)]
    public required string UnitName { get; init; }

    public required long FirstUnitLowPence { get; init; }

    public required long FirstUnitHighPence { get; init; }

    public required long ExtraUnitLowPence { get; init; }

    public required long ExtraUnitHighPence { get; init; }

    public required int FirstVisitMinutes { get; init; }

    public required int ExtraVisitPerUnitMinutes { get; init; }

    public required int MostUnits { get; init; }

    public required bool AsksBathroom { get; init; }

    public required bool AsksHighCeiling { get; init; }

    public required bool AsksPropertyAge { get; init; }

    public static IEnumerable<StoredPricedJob> From(int version, PriceList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        return list.Jobs.Select((job, position) => new StoredPricedJob
        {
            Version = version,
            Code = job.Code,
            Position = position + 1,
            Description = job.Description,
            UnitName = job.UnitName,
            FirstUnitLowPence = job.FirstUnit.Low.Pence,
            FirstUnitHighPence = job.FirstUnit.High.Pence,
            ExtraUnitLowPence = job.ExtraUnit.Low.Pence,
            ExtraUnitHighPence = job.ExtraUnit.High.Pence,
            FirstVisitMinutes = (int)job.FirstVisit.TotalMinutes,
            ExtraVisitPerUnitMinutes = (int)job.ExtraVisitPerUnit.TotalMinutes,
            MostUnits = job.MostUnits,
            AsksBathroom = job.Asks.Contains(JobQuestion.Bathroom),
            AsksHighCeiling = job.Asks.Contains(JobQuestion.HighCeiling),
            AsksPropertyAge = job.Asks.Contains(JobQuestion.PropertyAge),
        });
    }

    public PricedJob ToPricedJob() => new()
    {
        Code = Code,
        Description = Description,
        UnitName = UnitName,
        FirstUnit = new PriceRange(new Money(FirstUnitLowPence), new Money(FirstUnitHighPence)),
        ExtraUnit = new PriceRange(new Money(ExtraUnitLowPence), new Money(ExtraUnitHighPence)),
        FirstVisit = TimeSpan.FromMinutes(FirstVisitMinutes),
        ExtraVisitPerUnit = TimeSpan.FromMinutes(ExtraVisitPerUnitMinutes),
        MostUnits = MostUnits,
        Asks = new[]
        {
            (AsksBathroom, JobQuestion.Bathroom),
            (AsksHighCeiling, JobQuestion.HighCeiling),
            (AsksPropertyAge, JobQuestion.PropertyAge),
        }.Where(question => question.Item1).Select(question => question.Item2).ToHashSet(),
    };
}
