using Microsoft.AspNetCore.Diagnostics;

namespace Web;

internal static class NotFoundPage
{
    /// <summary>
    /// Shows the "Page not found" page, keeping the status 404, for an address that matches no page. Other errors,
    /// and a refusal to someone who is not signed in, stay as they were.
    /// </summary>
    public static void UseNotFoundPage(this WebApplication app)
    {
        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        app.Use(async (context, next) =>
        {
            await next(context);
            if (context.Response.StatusCode != StatusCodes.Status404NotFound
                && context.Features.Get<IStatusCodePagesFeature>() is { } statusCodePages)
            {
                statusCodePages.Enabled = false;
            }
        });
    }
}
