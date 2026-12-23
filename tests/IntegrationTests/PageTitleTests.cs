using System.Net;
using System.Text.RegularExpressions;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IntegrationTests;

/// <summary>The title on the browser tab, in a bookmark and in search results, with a business name made up for each run.</summary>
public sealed partial class PageTitleTests(RunningApp app) : IAsyncLifetime
{
    private const string Published = "home-office-sockets";

    private readonly AppDbContext _database = app.OpenDatabase("PageTitleTests");
    private readonly string _businessName = $"Example's {Guid.NewGuid()} & Sons";
    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;

    private HttpClient Client => _client ?? throw new InvalidOperationException("The app has not started.");

    public async ValueTask InitializeAsync()
    {
        await _database.Database.MigrateAsync(TestContext.Current.CancellationToken);
        await _database.BusinessSettings.ExecuteUpdateAsync(
            update => update.SetProperty(settings => settings.BusinessName, _businessName), TestContext.Current.CancellationToken);
        await ExampleData.AddCaseStudiesAsync(_database, TimeProvider.System, TestContext.Current.CancellationToken);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(
            host => host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString()));
        _client = _factory.CreateClient();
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

    // I33.1
    [Fact]
    public async Task HomePage_IsTitledWithTheBusinessName() =>
        Assert.Equal(_businessName, await GetTitleAsync("/", HttpStatusCode.OK));

    // I33.2
    [Fact]
    public async Task CaseStudyList_IsTitledOurPastWorkThenTheBusinessName() =>
        Assert.Equal($"Our past work | {_businessName}", await GetTitleAsync("/case-studies", HttpStatusCode.OK));

    // I33.3
    [Fact]
    public async Task PublishedCaseStudy_IsTitledWithItsTitleThenTheBusinessName()
    {
        string caseStudyTitle = await _database.CaseStudies
            .Where(caseStudy => caseStudy.Slug == Published)
            .Select(caseStudy => caseStudy.Title)
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal($"{caseStudyTitle} | {_businessName}", await GetTitleAsync($"/case-studies/{Published}", HttpStatusCode.OK));
    }

    // I33.4
    [Fact]
    public async Task AddressThatDoesNotExist_IsTitledPageNotFoundThenTheBusinessName() =>
        Assert.Equal($"Page not found | {_businessName}", await GetTitleAsync("/case-studies/never-used", HttpStatusCode.NotFound));

    // I38.1
    [Fact]
    public async Task QuotePage_IsTitledGetAQuoteThenTheBusinessName() =>
        Assert.Equal($"Get a quote | {_businessName}", await GetTitleAsync("/quote", HttpStatusCode.OK));

    // I43.4
    [Fact]
    public async Task PrivacyPage_IsTitledPrivacyNoticeThenTheBusinessName() =>
        Assert.Equal($"Privacy notice | {_businessName}", await GetTitleAsync("/privacy", HttpStatusCode.OK));

    // I43.4
    [Fact]
    public async Task BookingTermsPage_IsTitledBookingTermsThenTheBusinessName() =>
        Assert.Equal($"Booking terms | {_businessName}", await GetTitleAsync("/booking-terms", HttpStatusCode.OK));

    [Fact]
    public async Task EnquiryPage_IsTitledSendAnEnquiryThenTheBusinessName() =>
        Assert.Equal($"Send an enquiry | {_businessName}", await GetTitleAsync("/enquiry", HttpStatusCode.OK));

    // One title only, so the old fixed title cannot sit beside the new one.
    private async Task<string> GetTitleAsync(string address, HttpStatusCode expectedStatus)
    {
        using HttpResponseMessage response = await Client.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(expectedStatus, response.StatusCode);
        string page = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Match title = Assert.Single(Title().Matches(page));
        return WebUtility.HtmlDecode(title.Groups[1].Value);
    }

    [GeneratedRegex("<title>(.*?)</title>", RegexOptions.Singleline)]
    private static partial Regex Title();
}
