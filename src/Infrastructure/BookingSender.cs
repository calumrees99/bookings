namespace Infrastructure;

/// <summary>
/// Where a booking request came from, and the limits that apply to it. The internet address is empty when it is not
/// known, and is never logged.
/// </summary>
public sealed record BookingSender(string InternetAddress, RequestLimits Limits);
