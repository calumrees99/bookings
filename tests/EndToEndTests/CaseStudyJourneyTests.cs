using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace EndToEndTests;

public sealed class CaseStudyJourneyTests(Site site) : Journey(site)
{
    // I111.2: read a case study, starting from the home page.
    [Fact]
    public async Task Visitor_FromTheHomePage_ReadsACaseStudyWithItsPhotos()
    {
        await OpenAsync("/");
        await Link("See our past work").ClickAsync();
        await Expect(Heading("Our past work")).ToBeVisibleAsync();

        ILocator first = Page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Heading, new LocatorGetByRoleOptions { Level = 2 }).First.GetByRole(AriaRole.Link);
        string title = await first.InnerTextAsync();
        await first.ClickAsync();

        await Expect(Heading(title)).ToBeVisibleAsync();
        await Expect(Link("See all our past work")).ToBeVisibleAsync();
        foreach (ILocator photo in await Page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Img).AllAsync())
        {
            await Expect(photo).ToHaveJSPropertyAsync("complete", true);
            Assert.True(await photo.EvaluateAsync<int>("image => image.naturalWidth") > 0, $"A photo on {Page.Url} did not load.");
        }
    }
}
