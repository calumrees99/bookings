using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace EndToEndTests;

public sealed class EnquiryJourneyTests(Site site) : Journey(site)
{
    // I111.2: send an enquiry, starting from the link at the foot of the home page.
    [Fact]
    public async Task Customer_FromTheHomePage_SendsAnEnquiry()
    {
        await OpenAsync("/");
        await Page.GetByRole(AriaRole.Contentinfo).GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Send an enquiry" }).ClickAsync();
        await Expect(Heading("Send an enquiry")).ToBeVisibleAsync();

        await Page.GetByLabel("Your name").FillAsync("Testname Example-Person");
        await Page.GetByLabel("Email address").FillAsync($"{Marker}@example.com");
        await Page.GetByLabel("Your message").FillAsync($"Can you fit an outside light? Ref {Marker}");
        await Button("Send").ClickAsync();

        await Expect(Heading("We have received your enquiry")).ToBeVisibleAsync();
    }
}
