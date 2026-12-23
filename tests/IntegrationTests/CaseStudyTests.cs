using System.Net;
using System.Text.RegularExpressions;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IntegrationTests;

/// <summary>Case study pages inside the test process, each test with its own copy of the example data.</summary>
public sealed partial class CaseStudyTests(RunningApp app) : IAsyncLifetime
{
    private const string Newest = "home-office-sockets";
    private const string Oldest = "brighter-kitchen-lights";
    private const string Draft = "new-fuse-box";

    private readonly AppDbContext _database = app.OpenDatabase("CaseStudyTests");
    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;

    private HttpClient Client => _client ?? throw new InvalidOperationException("The app has not started.");

    public async ValueTask InitializeAsync()
    {
        await _database.Database.MigrateAsync(TestContext.Current.CancellationToken);
        await _database.CaseStudies.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        await AddExampleDataAsync();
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

    // S1.1
    [Fact]
    public async Task List_TwoPublishedAndOneDraft_ShowsOnlyPublishedNewestFirst()
    {
        string page = await GetPageAsync("/case-studies");

        Assert.Equal([Newest, Oldest], CaseStudyLink().Matches(page).Select(match => match.Groups[1].Value));
    }

    // S1.1: the order follows the publication date, not the order the rows were added.
    [Fact]
    public async Task List_OlderCaseStudyPublishedAgain_MovesToTheTop()
    {
        await _database.CaseStudies.Where(caseStudy => caseStudy.Slug == Oldest).ExecuteUpdateAsync(
            update => update.SetProperty(caseStudy => caseStudy.PublishedAt, TimeProvider.System.GetUtcNow()), TestContext.Current.CancellationToken);

        string page = await GetPageAsync("/case-studies");

        Assert.Equal([Oldest, Newest], CaseStudyLink().Matches(page).Select(match => match.Groups[1].Value));
    }

    [Fact]
    public async Task List_NothingPublished_SaysSo()
    {
        await _database.CaseStudies.ExecuteDeleteAsync(TestContext.Current.CancellationToken);

        Assert.Contains("There are no case studies yet.", await GetPageAsync("/case-studies"), StringComparison.Ordinal);
    }

    // S1.2: a draft looks exactly like an address that was never used, so nobody can tell that it exists.
    [Fact]
    public async Task Page_Draft_IsNotFound()
    {
        (HttpStatusCode draftStatus, string draftPage) = await GetAsync($"/case-studies/{Draft}");
        (HttpStatusCode unknownStatus, string unknownPage) = await GetAsync("/case-studies/never-used");

        Assert.Equal(HttpStatusCode.NotFound, draftStatus);
        Assert.Contains("<h1>Page not found</h1>", draftPage, StringComparison.Ordinal);
        Assert.Equal(unknownStatus, draftStatus);
        Assert.Equal(unknownPage, draftPage);
    }

    // S1.3 and I16.1
    [Fact]
    public async Task Page_OpenedFromTheList_ShowsTitleAreaStoryAndDescribedPhotos()
    {
        CaseStudy expected = await _database.CaseStudies.Include(caseStudy => caseStudy.Photos).SingleAsync(
            caseStudy => caseStudy.Slug == Newest, TestContext.Current.CancellationToken);
        string link = CaseStudyLink().Match(await GetPageAsync("/case-studies")).Groups[1].Value;

        string page = await GetPageAsync($"/case-studies/{link}");

        Assert.Contains($"<h1>{expected.Title}</h1>", page, StringComparison.Ordinal);
        Assert.Contains($"<p>{expected.Area}</p>", page, StringComparison.Ordinal);
        Assert.Contains($"<p>{expected.Story}</p>", page, StringComparison.Ordinal);
        Assert.Equal(2, expected.Photos.Count);
        Assert.Equal(expected.Photos.Count, page.Split("<img").Length - 1);
        foreach (CaseStudyPhoto photo in expected.Photos)
        {
            string address = PhotoAddress(Newest, photo.Position);
            Assert.Contains($"<img src=\"{address}\" alt=\"{photo.Description}\"", page, StringComparison.Ordinal);
            using HttpResponseMessage response = await Client.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
            Assert.Equal(photo.ContentType, response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(photo.Content, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        }
    }

    // I25.1: a draft's photo looks exactly like one that was never there. Publishing the draft is what makes it appear.
    [Fact]
    public async Task Photo_OfADraft_IsNotFound()
    {
        await AddPhotoToDraftAsync(1, "An invented fuse box.");

        Assert.Equal((HttpStatusCode.NotFound, ""), await GetAsync(PhotoAddress(Draft, 1)));
        Assert.Equal((HttpStatusCode.NotFound, ""), await GetAsync(PhotoAddress(Newest, 99)));

        await PublishDraftAsync();
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(PhotoAddress(Draft, 1))).Status);
    }

    // I25.2
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Photo_WithoutADescription_IsNotSaved(string? description)
    {
        await Assert.ThrowsAsync<DbUpdateException>(() => AddPhotoToDraftAsync(1, description));

        Assert.False(await _database.CaseStudyPhotos.AnyAsync(
            photo => photo.Description.Trim() == "", TestContext.Current.CancellationToken));
    }

    // I25.3: the order is the photo's position, not the order the rows were added.
    [Fact]
    public async Task Page_PhotosAddedOutOfOrder_ShowsThemInTheirSetOrder()
    {
        await AddPhotoToDraftAsync(3, "Third");
        await AddPhotoToDraftAsync(1, "First");
        await AddPhotoToDraftAsync(2, "Second");
        await PublishDraftAsync();

        string page = await GetPageAsync($"/case-studies/{Draft}");

        Assert.Equal(["First", "Second", "Third"], PhotoDescription().Matches(page).Select(match => match.Groups[1].Value));
    }

    // I16.2
    [Fact]
    public async Task ExampleData_WhenACaseStudyExists_AddsNothing()
    {
        await _database.CaseStudies.Where(caseStudy => caseStudy.Slug != Draft).ExecuteDeleteAsync(TestContext.Current.CancellationToken);

        await AddExampleDataAsync();

        CaseStudy only = await _database.CaseStudies.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(Draft, only.Slug);
    }

    // CON-4: the same list from the built image, with the example data that compose.yaml adds.
    [Fact]
    public async Task List_FromTheBuiltImage_ShowsTheExampleData()
    {
        string page = await app.Web.GetStringAsync(new Uri("/case-studies", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal([Newest, Oldest], CaseStudyLink().Matches(page).Select(match => match.Groups[1].Value));
    }

    private static string PhotoAddress(string slug, int position) => $"/case-studies/{slug}/photos/{position}";

    private async Task AddPhotoToDraftAsync(int position, string? description)
    {
        CaseStudy draft = await _database.CaseStudies.SingleAsync(
            caseStudy => caseStudy.Slug == Draft, TestContext.Current.CancellationToken);
        draft.Photos.Add(new CaseStudyPhoto { Position = position, Description = description!, ContentType = "image/png", Content = [1, 2, 3] });
        await _database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task PublishDraftAsync() =>
        await _database.CaseStudies.Where(caseStudy => caseStudy.Slug == Draft).ExecuteUpdateAsync(
            update => update.SetProperty(caseStudy => caseStudy.PublishedAt, TimeProvider.System.GetUtcNow()), TestContext.Current.CancellationToken);

    private Task AddExampleDataAsync() =>
        ExampleData.AddCaseStudiesAsync(_database, TimeProvider.System, TestContext.Current.CancellationToken);

    private async Task<string> GetPageAsync(string address)
    {
        (HttpStatusCode status, string page) = await GetAsync(address);
        Assert.Equal(HttpStatusCode.OK, status);
        return page;
    }

    private async Task<(HttpStatusCode Status, string Page)> GetAsync(string address)
    {
        using HttpResponseMessage response = await Client.GetAsync(
            new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [GeneratedRegex("href=\"/case-studies/([^\"]+)\"")]
    private static partial Regex CaseStudyLink();

    [GeneratedRegex("<img [^>]*alt=\"([^\"]*)\"")]
    private static partial Regex PhotoDescription();
}
