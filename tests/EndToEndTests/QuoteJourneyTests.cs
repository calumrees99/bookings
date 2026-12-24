using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace EndToEndTests;

public sealed partial class QuoteJourneyTests(Site site) : Journey(site)
{
    // The weeks of free times to look through before giving up.
    private const int WeeksToLook = 8;

    // I111.2: get a quote and send a booking request. The postcode is one that compose.yaml's example data adds.
    [Fact]
    public async Task Customer_GetsAnEstimate_HoldsATime_AndSendsARequest()
    {
        await OpenAsync("/");
        await Page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Get a quote" }).ClickAsync();
        await Expect(Heading("Is it safe?")).ToBeVisibleAsync();
        await Page.GetByLabel("None of these apply").CheckAsync();
        await Button("Continue").ClickAsync();

        await Expect(Heading("What job do you need?")).ToBeVisibleAsync();
        await Page.GetByLabel("Replace a socket or switch front").CheckAsync();
        await Button("Continue").ClickAsync();

        await Expect(Heading("About the job")).ToBeVisibleAsync();
        await Page.GetByLabel("How many fronts?").FillAsync("2");
        await Page.GetByRole(AriaRole.Group, new PageGetByRoleOptions { Name = "Is the work in a room with a bath or shower?" })
            .GetByLabel("No", new LocatorGetByLabelOptions { Exact = true }).CheckAsync();
        await Page.GetByLabel("What is the postcode where the work is?").FillAsync("ZZ1 1AB");
        await Button("Get an estimate").ClickAsync();

        await Expect(Heading("Your estimate")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Main)).ToContainTextAsync(Pounds());
        await Link("Choose a time").ClickAsync();

        await Expect(Heading("Choose a time")).ToBeVisibleAsync();
        await (await FirstFreeTimeAsync()).ClickAsync();

        await Expect(Heading("Your time is held")).ToBeVisibleAsync();
        await GiveDetailsAsync();
        await Button("Send request").ClickAsync();

        await Expect(Heading("Your request has been sent")).ToBeVisibleAsync();
        ILocator reference = Page.Locator("dt", new PageLocatorOptions { HasTextRegex = ReferenceTerm() }).Locator("xpath=following-sibling::dd[1]");
        await Expect(reference).ToHaveTextAsync(NotEmpty());
        await Expect(Page.GetByRole(AriaRole.Main)).ToContainTextAsync("This visit is not confirmed yet.");
    }

    /// <summary>The first time button, from this week or a later one.</summary>
    private async Task<ILocator> FirstFreeTimeAsync()
    {
        ILocator times = Page.GetByRole(AriaRole.Main).Locator("ul.times").GetByRole(AriaRole.Button);
        for (int week = 0; week < WeeksToLook && await times.CountAsync() == 0; week++)
        {
            Assert.True(await Link("Next week").CountAsync() > 0, "There are no free times to choose.");
            string shown = Page.Url;
            await Link("Next week").ClickAsync();
            await Expect(Page).Not.ToHaveURLAsync(shown);
        }

        Assert.True(await times.CountAsync() > 0, $"There are no free times in the next {WeeksToLook} weeks.");
        return times.First;
    }

    /// <summary>Invented details. The email address is new for each journey, so the limit of requests per email is never reached.</summary>
    private async Task GiveDetailsAsync()
    {
        await Page.GetByLabel("Your name").FillAsync("Testname Example-Person");
        await Page.GetByLabel("Email address").FillAsync($"{Marker}@example.com");
        await Page.GetByLabel("Phone number").FillAsync("07700 900123");
        await Page.GetByLabel("Address line 1").FillAsync("1 Example Street");
        await Page.GetByLabel("Town or city").FillAsync("Exampletown");
        await Page.GetByLabel("Anything we need to know to get in (optional)").FillAsync($"Ref {Marker}");

        // A visit within 15 days needs the customer to ask for an early start. Later visits have no box.
        ILocator earlyStart = Page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Checkbox);
        if (await earlyStart.CountAsync() > 0)
        {
            await earlyStart.CheckAsync();
        }
    }

    [GeneratedRegex(@"£\d+")]
    private static partial Regex Pounds();

    [GeneratedRegex("^Reference$")]
    private static partial Regex ReferenceTerm();

    [GeneratedRegex(@"\S")]
    private static partial Regex NotEmpty();
}
