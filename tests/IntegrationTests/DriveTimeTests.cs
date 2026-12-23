using Domain;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace IntegrationTests;

/// <summary>Drives from the postcode table, with the invented postcodes from the example data.</summary>
public sealed class DriveTimeTests(RunningApp app) : IAsyncLifetime
{
    private readonly AppDbContext _database = app.OpenDatabase("DriveTimeTests");

    private PostcodeDriveTimes DriveTimes => new(_database);

    public async ValueTask InitializeAsync()
    {
        await _database.Database.MigrateAsync(TestContext.Current.CancellationToken);
        await ExampleData.AddPostcodesAsync(_database, TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    // I42.1
    [Theory]
    [InlineData("ZZ1 1AA", 0)]
    [InlineData("ZZ1 1AB", 10)]
    [InlineData("ZZ1 1AD", 20)]
    [InlineData("ZZ1 1AE", 20)]
    [InlineData("ZZ1 1AF", 40)]
    [InlineData("ZZ1 1AG", 45)]
    public async Task FromBase_InventedPostcode_MatchesExample(string postcode, int minutes)
    {
        DriveResult result = await DriveTimes.FromBaseAsync(postcode, TestContext.Current.CancellationToken);

        Assert.Equal("ZZ1 1AA", result.From.Postcode?.Value);
        Assert.Equal(TimeSpan.FromMinutes(minutes), result.Drive);
    }

    // I42.2
    [Theory]
    [InlineData("ZZ1 1AB", "ZZ1 1AD", 10)]
    [InlineData("ZZ1 1AB", "ZZ1 1AE", 30)]
    [InlineData("ZZ1 1AD", "ZZ1 1AE", 40)]
    public async Task Between_EitherDirection_MatchesExample(string from, string to, int minutes)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        Assert.Equal(TimeSpan.FromMinutes(minutes), (await DriveTimes.BetweenAsync(from, to, cancellationToken)).Drive);
        Assert.Equal(TimeSpan.FromMinutes(minutes), (await DriveTimes.BetweenAsync(to, from, cancellationToken)).Drive);
    }

    // I42.3
    [Theory]
    [InlineData("zz11ab")]
    [InlineData(" ZZ1  1ab ")]
    public async Task Find_AnySpacingOrCapitals_IsFound(string text)
    {
        PostcodeLookup lookup = await DriveTimes.FindAsync(text, TestContext.Current.CancellationToken);

        Assert.Equal(PostcodeStatus.Found, lookup.Status);
        Assert.Equal("ZZ1 1AB", lookup.Postcode?.Value);
        Assert.Equal(new GeoPoint(53.84047, -1.55000), lookup.Location);
    }

    // I42.4
    [Fact]
    public async Task Find_NotAPostcodeAndUnknownPostcode_AreToldApartAndGiveNoDrive()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        DriveResult notAPostcode = await DriveTimes.FromBaseAsync("not a postcode", cancellationToken);
        DriveResult unknown = await DriveTimes.FromBaseAsync("zz9 9zz", cancellationToken);

        Assert.Equal(PostcodeStatus.NotAPostcode, notAPostcode.To.Status);
        Assert.Equal(PostcodeStatus.NotFound, unknown.To.Status);
        Assert.Equal("ZZ9 9ZZ", unknown.To.Postcode?.Value);
        Assert.Null(notAPostcode.Drive);
        Assert.Null(unknown.Drive);
    }

    // The app gives pages the same estimate through the one interface.
    [Fact]
    public async Task App_DriveTimes_AreFromThePostcodeTable()
    {
        await using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>().WithWebHostBuilder(
            host => host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString()));
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();

        DriveResult result = await scope.ServiceProvider.GetRequiredService<IDriveTimes>().FromBaseAsync("ZZ1 1AG", TestContext.Current.CancellationToken);

        Assert.Equal(TimeSpan.FromMinutes(45), result.Drive);
    }

    // I42.5: the same command that the migrate service in compose.yaml runs.
    [Fact]
    public async Task ExampleDataCommand_RunTwice_AddsTheInventedPostcodesOnce()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using AppDbContext database = app.OpenDatabase("PostcodeExampleDataTests");
        await database.Database.EnsureDeletedAsync(cancellationToken);
        string[] migrate = ["migrate", $"--ConnectionStrings:Bookings={database.Database.GetConnectionString()}"];

        Run(migrate);
        Assert.Empty(await database.Postcodes.ToListAsync(cancellationToken));

        Run([.. migrate, "example-data"]);
        Run([.. migrate, "example-data"]);
        Assert.Equal(
            ["ZZ1 1AA", "ZZ1 1AB", "ZZ1 1AD", "ZZ1 1AE", "ZZ1 1AF", "ZZ1 1AG"],
            await database.Postcodes.OrderBy(row => row.Postcode).Select(row => row.Postcode).ToListAsync(cancellationToken));
    }

    // I42.5: a local copy made before postcodes existed already has the case studies.
    [Fact]
    public async Task AddPostcodes_WhenSomeAreThere_AddsOnlyTheMissingOnes()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.Postcodes.Where(row => row.Postcode != "ZZ1 1AB").ExecuteDeleteAsync(cancellationToken);

        await ExampleData.AddPostcodesAsync(_database, cancellationToken);

        Assert.Equal(6, await _database.Postcodes.CountAsync(cancellationToken));
    }

    private static void Run(string[] arguments) => typeof(Program).Assembly.EntryPoint!.Invoke(null, [arguments]);
}
