using Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace Web;

/// <summary>
/// Sends the browser's booking request, and finds it again for the browser that sent it (story S5). The cookie holds
/// only the booking's ID, signed so that only this website can make one. A reference never finds a booking.
/// </summary>
public sealed class QuoteBookings(
    StoredBookings bookings,
    QuoteHolds holds,
    IOptions<BookingLimitOptions> limits,
    IDataProtectionProvider protection,
    ILogger<QuoteBookings> logger)
{
    private const string CookieName = "quote-booking";

    /// <summary>Long enough to see the request again until the electrician has answered it.</summary>
    private static readonly TimeSpan CookieLifetime = Domain.AnswerDeadline.Lifetime;

    private readonly IDataProtector _protector = protection.CreateProtector("Web.QuoteBookings.Cookie");

    /// <summary>Books the browser's held time. When the booking is made, now or before, this browser can see it.</summary>
    public async Task<BookingOutcome> RequestAsync(HttpContext context, StoredEstimate estimate, BookingDetails details, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(estimate);
        // The internet address is never logged. Behind a proxy it will be the proxy's, until hosting is set up.
        BookingSender sender = new(context.Connection.RemoteIpAddress?.ToString() ?? "", limits.Value.ToLimits());
        BookingResult result = await bookings.RequestAsync(estimate, holds.ReadId(context.Request), details, sender, cancellationToken);
        if (result.Booking is not { } booking)
        {
            Log.BookingRefused(logger, estimate.Id, result.Outcome);
            return result.Outcome;
        }

        if (result.Outcome == BookingOutcome.Requested)
        {
            Log.BookingRequested(logger, booking.Id, estimate.Id);
        }
        else
        {
            Log.BookingRepeated(logger, booking.Id, estimate.Id);
        }

        context.Response.Cookies.Append(CookieName, SignedId.Protect(_protector, booking.Id), new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            MaxAge = CookieLifetime,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
        });
        return result.Outcome;
    }

    /// <summary>The booking this browser sent, if any.</summary>
    public async Task<StoredBooking?> FindSentAsync(HttpContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return SignedId.Unprotect(_protector, context.Request.Cookies[CookieName]) is { } id
            ? await bookings.FindAsync(id, cancellationToken)
            : null;
    }
}
