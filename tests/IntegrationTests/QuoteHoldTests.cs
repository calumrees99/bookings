using System.Net;
using Domain;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace IntegrationTests;

/// <summary>Holding a free time while the customer gives their details, in a database of their own (story S5).</summary>
public sealed class QuoteHoldTests(RunningApp app) : IAsyncLifetime
{
    private const string TimeStep = "/quote?step=time";
    private const string DetailsStep = "/quote?step=details";
    private const string Q1 = "Units=1&Bathroom=no&HighCeiling=no&Postcode=ZZ1 1AB";
    private const string Times = "<ul class=\"times\">";
    private const string Gone = "That time has just gone.";
    private const string PhoneLink = "<a href=\"tel:07700900000\">Call 07700 900000</a>";

    // Monday 11 January 2027 is the first day with free times. The UK is on GMT then, so UK and UTC times are the same.
    private const string Monday9 = "2027-01-11T09:00Z";
    private const string Monday930 = "2027-01-11T09:30Z";
    private const string Monday11 = "2027-01-11T11:00Z";
    private const string Monday14 = "2027-01-11T14:00Z";

    private readonly AppDbContext _database = app.OpenDatabase("QuoteHoldTests");

    // Thursday 7 January 2027, 10:00:00 in the UK.
    private readonly MovableTime _time = new(new DateTimeOffset(2027, 1, 7, 10, 0, 0, TimeSpan.Zero));

    public static TheoryData<string> DangerSigns => [.. SafetyCheck.DangerSigns];

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.Database.MigrateAsync(cancellationToken);
        await ExampleData.AddPostcodesAsync(_database, cancellationToken);
        await _database.Holds.ExecuteDeleteAsync(cancellationToken);
        await _database.Estimates.ExecuteDeleteAsync(cancellationToken);
        await _database.BlockedTimes.ExecuteDeleteAsync(cancellationToken);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    // S5.2. Two copies of the website share the customers, so a lock in the memory of one copy could not pass.
    [Fact]
    public async Task ClashingHolds_SentAtTheSameMoment_LeaveExactlyOne()
    {
        await using WebApplicationFactory<Program> first = CreateFactory(holdsPerHour: 1000);
        await using WebApplicationFactory<Program> second = CreateFactory(holdsPerHour: 1000);
        List<Customer> customers = [];
        for (int count = 0; count < 20; count++)
        {
            customers.Add(await GetEstimateAsync(count % 2 == 0 ? first : second));
        }

        for (int round = 0; round < 50; round++)
        {
            HttpResponseMessage[] responses = await Task.WhenAll(
                customers.Select((customer, count) => customer.HoldAsync(count % 2 == 0 ? Monday9 : Monday930)));

            Assert.Equal(1, await CountHoldsAsync());
            Assert.Single(responses, response => response.RequestMessage!.RequestUri!.PathAndQuery == DetailsStep);
            foreach (HttpResponseMessage lost in responses.Where(response => response.StatusCode == HttpStatusCode.Conflict))
            {
                string main = await ReadMainAsync(lost);
                Assert.Contains(Gone, main, StringComparison.Ordinal);
                Assert.Contains(Times, main, StringComparison.Ordinal);
            }

            Assert.Equal(19, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
            Array.ForEach(responses, response => response.Dispose());
            await _database.Holds.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        }
    }

    // S5.6
    [Fact]
    public async Task Hold_HidesClashingTimesFromOthersUntilItEnds()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer holder = await GetEstimateAsync(factory);
        Customer other = await GetEstimateAsync(factory);
        using HttpResponseMessage held = await holder.HoldAsync(Monday9);

        List<string> othersDuring = StartsOn(await other.ReadAsync(TimeStep), "Monday 11 January");
        List<string> holdersDuring = StartsOn(await holder.ReadAsync(TimeStep), "Monday 11 January");
        _time.Now += HoldExpiry.Lifetime;
        List<string> othersAfter = StartsOn(await other.ReadAsync(TimeStep), "Monday 11 January");

        Assert.Equal(DetailsStep, held.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.DoesNotContain("08:30", othersDuring);
        Assert.DoesNotContain("09:00", othersDuring);
        Assert.DoesNotContain("09:30", othersDuring);
        Assert.Contains("11:00", othersDuring);
        Assert.Contains("09:00", holdersDuring);
        Assert.Contains("08:30", othersAfter);
        Assert.Contains("09:00", othersAfter);
        Assert.Contains("09:30", othersAfter);
    }

    // S4.6
    [Fact]
    public async Task DayAfterTheClocksGoForward_Offers8InTheUkAndStores7Utc()
    {
        _time.Now = new DateTimeOffset(2027, 3, 25, 9, 0, 0, TimeSpan.Zero);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await GetEstimateAsync(factory);

        string times = await customer.ReadAsync($"{TimeStep}&week=2027-03-29");
        using HttpResponseMessage held = await customer.HoldAsync("2027-03-29T07:00Z");
        StoredHold hold = await _database.Holds.SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal("08:00", StartsOn(times, "Monday 29 March")[0]);
        Assert.Contains("value=\"2027-03-29T07:00Z\" aria-label=\"Monday 29 March at 08:00\">08:00</button>", times, StringComparison.Ordinal);
        Assert.Contains("<dd>Monday 29 March at 08:00, UK time</dd>", await ReadMainAsync(held), StringComparison.Ordinal);
        Assert.Equal(new DateTimeOffset(2027, 3, 29, 7, 0, 0, TimeSpan.Zero), hold.StartsAt);
        Assert.Equal(TimeSpan.Zero, hold.StartsAt.Offset);
        Assert.Equal(new DateTimeOffset(2027, 3, 29, 8, 0, 0, TimeSpan.Zero), hold.EndsAt);
    }

    // I50.1: taken by a block, off the half hour, too soon, at the weekend, ending after 17:00, before 08:00,
    // after the furthest day ahead, and not a time.
    [Theory]
    [InlineData("2027-01-11T12:00Z")]
    [InlineData("2027-01-11T09:15Z")]
    [InlineData("2027-01-08T10:00Z")]
    [InlineData("2027-01-09T10:00Z")]
    [InlineData("2027-01-11T16:30Z")]
    [InlineData("2027-01-11T07:30Z")]
    [InlineData("2027-03-08T09:00Z")]
    [InlineData("2027-01-11T09:00:00Z")]
    [InlineData("next Monday")]
    [InlineData("")]
    public async Task HoldSentDirectly_ForATimeThatIsNotFree_IsNotMadeAndShowsFreshTimes(string start)
    {
        _database.BlockedTimes.Add(new BlockedTime { StartsAt = new(2027, 1, 11, 12, 0, 0, TimeSpan.Zero), EndsAt = new(2027, 1, 11, 13, 0, 0, TimeSpan.Zero) });
        await _database.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await GetEstimateAsync(factory);

        using HttpResponseMessage response = await customer.HoldAsync(start);
        string main = await ReadMainAsync(response);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(Gone, main, StringComparison.Ordinal);
        Assert.Contains("11:00", StartsOn(main, "Monday 11 January"));
        Assert.Equal(0, await CountHoldsAsync());
    }

    // I50.2
    [Fact]
    public async Task AnotherTime_WhenFree_ReplacesTheHoldAndWhenGone_LeavesIt()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await GetEstimateAsync(factory);
        Customer other = await GetEstimateAsync(factory);
        using HttpResponseMessage first = await customer.HoldAsync(Monday9);

        using HttpResponseMessage moved = await customer.HoldAsync(Monday11);
        StoredHold kept = await _database.Holds.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        using HttpResponseMessage othersHold = await other.HoldAsync(Monday14);
        using HttpResponseMessage gone = await customer.HoldAsync(Monday14);
        string main = await ReadMainAsync(gone);
        StoredHold after = await _database.Holds.AsNoTracking().SingleAsync(hold => hold.Id == kept.Id, TestContext.Current.CancellationToken);

        Assert.Equal(DetailsStep, moved.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Equal(new DateTimeOffset(2027, 1, 11, 11, 0, 0, TimeSpan.Zero), kept.StartsAt);
        Assert.Equal(HttpStatusCode.Conflict, gone.StatusCode);
        Assert.Contains(Gone, main, StringComparison.Ordinal);
        Assert.Equal(2, await CountHoldsAsync());
        Assert.Equal(kept.StartsAt, after.StartsAt);
        Assert.Equal(kept.HeldUntil, after.HeldUntil);
        Assert.Contains("<dd>Monday 11 January at 11:00, UK time</dd>", await customer.ReadAsync(DetailsStep), StringComparison.Ordinal);
    }

    // I50.3
    [Theory]
    [MemberData(nameof(DangerSigns))]
    public async Task HoldSentDirectly_AfterADangerSign_IsRefused(string sign)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await GetEstimateAsync(factory);
        using HttpResponseMessage danger = await customer.Browser.SendAsync("/quote", customer.Token, "safety", $"Signs={sign}");

        using HttpResponseMessage response = await customer.HoldAsync(Monday9);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await CountHoldsAsync());
    }

    // I50.3
    [Fact]
    public async Task HoldSentDirectly_WithNoEstimate_IsRefused()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        QuoteBrowser browser = new(factory, followRedirects: false);
        string token = await browser.PassSafetyAsync();

        using HttpResponseMessage response = await browser.SendAsync(TimeStep, token, "hold", $"Start={Monday9}");

        Assert.False(response.IsSuccessStatusCode, response.StatusCode.ToString());
        Assert.NotEqual(DetailsStep, response.Headers.Location?.OriginalString);
        Assert.Equal(0, await CountHoldsAsync());
    }

    // I50.3
    [Fact]
    public async Task HoldSentDirectly_WithAnOutOfDateEstimate_IsRefused()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await GetEstimateAsync(factory);

        _time.Now += EstimateExpiry.Lifetime + TimeSpan.FromSeconds(1);
        using HttpResponseMessage response = await customer.HoldAsync("2027-01-12T09:00Z");

        Assert.False(response.IsSuccessStatusCode, response.StatusCode.ToString());
        Assert.Equal(0, await CountHoldsAsync());
    }

    // I50.4. Issue 51 put the details form in place of "Sending a request online is not ready yet".
    [Fact]
    public async Task DetailsStep_ShowsTheTimeUntilExactly10Minutes_ThenFreshTimes()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await GetEstimateAsync(factory);
        using HttpResponseMessage held = await customer.HoldAsync(Monday9);

        _time.Now += HoldExpiry.Lifetime - TimeSpan.FromSeconds(1);
        string during = await customer.ReadAsync(DetailsStep);
        _time.Now += TimeSpan.FromSeconds(1);
        string ended = await customer.ReadAsync(DetailsStep);

        Assert.Contains("<h1>Your time is held</h1>", during, StringComparison.Ordinal);
        Assert.Contains("<dd>Replace a light fitting the customer supplies</dd>", during, StringComparison.Ordinal);
        Assert.Contains("<dd>About 1 hour</dd>", during, StringComparison.Ordinal);
        Assert.Contains("<dd>Monday 11 January at 09:00, UK time</dd>", during, StringComparison.Ordinal);
        Assert.Contains("We are holding this time for you until 10:10.", during, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\">Send request</button>", during, StringComparison.Ordinal);
        Assert.Contains("The hold on your time has ended.", ended, StringComparison.Ordinal);
        Assert.DoesNotContain("Your time is held", ended, StringComparison.Ordinal);
        Assert.Contains("09:00", StartsOn(ended, "Monday 11 January"));
    }

    // I50.5
    [Fact]
    public async Task HoldsFromOneAddress_After20InAnHour_AreRefusedWithThePhoneNumber()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await GetEstimateAsync(factory);
        string[] starts = [.. Enumerable.Range(0, 21).Select(count => $"2027-01-{11 + (count / 10):D2}T{8 + (count % 10 / 2):D2}:{count % 2 * 30:D2}Z")];
        for (int count = 0; count < 20; count++)
        {
            using HttpResponseMessage held = await customer.HoldAsync(starts[count]);
            Assert.Equal(DetailsStep, held.RequestMessage!.RequestUri!.PathAndQuery);
        }

        using HttpResponseMessage refused = await customer.HoldAsync(starts[20]);
        string main = await ReadMainAsync(refused);
        StoredHold hold = await _database.Holds.SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains("please call us", main, StringComparison.Ordinal);
        Assert.Contains(PhoneLink, main, StringComparison.Ordinal);
        Assert.Equal(Utc(starts[19]), hold.StartsAt);
    }

    // I50.6
    [Fact]
    public async Task HoldSent_WithoutItsToken_IsRefused()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await GetEstimateAsync(factory);

        using HttpResponseMessage response = await customer.Browser.SendAsync(TimeStep, "", "hold", $"Start={Monday9}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await CountHoldsAsync());
    }

    private static DateTimeOffset Utc(string start) =>
        DateTimeOffset.ParseExact(start, "yyyy-MM-dd'T'HH:mm'Z'", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);

    private static async Task<Customer> GetEstimateAsync(WebApplicationFactory<Program> factory)
    {
        QuoteBrowser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        using HttpResponseMessage made = await browser.SendJobAsync("J1", token, Q1);
        Assert.Contains("<dd>About 1 hour</dd>", await ReadMainAsync(made), StringComparison.Ordinal);
        return new Customer(browser, token);
    }

    /// <summary>The start times listed under a day's heading.</summary>
    private static List<string> StartsOn(string main, string day)
    {
        int heading = main.IndexOf($"<h3>{day}</h3>", StringComparison.Ordinal);
        Assert.True(heading >= 0, $"{day} is not shown.");
        int end = main.IndexOf("</ul>", heading, StringComparison.Ordinal);
        return [.. main[heading..end].Split("</button>").SkipLast(1).Select(item => item[(item.LastIndexOf('>') + 1)..])];
    }

    private async Task<int> CountHoldsAsync() => await _database.Holds.CountAsync(TestContext.Current.CancellationToken);

    private WebApplicationFactory<Program> CreateFactory(int? holdsPerHour = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString());
            if (holdsPerHour is { } limit)
            {
                host.UseSetting("Holds:PerHour", limit.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            host.ConfigureServices(services => services.AddSingleton<TimeProvider>(_time));
        });

    private static async Task<string> ReadMainAsync(HttpResponseMessage response)
    {
        string page = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        int main = page.IndexOf("<main>", StringComparison.Ordinal);
        Assert.True(main >= 0, page);
        return page[main..];
    }

    /// <summary>A browser with a saved estimate, and its form token.</summary>
    private sealed record Customer(QuoteBrowser Browser, string Token)
    {
        public Task<HttpResponseMessage> HoldAsync(string start) => Browser.SendAsync(TimeStep, Token, "hold", $"Start={start}");

        public async Task<string> ReadAsync(string address)
        {
            using HttpResponseMessage response = await Browser.GetAsync(address);
            return await ReadMainAsync(response);
        }
    }
}
