using Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace IntegrationTests;

public sealed class MigrationTests(RunningApp app)
{
    // APP-12
    [Fact]
    public void Migrations_MatchTheModel()
    {
        using AppDbContext database = app.OpenDatabase();

        Assert.False(database.Database.HasPendingModelChanges());
    }

    // The same command that the migrate service in compose.yaml runs.
    [Fact]
    public async Task MigrateCommand_OnAnEmptyDatabase_CanBeRolledBack()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using AppDbContext database = app.OpenDatabase("MigrationTests");

        typeof(Program).Assembly.EntryPoint!.Invoke(
            null, [new[] { "migrate", $"--ConnectionStrings:Bookings={database.Database.GetConnectionString()}" }]);
        Assert.Equal("Example Electrical", (await database.BusinessSettings.SingleAsync(cancellationToken)).BusinessName);

        await database.Database.MigrateAsync(Migration.InitialDatabase, cancellationToken);
        Assert.Empty(await database.Database.GetAppliedMigrationsAsync(cancellationToken));
    }
}
