using System.Net;
using System.Text.RegularExpressions;
using Domain;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace IntegrationTests;

/// <summary>Saving an estimate and finding it again at the price step, on a database of their own.</summary>
public sealed partial class QuoteEstimateTests(RunningApp app) : IAsyncLifetime
{
    private const string JobStep = "/quote?step=job";
    private const string PriceStep = "/quote?step=price";
    private const string CookieName = "quote-estimate";
    private const string Q1 = "Units=1&Bathroom=no&HighCeiling=no&Postcode=ZZ1 1AB";
    private static readonly Uri Site = new("http://localhost");

    private readonly AppDbContext _database = app.OpenDatabase("QuoteEstimateTests");
    private readonly MovableTime _time = new(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.Database.MigrateAsync(cancellationToken);
        await ExampleData.AddPostcodesAsync(_database, cancellationToken);
        await _database.Estimates.ExecuteDeleteAsync(cancellationToken);
        await _database.PriceLists.Where(list => list.Version > 1).ExecuteDeleteAsync(cancellationToken);
        await SetVatRegisteredAsync(false);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    // I47.1
    [Fact]
    public async Task PriceStep_WhenReloaded_ShowsTheSameEstimate()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Browser browser = new(factory);
        string token = await browser.PassSafetyAsync();

        using HttpResponseMessage shown = await browser.SendJobAsync("J1", token, Q1);
        using HttpResponseMessage reloaded = await browser.GetAsync(PriceStep);
        string first = await ReadMainAsync(shown);

        Assert.Equal(PriceStep, shown.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains("<dd>Replace a light fitting the customer supplies</dd>", first, StringComparison.Ordinal);
        Assert.Contains("<dd>1 lights</dd>", first, StringComparison.Ordinal);
        Assert.Contains("<dd>£60 to £90</dd>", first, StringComparison.Ordinal);
        Assert.Contains("<dd>About 1 hour</dd>", first, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, reloaded.StatusCode);
        Assert.Equal(first, await ReadMainAsync(reloaded));
    }

    // I47.2
    [Fact]
    public async Task SavedEstimate_WhenPricesAndVatChange_KeepsWhatWasShown()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Browser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        using HttpResponseMessage before = await browser.SendJobAsync("J1", token, Q1);

        PriceList changed = PriceList.Starting with
        {
            Jobs = [.. PriceList.Starting.Jobs.Select(job => job.Code == "J1"
                ? job with { FirstUnit = new PriceRange(Money.FromPounds(70), Money.FromPounds(100)) }
                : job)],
        };
        _database.PriceLists.Add(StoredPriceList.From(2, changed));
        _database.PricedJobs.AddRange(StoredPricedJob.From(2, changed));
        await _database.SaveChangesAsync(cancellationToken);
        await SetVatRegisteredAsync(true);
        string old = await ReadMainAsync(await browser.GetAsync(PriceStep));
        _time.Now += TimeSpan.FromMinutes(1);
        string fresh = await ReadMainAsync(await browser.SendJobAsync("J1", token, Q1));

        Assert.Contains("<dd>£60 to £90</dd>", old, StringComparison.Ordinal);
        Assert.DoesNotContain("VAT", old, StringComparison.Ordinal);
        Assert.Contains("<dd>£80 to £120, including VAT</dd>", fresh, StringComparison.Ordinal);
        List<StoredEstimate> saved = await _database.Estimates.OrderBy(estimate => estimate.MadeAt).ToListAsync(cancellationToken);
        Assert.Equal([(1, false, 6_000L), (2, true, 8_000L)], saved.Select(row => (row.PriceListVersion, row.VatIncluded, row.LowPence)));
    }

    // I47.3
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task PriceStep_24HoursLater_ShowsThePriceOnlyUntilTheExactSecond(int secondsOver, bool shown)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Browser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        using HttpResponseMessage made = await browser.SendJobAsync("J1", token, Q1);

        _time.Now += TimeSpan.FromHours(24) + TimeSpan.FromSeconds(secondsOver);
        using HttpResponseMessage later = await browser.GetAsync(PriceStep);
        string main = await ReadMainAsync(later);

        Assert.Equal(PriceStep, later.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Equal(shown, main.Contains("<dd>£60 to £90</dd>", StringComparison.Ordinal));
        Assert.Equal(!shown, main.Contains("Your estimate is out of date", StringComparison.Ordinal));
        Assert.Equal(!shown, main.Contains($"<a href=\"{JobStep}\">Answer the questions about the job again</a>", StringComparison.Ordinal));
        Assert.Equal(shown, main.Contains('£', StringComparison.Ordinal));
    }

    // I47.4
    [Theory]
    [InlineData("missing")]
    [InlineData("altered")]
    [InlineData("an ID")]
    [InlineData("nonsense")]
    public async Task PriceStep_WithoutACookieThisSiteMade_SendsToTheJobQuestions(string cookie)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Browser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        if (cookie != "missing")
        {
            using HttpResponseMessage made = await browser.SendJobAsync("J1", token, Q1);
            string value = browser.Cookies.GetCookies(Site)[CookieName]!.Value;
            browser.Cookies.Add(Site, new Cookie(CookieName, cookie switch
            {
                "altered" => Alter(value),
                "an ID" => (await _database.Estimates.FirstAsync(TestContext.Current.CancellationToken)).Id.ToString("N"),
                _ => "nonsense",
            })
            { Path = "/" });
        }

        using HttpResponseMessage response = await browser.GetAsync(PriceStep);
        string main = await ReadMainAsync(response);

        Assert.Equal(JobStep, response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains("What job do you need?", main, StringComparison.Ordinal);
        Assert.DoesNotContain("£", main, StringComparison.Ordinal);
    }

    // I47.5
    [Fact]
    public async Task TwoBrowsers_EachSeeOnlyTheirOwnEstimate()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Browser first = new(factory);
        Browser second = new(factory);
        string firstToken = await first.PassSafetyAsync();
        string secondToken = await second.PassSafetyAsync();
        using HttpResponseMessage lights = await first.SendJobAsync("J1", firstToken, Q1);
        using HttpResponseMessage fault = await second.SendJobAsync("J7", secondToken, "Postcode=ZZ1 1AB");

        string firstPage = await ReadMainAsync(await first.GetAsync(PriceStep));
        string secondPage = await ReadMainAsync(await second.GetAsync(PriceStep));

        Assert.Contains("<dd>£60 to £90</dd>", firstPage, StringComparison.Ordinal);
        Assert.DoesNotContain("Find a fault", firstPage, StringComparison.Ordinal);
        Assert.Contains("<dd>£60 to £110</dd>", secondPage, StringComparison.Ordinal);
        Assert.DoesNotContain("light fitting", secondPage, StringComparison.Ordinal);
    }

    // I47.6
    [Fact]
    public async Task PriceStep_AfterADangerSignIsTicked_IsForbiddenAndGivesTheAdvice()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Browser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        using HttpResponseMessage made = await browser.SendJobAsync("J1", token, Q1);

        using HttpResponseMessage danger = await browser.SendAsync("/quote", token, "safety", $"Signs={SafetyCheck.DangerSigns[0]}");
        using HttpResponseMessage response = await browser.GetAsync(PriceStep);
        string main = await ReadMainAsync(response);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Do not wait for a quote", main, StringComparison.Ordinal);
        Assert.DoesNotContain("£", main, StringComparison.Ordinal);
    }

    // The cookie is necessary, only for this site, and holds no answers, prices or even the plain ID.
    [Theory]
    [InlineData("http://localhost", false)]
    [InlineData("https://localhost", true)]
    public async Task EstimateCookie_IsHttpOnlyLaxAndSecureOverHttps(string site, bool secure)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Browser browser = new(factory, new Uri(site), followRedirects: false);
        string token = await browser.PassSafetyAsync();

        using HttpResponseMessage response = await browser.SendJobAsync("J1", token, Q1);
        string cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), header => header.StartsWith($"{CookieName}=", StringComparison.Ordinal));
        StoredEstimate saved = await _database.Estimates.SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.EndsWith(PriceStep, response.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(secure, cookie.Contains("secure", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(saved.Id.ToString("N"), cookie, StringComparison.OrdinalIgnoreCase);
    }

    // Nothing in the application can change a saved estimate.
    [Fact]
    public async Task SavedEstimate_WhenChanged_IsNotSaved()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Browser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        using HttpResponseMessage made = await browser.SendJobAsync("J1", token, Q1);
        StoredEstimate saved = await _database.Estimates.FirstAsync(cancellationToken);

        _database.Entry(saved).Property(estimate => estimate.LowPence).CurrentValue = 1;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _database.SaveChangesAsync(cancellationToken));
        Assert.Throws<InvalidOperationException>(() => _database.SaveChanges());
        _database.Entry(saved).State = EntityState.Detached;
    }

    private static string Alter(string value)
    {
        int middle = value.Length / 2;
        return string.Concat(value.AsSpan(0, middle), value[middle] == 'A' ? "B" : "A", value.AsSpan(middle + 1));
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString());
            host.ConfigureServices(services => services.AddSingleton<TimeProvider>(_time));
        });

    private async Task SetVatRegisteredAsync(bool registered) =>
        await _database.BusinessSettings.ExecuteUpdateAsync(
            settings => settings.SetProperty(row => row.VatRegistered, registered), TestContext.Current.CancellationToken);

    private static async Task<string> ReadMainAsync(HttpResponseMessage response)
    {
        string page = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        int main = page.IndexOf("<main>", StringComparison.Ordinal);
        Assert.True(main >= 0, page);
        return page[main..];
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenField();

    /// <summary>One browser, with cookies the test can read and change.</summary>
    private sealed class Browser
    {
        private readonly HttpClient _client;

        public Browser(WebApplicationFactory<Program> factory, Uri? site = null, bool followRedirects = true)
        {
            DelegatingHandler cookies = new CookieContainerHandler(Cookies);
            _client = followRedirects
                ? factory.CreateDefaultClient(site ?? Site, new RedirectHandler(), cookies)
                : factory.CreateDefaultClient(site ?? Site, cookies);
        }

        public CookieContainer Cookies { get; } = new();

        public Task<HttpResponseMessage> GetAsync(string address) =>
            _client.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);

        /// <summary>Answers "none apply" and returns the form token.</summary>
        public async Task<string> PassSafetyAsync()
        {
            string page = await _client.GetStringAsync(new Uri("/quote", UriKind.Relative), TestContext.Current.CancellationToken);
            string token = TokenField().Match(page).Groups[1].Value;
            using HttpResponseMessage answer = await SendAsync("/quote", token, "safety", "NoneApply=true");
            Assert.True(answer.IsSuccessStatusCode || answer.StatusCode == HttpStatusCode.Redirect);
            return token;
        }

        public Task<HttpResponseMessage> SendJobAsync(string job, string token, string answers) =>
            SendAsync($"{JobStep}&job={job}", token, "job", answers);

        /// <summary>Sends a form. The answers are written like "Units=3&amp;Postcode=ZZ1 1AB".</summary>
        public async Task<HttpResponseMessage> SendAsync(string address, string token, string form, string answers)
        {
            IEnumerable<KeyValuePair<string, string>> fields = answers.Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(answer => answer.Split('=', 2))
                .Select(parts => KeyValuePair.Create(parts[0], parts[1]))
                .Append(KeyValuePair.Create("_handler", form))
                .Append(KeyValuePair.Create("__RequestVerificationToken", token));
            using FormUrlEncodedContent content = new(fields);
            return await _client.PostAsync(new Uri(address, UriKind.Relative), content, TestContext.Current.CancellationToken);
        }
    }
}
