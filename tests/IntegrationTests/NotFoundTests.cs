using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace IntegrationTests;

/// <summary>An address that matches no page, opened by a visitor who is not signed in.</summary>
public sealed class NotFoundTests(RunningApp app)
{
    private const string Mistyped = "/no-such-page";

    // I39.1
    [Fact]
    public async Task AddressThatMatchesNoPage_ShowsPageNotFoundWithTheHeaderAndALinkHome()
    {
        (_, string page) = await GetAsync(Mistyped);

        Assert.Contains("<h1>Page not found</h1>", page, StringComparison.Ordinal);
        Assert.Contains("<header>", page, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/quote\">Get a quote</a>", page, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/\">Home</a>", page, StringComparison.Ordinal);
    }

    // I39.2
    [Fact]
    public async Task AddressThatMatchesNoPage_StillHasStatus404()
    {
        (HttpStatusCode status, _) = await GetAsync(Mistyped);

        Assert.Equal(HttpStatusCode.NotFound, status);
    }

    // I39.3
    [Fact]
    public async Task AddressThatNeedsSignIn_WithoutSignIn_IsStillRefused()
    {
        (HttpStatusCode status, string page) = await GetAsync($"/api/bookings/{Guid.Empty}");

        Assert.Contains(status, new[] { HttpStatusCode.Redirect, HttpStatusCode.Unauthorized });
        Assert.DoesNotContain("Page not found", page, StringComparison.Ordinal);
    }

    private async Task<(HttpStatusCode Status, string Page)> GetAsync(string address)
    {
        await using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>().WithWebHostBuilder(
            host => host.UseSetting("ConnectionStrings:Bookings", app.ConnectionString));
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using HttpResponseMessage response = await client.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
