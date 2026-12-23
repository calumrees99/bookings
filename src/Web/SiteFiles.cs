namespace Web;

internal static class SiteFiles
{
    /// <summary>
    /// Serves the stylesheet and fonts in wwwroot to everyone, before sign-in is checked. Everything in that folder is
    /// public, so nothing else may go there.
    /// </summary>
    public static void UseSiteFiles(this WebApplication app) =>
        app.UseStaticFiles(new StaticFileOptions
        {
            // The browser asks each time whether the file has changed, so a release never shows new pages in an old style.
            OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-cache",
        });
}
