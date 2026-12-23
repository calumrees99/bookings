using System.Threading.RateLimiting;

namespace Web;

/// <summary>
/// Limits how often one internet address can send each public form. Pages ask this themselves, instead of using the
/// rate limiting middleware, so that someone who ticks a danger sign always gets the advice.
/// </summary>
public sealed class FormLimit : IDisposable
{
    public const string Safety = "safety";
    public const string Job = "job";
    public const string Enquiry = "enquiry";

    private const int FormsPerMinute = 30;

    // Issue 45 chose this limit, which the product specification leaves open.
    private const int EnquiriesPerHour = 5;

    private readonly PartitionedRateLimiter<(string Form, string? Address)> _limiter =
        PartitionedRateLimiter.Create<(string Form, string? Address), (string Form, string? Address)>(
            formAndAddress => formAndAddress.Form == Enquiry
                ? RateLimitPartition.GetSlidingWindowLimiter(formAndAddress, _ => PerHour)
                : RateLimitPartition.GetFixedWindowLimiter(formAndAddress, _ => PerMinute));

    private static FixedWindowRateLimiterOptions PerMinute => new() { PermitLimit = FormsPerMinute, Window = TimeSpan.FromMinutes(1) };

    // Any 60 minutes in a row, counted to the minute, so that the count cannot double where two hours meet.
    private static SlidingWindowRateLimiterOptions PerHour =>
        new() { PermitLimit = EnquiriesPerHour, Window = TimeSpan.FromHours(1), SegmentsPerWindow = 60 };

    /// <summary>Each form has its own count, so answering one does not use up the other.</summary>
    public bool Allows(HttpContext context, string form)
    {
        ArgumentNullException.ThrowIfNull(context);
        using RateLimitLease lease = _limiter.AttemptAcquire((form, context.Connection.RemoteIpAddress?.ToString()));
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
