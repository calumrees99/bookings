namespace Domain;

/// <summary>An estimate can be used until exactly 24 hours after it was made, and is never changed.</summary>
public static class EstimateExpiry
{
    public static TimeSpan Lifetime { get; } = TimeSpan.FromHours(24);

    public static bool IsUsable(DateTimeOffset madeAt, DateTimeOffset now) => now <= madeAt + Lifetime;
}
