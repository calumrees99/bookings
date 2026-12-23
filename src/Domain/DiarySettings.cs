namespace Domain;

/// <summary>When visits may start (story S4). The defaults are guess G6. Times of day are UK time.</summary>
public sealed record DiarySettings
{
    public static DiarySettings Default { get; } = new();

    public IReadOnlySet<DayOfWeek> WorkingDays { get; init; } = new HashSet<DayOfWeek>
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
    };

    public TimeOnly DayStarts { get; init; } = new(8, 0);

    /// <summary>A visit must end by this time.</summary>
    public TimeOnly DayEnds { get; init; } = new(17, 0);

    /// <summary>Start times fall on whole multiples of this since midnight.</summary>
    public TimeSpan StartEvery { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>A start exactly this far from now is allowed.</summary>
    public TimeSpan ShortestNotice { get; init; } = TimeSpan.FromHours(48);

    /// <summary>The last day a visit may start on is this many days after today's date.</summary>
    public int FurthestAheadDays { get; init; } = 56;

    /// <summary>Parking and setting up, added to every drive between visits.</summary>
    public TimeSpan SetUpGap { get; init; } = TimeSpan.FromMinutes(10);
}
