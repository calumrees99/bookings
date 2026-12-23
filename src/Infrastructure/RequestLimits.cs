namespace Infrastructure;

/// <summary>
/// How many booking requests may be made online (story S5, guess G8). <paramref name="PerEmail"/> counts upcoming
/// bookings for one email address. <paramref name="PerInternetAddress"/> counts requests sent from one internet address
/// in the last 24 hours.
/// </summary>
public sealed record RequestLimits(int PerEmail, int PerInternetAddress);
