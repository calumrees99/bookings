using System.Diagnostics;
using Infrastructure;
using IntegrationTests;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

[assembly: AssemblyFixture(typeof(RunningApp))]

namespace IntegrationTests;

/// <summary>The real app and SQL Server, started from compose.yaml beside any copy a developer has running.</summary>
public sealed class RunningApp : IAsyncLifetime
{
    private static readonly TimeSpan StartLimit = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(250);

    public string ConnectionString { get; private set; } = "";

    public HttpClient Web { get; } = new();

    /// <summary>Mailpit's own API, where a test reads the emails the app sent.</summary>
    public HttpClient Mailpit { get; } = new();

    /// <summary>Mailpit's SMTP address on this computer, such as "127.0.0.1:55001".</summary>
    public string SmtpAddress { get; private set; } = "";

    public async ValueTask InitializeAsync()
    {
        using CancellationTokenSource limit = new(StartLimit);
        try
        {
            await ComposeAsync(limit.Token, "up", "--build", "--detach");
            string settings = await ComposeAsync(limit.Token, "exec", "-T", "db", "cat", "/var/opt/mssql/web-settings/ConnectionStrings__Bookings");
            string databaseAddress = await ComposeAsync(limit.Token, "port", "db", "1433");
            ConnectionString = new SqlConnectionStringBuilder(settings) { DataSource = databaseAddress.Replace(':', ',') }.ConnectionString;
            Web.BaseAddress = new Uri($"http://{await ComposeAsync(limit.Token, "port", "web", "8080")}");
            Mailpit.BaseAddress = new Uri($"http://{await ComposeAsync(limit.Token, "port", "mailpit", "8025")}");
            SmtpAddress = await ComposeAsync(limit.Token, "port", "mailpit", "1025");
            await WaitUntilHealthyAsync(limit.Token);
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Web.Dispose();
        Mailpit.Dispose();
        await ComposeAsync(CancellationToken.None, "down", "--volumes", "--timeout", "0");
    }

    public AppDbContext OpenDatabase(string name = "Bookings")
    {
        string connection = new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = name }.ConnectionString;
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options);
    }

    private async Task WaitUntilHealthyAsync(CancellationToken cancellationToken)
    {
        using PeriodicTimer timer = new(RetryInterval);
        while (!await IsHealthyAsync(cancellationToken))
        {
            await timer.WaitForNextTickAsync(cancellationToken);
        }
    }

    private async Task<bool> IsHealthyAsync(CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await Web.GetAsync(new Uri("/health", UriKind.Relative), cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private static async Task<string> ComposeAsync(CancellationToken cancellationToken, params string[] arguments)
    {
        ProcessStartInfo start = new("docker", ["compose", "--project-name", "bookings-test", .. arguments])
        {
            WorkingDirectory = FindRepository(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["WEB_PORT"] = "0";
        start.Environment["MAIL_PORT"] = "0";
        using Process process = Process.Start(start)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> errors = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return process.ExitCode == 0
            ? (await output).Trim()
            : throw new InvalidOperationException($"docker compose {arguments[0]} failed.\n{await output}\n{await errors}");
    }

    private static string FindRepository()
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "compose.yaml")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("Run the tests from inside the repository.");
    }
}
