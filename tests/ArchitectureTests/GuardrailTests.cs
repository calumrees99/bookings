using System.Text.Json;
using Xunit;

namespace ArchitectureTests;

public sealed class GuardrailTests
{
    private static readonly JsonElement Permissions =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo.Root, ".claude", "settings.json"))).RootElement.GetProperty("permissions");

    // I55.1
    [Fact]
    public void ClaudeSettings_AskBeforeNoEdit()
    {
        Assert.False(Permissions.TryGetProperty("ask", out _));
    }

    // I55.1
    [Theory]
    [InlineData("Bash(gh pr merge *)")]
    [InlineData("Bash(git push --force *)")]
    [InlineData("Bash(git push -f *)")]
    [InlineData("Bash(git commit --no-verify *)")]
    [InlineData("Bash(terraform apply *)")]
    [InlineData("Bash(terraform destroy *)")]
    [InlineData("Bash(terraform state *)")]
    [InlineData("Read(**/*.tfstate)")]
    [InlineData("Read(**/.env)")]
    public void ClaudeSettings_StillDeny(string rule)
    {
        Assert.Contains(rule, Permissions.GetProperty("deny").EnumerateArray().Select(entry => entry.GetString()));
    }

    // I55.2: each file that .claude/settings.json used to ask about.
    [Theory]
    [InlineData(".claude/settings.json")]
    [InlineData(".editorconfig")]
    [InlineData(".checkov.yaml")]
    [InlineData(".tflint.hcl")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData("BannedSymbols.txt")]
    [InlineData("CodeMetricsConfig.txt")]
    [InlineData("Directory.Build.props")]
    [InlineData("infra/allowed-resource-types.txt")]
    [InlineData("scripts/check.sh")]
    [InlineData("tests/ArchitectureTests/GuardrailTests.cs")]
    public void FormerlyAskedAbout_NeedsTheOwner(string path)
    {
        Assert.NotEmpty(CodeOwners.For(path));
    }

    // I55.3
    [Theory]
    [InlineData(".mcp.json")]
    [InlineData("src/Web/.mcp.json")]
    [InlineData(".claude/settings.local.json")]
    [InlineData(".claude/agents/reviewer.md")]
    [InlineData("src/Web/.claude/settings.json")]
    [InlineData("tests/UnitTests/.claude/commands/run.md")]
    public void ClaudeCodeSettings_InAnyFolder_NeedTheOwner(string path)
    {
        Assert.NotEmpty(CodeOwners.For(path));
    }

    // The matcher itself, so that a pass above means something.
    [Theory]
    [InlineData("README.md")]
    [InlineData("src/Web/Program.cs")]
    [InlineData("src/Web/claude.json")]
    [InlineData("tests/UnitTests/MoneyTests.cs")]
    public void OrdinaryFiles_DoNotNeedTheOwner(string path)
    {
        Assert.Empty(CodeOwners.For(path));
    }
}
