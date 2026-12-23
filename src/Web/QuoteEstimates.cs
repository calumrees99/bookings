using System.Security.Cryptography;
using Domain;
using Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Web;

/// <summary>
/// Saves estimates and finds the browser's current one. Every step after the estimate must get it from
/// <see cref="FindAsync"/>, which gives it only while it is in date and the safety answer is clear.
/// The cookie holds only the estimate's ID, signed so that only this website can make one.
/// </summary>
public sealed class QuoteEstimates(AppDbContext database, TimeProvider time, IDataProtectionProvider protection, ILogger<QuoteEstimates> logger)
{
    private const string CookieName = "quote-estimate";

    /// <summary>As long as an estimate that is never booked is kept (story S15).</summary>
    private static readonly TimeSpan CookieLifetime = TimeSpan.FromDays(30);

    private readonly IDataProtector _protector = protection.CreateProtector("Web.QuoteEstimates.Cookie");

    /// <summary>Saves the estimate and makes it this browser's current one, in place of any other.</summary>
    public async Task SaveAsync(HttpContext context, StoredEstimate estimate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(estimate);
        database.Estimates.Add(estimate);
        await database.SaveChangesAsync(cancellationToken);
        Log.EstimateSaved(logger, estimate.Id);
        context.Response.Cookies.Append(CookieName, _protector.Protect(estimate.Id.ToString("N")), new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            MaxAge = CookieLifetime,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
        });

        // The safety answer must last as long as the estimate can be used.
        SafetyAnswer.Save(context, SafetyResult.Clear);
    }

    public async Task<EstimateLookup> FindAsync(HttpContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (SafetyAnswer.Read(context.Request) != SafetyResult.Clear || ReadId(context.Request) is not { } id)
        {
            return EstimateLookup.None;
        }

        StoredEstimate? estimate = await database.Estimates.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (estimate is null)
        {
            return EstimateLookup.None;
        }

        return EstimateExpiry.IsUsable(estimate.MadeAt, time.GetUtcNow())
            ? new EstimateLookup(EstimateState.Usable, estimate)
            : new EstimateLookup(EstimateState.OutOfDate, null);
    }

    private Guid? ReadId(HttpRequest request)
    {
        if (request.Cookies[CookieName] is not { } cookie)
        {
            return null;
        }

        try
        {
            return Guid.TryParseExact(_protector.Unprotect(cookie), "N", out Guid id) ? id : null;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
