namespace Web;

internal static class NotFoundPage
{
    private const string Address = "/not-found";

    /// <summary>
    /// Shows the "Page not found" page, with the status 404, for an address that matches no page. It answers before
    /// sign-in is checked, because such an address has nothing to protect. An address that matches a page or endpoint
    /// goes on as before, so its own refusals and empty 404 responses stay as they were.
    /// </summary>
    /// <remarks>
    /// The page renders with the status 200 and gets 404 as the response starts, because Blazor sends no body for a
    /// page whose status is already 404 and does not wait for the layout on a re-executed request.
    /// </remarks>
    public static void UseNotFoundPage(this WebApplication app)
    {
        app.UseRouting();
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint() is null)
            {
                context.SetEndpoint(FindPage(context.RequestServices.GetRequiredService<EndpointDataSource>()));
                context.Response.OnStarting(() =>
                {
                    // A failure on the page keeps its own status.
                    if (context.Response.StatusCode == StatusCodes.Status200OK)
                    {
                        context.Response.StatusCode = StatusCodes.Status404NotFound;
                    }

                    return Task.CompletedTask;
                });
            }

            await next(context);
        });
    }

    private static RouteEndpoint FindPage(EndpointDataSource endpoints) =>
        endpoints.Endpoints.OfType<RouteEndpoint>().Single(endpoint => endpoint.RoutePattern.RawText == Address);
}
