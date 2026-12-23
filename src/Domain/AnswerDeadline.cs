namespace Domain;

/// <summary>
/// The electrician answers a booking request within exactly 24 hours (story S5). Until then the time is reserved, and
/// from that moment it is free again.
/// </summary>
public static class AnswerDeadline
{
    public static TimeSpan Lifetime { get; } = TimeSpan.FromHours(24);

    /// <summary>The deadline for a request made at <paramref name="requestedAt"/>, in UTC.</summary>
    public static DateTimeOffset For(DateTimeOffset requestedAt) => requestedAt.ToUniversalTime() + Lifetime;

    public static bool IsOpen(DateTimeOffset deadline, DateTimeOffset now) => now < deadline;
}
