using System.Net;
using System.Text.RegularExpressions;
using Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace IntegrationTests;

/// <summary>The limits on booking requests made online, per email address and per internet address (story S5, guess G8).</summary>
public sealed partial class QuoteLimitTests(RunningApp app) : IAsyncLifetime
{
    private const string TimeStep = "/quote?step=time";
    private const string DetailsStep = "/quote?step=details";
    private const string SentStep = "/quote?step=sent";
    private const string Q1 = "Units=1&Bathroom=no&HighCeiling=no&Postcode=ZZ1 1AB";
    private const string Sent = "<h1>Your request has been sent</h1>";
    private const string SendButton = "<button type=\"submit\">Send request</button>";
    private const string Refused = "<li><strong>We cannot take another request online at the moment. Please call us.</strong></li>";
    private const string PhoneLink = "<a href=\"tel:07700900000\">Call 07700 900000</a>";

    // Thursday 7 January 2027, 10:00:00 in the UK, which is on GMT then. Free times start on Monday 11 January.
    private static readonly DateTimeOffset Start = new(2027, 1, 7, 10, 0, 0, TimeSpan.Zero);

    // Visits on Monday to Wednesday at 09:00, 11:00 and 14:00, which never clash with each other.
    private static readonly string[] Starts =
        [.. new[] { 11, 12, 13 }.SelectMany(day => new[] { 9, 11, 14 }.Select(hour => $"2027-01-{day}T{hour:00}:00Z"))];

    // Addresses kept for documentation, which no real computer uses.
    private static readonly IPAddress First = IPAddress.Parse("192.0.2.1");
    private static readonly IPAddress Second = IPAddress.Parse("192.0.2.2");
    private static readonly IPAddress Third = IPAddress.Parse("2001:db8::3");

    private readonly AppDbContext _database = app.OpenDatabase("QuoteLimitTests");
    private readonly MovableTime _time = new(Start);
    private readonly string _marker = Guid.NewGuid().ToString("N");

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.Database.MigrateAsync(cancellationToken);
        await ExampleData.AddPostcodesAsync(_database, cancellationToken);
        await DeleteBookingsAsync();
        await _database.Senders.ExecuteDeleteAsync(cancellationToken);
        await _database.Estimates.ExecuteDeleteAsync(cancellationToken);
        await _database.BlockedTimes.ExecuteDeleteAsync(cancellationToken);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    // S5.9. The email address is typed with other capitals and outer spaces, and still counts. No internet address is logged.
    [Fact]
    public async Task AtEitherLimit_ARequest_IsRefusedTheSameWay_WithThePhoneNumber_AndKeepsTheHoldAndDetails()
    {
        using LogRecorder logs = new();
        await using WebApplicationFactory<Program> first = CreateFactory(First, logs);
        await using WebApplicationFactory<Program> second = CreateFactory(Second, logs);
        await using WebApplicationFactory<Program> third = CreateFactory(Third, logs);
        await AssertSentAsync(first, Starts[0], Email("known"));
        await AssertSentAsync(first, Starts[1], Email("known"));
        await AssertSentAsync(second, Starts[2], Email("a"));
        await AssertSentAsync(second, Starts[3], Email("b"));
        await AssertSentAsync(second, Starts[4], Email("c"));

        string byEmail = await AssertRefusedAsync(third, Starts[5], $"  {Email("KNOWN")} ");
        string byInternetAddress = await AssertRefusedAsync(second, Starts[6], Email("new"));

        Assert.Equal(5, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(Comparable(byEmail), Comparable(byInternetAddress));
        Assert.Contains(logs.Lines, line => line.Contains("because Limited", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains("192.0.2.", StringComparison.Ordinal) || line.Contains("2001:db8", StringComparison.OrdinalIgnoreCase));
    }

    // I52.1. Each request comes from its own internet address and copy of the website, so only the email limit applies.
    [Fact]
    public async Task OneUpcomingRequest_ThenTwoSentTogether_SavesExactlyOne()
    {
        await using WebApplicationFactory<Program> first = CreateFactory(First);
        await using WebApplicationFactory<Program> second = CreateFactory(Second);
        await using WebApplicationFactory<Program> third = CreateFactory(Third);
        for (int round = 0; round < 5; round++)
        {
            await AssertSentAsync(first, Starts[0], Email("same"));
            Customer[] customers = [await HoldAsync(second, Starts[1]), await HoldAsync(third, Starts[2])];

            HttpResponseMessage[] responses = await Task.WhenAll(customers.Select(customer => customer.SendAsync(Details(Email("same")))));

            Assert.Equal(2, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
            Assert.Single(responses, response => response.RequestMessage!.RequestUri!.PathAndQuery == SentStep);
            HttpResponseMessage refused = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.TooManyRequests);
            Assert.Contains(Refused, await ReadMainAsync(refused), StringComparison.Ordinal);
            Array.ForEach(responses, response => response.Dispose());
            await DeleteBookingsAsync();
            await _database.Holds.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
            await _database.Senders.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        }
    }

    // I52.2
    [Fact]
    public async Task TwoRequests_WhenOnePassesItsAnswerDeadline_AllowAnother()
    {
        await using WebApplicationFactory<Program> first = CreateFactory(First);
        await using WebApplicationFactory<Program> second = CreateFactory(Second);
        await AssertSentAsync(first, Starts[0], Email("same"));
        _time.Now = Start.AddHours(1);
        await AssertSentAsync(first, Starts[1], Email("same"));
        _time.Now = Start.AddHours(24).AddSeconds(-1);
        Customer waiting = await HoldAsync(second, Starts[2]);
        using HttpResponseMessage refused = await waiting.SendAsync(Details(Email("same")));

        _time.Now = Start.AddHours(24);
        using HttpResponseMessage accepted = await waiting.SendAsync(Details(Email("same")));

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains(Sent, await ReadMainAsync(accepted), StringComparison.Ordinal);
        Assert.Equal(3, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
    }

    // I52.3. The fourth customer's hold stays, so the same request is accepted once the first is 24 hours old.
    [Fact]
    public async Task ThreeRequestsFromOneInternetAddress_AfterARestart_RefuseAFourth_UntilTheFirstIs24HoursOld()
    {
        await using (WebApplicationFactory<Program> before = CreateFactory(First))
        {
            for (int sent = 0; sent < 3; sent++)
            {
                _time.Now = Start.AddHours(sent);
                await AssertSentAsync(before, Starts[sent], Email($"r{sent}"));
            }
        }

        await using WebApplicationFactory<Program> after = CreateFactory(First);
        await AssertRefusedAsync(after, Starts[3], Email("r3"));
        _time.Now = Start.AddHours(24).AddSeconds(-1);
        Customer fourth = await HoldAsync(after, Starts[4]);
        using HttpResponseMessage refused = await fourth.SendAsync(Details(Email("r4")));

        _time.Now = Start.AddHours(24);
        using HttpResponseMessage accepted = await fourth.SendAsync(Details(Email("r4")));

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains(Sent, await ReadMainAsync(accepted), StringComparison.Ordinal);
        Assert.Equal(4, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
    }

    // I52.4
    [Fact]
    public async Task TheThirdRequest_SentAgain_ShowsItsFirstResult_AndAddsNothing()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(First);
        await AssertSentAsync(factory, Starts[0], Email("a"));
        await AssertSentAsync(factory, Starts[1], Email("b"));
        Customer third = await HoldAsync(factory, Starts[2]);
        using HttpResponseMessage first = await third.SendAsync(Details(Email("c")));
        string reference = (await _database.Bookings.SingleAsync(booking => booking.StartsAt == Utc(Starts[2]), TestContext.Current.CancellationToken)).Reference;

        using HttpResponseMessage again = await third.SendAsync(Details(Email("c")));

        foreach (HttpResponseMessage response in new[] { first, again })
        {
            Assert.Equal(SentStep, response.RequestMessage!.RequestUri!.PathAndQuery);
            Assert.Contains($"<dd>{reference}</dd>", await ReadMainAsync(response), StringComparison.Ordinal);
        }

        Assert.Equal(3, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(3, await _database.Senders.CountAsync(TestContext.Current.CancellationToken));
    }

    // I52.5. Each copy of the website deletes old addresses when it starts and every 10 minutes after.
    [Fact]
    public async Task AStoredInternetAddress_KeptFor25Hours_IsDeleted()
    {
        await using (WebApplicationFactory<Program> factory = CreateFactory(First))
        {
            await AssertSentAsync(factory, Starts[0], Email("old"));
            _time.Now = Start.AddHours(2);
            await AssertSentAsync(factory, Starts[1], Email("newer"));
        }

        _time.Now = Start.AddHours(25);
        await using WebApplicationFactory<Program> copy = CreateFactory(Second);
        _ = copy.Server;
        await WaitUntilAsync(async cancellationToken => !await _database.Senders.AnyAsync(sender => sender.SentAt == Start, cancellationToken));

        StoredSender kept = await _database.Senders.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(Start.AddHours(2), kept.SentAt);
        Assert.Equal(First.ToString(), kept.InternetAddress);
    }

    private static DateTimeOffset Utc(string start) =>
        DateTimeOffset.ParseExact(start, "yyyy-MM-dd'T'HH:mm'Z'", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);

    /// <summary>The refused page without its visit time and typed values, which are the only things that should differ.</summary>
    private static string Comparable(string main) => Value().Replace(VisitTime().Replace(main, ""), "");

    [GeneratedRegex("<dd>[^<]*, UK time</dd>")]
    private static partial Regex VisitTime();

    [GeneratedRegex("value=\"[^\"]*\"")]
    private static partial Regex Value();

    private static async Task WaitUntilAsync(Func<CancellationToken, Task<bool>> done)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(100));
        while (!await done(limit.Token))
        {
            await timer.WaitForNextTickAsync(limit.Token);
        }
    }

    private static async Task<Customer> HoldAsync(WebApplicationFactory<Program> factory, string start)
    {
        QuoteBrowser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        using HttpResponseMessage made = await browser.SendJobAsync("J1", token, Q1);
        Assert.Equal(HttpStatusCode.OK, made.StatusCode);
        Customer customer = new(browser, token);
        using HttpResponseMessage held = await customer.HoldAsync(start);
        Assert.Equal(DetailsStep, held.RequestMessage!.RequestUri!.PathAndQuery);
        return customer;
    }

    private static async Task<string> ReadMainAsync(HttpResponseMessage response)
    {
        string page = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        int main = page.IndexOf("<main>", StringComparison.Ordinal);
        Assert.True(main >= 0, page);
        return page[main..];
    }

    private static string Form(Dictionary<string, string> details) => string.Join('&', details.Select(detail => $"{detail.Key}={detail.Value}"));

    private static async Task AssertSentAsync(WebApplicationFactory<Program> factory, string start, string email)
    {
        Customer customer = await HoldAsync(factory, start);
        using HttpResponseMessage response = await customer.SendAsync(Details(email));
        Assert.Contains(Sent, await ReadMainAsync(response), StringComparison.Ordinal);
    }

    /// <summary>Checks the refusal, and that the hold and every answer are kept, ready to send again. Returns the page.</summary>
    private async Task<string> AssertRefusedAsync(WebApplicationFactory<Program> factory, string start, string email)
    {
        Customer customer = await HoldAsync(factory, start);
        int bookings = await _database.Bookings.CountAsync(TestContext.Current.CancellationToken);
        Dictionary<string, string> details = Details(email);

        using HttpResponseMessage response = await customer.SendAsync(details);
        string main = await ReadMainAsync(response);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Contains(Refused, main, StringComparison.Ordinal);
        Assert.Contains(PhoneLink, main, StringComparison.Ordinal);
        Assert.Contains("<h1>Your time is held</h1>", main, StringComparison.Ordinal);
        Assert.Contains(SendButton, main, StringComparison.Ordinal);
        Assert.Contains($"value=\"{details["Name"]}\"", main, StringComparison.Ordinal);
        Assert.Contains($"value=\"{details["Line1"]}\"", main, StringComparison.Ordinal);
        Assert.Contains($">{details["AccessNotes"]}</textarea>", main, StringComparison.Ordinal);
        Assert.Equal(bookings, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        Assert.True(await _database.Holds.AnyAsync(hold => hold.StartsAt == Utc(start), TestContext.Current.CancellationToken));
        return main;
    }

    private string Email(string name) => $"{name}.{_marker}@example.com";

    /// <summary>
    /// Valid details, invented for each test, the same apart from the email address. Every visit is within 15 days, so the
    /// early-start box is ticked.
    /// </summary>
    private static Dictionary<string, string> Details(string email) => new()
    {
        ["Name"] = "Testname Example",
        ["Email"] = email,
        ["Phone"] = "07700 900123",
        ["Line1"] = "1 Example Road",
        ["Line2"] = "",
        ["Town"] = "Exampletown",
        ["AccessNotes"] = "Side gate",
        ["EarlyStart"] = "true",
    };

    private async Task DeleteBookingsAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.BookingChanges.ExecuteDeleteAsync(cancellationToken);
        await _database.Messages.ExecuteDeleteAsync(cancellationToken);
        await _database.Bookings.ExecuteDeleteAsync(cancellationToken);
        await _database.Holds.ExecuteDeleteAsync(cancellationToken);
        await _database.Addresses.ExecuteDeleteAsync(cancellationToken);
        await _database.Customers.ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>A copy of the website with the starting limits, where every browser comes from <paramref name="address"/>.</summary>
    private WebApplicationFactory<Program> CreateFactory(IPAddress address, LogRecorder? logs = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString());
            host.UseSetting("Holds:PerHour", "1000");
            host.ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(_time);
                services.AddSingleton<IStartupFilter>(new FromAddress(address));
                if (logs is not null)
                {
                    services.AddLogging(logging => logging.AddProvider(logs));
                }
            });
        });

    /// <summary>A browser with a saved estimate, and its form token.</summary>
    private sealed record Customer(QuoteBrowser Browser, string Token)
    {
        public Task<HttpResponseMessage> HoldAsync(string start) => Browser.SendAsync(TimeStep, Token, "hold", $"Start={start}");

        public Task<HttpResponseMessage> SendAsync(Dictionary<string, string> details) => Browser.SendAsync(DetailsStep, Token, "request", Form(details));
    }

    /// <summary>Makes every request seem to come from one internet address, as the test server gives none.</summary>
    private sealed class FromAddress(IPAddress address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => builder =>
        {
            builder.Use((context, nextStep) =>
            {
                context.Connection.RemoteIpAddress = address;
                return nextStep(context);
            });
            next(builder);
        };
    }
}
