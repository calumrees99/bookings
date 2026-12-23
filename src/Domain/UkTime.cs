namespace Domain;

/// <summary>Converts between UTC and UK time (Europe/London), which changes with the clocks.</summary>
public static class UkTime
{
    public static TimeZoneInfo Zone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

    public static DateTimeOffset FromUtc(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone);

    public static DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(FromUtc(instant).DateTime);

    /// <summary>Null when the clocks skip that time. When they repeat it, the later one, after they go back.</summary>
    public static DateTimeOffset? ToUtc(DateOnly date, TimeSpan timeOfDay)
    {
        DateTime local = date.ToDateTime(TimeOnly.MinValue) + timeOfDay;
        return Zone.IsInvalidTime(local) ? null : new DateTimeOffset(local, Zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
