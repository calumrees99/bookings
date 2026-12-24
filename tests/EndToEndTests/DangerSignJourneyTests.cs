using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace EndToEndTests;

public sealed class DangerSignJourneyTests(Site site) : Journey(site)
{
    // I111.2: be stopped by a danger sign, and stay stopped when trying the next step's address.
    [Fact]
    public async Task Customer_WhoTicksADangerSign_IsGivenAdviceAndCannotGoOn()
    {
        await OpenAsync("/quote");
        await Page.GetByLabel("Exposed wires").CheckAsync();
        await Button("Continue").ClickAsync();

        await Expect(Heading("Do not wait for a quote")).ToBeVisibleAsync();
        await Expect(Link("Call 999")).ToBeVisibleAsync();

        IResponse? next = await Page.GotoAsync("/quote?step=job");
        Assert.Equal(403, next?.Status);
        await Expect(Heading("Do not wait for a quote")).ToBeVisibleAsync();
        await Expect(Heading("What job do you need?")).ToHaveCountAsync(0);
    }
}
