using System.Threading.RateLimiting;

namespace Web;

/// <summary>
/// Limits how often one internet address can send the safety form. The page asks this itself, instead of using the
/// rate limiting middleware, so that someone who ticks a danger sign always gets the advice.
/// </summary>
public sealed class SafetyFormLimit : IDisposable
{
    private const int FormsPerMinute = 30;

    private readonly PartitionedRateLimiter<HttpContext> _limiter = PartitionedRateLimiter.Create<HttpContext, string>(
        context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = FormsPerMinute, Window = TimeSpan.FromMinutes(1) }));

    public bool Allows(HttpContext context)
    {
        using RateLimitLease lease = _limiter.AttemptAcquire(context);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
