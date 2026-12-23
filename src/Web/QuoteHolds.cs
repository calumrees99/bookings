using Infrastructure;
using Microsoft.AspNetCore.DataProtection;

namespace Web;

/// <summary>
/// Holds a time for the browser's estimate, and finds the browser's hold (story S5). The cookie holds only the hold's ID,
/// signed so that only this website can make one. A browser has one hold: a new one releases the last.
/// </summary>
public sealed class QuoteHolds(StoredHolds holds, IDataProtectionProvider protection, ILogger<QuoteHolds> logger)
{
    private const string CookieName = "quote-hold";

    /// <summary>Long enough to say that a hold has ended while the estimate can still be used.</summary>
    private static readonly TimeSpan CookieLifetime = Domain.EstimateExpiry.Lifetime;

    private readonly IDataProtector _protector = protection.CreateProtector("Web.QuoteHolds.Cookie");

    /// <summary>The browser's last hold, live or not, which never blocks the times it is shown.</summary>
    public Guid? ReadId(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return SignedId.Unprotect(_protector, request.Cookies[CookieName]);
    }

    /// <summary>Null when the start is not free, and then the browser keeps any hold it had.</summary>
    public async Task<StoredHold?> HoldAsync(HttpContext context, StoredEstimate estimate, DateTimeOffset start, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(estimate);
        if (await holds.HoldAsync(estimate, start, ReadId(context.Request), cancellationToken) is not { } hold)
        {
            Log.HoldRefused(logger, estimate.Id);
            return null;
        }

        Log.HoldMade(logger, hold.Id, estimate.Id);
        context.Response.Cookies.Append(CookieName, SignedId.Protect(_protector, hold.Id), new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            MaxAge = CookieLifetime,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
        });
        return hold;
    }

    /// <summary>The browser's hold, while it is live and for this estimate.</summary>
    public async Task<StoredHold?> FindAsync(HttpContext context, StoredEstimate estimate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(estimate);
        return ReadId(context.Request) is { } id ? await holds.FindLiveAsync(id, estimate.Id, cancellationToken) : null;
    }
}
