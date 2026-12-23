using Xunit;

namespace ArchitectureTests;

/// <summary>Runs scripts/check-bugs.sh on made-up open issues.</summary>
public sealed class BugCheckTests : IDisposable
{
    private const string NoAnswer = "_No response_";

    private readonly ScriptRun _run = new("check-bugs.sh");

    public void Dispose() => _run.Dispose();

    // I110.4
    [Theory]
    [InlineData("Critical", "", "critical")]
    [InlineData("High", "", "high")]
    [InlineData("High", "low", "high")]
    [InlineData("Low", "high", "high")]
    [InlineData("Medium", "bug,Critical", "critical")]
    [InlineData(NoAnswer, "high", "high")]
    public async Task SeriousOpenFault_FailsWithLink(string answer, string labels, string level)
    {
        await GivenOpenAsync(Fault(7, answer, labels), Fault(8, "Low", ""));

        (int exitCode, string output) = await _run.RunAsync();

        Assert.Equal($"::error::{Url(7)} is an open {level} fault. Fix it, or close it if it is not real.\n", output);
        Assert.Equal(1, exitCode);
    }

    // I110.4
    [Theory]
    [InlineData(NoAnswer, "")]
    [InlineData(NoAnswer, "bug")]
    public async Task UnratedOpenFault_FailsWithLink(string answer, string labels)
    {
        await GivenOpenAsync(Fault(7, answer, labels));

        (int exitCode, string output) = await _run.RunAsync();

        Assert.Contains($"{Url(7)} is an open fault that nobody has rated yet.", output, StringComparison.Ordinal);
        Assert.Equal(1, exitCode);
    }

    // I110.4
    [Fact]
    public async Task OnlyMediumAndLowFaults_Pass()
    {
        await GivenOpenAsync(
            Fault(7, "Medium", ""),
            Fault(8, "Low", "low"),
            Fault(9, NoAnswer, "medium"),
            Fault(10, "Low", "medium"),
            Fault(11, "Critical", "") with { Kind = "Feature" },
            Fault(12, "Critical", "critical") with { PullRequest = new { } });

        (int exitCode, string output) = await _run.RunAsync();

        Assert.Equal("", output);
        Assert.Equal(0, exitCode);
    }

    // I110.4
    [Fact]
    public async Task NoOpenIssues_Pass()
    {
        (int exitCode, string output) = await _run.RunAsync();

        Assert.Equal("", output);
        Assert.Equal(0, exitCode);
    }

    // I110.5
    [Fact]
    public async Task ShellCommandsInIssue_DoNotRun()
    {
        string commands = ShellCommands.In(_run.Marker);
        object fault = new
        {
            number = 7,
            html_url = Url(7),
            body = $"{commands}\r\n### Kind of work\r\n\r\nFault\r\n\r\n### How serious is a fault?\r\n\r\n{commands}\r\n",
            labels = new[] { new { name = commands } },
        };
        await _run.WriteReplyAsync("list.json", new[] { fault });

        (int exitCode, string output) = await _run.RunAsync();

        Assert.False(File.Exists(_run.Marker), "A command from the issue ran.");
        Assert.Equal($"::error::{Url(7)} is an open fault that nobody has rated yet. Add a critical, high, medium or low label.\n", output);
        Assert.Equal(1, exitCode);
    }

    private static string Url(int number) => $"https://github.com/owner/bookings/issues/{number}";

    private static IssueReply Fault(int number, string answer, string labels) => new()
    {
        Number = number,
        Answer = answer,
        Labels = labels.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(name => new { name }).ToArray(),
    };

    private Task GivenOpenAsync(params IssueReply[] issues) =>
        _run.WriteReplyAsync("list.json", issues.Select(issue => issue.ToReply()).ToArray());

    private sealed record IssueReply
    {
        public int Number { get; init; }
        public string Kind { get; init; } = "Fault";
        public string Answer { get; init; } = "";
        public object[] Labels { get; init; } = [];
        public object? PullRequest { get; init; }

        public object ToReply()
        {
            string body = $"### Kind of work\r\n\r\n{Kind}\r\n\r\n### How serious is a fault?\r\n\r\n{Answer}\r\n\r\n### What is needed, and why\r\n\r\nHigh\r\n";
            return PullRequest is null
                ? new { Number, HtmlUrl = Url(Number), Body = body, Labels }
                : new { Number, HtmlUrl = Url(Number), Body = body, Labels, PullRequest };
        }
    }
}
