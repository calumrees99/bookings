using Domain;

namespace Web;

/// <summary>
/// Refuses every quote form except the safety questions until they are answered with "none apply". The page cannot do
/// this itself, because Blazor answers a form that the page does not show with 400 before the page can say 403.
/// </summary>
public static class QuoteStepGate
{
    private const string QuotePage = "/quote";
    private const string SafetyForm = "safety";

    public static async Task RefuseUntilSafeAsync(HttpContext context, RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        if (await IsUnsafeQuoteFormAsync(context))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("Answer the safety questions at /quote first.", context.RequestAborted);
            return;
        }

        await next(context);
    }

    private static async Task<bool> IsUnsafeQuoteFormAsync(HttpContext context)
    {
        HttpRequest request = context.Request;
        if (!HttpMethods.IsPost(request.Method)
            || !request.Path.StartsWithSegments(QuotePage, StringComparison.OrdinalIgnoreCase)
            || SafetyAnswer.Read(request) == SafetyResult.Clear)
        {
            return false;
        }

        IFormCollection form = request.HasFormContentType ? await request.ReadFormAsync(context.RequestAborted) : FormCollection.Empty;
        return form["_handler"] != SafetyForm;
    }
}
