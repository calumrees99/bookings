using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ArchitectureTests;

public sealed class EndpointTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    // SEC-2: adding a public page means adding it here, where the reviewer sees it.
    private static readonly string[] PublicRoutes =
    [
        "/",
        "/health",
        "/case-studies",
        "/case-studies/{slug}",
        "/case-studies/{slug}/photos/{position:int}",
        "/quote",
        "/not-found",
        "/enquiry",
        "/privacy",
        "/booking-terms",
        "/services",
        "/about",
        "/contact",
        "/sign-in",
        "/password-reset",
        "/password-reset/{secret}",
        "/my-booking/{secret}",
        "/data-request",
    ];

    private static readonly string[] BeforeQuoteJourney =
        ["/", "/health", "/case-studies", "/case-studies/{slug}", "/case-studies/{slug}/photos/{position:int}", "/quote", "/not-found"];

    private static readonly string[] QuoteJourney = ["/enquiry", "/privacy", "/booking-terms"];

    private static readonly string[] RemainingStories =
        ["/services", "/about", "/contact", "/sign-in", "/password-reset", "/password-reset/{secret}", "/my-booking/{secret}", "/data-request"];

    // I40.1
    [Fact]
    public void ApprovedList_AddsTheQuoteJourneyPages_AndNothingElse()
    {
        Assert.Equal(BeforeQuoteJourney.Concat(QuoteJourney), PublicRoutes.Take(BeforeQuoteJourney.Length + QuoteJourney.Length));
    }

    // I95.1
    [Fact]
    public void ApprovedList_AddsThePagesForTheRemainingStories_AndNothingElse()
    {
        Assert.Equal(BeforeQuoteJourney.Concat(QuoteJourney).Concat(RemainingStories), PublicRoutes);
    }

    [Fact]
    public void PublicEndpoints_AreOnTheApprovedList()
    {
        IEnumerable<string> open = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText ?? "")
            .Where(route => !route.TrimStart('/').StartsWith('_'));

        Assert.Empty(open.Except(PublicRoutes));
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutSignIn_IsRefused()
    {
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/bookings/{Guid.Empty}", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains(response.StatusCode, new[] { System.Net.HttpStatusCode.Redirect, System.Net.HttpStatusCode.Unauthorized });
    }
}
