using System.Diagnostics;
using System.Text.Json;
using Xunit;

namespace ArchitectureTests;

/// <summary>Runs containers/claude/worker.sh with stand-ins for GitHub, Claude and Git, which reply from files.</summary>
public sealed class WorkerTests : IDisposable
{
    private const string Finished = """{"type":"result","subtype":"success","is_error":false,"num_turns":9,"result":"Needs a decision from @someone."}""";

    private const string BuildAfter = "### What is needed, and why\n\n**Build after** #41, #42. Issue #43 is only related.\n\n";

    private const string OwnPullRequest = """[{"isCrossRepository":false,"state":"OPEN","closedAt":null,"mergeable":"MERGEABLE","headRefOid":"abc"}]""";

    private const string GitHub = """
        #!/usr/bin/env bash
        issue() { # The reply for one issue, if the test wrote one, or else issue.json.
          if [[ "$*" =~ issues/([0-9]+) && -f "$REPLIES/issue-${BASH_REMATCH[1]}.json" ]]; then
            cat "$REPLIES/issue-${BASH_REMATCH[1]}.json"
          else
            cat "$REPLIES/issue.json"
          fi
        }
        case "$*" in
          *"-X PATCH"*)
            if [[ -f "$REPLIES/refuse-status" ]]; then echo 'HTTP 403: Resource not accessible' >&2; exit 1; fi
            [[ "$*" =~ issues/([0-9]+).*status=(.*) ]] && echo "status ${BASH_REMATCH[1]} ${BASH_REMATCH[2]}" >>"$REPLIES/timeline.txt"
            ;;
          *lastEditedAt*) cat "$REPLIES/edited.json" ;;
          *graphql*) [[ "$*" =~ number=([0-9]+) ]] && cat "$REPLIES/pulls-${BASH_REMATCH[1]}.json" ;;
          *labels=*) cat "$REPLIES/issues.json" ;;
          */events*) cat "$REPLIES/events.json" ;;
          */check-runs*) cat "$REPLIES/checks.json" ;;
          */comments*) echo "$*" >>"$REPLIES/comments.txt" && echo comment >>"$REPLIES/timeline.txt" ;;
          *pulls\?*) cat "$REPLIES/open.txt" ;;
          *--jq*) issue "$*" | jq -r .body ;;
          *) issue "$*" ;;
        esac
        """;

    private const string Claude = """
        #!/usr/bin/env bash
        if [[ "$1" == auth ]]; then cat "$REPLIES/auth.json"; exit; fi
        cat >>"$REPLIES/prompts.txt"
        echo run >>"$REPLIES/runs.txt"
        echo claude >>"$REPLIES/timeline.txt"
        cat "$REPLIES/outcome.json"
        """;

    private const string Git = """
        #!/usr/bin/env bash
        case "$1" in
          show) cat "$ROOT/scripts/check-spec.sh" ;;
          show-ref) exit 1 ;;
          checkout) echo "$*" >>"$REPLIES/checkouts.txt" ;;
        esac
        """;

    private readonly DirectoryInfo _replies = Directory.CreateTempSubdirectory("worker-");

    public WorkerTests()
    {
        Write("gh", GitHub);
        Write("claude", Claude);
        Write("git", Git);
        Write("auth.json", """{"loggedIn":true,"authMethod":"claude.ai"}""");
        Write("outcome.json", Finished);
        Write("open.txt", "1");
        WriteIssues("""{"number":12,"assignees":[]}""");
        WriteSpecification("owner", 1, null);
        WritePullRequests(12, "[]", "[]");
    }

    public void Dispose() => _replies.Delete(recursive: true);

    // I29.1
    [Fact]
    public async Task ApprovedIssue_IsStarted()
    {
        await LookAsync();

        Assert.Equal(1, Runs);
        Assert.Contains("claude/issue-12 origin/main", Read("checkouts.txt"), StringComparison.Ordinal);
    }

    // I29.2
    [Theory]
    [InlineData("someone-else", null)]
    [InlineData("owner", "2026-12-23T10:00:01Z")]
    public async Task InvalidApproval_IsNotStarted(string actor, string? editedAt)
    {
        WriteSpecification(actor, 1, editedAt);

        Assert.Contains("SPC-1", await LookAsync(), StringComparison.Ordinal);
        Assert.Equal(0, Runs);
    }

    // I29.3
    [Fact]
    public async Task Prompt_HoldsOnlyTheApprovedSpecification()
    {
        await LookAsync();

        string prompt = Read("prompts.txt");
        Assert.Contains("Given an old quote", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("a title from someone else", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("a comment from someone else", prompt, StringComparison.Ordinal);
    }

    // I29.4
    [Fact]
    public async Task AssignedIssue_IsLeftAlone()
    {
        WriteIssues("""{"number":12,"assignees":[{"login":"owner"}]}""");

        await LookAsync();

        Assert.Equal(0, Runs);
    }

    // I29.4. A pull request from a fork does not count, or a stranger could hold up the work.
    [Theory]
    [InlineData("false", 0)]
    [InlineData("true", 1)]
    public async Task PullRequestFromAnotherBranch_IsLeftAlone(string fork, int runs)
    {
        WritePullRequests(12, $$"""[{"headRefName":"feat/quotes","isCrossRepository":{{fork}}}]""", "[]");

        await LookAsync();

        Assert.Equal(runs, Runs);
    }

    // I29.5
    [Fact]
    public async Task SecondIssue_WaitsForTheFirst()
    {
        WriteIssues("""{"number":12,"assignees":[]}""", """{"number":13,"assignees":[]}""");
        WritePullRequests(13, "[]", "[]");
        await LookAsync();
        Assert.Equal(1, Runs);

        WritePullRequests(12, "[]", OwnPullRequest);
        WriteChecks("in_progress", null);
        await LookAsync();
        Assert.Equal(1, Runs);

        WriteChecks("completed", "success");
        await LookAsync();
        Assert.Equal(2, Runs);
        Assert.Contains("Build issue #13", Read("prompts.txt"), StringComparison.Ordinal);
    }

    // I29.6
    [Theory]
    [InlineData("""{"loggedIn":false,"authMethod":"none"}""")]
    [InlineData("""{"loggedIn":true,"authMethod":"api_key"}""")]
    public async Task NoClaudePlan_IsNotStartedOrCounted(string signIn)
    {
        Write("auth.json", signIn);

        Assert.Contains("not signed in with a Claude plan", await LookAsync(), StringComparison.Ordinal);
        Assert.Equal(0, Runs);
        Assert.Empty(Notes);
    }

    // I29.6
    [Fact]
    public async Task RefusedSignInOrPlanLimit_IsNotCounted()
    {
        Write("outcome.json", """{"type":"result","subtype":"success","is_error":true,"api_error_status":429}""");

        await LookAsync();

        Assert.Equal("0", (await File.ReadAllTextAsync(Assert.Single(Notes), TestContext.Current.CancellationToken)).Trim());
        Assert.Equal("", Read("comments.txt"));
    }

    // I29.7
    [Theory]
    [InlineData("MERGEABLE", "failure", "Standards (https://example.test/log)")]
    [InlineData("CONFLICTING", "success", "conflicts with main")]
    public async Task BrokenPullRequest_IsStartedAgain(string mergeable, string conclusion, string problem)
    {
        WritePullRequests(12, "[]", OwnPullRequest.Replace("MERGEABLE", mergeable, StringComparison.Ordinal));
        WriteChecks("completed", conclusion);

        await LookAsync();

        Assert.Equal(1, Runs);
        Assert.Contains(problem, Read("prompts.txt"), StringComparison.Ordinal);
    }

    // I29.8, I29.9, I29.10. Each look is a new process, as it is after a restart.
    [Fact]
    public async Task ThreeAttempts_ThenOneComment_UntilApprovedAgain()
    {
        WritePullRequests(12, "[]", OwnPullRequest);
        WriteChecks("completed", "failure");
        for (int look = 0; look < 6; look++)
        {
            await LookAsync();
        }

        Assert.Equal(3, Runs);
        Assert.Equal(1, Comments);
        Assert.Contains("Standards", Read("comments.txt"), StringComparison.Ordinal);

        WriteSpecification("owner", 2, null);
        await LookAsync();
        Assert.Equal(4, Runs);
    }

    // I29.8
    [Fact]
    public async Task ClaudeThatCannotFinish_SaysWhyOnce()
    {
        Write("open.txt", "0");

        await LookAsync();
        await LookAsync();

        Assert.Equal(1, Runs);
        Assert.Equal(1, Comments);
        Assert.Contains("Needs a decision from @ someone.", Read("comments.txt"), StringComparison.Ordinal);
    }

    // I57.1
    [Theory]
    [InlineData("open", null, "closed", "completed", "41")]
    [InlineData("closed", "completed", "open", null, "42")]
    public async Task EarlierIssueOpen_IsNotStartedOrCounted(string state41, string? reason41, string state42, string? reason42, string waitingFor)
    {
        WriteSpecification("owner", 1, null, BuildAfter);
        WriteIssue(41, state41, reason41);
        WriteIssue(42, state42, reason42);

        string output = await LookAsync();

        Assert.Equal(0, Runs);
        Assert.Empty(Notes);
        Assert.Contains($"Issue 12: waiting for issue #{waitingFor}", output, StringComparison.Ordinal);
    }

    // I57.2
    [Fact]
    public async Task EarlierIssuesCompleted_IsStarted()
    {
        WriteSpecification("owner", 1, null, BuildAfter);
        WriteIssue(41, "closed", "completed");
        WriteIssue(42, "closed", "completed");
        WriteIssue(43, "open", null);

        await LookAsync();

        Assert.Equal(1, Runs);
        Assert.Contains("Build issue #12", Read("prompts.txt"), StringComparison.Ordinal);
    }

    // I57.3
    [Fact]
    public async Task WaitingIssue_LetsALaterOneStart()
    {
        WriteIssues("""{"number":12,"assignees":[]}""", """{"number":13,"assignees":[]}""");
        WritePullRequests(13, "[]", "[]");
        WriteSpecification("owner", 1, null, BuildAfter, issue: 12);
        WriteIssue(41, "open", null);

        await LookAsync();

        Assert.Equal(1, Runs);
        Assert.Contains("Build issue #13", Read("prompts.txt"), StringComparison.Ordinal);
        Assert.DoesNotContain("Build issue #12", Read("prompts.txt"), StringComparison.Ordinal);
    }

    // I57.4
    [Fact]
    public async Task EarlierIssueNotPlanned_StillWaits()
    {
        WriteSpecification("owner", 1, null, BuildAfter);
        WriteIssue(41, "closed", "completed");
        WriteIssue(42, "closed", "not_planned");

        Assert.Contains("waiting for issue #42", await LookAsync(), StringComparison.Ordinal);
        Assert.Equal(0, Runs);
    }

    // I57.5
    [Fact]
    public async Task OtherIssuesMentioned_WithoutABuildAfterLine_DoNotWait()
    {
        WriteSpecification("owner", 1, null, "This follows #41. We could **Build after** #42, but need not.\n\n");
        WriteIssue(41, "open", null);
        WriteIssue(42, "open", null);

        await LookAsync();

        Assert.Equal(1, Runs);
    }

    // I80.1
    [Fact]
    public async Task StartedIssue_IsInProgress_BeforeClaudeStarts()
    {
        await LookAsync();

        Assert.Equal(["status 12 In progress", "claude"], Timeline);
    }

    // I80.2
    [Theory]
    [InlineData("assigned")]
    [InlineData("waiting")]
    [InlineData("checks running")]
    [InlineData("not signed in")]
    public async Task IssueNotStarted_KeepsItsStatus(string reason)
    {
        switch (reason)
        {
            case "assigned":
                WriteIssues("""{"number":12,"assignees":[{"login":"owner"}]}""");
                break;
            case "waiting":
                WriteSpecification("owner", 1, null, BuildAfter);
                WriteIssue(41, "open", null);
                break;
            case "checks running":
                WritePullRequests(12, "[]", OwnPullRequest);
                WriteChecks("in_progress", null);
                break;
            default:
                Write("auth.json", """{"loggedIn":false,"authMethod":"none"}""");
                break;
        }

        await LookAsync();

        Assert.Empty(Timeline);
    }

    // I80.3
    [Fact]
    public async Task RefusedStatus_IsLogged_AndTheBuildCarriesOn()
    {
        Write("refuse-status", "");

        string output = await LookAsync();

        Assert.Contains("Issue 12: GitHub refused to set its status to \"In progress\". HTTP 403", output, StringComparison.Ordinal);
        Assert.Equal(1, Runs);
    }

    // I80.4
    [Theory]
    [InlineData("MERGEABLE", "failure")]
    [InlineData("CONFLICTING", "success")]
    public async Task IssueWithAPullRequest_StaysInReview(string mergeable, string conclusion)
    {
        WritePullRequests(12, "[]", OwnPullRequest.Replace("MERGEABLE", mergeable, StringComparison.Ordinal));
        WriteChecks("completed", conclusion);

        await LookAsync();

        Assert.Equal(["claude"], Timeline);
    }

    // I80.5
    [Fact]
    public async Task GivingUp_MovesTheIssueToBacklog()
    {
        Write("open.txt", "0");

        await LookAsync();

        Assert.Equal(["status 12 In progress", "claude", "comment", "status 12 Backlog"], Timeline);
    }

    // I80.5
    [Fact]
    public async Task GivingUpAfterThreeAttempts_MovesTheIssueToBacklog()
    {
        WritePullRequests(12, "[]", OwnPullRequest);
        WriteChecks("completed", "failure");
        for (int look = 0; look < 4; look++)
        {
            await LookAsync();
        }

        Assert.Equal(["claude", "claude", "claude", "comment", "status 12 Backlog"], Timeline);
    }

    private int Runs => Read("runs.txt").Count(character => character == '\n');

    private int Comments => Read("comments.txt").Split("The worker stopped").Length - 1;

    private string[] Timeline => Read("timeline.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private string[] Notes => Directory.GetFiles(Path.Combine(_replies.FullName, "notes"));

    private async Task<string> LookAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        ProcessStartInfo start = new("bash")
        {
            RedirectStandardOutput = true,
            WorkingDirectory = _replies.FullName,
            ArgumentList =
            {
                "-c", "chmod +x gh claude git && PATH=\"$REPLIES:$PATH\" && exec bash \"$0\" once",
                Path.Combine(Repo.Root, "containers/claude/worker.sh"),
            },
            Environment =
            {
                ["REPLIES"] = _replies.FullName,
                ["ROOT"] = Repo.Root,
                ["NOTES"] = Path.Combine(_replies.FullName, "notes"),
                ["REPOSITORY"] = "owner/bookings",
            },
        };
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("bash did not start.");
        string output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        Assert.Equal(0, process.ExitCode);
        return output;
    }

    private void WriteIssues(params string[] issues) => Write("issues.json", $"[{string.Join(',', issues)}]");

    private void WritePullRequests(int issue, string linked, string own) => Write($"pulls-{issue}.json", $$"""
        {"data": {"repository": {"issue": {"closedByPullRequestsReferences": {"nodes": {{linked}} } }, "pullRequests": {"nodes": {{own}} } } } }
        """);

    private void WriteChecks(string status, string? conclusion) => Write("checks.json", JsonSerializer.Serialize(new
    {
        check_runs = new[] { new { id = 1, name = "Standards", status, conclusion, details_url = "https://example.test/log" } },
    }));

    private void WriteIssue(int issue, string state, string? reason) =>
        Write($"issue-{issue}.json", JsonSerializer.Serialize(new { state, state_reason = reason }));

    private void WriteSpecification(string actor, int approval, string? editedAt, string before = "", int? issue = null)
    {
        string body = before + "### Acceptance criteria\n\n| S3.8 | Given an old quote, when the customer books, then they are asked to recalculate | High |";
        Write(issue is null ? "issue.json" : $"issue-{issue}.json", JsonSerializer.Serialize(new
        {
            state = "open",
            title = "a title from someone else",
            body,
            comments = "a comment from someone else",
            labels = new[] { new { name = "spec-approved" } },
        }));
        Write("events.json", JsonSerializer.Serialize(new[]
        {
            new { id = approval, @event = "labeled", label = new { name = "spec-approved" }, actor = new { login = actor }, created_at = "2026-12-23T10:00:00Z" },
        }));
        Write("edited.json", JsonSerializer.Serialize(new { data = new { repository = new { issue = new { lastEditedAt = editedAt } } } }));
    }

    private void Write(string name, string content) => File.WriteAllText(Path.Combine(_replies.FullName, name), content);

    private string Read(string name)
    {
        string path = Path.Combine(_replies.FullName, name);
        return File.Exists(path) ? File.ReadAllText(path) : "";
    }
}
