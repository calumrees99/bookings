using EndToEndTests;
using Microsoft.Playwright;
using Xunit;

[assembly: AssemblyFixture(typeof(Site))]

namespace EndToEndTests;

/// <summary>The website under test, and one Chrome in which each test opens a window of its own.</summary>
public sealed class Site : IAsyncLifetime
{
    // Playwright's assertions wait up to this long for the page to show what they expect, and pass as soon as it does.
    private const float ExpectLimitMilliseconds = 15_000;

    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public SiteSettings Settings { get; } = SiteSettings.Read();

    public async ValueTask InitializeAsync()
    {
        if (Settings.Site is null)
        {
            throw new InvalidOperationException("No website to test. Run scripts/test-image.sh <image>, which starts one and sets ENDTOEND_SITE.");
        }

        Assertions.SetDefaultExpectTimeout(ExpectLimitMilliseconds);
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome" });
    }

    /// <summary>A new window with no cookies, as if a different customer opened the website.</summary>
    public Task<IBrowserContext> OpenWindowAsync() => _browser!.NewContextAsync(new BrowserNewContextOptions
    {
        BaseURL = Settings.Site!.ToString(),
        Locale = "en-GB",
        TimezoneId = "Europe/London",
    });

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
    }
}
