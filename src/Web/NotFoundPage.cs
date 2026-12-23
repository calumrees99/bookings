using Microsoft.AspNetCore.Diagnostics;

namespace Web;

internal static class NotFoundPage
{
    /// <summary>
    /// Shows the "Page not found" page, with the status 404, for an address that matches no page. It answers before
    /// sign-in is checked, because such an address has nothing to protect. An address that matches a page or endpoint
    /// goes on as before, so its own refusals and empty 404 responses stay as they were.
    /// </summary>
    public static void UseNotFoundPage(this WebApplication app)
    {
        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        app.UseRouting();
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint() is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            if (context.Features.Get<IStatusCodePagesFeature>() is { } statusCodePages)
            {
                statusCodePages.Enabled = false;
            }

            await next(context);
        });
    }
}
