namespace Infrastructure;

public sealed class BookingRecord
{
    public Guid Id { get; init; }

    public DateTimeOffset StartsAt { get; init; }

    public DateTimeOffset EndsAt { get; init; }
}
