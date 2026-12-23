namespace Domain;

/// <summary>A hold keeps a time for a customer while they give their details, and has ended at exactly 10 minutes (story S5).</summary>
public static class HoldExpiry
{
    public static TimeSpan Lifetime { get; } = TimeSpan.FromMinutes(10);

    /// <summary>The moment a hold made at <paramref name="madeAt"/> ends.</summary>
    public static DateTimeOffset EndsAt(DateTimeOffset madeAt) => madeAt.ToUniversalTime() + Lifetime;

    public static bool IsLive(DateTimeOffset endsAt, DateTimeOffset now) => now < endsAt;
}
