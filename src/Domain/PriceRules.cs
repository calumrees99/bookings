namespace Domain;

/// <summary>The amounts that apply to every job. The electrician can change them.</summary>
public sealed record PriceRules
{
    public required Money MinimumCharge { get; init; }

    /// <summary>Multiplies the high price when the property was built before 1970 or its age is not known.</summary>
    public required decimal OldPropertyMultiplier { get; init; }

    public required PriceRange HighCeilingExtra { get; init; }

    public required TimeSpan HighCeilingExtraVisit { get; init; }

    /// <summary>A drive longer than this adds <see cref="LongDriveExtra"/> to both prices.</summary>
    public required TimeSpan LongDriveOver { get; init; }

    public required Money LongDriveExtra { get; init; }

    /// <summary>A drive longer than this cannot be estimated.</summary>
    public required TimeSpan ServiceAreaLimit { get; init; }

    public required decimal VatMultiplier { get; init; }
}
