using System.Diagnostics;
using System.Text.Json;
using Xunit;

namespace ArchitectureTests;

/// <summary>Runs scripts/check-spec.sh with a stand-in for the GitHub CLI, which replies from files.</summary>
public sealed class SpecCheckTests : IDisposable
{
    private const string GoodRow = "| S3.8 | Given an old quote, when the customer books, then they are asked to recalculate | High |";

    private const string StandIn = """
        #!/usr/bin/env bash
        case "$*" in
          *graphql*) cat "$REPLIES/edited.json" ;;
          *events*) cat "$REPLIES/events.json" ;;
          *) cat "$REPLIES/issue.json" ;;
        esac
        """;

    private readonly DirectoryInfo _replies = Directory.CreateTempSubdirectory("spec-check-");

    public void Dispose() => _replies.Delete(recursive: true);

    // I4.5
    [Fact]
    public async Task ApprovedSpecification_Passes()
    {
        (int exitCode, string output) = await CheckAsync(new Issue());

        Assert.Equal("", output);
        Assert.Equal(0, exitCode);
    }

    // I4.5
    [Fact]
    public async Task EditBeforeApproval_Passes()
    {
        (int exitCode, _) = await CheckAsync(new Issue { EditedAt = "2026-12-22T09:59:59Z" });

        Assert.Equal(0, exitCode);
    }

    // I4.1
    [Fact]
    public Task MissingLabel_Fails() =>
        AssertRefusedAsync(new Issue { Labels = ["enhancement"] }, "does not have the spec-approved label");

    // I4.1
    [Theory]
    [InlineData("No issue here")]
    [InlineData("Relates to #12")]
    public Task NoLinkedIssue_Fails(string description) =>
        AssertRefusedAsync(new Issue { Description = description }, "must link an issue");

    // I4.1
    [Fact]
    public Task ClosedIssue_Fails() => AssertRefusedAsync(new Issue { State = "closed" }, "not an open issue");

    // I4.2
    [Theory]
    [InlineData("someone-else", null)]
    [InlineData("owner", "claude")]
    public Task LabelNotAddedByOwnerByHand_Fails(string actor, string? app) =>
        AssertRefusedAsync(new Issue { Actor = actor, App = app }, $"was added by {actor}");

    // I4.3
    [Fact]
    public Task EditAfterApproval_Fails() =>
        AssertRefusedAsync(new Issue { EditedAt = "2026-12-22T10:00:01Z" }, "edited after it was approved");

    // I4.4
    [Theory]
    [InlineData("", "has no rows")]
    [InlineData("| S3.8 | The customer is asked to recalculate | High |", "is not '|")]
    [InlineData("| S3.8 | Given an old quote, when the customer books, then it is refused | Urgent |", "is not '|")]
    [InlineData("| I13.1 | Given an old quote, when the customer books, then it is refused | High |", "is not '|")]
    [InlineData(GoodRow + "\n" + GoodRow, "more than once")]
    public Task BadCriteria_Fail(string rows, string reason) => AssertRefusedAsync(new Issue { Rows = rows }, reason);

    private async Task AssertRefusedAsync(Issue issue, string reason)
    {
        (int exitCode, string output) = await CheckAsync(issue);

        Assert.Contains(reason, output, StringComparison.Ordinal);
        Assert.Equal(1, exitCode);
    }

    private async Task<(int ExitCode, string Output)> CheckAsync(Issue issue)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        string body = $"### Acceptance criteria\r\n\r\n| No. | Given, when, then | If it fails |\r\n| --- | --- | --- |\r\n{issue.Rows}\r\n\r\n### Not included\r\n\r\n| Other | table |";
        await WriteAsync("issue.json", new { state = issue.State, body, labels = issue.Labels.Select(name => new { name }) });
        await WriteAsync("events.json", new object[]
        {
            Labelled("an-earlier-person", null, "2026-12-22T08:00:00Z"),
            Labelled(issue.Actor, issue.App, "2026-12-22T10:00:00Z"),
        });
        await WriteAsync("edited.json", new { data = new { repository = new { issue = new { lastEditedAt = issue.EditedAt } } } });
        string standIn = Path.Combine(_replies.FullName, "gh");
        await File.WriteAllTextAsync(standIn, StandIn, cancellationToken);

        ProcessStartInfo start = new("bash")
        {
            RedirectStandardOutput = true,
            ArgumentList = { "-c", "chmod +x \"$REPLIES/gh\" && PATH=\"$REPLIES:$PATH\" && exec \"$0\"", Path.Combine(Repo.Root, "scripts/check-spec.sh") },
            Environment =
            {
                ["REPLIES"] = _replies.FullName,
                ["PR_BODY"] = issue.Description,
                ["APPROVER"] = "owner",
                ["GH_REPO"] = "owner/bookings",
            },
        };
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("bash did not start.");
        string output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return (process.ExitCode, output);
    }

    private static object Labelled(string login, string? slug, string createdAt) => new
    {
        @event = "labeled",
        label = new { name = "spec-approved" },
        actor = new { login },
        performed_via_github_app = slug is null ? null : new { slug },
        created_at = createdAt,
    };

    private Task WriteAsync(string name, object reply) =>
        File.WriteAllTextAsync(Path.Combine(_replies.FullName, name), JsonSerializer.Serialize(reply), TestContext.Current.CancellationToken);

    private sealed record Issue
    {
        public string Description { get; init; } = "Closes #12";
        public string State { get; init; } = "open";
        public string[] Labels { get; init; } = ["spec-approved"];
        public string Actor { get; init; } = "owner";
        public string? App { get; init; }
        public string? EditedAt { get; init; }
        public string Rows { get; init; } = GoodRow;
    }
}
