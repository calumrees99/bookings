using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Xunit;

namespace IntegrationTests;

/// <summary>The look that every page shares: its files, its widths and the parts that show where the visitor is.</summary>
public sealed partial class DesignTests(RunningApp app)
{
    private const string Database = "DesignTests";
    private static readonly int[] Widths = [320, 768, 1440];
    private static readonly string[] PublicPages =
        ["/", "/case-studies", "/case-studies/home-office-sockets", "/quote", "/enquiry", "/privacy", "/booking-terms", "/no-such-page"];

    // I94.1 and I94.3, for the public pages. The pages come from the built image.
    [Fact]
    public async Task PublicPages_AtEachWidth_LoadOnlyOurStylesAndFonts_AndNeedNoSidewaysScrolling()
    {
        using IPlaywright playwright = await Playwright.CreateAsync();
        await using IBrowser browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome" });
        IPage page = await OpenAsync(browser);
        ConcurrentBag<IResponse> responses = [];
        page.Response += (_, response) => responses.Add(response);

        foreach (string address in PublicPages)
        {
            await page.GotoAsync(address);
            Assert.True(await page.EvaluateAsync<bool>("document.fonts.ready.then(() => document.fonts.check('1rem Figtree') && document.fonts.check('1rem Gabarito'))"), $"A font is missing on {address}.");
            await AssertFitsEachWidthAsync(page);
        }

        Assert.All(responses, response => Assert.Equal(app.Web.BaseAddress!.Authority, new Uri(response.Url).Authority));
        string[] loaded = responses.Where(response => response.Status is 200 or 304).Select(response => new Uri(response.Url).AbsolutePath).ToArray();
        Assert.Contains("/site.css", loaded);
        Assert.Equal(2, loaded.Where(path => path.EndsWith(".woff2", StringComparison.Ordinal)).Distinct().Count());
    }

    // I94.3 and I94.5, for the quote steps. The pages come from the built image.
    [Fact]
    public async Task QuoteSteps_AtEachWidth_MarkTheCurrentStep_AndNeedNoSidewaysScrolling()
    {
        using IPlaywright playwright = await Playwright.CreateAsync();
        await using IBrowser browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome" });
        IPage page = await OpenAsync(browser);

        await page.GotoAsync("/quote");
        await AssertStepAsync(page, "Safety");
        await page.GetByLabel("None of these apply").CheckAsync();
        await PressAsync(page, "Continue");
        await AssertStepAsync(page, "Job");
        await page.GetByLabel("Replace a light fitting the customer supplies").CheckAsync();
        await PressAsync(page, "Continue");
        await page.GetByLabel("How many lights?").FillAsync("1");
        foreach (ILocator no in await page.GetByLabel("No", new PageGetByLabelOptions { Exact = true }).AllAsync())
        {
            await no.CheckAsync();
        }

        await page.GetByLabel("What is the postcode where the work is?").FillAsync("ZZ1 1AB");
        await AssertStepAsync(page, "Job");
        await PressAsync(page, "Get an estimate");
        await AssertStepAsync(page, "Estimate");
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Choose a time" }).ClickAsync();
        await AssertStepAsync(page, "Time");
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Next week" }).ClickAsync();
        await page.Locator(".times button").Last.ClickAsync();
        await AssertStepAsync(page, "Details");
    }

    // I94.5
    [Fact]
    public async Task DangerAdvice_ShowsNoSteps()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(app.ConnectionString);
        QuoteBrowser customer = new(factory);
        using HttpResponseMessage questions = await customer.GetAsync("/quote");
        string page = await questions.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("aria-current=\"step\">Safety</li>", page, StringComparison.Ordinal);

        using HttpResponseMessage danger = await customer.SendAsync("/quote", Token().Match(page).Groups[1].Value, "safety", "Signs=A burning smell");

        string advice = await danger.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("Do not wait for a quote", advice, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-current", advice, StringComparison.Ordinal);
    }

    // I94.1 and I94.2: everything in the folder is public, so the kinds of file in it are fixed.
    [Fact]
    public async Task PublicFolder_HoldsOnlyStylesFontsAndLicences_ThatOpenWithoutSignIn()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(app.ConnectionString);
        string folder = factory.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        string[] files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))
            .ToArray();

        Assert.NotEmpty(files);
        Assert.All(files, file => Assert.Matches(PublicFile(), file));
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        foreach (string file in files)
        {
            using HttpResponseMessage response = await client.GetAsync(new Uri($"/{file}", UriKind.Relative), TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    // I94.4 and I94.6
    [Fact]
    public async Task HomePage_FourPublishedAndADraft_ShowsTheNewestThreeWithPhotos_UnderALinkedName()
    {
        await using AppDbContext database = app.OpenDatabase(Database);
        await database.Database.MigrateAsync(TestContext.Current.CancellationToken);
        await database.CaseStudies.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        await ExampleData.AddCaseStudiesAsync(database, TimeProvider.System, TestContext.Current.CancellationToken);
        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        database.CaseStudies.AddRange(Example("garden-lights", now.AddDays(-1)), Example("long-ago", now.AddYears(-1)));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using WebApplicationFactory<Program> factory = CreateFactory(database.Database.GetConnectionString()!);
        using HttpClient client = factory.CreateClient();

        string page = await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(["garden-lights", "home-office-sockets", "brighter-kitchen-lights"], CaseStudyLink().Matches(page).Select(match => match.Groups[1].Value));
        Assert.Contains("<img src=\"/case-studies/home-office-sockets/photos/2\"", page, StringComparison.Ordinal);
        Assert.Contains("<img src=\"/case-studies/brighter-kitchen-lights/photos/2\"", page, StringComparison.Ordinal);
        Assert.Contains("<a class=\"brand\" href=\"/\">", page, StringComparison.Ordinal);
    }

    private static CaseStudy Example(string slug, DateTimeOffset publishedAt) =>
        new() { Slug = slug, Title = slug, Summary = "Invented.", Story = "Invented.", Area = "Exampleton", PublishedAt = publishedAt };

    private static WebApplicationFactory<Program> CreateFactory(string connection) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseSetting("ConnectionStrings:Bookings", connection));

    private Task<IPage> OpenAsync(IBrowser browser) =>
        browser.NewPageAsync(new BrowserNewPageOptions { BaseURL = app.Web.BaseAddress!.ToString() });

    private static Task PressAsync(IPage page, string button) =>
        page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = button }).ClickAsync();

    private static async Task AssertStepAsync(IPage page, string name)
    {
        await Assertions.Expect(page.Locator("[aria-current=step]")).ToHaveTextAsync(name);
        await AssertFitsEachWidthAsync(page);
    }

    private static async Task AssertFitsEachWidthAsync(IPage page)
    {
        foreach (int width in Widths)
        {
            await page.SetViewportSizeAsync(width, 800);
            Assert.Equal(width, await page.EvaluateAsync<int>("document.documentElement.scrollWidth"));
        }
    }

    [GeneratedRegex("^(site\\.css|fonts/[a-z-]+\\.woff2|fonts/[a-z]+-LICENSE\\.txt)$")]
    private static partial Regex PublicFile();

    [GeneratedRegex("href=\"/case-studies/([^\"]+)\"")]
    private static partial Regex CaseStudyLink();

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
