using System.ComponentModel.DataAnnotations;
using Infrastructure;

namespace Web;

/// <summary>Limits on booking requests made online, from the "BookingLimits" section. The starting values are guess G8.</summary>
public sealed class BookingLimitOptions
{
    public const string Section = "BookingLimits";

    /// <summary>How many upcoming requests or bookings one email address may have.</summary>
    [Range(1, int.MaxValue)]
    public int PerEmail { get; set; } = 2;

    /// <summary>How many requests one internet address may send in any 24 hours.</summary>
    [Range(1, int.MaxValue)]
    public int PerInternetAddress { get; set; } = 3;

    public RequestLimits ToLimits() => new(PerEmail, PerInternetAddress);
}
