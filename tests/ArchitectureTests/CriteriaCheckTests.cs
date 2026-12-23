using Xunit;

namespace ArchitectureTests;

/// <summary>
/// Runs scripts/check-criteria.sh on made-up issues and tests.
/// The criterion numbers are built at run time, so that this file does not name them for the real check.
/// </summary>
public sealed class CriteriaCheckTests : IDisposable
{
    private const string Exceptions = "tests/ArchitectureTests/untested-criteria.txt";

    private readonly ScriptRun _run = new("check-criteria.sh");

    public void Dispose() => _run.Dispose();

    // I110.1
    [Theory]
    [InlineData("High")]
    [InlineData("Critical")]
    public async Task UntestedSeriousCriterion_FailsWithIssueAndNumber(string severity)
    {
        await GivenCompletedAsync(Issue(901, Row(Id(901, 1), severity), Row(Id(901, 2), "High")));
        await GivenTestsNameAsync(Id(901, 2));

        (int exitCode, string output) = await _run.RunAsync();

        Assert.Contains($"issue #901: {Id(901, 1)} ({severity}) has no test.", output, StringComparison.Ordinal);
        Assert.DoesNotContain(Id(901, 2), output, StringComparison.Ordinal);
        Assert.Equal(1, exitCode);
    }

    // I110.2
    [Fact]
    public async Task EveryCriterionTestedOrExplained_Passes()
    {
        object completed = Issue(901, Row(Id(901, 1), "High"), Row(Id(901, 2), "Critical"), Row(Id(901, 3), "Medium"), Row(Id(901, 4), "Low"));
        object notPlanned = Issue(902, Row(Id(902, 1), "High")) with { StateReason = "not_planned" };
        await GivenCompletedAsync(completed, notPlanned);
        await GivenTestsNameAsync($"{Id(901, 1)}: the customer books");
        await _run.WriteFileAsync(Exceptions, $"# Comments and blank lines are fine.\n\n{Id(901, 2)} Only GitHub can show it.\n");

        (int exitCode, string output) = await _run.RunAsync();

        Assert.Equal("", output);
        Assert.Equal(0, exitCode);
    }

    // I110.2
    [Fact]
    public async Task GivenIssueNumbers_ReadsOnlyThoseIssues()
    {
        await GivenCompletedAsync(Issue(902, Row(Id(902, 1), "High")));
        await _run.WriteReplyAsync("issue-901.json", Issue(901, Row(Id(901, 1), "High")) with { State = "open", StateReason = null });
        await GivenTestsNameAsync(Id(901, 1));
        await _run.WriteFileAsync(Exceptions, $"{Id(903, 1)} Belongs to an issue that this run does not read.\n");

        (int exitCode, string output) = await _run.RunAsync("901");

        Assert.Equal("", output);
        Assert.Equal(0, exitCode);
    }

    // I110.3
    [Fact]
    public async Task ExceptionThatATestNames_Fails()
    {
        await GivenCompletedAsync(Issue(901, Row(Id(901, 1), "High")));
        await GivenTestsNameAsync(Id(901, 1));
        await _run.WriteFileAsync(Exceptions, $"{Id(901, 1)} Only GitHub can show it.\n");

        (int exitCode, string output) = await _run.RunAsync();

        Assert.Contains($"{Id(901, 1)} has a test now.", output, StringComparison.Ordinal);
        Assert.Equal(1, exitCode);
    }

    // I110.3
    [Fact]
    public async Task ExceptionInNoIssue_Fails()
    {
        await GivenCompletedAsync(Issue(901, Row(Id(901, 1), "Medium")));
        await _run.WriteFileAsync(Exceptions, $"{Id(903, 1)} Only GitHub can show it.\n");

        (int exitCode, string output) = await _run.RunAsync();

        Assert.Contains($"{Id(903, 1)} is in {Exceptions} but in no completed issue.", output, StringComparison.Ordinal);
        Assert.Equal(1, exitCode);
    }

    // I110.3
    [Theory]
    [InlineData("{0}")]
    [InlineData("{0}x Only GitHub can show it.")]
    public async Task ExceptionWithoutNumberAndReason_Fails(string line)
    {
        await GivenCompletedAsync(Issue(901, Row(Id(901, 1), "High")));
        await _run.WriteFileAsync(Exceptions, "# Untested\n" + string.Format(null, line, Id(901, 1)));

        (int exitCode, string output) = await _run.RunAsync();

        Assert.Contains($"line 2 of {Exceptions} needs a criterion number", output, StringComparison.Ordinal);
        Assert.Equal(1, exitCode);
    }

    // I110.5
    [Fact]
    public async Task ShellCommandsInIssue_DoNotRun()
    {
        string commands = ShellCommands.In(_run.Marker);
        string[] rows = [Row(commands, "Critical"), Row(Id(901, 1), commands), $"| {Id(901, 2)} | {commands} | High |"];
        await GivenCompletedAsync(new IssueReply { Number = 901, Body = $"{commands}\n### Acceptance criteria {commands}\n{Body(rows)}" });

        (int exitCode, string output) = await _run.RunAsync();

        Assert.False(File.Exists(_run.Marker), "A command from the issue ran.");
        Assert.Contains("issue #901 has a Critical criterion whose number cannot be read.", output, StringComparison.Ordinal);
        Assert.Contains($"issue #901: {Id(901, 2)} (High) has no test.", output, StringComparison.Ordinal);
        Assert.DoesNotContain("touch", output, StringComparison.Ordinal);
        Assert.Equal(1, exitCode);
    }

    private static string Id(int issue, int count) => $"I{issue}.{count}";

    private static string Row(string id, string severity) =>
        $"| {id} | Given a quote, when the customer books, then the visit is saved | {severity} |";

    private static IssueReply Issue(int number, params string[] rows) => new() { Number = number, Body = Body(rows) };

    private static string Body(string[] rows) =>
        "### Kind of work\r\n\r\nFeature\r\n\r\n### Acceptance criteria\r\n\r\n| No. | Given, when, then | If it fails |\r\n| --- | --- | --- |\r\n"
        + string.Join("\r\n", rows) + "\r\n\r\n### Not included\r\n\r\n| Other | Not a criterion | High |";

    private async Task GivenCompletedAsync(params object[] issues)
    {
        await _run.WriteReplyAsync("list.json", issues);
        await _run.WriteFileAsync(Exceptions, "");
    }

    private Task GivenTestsNameAsync(string text) =>
        _run.WriteFileAsync("tests/UnitTests/BookingTests.cs", $"// {text}\npublic sealed class BookingTests;\n");

    private sealed record IssueReply
    {
        public int Number { get; init; }
        public string State { get; init; } = "closed";
        public string? StateReason { get; init; } = "completed";
        public string Body { get; init; } = "";
    }
}
