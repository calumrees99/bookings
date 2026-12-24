using System.Diagnostics;
using Xunit;

namespace ArchitectureTests;

/// <summary>
/// Runs scripts/test-image.sh with stand-ins for Docker, .NET and curl. Each writes the command it was given to a file and
/// answers as the test sets it up to.
/// </summary>
public sealed class TestImageTests : IDisposable
{
    private const string Image = "bookings:check";
    private const string ImageId = "sha256:tested";

    private const string Docker = """
        #!/usr/bin/env bash
        echo "docker $* WEB_IMAGE=${WEB_IMAGE-} WEB_PORT=${WEB_PORT-}" >> "$STANDINS/calls"
        case "$*" in
          "image inspect"*) [[ -f "$STANDINS/no-image" ]] && exit 1; echo "$IMAGE_ID" ;;
          pull*) exit 1 ;;
          "inspect --format {{.Image}} container-of-web") echo "${WEB_IMAGE_ID:-$IMAGE_ID}" ;;
          "inspect --format {{.Image}}"*) echo "$IMAGE_ID" ;;
          *" ps --all --quiet "*) echo "container-of-${*: -1}" ;;
          *" ps --status running --quiet web") [[ -f "$STANDINS/web-stopped" ]] || echo running ;;
          *" port web 8080") echo "127.0.0.1:49153" ;;
          *" logs "*) echo "what the containers said" ;;
        esac
        """;

    private const string Dotnet = """
        #!/usr/bin/env bash
        echo "dotnet $* ENDTOEND_SITE=${ENDTOEND_SITE-}" >> "$STANDINS/calls"
        [[ "$1" != test ]] || [[ ! -f "$STANDINS/tests-fail" ]]
        """;

    private const string Curl = """
        #!/usr/bin/env bash
        echo "curl $*" >> "$STANDINS/calls"
        [[ ! -f "$STANDINS/web-stopped" ]]
        """;

    private readonly DirectoryInfo _standIns = Directory.CreateTempSubdirectory("test-image-");

    private string Results => Path.Combine(_standIns.FullName, "results");

    public void Dispose() => _standIns.Delete(recursive: true);

    // I111.1
    [Fact]
    public async Task Image_IsTheOneEveryContainerUses_AndNothingIsBuilt()
    {
        (int exitCode, string[] calls) = await RunAsync();

        Assert.Equal(0, exitCode);
        string up = Assert.Single(calls, call => call.Contains(" up ", StringComparison.Ordinal));
        Assert.Contains("--no-build", up, StringComparison.Ordinal);
        Assert.All(Compose(calls), call => Assert.Contains($"WEB_IMAGE={Image} ", call, StringComparison.Ordinal));
        Assert.DoesNotContain(calls, call => call.StartsWith("docker build", StringComparison.Ordinal) || call.Contains("--build ", StringComparison.Ordinal));
        Assert.Contains(calls, call => call.StartsWith("docker inspect --format {{.Image}} container-of-migrate", StringComparison.Ordinal));
        Assert.Contains(calls, call => call.StartsWith("docker inspect --format {{.Image}} container-of-web", StringComparison.Ordinal));
        Assert.Contains(calls, call => call.StartsWith("dotnet test", StringComparison.Ordinal) && call.EndsWith("ENDTOEND_SITE=http://127.0.0.1:49153", StringComparison.Ordinal));
        Assert.EndsWith("--remove-orphans --timeout 0", Down(calls).Split(" WEB_IMAGE=")[0], StringComparison.Ordinal);
        Assert.False(Directory.Exists(Results) && Directory.EnumerateFileSystemEntries(Results).Any(), "A passing run left results behind.");
    }

    // I111.1
    [Fact]
    public async Task Container_RunningAnotherImage_FailsTheRun()
    {
        (int exitCode, string[] calls) = await RunAsync(webImageId: "sha256:something-else");

        Assert.NotEqual(0, exitCode);
        Assert.DoesNotContain(calls, call => call.StartsWith("dotnet test", StringComparison.Ordinal));
        Assert.Contains("--volumes", Down(calls), StringComparison.Ordinal);
    }

    // I111.1
    [Fact]
    public async Task Image_ThatIsNowhere_FailsBeforeAnythingStarts()
    {
        (int exitCode, string[] calls) = await RunAsync("no-image");

        Assert.NotEqual(0, exitCode);
        Assert.Empty(Compose(calls));
    }

    // I111.3
    [Fact]
    public async Task FailedTests_FailTheRun_KeepTheLogs_AndRemoveEverything()
    {
        (int exitCode, string[] calls) = await RunAsync("tests-fail");

        Assert.NotEqual(0, exitCode);
        Assert.Contains("--volumes", Down(calls), StringComparison.Ordinal);
        string log = Assert.Single(Directory.EnumerateFiles(Results, "containers.log", SearchOption.AllDirectories));
        Assert.Contains("what the containers said", await File.ReadAllTextAsync(log, TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    // I111.3
    [Fact]
    public async Task Website_ThatStopsBeforeItIsHealthy_FailsTheRun_AndRemovesEverything()
    {
        (int exitCode, string[] calls) = await RunAsync("web-stopped");

        Assert.NotEqual(0, exitCode);
        Assert.DoesNotContain(calls, call => call.StartsWith("dotnet test", StringComparison.Ordinal));
        Assert.Contains("--volumes", Down(calls), StringComparison.Ordinal);
    }

    // I111.4: a project name of its own, and ports that the computer chooses, beside the "bookings" project of docker compose up.
    [Fact]
    public async Task EachRun_HasItsOwnProjectAndPorts()
    {
        (_, string[] first) = await RunAsync();
        (_, string[] second) = await RunAsync();

        string[] projects = [.. Compose(first).Concat(Compose(second)).Select(ProjectName).Distinct()];
        Assert.Equal(2, projects.Length);
        Assert.All(projects, project => Assert.StartsWith("bookings-e2e-", project, StringComparison.Ordinal));
        Assert.All(Compose(first), call => Assert.EndsWith("WEB_PORT=0", call, StringComparison.Ordinal));
    }

    private static IEnumerable<string> Compose(string[] calls) => calls.Where(call => call.StartsWith("docker compose", StringComparison.Ordinal));

    private static string Down(string[] calls) => Assert.Single(calls, call => call.Contains(" down ", StringComparison.Ordinal));

    private static string ProjectName(string call)
    {
        string[] words = call.Split(' ');
        return words[Array.IndexOf(words, "--project-name") + 1];
    }

    /// <summary>Runs the script. Each flag is a file that makes a stand-in answer differently.</summary>
    private async Task<(int ExitCode, string[] Calls)> RunAsync(string? flag = null, string? webImageId = null)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        File.Delete(Path.Combine(_standIns.FullName, "calls"));
        foreach ((string name, string script) in new[] { ("docker", Docker), ("dotnet", Dotnet), ("curl", Curl) })
        {
            await File.WriteAllTextAsync(Path.Combine(_standIns.FullName, name), script, cancellationToken);
        }

        if (flag is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(_standIns.FullName, flag), "", cancellationToken);
        }

        ProcessStartInfo start = new("bash")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            ArgumentList =
            {
                "-c", "chmod +x \"$STANDINS\"/docker \"$STANDINS\"/dotnet \"$STANDINS\"/curl && PATH=\"$STANDINS:$PATH\" && exec \"$0\" \"$1\"",
                Path.Combine(Repo.Root, "scripts/test-image.sh"),
                Image,
            },
            Environment =
            {
                ["STANDINS"] = _standIns.FullName,
                ["IMAGE_ID"] = ImageId,
                ["WEB_IMAGE_ID"] = webImageId ?? ImageId,
                ["E2E_RESULTS"] = Results,
            },
        };
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("bash did not start.");
        Task<string> output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> errors = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        await Task.WhenAll(output, errors);
        return (process.ExitCode, await File.ReadAllLinesAsync(Path.Combine(_standIns.FullName, "calls"), cancellationToken));
    }
}
