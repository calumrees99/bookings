using Microsoft.Playwright;
using Xunit;

namespace EndToEndTests;

/// <summary>
/// One customer's whole journey, in a window of its own with its own invented details, so that journeys can run side by
/// side. A journey that fails leaves a screenshot of where it stopped.
/// </summary>
public abstract class Journey(Site site) : IAsyncLifetime
{
    private IBrowserContext? _window;

    /// <summary>Unique to this journey, so that its details can be told apart from any other's.</summary>
    protected string Marker { get; } = Guid.NewGuid().ToString("N");

    protected IPage Page { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _window = await site.OpenWindowAsync();
        Page = await _window.NewPageAsync();
    }

    // xUnit records the result before it disposes the test class, so a failure can be seen here.
    public async ValueTask DisposeAsync()
    {
        if (TestContext.Current.TestState?.Result == TestResult.Failed)
        {
            Directory.CreateDirectory(site.Settings.Results);
            string name = string.Concat(TestContext.Current.Test!.TestDisplayName.Select(letter => char.IsLetterOrDigit(letter) ? letter : '-'));
            await Page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(site.Settings.Results, $"{name}.png"), FullPage = true });
        }

        if (_window is not null)
        {
            await _window.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>Opens an address on the website, and fails unless the website answers it successfully.</summary>
    protected async Task OpenAsync(string address)
    {
        IResponse? response = await Page.GotoAsync(address);
        Assert.True(response?.Ok, $"{address} answered {response?.Status}.");
    }

    protected ILocator Heading(string name) =>
        Page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = name, Level = 1, Exact = true });

    protected ILocator Link(string name) => Page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = name, Exact = true });

    protected ILocator Button(string name) => Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = name, Exact = true });
}
