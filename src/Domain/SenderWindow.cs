namespace Domain;

/// <summary>
/// An internet address counts each booking request it sent for exactly 24 hours (story S5, guess G8). From then on the
/// request no longer counts, and the address must be deleted within the hour.
/// </summary>
public static class SenderWindow
{
    public static TimeSpan Length { get; } = TimeSpan.FromHours(24);

    /// <summary>A request sent after this moment still counts at <paramref name="now"/>. One sent at or before it does not.</summary>
    public static DateTimeOffset CountsAfter(DateTimeOffset now) => now.ToUniversalTime() - Length;
}
