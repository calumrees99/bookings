using Domain;

namespace Web;

/// <summary>
/// Remembers the safety answer in the browser. Every step that gives a quote, holds a time or takes a booking must
/// first check that <see cref="Read"/> returns <see cref="SafetyResult.Clear"/>.
/// The cookie is not signed: changing it gains nothing that ticking "none apply" would not.
/// </summary>
public static class SafetyAnswer
{
    private const string CookieName = "quote-safety";
    private const string Danger = "danger";
    private const string Clear = "clear";
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    public static SafetyResult Read(HttpRequest request) => request.Cookies[CookieName] switch
    {
        Danger => SafetyResult.Danger,
        Clear => SafetyResult.Clear,
        _ => SafetyResult.Unanswered,
    };

    public static void Save(HttpContext context, SafetyResult result)
    {
        if (result == SafetyResult.Unanswered)
        {
            return;
        }

        context.Response.Cookies.Append(CookieName, result == SafetyResult.Danger ? Danger : Clear, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            MaxAge = Lifetime,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
        });
    }
}
