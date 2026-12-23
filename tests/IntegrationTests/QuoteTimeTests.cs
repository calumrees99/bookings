using System.Net;
using System.Text.RegularExpressions;
using Domain;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Xunit;

namespace IntegrationTests;

/// <summary>The free times for a saved estimate, from the diary in a database of their own.</summary>
public sealed partial class QuoteTimeTests(RunningApp app) : IAsyncLifetime
{
    private const string JobStep = "/quote?step=job";
    private const string TimeStep = "/quote?step=time";
    private const string Q1 = "Units=1&Bathroom=no&HighCeiling=no&Postcode=ZZ1 1AB";
    private const string Times = "<ul class=\"times\">";
    private const string Reason = "Collecting the van from the garage";

    private readonly AppDbContext _database = app.OpenDatabase("QuoteTimeTests");

    // Thursday 7 January 2027, 09:00 in the UK, which is on GMT then.
    private readonly MovableTime _time = new(new DateTimeOffset(2027, 1, 7, 9, 0, 0, TimeSpan.Zero));

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.Database.MigrateAsync(cancellationToken);
        await ExampleData.AddPostcodesAsync(_database, cancellationToken);
        await _database.Estimates.ExecuteDeleteAsync(cancellationToken);
        await _database.BlockedTimes.ExecuteDeleteAsync(cancellationToken);
        await SetDayEndsAsync(DiarySettings.Default.DayEnds);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    // I49.1. Issue 50 made each time a button that holds it, in place of "Choosing a time online is not ready yet".
    [Fact]
    public async Task FirstWeek_WithABlockAtNoon_OffersTimesAroundItAndKeepsTheReasonPrivate()
    {
        await AddBlockAsync(Uk(2027, 1, 11, 12), Uk(2027, 1, 11, 13), Reason);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        QuoteBrowser browser = await GetEstimateAsync(factory);

        string price = await ReadMainAsync(await browser.GetAsync("/quote?step=price"));
        using HttpResponseMessage response = await browser.GetAsync(TimeStep);
        string main = await ReadMainAsync(response);
        List<string> monday = StartsOn(main, "Monday 11 January");

        Assert.Contains($"<a href=\"{TimeStep}\">Choose a time</a>", price, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<h2>Week starting Monday 11 January</h2>", main, StringComparison.Ordinal);
        Assert.Contains("11:00", monday);
        Assert.Contains("13:00", monday);
        Assert.DoesNotContain("11:30", monday);
        Assert.DoesNotContain("12:00", monday);
        Assert.DoesNotContain("12:30", monday);
        Assert.DoesNotContain("garage", main, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("The electrician must accept your request before the visit is confirmed.", main, StringComparison.Ordinal);
        Assert.Contains("we will hold it for you for 10 minutes", main, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\" name=\"Start\" value=\"2027-01-11T11:00Z\" aria-label=\"Monday 11 January at 11:00\">11:00</button>", main, StringComparison.Ordinal);
        Assert.Contains("<a href=\"tel:07700900000\">Call 07700 900000</a>", main, StringComparison.Ordinal);
        Assert.DoesNotContain("Thursday 7 January", main, StringComparison.Ordinal);
    }

    // I49.2
    [Fact]
    public async Task WorkingHours_WhenChangedToEndAtFour_StartNoHourVisitAfterThree()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        QuoteBrowser browser = await GetEstimateAsync(factory);
        string before = await ReadMainAsync(await browser.GetAsync(TimeStep));

        await SetDayEndsAsync(new TimeOnly(16, 0));
        string after = await ReadMainAsync(await browser.GetAsync(TimeStep));
        List<string> starts = AllStarts(after);

        Assert.Equal("16:00", StartsOn(before, "Monday 11 January")[^1]);
        Assert.Equal(5, after.Split("<h3>").Length - 1);
        Assert.Equal(5 * 15, starts.Count);
        Assert.All(starts, start => Assert.True(string.CompareOrdinal(start, "15:00") <= 0, start));
        Assert.Equal("15:00", StartsOn(after, "Friday 15 January")[^1]);
    }

    // I49.3
    [Theory]
    [InlineData("2026-12-28")]
    [InlineData("2027-01-03")]
    [InlineData("2027-03-08")]
    [InlineData("2099-01-04")]
    [InlineData("next-week")]
    [InlineData("2027-13-45")]
    [InlineData("")]
    public async Task WeekOutsideTheLimitsOrNotADate_ShowsTheFirstWeekWithATime(string week)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        QuoteBrowser browser = await GetEstimateAsync(factory);

        using HttpResponseMessage response = await browser.GetAsync($"{TimeStep}&week={Uri.EscapeDataString(week)}");
        string main = await ReadMainAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<h2>Week starting Monday 11 January</h2>", main, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/quote?step=time&week=2027-01-04\">Previous week</a>", main, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/quote?step=time&week=2027-01-18\">Next week</a>", main, StringComparison.Ordinal);
    }

    // I49.3
    [Fact]
    public async Task FirstAndLastWeeks_OfferNothingOutsideTheLimits()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        QuoteBrowser browser = await GetEstimateAsync(factory);

        string first = await ReadMainAsync(await browser.GetAsync($"{TimeStep}&week=2027-01-07"));
        string last = await ReadMainAsync(await browser.GetAsync($"{TimeStep}&week=2027-03-01"));

        Assert.Contains("<h2>Week starting Monday 4 January</h2>", first, StringComparison.Ordinal);
        Assert.Contains("There are no free times this week.", first, StringComparison.Ordinal);
        Assert.DoesNotContain(Times, first, StringComparison.Ordinal);
        Assert.DoesNotContain("Previous week", first, StringComparison.Ordinal);
        Assert.Contains("<h2>Week starting Monday 1 March</h2>", last, StringComparison.Ordinal);
        Assert.Contains("<h3>Thursday 4 March</h3>", last, StringComparison.Ordinal);
        Assert.DoesNotContain("Friday 5 March", last, StringComparison.Ordinal);
        Assert.DoesNotContain("Next week", last, StringComparison.Ordinal);
    }

    // S4.7
    [Fact]
    public async Task NoFreeTimesInTheFiftySixDays_SaysSoAndOffersTheEnquiryForm()
    {
        await AddBlockAsync(Uk(2027, 1, 7, 0), Uk(2027, 4, 1, 0), null);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        QuoteBrowser browser = await GetEstimateAsync(factory);

        using HttpResponseMessage response = await browser.GetAsync(TimeStep);
        string main = await ReadMainAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("There are no free times in the next 56 days.", main, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/enquiry\">Send an enquiry</a>", main, StringComparison.Ordinal);
        Assert.DoesNotContain(Times, main, StringComparison.Ordinal);
        Assert.DoesNotContain("Next week", main, StringComparison.Ordinal);
    }

    // I49.4
    [Fact]
    public async Task TimeStep_AfterADangerSignIsTicked_IsForbiddenAndGivesTheAdvice()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        QuoteBrowser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        using HttpResponseMessage made = await browser.SendJobAsync("J1", token, Q1);

        using HttpResponseMessage danger = await browser.SendAsync("/quote", token, "safety", $"Signs={SafetyCheck.DangerSigns[0]}");
        using HttpResponseMessage response = await browser.GetAsync(TimeStep);
        string main = await ReadMainAsync(response);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Do not wait for a quote", main, StringComparison.Ordinal);
        Assert.DoesNotContain(Times, main, StringComparison.Ordinal);
    }

    // I49.4
    [Fact]
    public async Task TimeStep_WithNoEstimate_AsksTheJobQuestions()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        QuoteBrowser browser = new(factory);
        await browser.PassSafetyAsync();

        using HttpResponseMessage response = await browser.GetAsync(TimeStep);
        string main = await ReadMainAsync(response);

        Assert.Equal(JobStep, response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains("What job do you need?", main, StringComparison.Ordinal);
        Assert.DoesNotContain(Times, main, StringComparison.Ordinal);
    }

    // I49.4
    [Fact]
    public async Task TimeStep_WithAnOutOfDateEstimate_AsksTheJobQuestionsAgain()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        QuoteBrowser browser = await GetEstimateAsync(factory);

        _time.Now += TimeSpan.FromHours(24) + TimeSpan.FromSeconds(1);
        using HttpResponseMessage response = await browser.GetAsync(TimeStep);
        string main = await ReadMainAsync(response);

        Assert.Equal(TimeStep, response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains("Your estimate is out of date", main, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"{JobStep}\">Answer the questions about the job again</a>", main, StringComparison.Ordinal);
        Assert.DoesNotContain(Times, main, StringComparison.Ordinal);
    }

    // I49.5, holding a time for issue 50, and I51.8 to a sent request: in Chrome on a small phone, using only the keyboard.
    // The pages come from the built image.
    [Fact]
    public async Task SafetyQuestionsToTimesToNextWeekToHoldToSentRequest_InABrowserWithAKeyboard_NeedsNoSidewaysScrolling()
    {
        using IPlaywright playwright = await Playwright.CreateAsync();
        await using IBrowser browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome" });
        IPage page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            BaseURL = app.Web.BaseAddress!.ToString(),
            ViewportSize = new ViewportSize { Width = 375, Height = 667 },
        });
        await page.GotoAsync("/quote");
        await page.GetByLabel("None of these apply").PressAsync("Space");
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Continue" }).PressAsync("Enter");
        await page.GetByLabel("Replace a light fitting the customer supplies").PressAsync("Space");
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Continue" }).PressAsync("Enter");
        await page.GetByLabel("How many lights?").PressSequentiallyAsync("1");
        await ChooseNoAsync(page, "Is the work in a room with a bath or shower?");
        await ChooseNoAsync(page, "Is the ceiling over 3 metres high?");
        await page.GetByLabel("What is the postcode where the work is?").PressSequentiallyAsync("ZZ1 1AB");
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Get an estimate" }).PressAsync("Enter");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Your estimate" })).ToBeVisibleAsync();
        await AssertNoSidewaysScrollingAsync(page);

        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Choose a time" }).PressAsync("Enter");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Choose a time" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".times").First).ToBeVisibleAsync();
        await AssertNoSidewaysScrollingAsync(page);
        string firstWeek = await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Level = 2 }).Last.InnerTextAsync();

        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Next week" }).PressAsync("Enter");
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("week=\\d{4}-\\d{2}-\\d{2}$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Previous week" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Level = 2 }).Last).Not.ToHaveTextAsync(firstWeek);
        await AssertNoSidewaysScrollingAsync(page);

        await page.Locator(".times button").First.PressAsync("Enter");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Your time is held" })).ToBeVisibleAsync();
        await AssertNoSidewaysScrollingAsync(page);

        await TypeAsync(page, "Your name", "Testname Keyboard");
        await TypeAsync(page, "Email address", $"{Guid.NewGuid():N}@example.com");
        await TypeAsync(page, "Phone number", "07700 900123");
        await TypeAsync(page, "Address line 1", "1 Example Road");
        await TypeAsync(page, "Town or city", "Exampletown");

        // The second week is always within 15 days, so the early-start box is shown (S5.7).
        await page.GetByRole(AriaRole.Checkbox, new PageGetByRoleOptions { Name = EarlyStart.Wording }).PressAsync("Space");
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Send request" }).PressAsync("Enter");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Your request has been sent" })).ToBeVisibleAsync();
        await AssertNoSidewaysScrollingAsync(page);
    }

    private static async Task TypeAsync(IPage page, string label, string text) =>
        await page.GetByLabel(label, new PageGetByLabelOptions { Exact = true }).PressSequentiallyAsync(text);

    private static async Task ChooseNoAsync(IPage page, string question) =>
        await page.GetByRole(AriaRole.Group, new PageGetByRoleOptions { Name = question })
            .GetByLabel("No", new LocatorGetByLabelOptions { Exact = true }).PressAsync("Space");

    private static async Task AssertNoSidewaysScrollingAsync(IPage page) =>
        Assert.Equal(375, await page.EvaluateAsync<int>("document.documentElement.scrollWidth"));

    private static async Task<QuoteBrowser> GetEstimateAsync(WebApplicationFactory<Program> factory)
    {
        QuoteBrowser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        using HttpResponseMessage made = await browser.SendJobAsync("J1", token, Q1);
        Assert.Contains("<dd>About 1 hour</dd>", await ReadMainAsync(made), StringComparison.Ordinal);
        return browser;
    }

    /// <summary>The start times listed under a day's heading.</summary>
    private static List<string> StartsOn(string main, string day)
    {
        int heading = main.IndexOf($"<h3>{day}</h3>", StringComparison.Ordinal);
        Assert.True(heading >= 0, $"{day} is not shown.");
        int end = main.IndexOf("</ul>", heading, StringComparison.Ordinal);
        return AllStarts(main[heading..end]);
    }

    private static List<string> AllStarts(string html) =>
        [.. StartButton().Matches(html).Select(button => button.Groups[1].Value)];

    private async Task AddBlockAsync(DateTimeOffset startsAt, DateTimeOffset endsAt, string? reason)
    {
        _database.BlockedTimes.Add(new BlockedTime { StartsAt = startsAt, EndsAt = endsAt, Reason = reason });
        await _database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task SetDayEndsAsync(TimeOnly dayEnds) =>
        await _database.BusinessSettings.ExecuteUpdateAsync(
            settings => settings.SetProperty(row => row.DayEnds, dayEnds), TestContext.Current.CancellationToken);

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString());
            host.ConfigureServices(services => services.AddSingleton<TimeProvider>(_time));
        });

    private static DateTimeOffset Uk(int year, int month, int day, int hour) =>
        UkTime.ToUtc(new DateOnly(year, month, day), TimeSpan.FromHours(hour))!.Value;

    private static async Task<string> ReadMainAsync(HttpResponseMessage response)
    {
        string page = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        int main = page.IndexOf("<main>", StringComparison.Ordinal);
        Assert.True(main >= 0, page);
        return page[main..];
    }

    [GeneratedRegex(">(\\d{2}:\\d{2})</button></li>")]
    private static partial Regex StartButton();
}
