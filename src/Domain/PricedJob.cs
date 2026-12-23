namespace Domain;

/// <summary>One job on the price list, with its prices before VAT.</summary>
public sealed record PricedJob
{
    public required string Code { get; init; }

    public required string Description { get; init; }

    /// <summary>What one unit is, as a plural, such as "lights". The quantity question uses it.</summary>
    public required string UnitName { get; init; }

    public required PriceRange FirstUnit { get; init; }

    public required PriceRange ExtraUnit { get; init; }

    public required TimeSpan FirstVisit { get; init; }

    public required TimeSpan ExtraVisitPerUnit { get; init; }

    public required int MostUnits { get; init; }

    public required IReadOnlySet<JobQuestion> Asks { get; init; }
}
