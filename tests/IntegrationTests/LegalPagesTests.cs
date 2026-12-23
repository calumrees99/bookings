using System.Net;
using System.Text.RegularExpressions;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IntegrationTests;

/// <summary>The privacy notice and booking terms, read by a visitor who is not signed in, with a business made up for each run.</summary>
public sealed partial class LegalPagesTests(RunningApp app) : IAsyncLifetime
{
    private const string Phone = "07700 900123";

    private readonly AppDbContext _database = app.OpenDatabase("LegalPagesTests");
    private readonly string _businessName = $"Example {Guid.NewGuid()} Electrical";
    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;

    private HttpClient Client => _client ?? throw new InvalidOperationException("The app has not started.");

    public async ValueTask InitializeAsync()
    {
        await _database.Database.MigrateAsync(TestContext.Current.CancellationToken);
        await _database.BusinessSettings.ExecuteUpdateAsync(
            update => update
                .SetProperty(settings => settings.BusinessName, _businessName)
                .SetProperty(settings => settings.Phone, Phone),
            TestContext.Current.CancellationToken);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(
            host => host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString()));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _database.DisposeAsync();
    }

    // I43.1
    [Fact]
    public async Task PrivacyPage_WithoutSignIn_ShowsEveryPointWithTheBusinessNameAndPhone()
    {
        (string html, string text) = await GetMainAsync("/privacy");

        Assert.Contains($"{_businessName} decides how your details are used", text, StringComparison.Ordinal);
        Assert.Contains("<a href=\"tel:07700900123\">Call 07700 900123</a>", html, StringComparison.Ordinal);
        AssertContainsAll(
            text,
            "Your name, email address, phone number, address, postcode, notes on how to get into the property, and what you tell us about the job.",
            "To quote for the job, arrange and carry out visits, and send you messages about them. We need to do this to keep our contract with you.",
            "To reply to general enquiries and to prevent fake bookings. These are our legitimate interests.",
            "To keep tax records of paid work. The law requires this.",
            "We do not send marketing, and we never sell your details.",
            "Completed bookings: the five years that tax law requires, until the 1 February after those five years end.",
            "Bookings that did not go ahead: 12 months after the visit date.",
            "Closed enquiries: 12 months.",
            "Estimates that were never booked: 30 days.",
            "We keep the internet address your request came from for about a day, to limit fake requests.",
            "We use only the cookies needed for quotes, bookings and signing in.",
            "You can ask us for a copy of your details, ask us to correct them or delete them, and object to how we use them.",
            "you can complain to us, and to the Information Commissioner's Office.");
    }

    // I43.2
    [Fact]
    public async Task BookingTermsPage_WithoutSignIn_ShowsEveryPoint()
    {
        (string html, string text) = await GetMainAsync("/booking-terms");

        AssertContainsAll(
            text,
            "A price shown online is an estimate. We agree the final price with you before any work starts.",
            "A request is not a booking until the electrician accepts it. The electrician has 24 hours to accept it.",
            "You can cancel at any time before the visit starts. We never charge a cancellation fee.",
            "You normally have 14 days to cancel after the electrician accepts your request.",
            "If you want the visit sooner, you must ask us to start the work within those 14 days.",
            "To cancel after work has begun, phone us.");
        Assert.Contains("<a href=\"tel:07700900123\">Call 07700 900123</a>", html, StringComparison.Ordinal);
    }

    // The note that a legal professional must check the text is for the team, not for visitors.
    [Theory]
    [InlineData("/privacy")]
    [InlineData("/booking-terms")]
    public async Task LegalPages_DoNotShowTheReviewNoteToVisitors(string address)
    {
        using HttpResponseMessage response = await Client.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
        string page = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.DoesNotContain("legal professional", page, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertContainsAll(string text, params string[] points) =>
        Assert.DoesNotContain(points, point => !text.Contains(point, StringComparison.Ordinal));

    // The main part of the page as markup, and as the words a visitor reads.
    private async Task<(string Html, string Text)> GetMainAsync(string address)
    {
        using HttpResponseMessage response = await Client.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string page = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        string main = page[page.IndexOf("<main>", StringComparison.Ordinal)..page.IndexOf("</main>", StringComparison.Ordinal)];
        string text = WebUtility.HtmlDecode(Whitespace().Replace(Tag().Replace(main, " "), " "));
        return (main, Whitespace().Replace(text.Replace(" .", ".", StringComparison.Ordinal), " "));
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
