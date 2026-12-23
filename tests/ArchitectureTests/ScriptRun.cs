using System.Diagnostics;
using System.Text.Json;
using Xunit;

namespace ArchitectureTests;

/// <summary>
/// Runs a copy of a script from scripts/ in a temporary repository, with a stand-in for the GitHub CLI.
/// The stand-in replies with replies/list.json to a list of issues, and replies/issue-12.json for issue 12.
/// </summary>
internal sealed class ScriptRun : IDisposable
{
    private const string StandIn = """
        #!/usr/bin/env bash
        path=${!#}
        case "$path" in
          *"issues?"*) cat "$REPLIES/list.json" ;;
          *) cat "$REPLIES/issue-${path##*/}.json" ;;
        esac
        """;

    private static readonly JsonSerializerOptions SnakeCase = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("script-run-");
    private readonly string _script;

    public ScriptRun(string script)
    {
        _script = Path.Combine(_root.FullName, "scripts", script);
        Directory.CreateDirectory(Path.Combine(_root.FullName, "scripts"));
        Directory.CreateDirectory(Replies);
        File.Copy(Path.Combine(Repo.Root, "scripts", script), _script);
        File.WriteAllText(Path.Combine(Replies, "gh"), StandIn);
        File.WriteAllText(Path.Combine(Replies, "list.json"), "[]");
    }

    /// <summary>A file that the shell commands in a test issue would create if anything ran them.</summary>
    public string Marker => Path.Combine(Replies, "ran");

    private string Replies => Path.Combine(_root.FullName, "replies");

    public void Dispose() => _root.Delete(recursive: true);

    public Task WriteFileAsync(string relativePath, string text)
    {
        string path = Path.Combine(_root.FullName, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return File.WriteAllTextAsync(path, text, TestContext.Current.CancellationToken);
    }

    /// <summary>Writes a reply from GitHub, with property names in snake case as GitHub sends them.</summary>
    public Task WriteReplyAsync(string name, object reply) =>
        WriteFileAsync(Path.Combine("replies", name), JsonSerializer.Serialize(reply, SnakeCase));

    public async Task<(int ExitCode, string Output)> RunAsync(params string[] arguments)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        ProcessStartInfo start = new("bash")
        {
            RedirectStandardOutput = true,
            ArgumentList = { "-c", "chmod +x \"$REPLIES/gh\" \"$0\" && PATH=\"$REPLIES:$PATH\" && exec \"$0\" \"$@\"", _script },
            Environment = { ["REPLIES"] = Replies, ["GH_REPO"] = "owner/bookings" },
        };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start) ?? throw new InvalidOperationException("bash did not start.");
        string output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return (process.ExitCode, output);
    }
}
