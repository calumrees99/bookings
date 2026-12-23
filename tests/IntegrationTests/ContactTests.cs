using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Playwright;
using Xunit;

namespace IntegrationTests;

/// <summary>The quote link and phone number that every public page starts with.</summary>
public sealed class ContactTests(RunningApp app)
{
    private const string Phone = "07700 900000";
    private const string PhoneLink = "<a href=\"tel:07700900000\">Call 07700 900000</a>";

    // S1.4 and I43.3: measured in Chrome, which must be installed, on the size of a small phone. The pages come from the built image.
    [Fact]
    public async Task PublicPages_OnASmallPhone_ShowQuoteLinkAndPhoneWithoutScrolling()
    {
        using IPlaywright playwright = await Playwright.CreateAsync();
        await using IBrowser browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome" });
        IPage page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            BaseURL = app.Web.BaseAddress!.ToString(),
            ViewportSize = new ViewportSize { Width = 375, Height = 667 },
        });

        foreach (string address in PublicPages)
        {
            await page.GotoAsync(address);
            ILocator header = page.Locator("header");
            await AssertOnScreenAsync(header.GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Get a quote" }), address);
            await AssertOnScreenAsync(header.GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = Phone }), address);
            Assert.Equal(375, await page.EvaluateAsync<int>("document.documentElement.scrollWidth"));
            ILocator footer = page.Locator("footer");
            Assert.Equal(1, await footer.GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Privacy notice" }).CountAsync());
            Assert.Equal(1, await footer.GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Booking terms" }).CountAsync());
            Assert.Equal(1, await footer.GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Send an enquiry" }).CountAsync());
        }
    }

    // I26.1, I43.3, I45 (the footer link), and S1.4 again inside the test process, where coverage can be measured.
    [Fact]
    public async Task PublicPages_InTheTestProcess_StartWithQuoteLinkAndPhoneLink_AndEndWithLegalLinks()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();

        foreach (string address in PublicPages)
        {
            string page = await GetAsync(client, address);
            string header = page[page.IndexOf("<header>", StringComparison.Ordinal)..page.IndexOf("</header>", StringComparison.Ordinal)];
            Assert.Contains("<a href=\"/quote\">Get a quote</a>", header, StringComparison.Ordinal);
            Assert.Contains(PhoneLink, header, StringComparison.Ordinal);
            string footer = page[page.IndexOf("<footer>", StringComparison.Ordinal)..page.IndexOf("</footer>", StringComparison.Ordinal)];
            Assert.Contains("<a href=\"/privacy\">Privacy notice</a>", footer, StringComparison.Ordinal);
            Assert.Contains("<a href=\"/booking-terms\">Booking terms</a>", footer, StringComparison.Ordinal);
            Assert.Contains("<a href=\"/enquiry\">Send an enquiry</a>", footer, StringComparison.Ordinal);
        }
    }

    // The last two addresses match no page and no case study, so they show the "Page not found" page.
    private static readonly string[] PublicPages =
        ["/", "/case-studies", "/case-studies/home-office-sockets", "/quote", "/enquiry", "/privacy", "/booking-terms", "/case-studies/never-used", "/no-such-page"];

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(
            host => host.UseSetting("ConnectionStrings:Bookings", app.ConnectionString));

    private static async Task<string> GetAsync(HttpClient client, string address)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static async Task AssertOnScreenAsync(ILocator link, string address)
    {
        LocatorBoundingBoxResult? box = await link.BoundingBoxAsync();
        Assert.True(await link.IsVisibleAsync() && box is not null, $"A link is hidden on {address}.");
        Assert.True(
            box.X >= 0 && box.Y >= 0 && box.X + box.Width <= 375 && box.Y + box.Height <= 667,
            $"A link on {address} needs scrolling to reach.");
    }
}
