using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IntegrationTests;

public sealed class HomePageTests(RunningApp app)
{
    // CON-4: the page comes from the built image, running beside SQL Server.
    [Fact]
    public async Task HomePage_FromTheBuiltImage_ShowsTheNameInTheDatabase()
    {
        string name = await SaveNewNameAsync();

        string page = await app.Web.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains($"<h1>{name}</h1>", page, StringComparison.Ordinal);
    }

    // TST-2: the same page inside the test process, where coverage can be measured.
    [Fact]
    public async Task HomePage_InTheTestProcess_ShowsTheNameInTheDatabase()
    {
        string name = await SaveNewNameAsync();
        await using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(host => host.UseSetting("ConnectionStrings:Bookings", app.ConnectionString));
        using HttpClient client = factory.CreateClient();

        string page = await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains($"<h1>{name}</h1>", page, StringComparison.Ordinal);
    }

    private async Task<string> SaveNewNameAsync()
    {
        string name = $"Example {Guid.NewGuid()}";
        await using AppDbContext database = app.OpenDatabase();
        await database.BusinessSettings.ExecuteUpdateAsync(
            update => update.SetProperty(settings => settings.BusinessName, name), TestContext.Current.CancellationToken);
        return name;
    }
}
