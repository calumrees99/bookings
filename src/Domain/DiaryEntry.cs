namespace Domain;

/// <summary>Time taken in the diary. Reserved time is a visit at a place. Blocked time has no place and needs no drive around it.</summary>
public sealed record DiaryEntry
{
    private DiaryEntry(BookingSlot slot, string? place)
    {
        Slot = slot;
        Place = place;
    }

    public BookingSlot Slot { get; }

    /// <summary>Null for blocked time.</summary>
    public string? Place { get; }

    public static DiaryEntry Reserved(DateTimeOffset startsAt, DateTimeOffset endsAt, string place)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(place);
        return new DiaryEntry(Period(startsAt, endsAt), place);
    }

    public static DiaryEntry Blocked(DateTimeOffset startsAt, DateTimeOffset endsAt) => new(Period(startsAt, endsAt), null);

    private static BookingSlot Period(DateTimeOffset startsAt, DateTimeOffset endsAt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(endsAt, startsAt);
        return new BookingSlot(startsAt.ToUniversalTime(), endsAt.ToUniversalTime());
    }
}
