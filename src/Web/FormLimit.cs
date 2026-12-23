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

    private const int FormsPerMinute = 30;

    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(
        formAndAddress => RateLimitPartition.GetFixedWindowLimiter(
            formAndAddress,
            _ => new FixedWindowRateLimiterOptions { PermitLimit = FormsPerMinute, Window = TimeSpan.FromMinutes(1) }));

    /// <summary>Each form has its own count, so answering one does not use up the other.</summary>
    public bool Allows(HttpContext context, string form)
    {
        ArgumentNullException.ThrowIfNull(context);
        using RateLimitLease lease = _limiter.AttemptAcquire($"{form} {context.Connection.RemoteIpAddress}");
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
