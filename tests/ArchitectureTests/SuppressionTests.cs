using System.Text.RegularExpressions;
using Xunit;

namespace ArchitectureTests;

public sealed partial class SuppressionTests
{
    // APP-10
    [Fact]
    public void Suppressions_GiveAReason()
    {
        IEnumerable<string> offenders =
            from file in Repo.Files("src", "*.cs").Concat(Repo.Files("tests", "*.cs"))
            where !file.Contains("Migrations", StringComparison.Ordinal) && !file.EndsWith("SuppressionTests.cs", StringComparison.Ordinal)
            from line in File.ReadLines(file)
            where PragmaWithoutReason().IsMatch(line) || (line.Contains("SuppressMessage(", StringComparison.Ordinal) && !line.Contains("Justification = \"", StringComparison.Ordinal))
            select $"{Repo.Name(file)}: {line.Trim()}";

        Assert.Empty(offenders);
    }

    // APP-10
    [Fact]
    public void CheckovSkips_GiveAReason()
    {
        IEnumerable<string> offenders =
            from file in Repo.Files("infra", "*.tf").Concat(Repo.Files(".", "Dockerfile*"))
            from line in File.ReadLines(file)
            where CheckovSkipWithoutReason().IsMatch(line)
            select $"{Repo.Name(file)}: {line.Trim()}";

        Assert.Empty(offenders);
    }

    // TST-5
    [Fact]
    public void Tests_AreNotSkipped()
    {
        IEnumerable<string> offenders =
            from file in Repo.Files("tests", "*.cs")
            where !file.EndsWith("SuppressionTests.cs", StringComparison.Ordinal)
            from line in File.ReadLines(file)
            where SkippedTest().IsMatch(line)
            select $"{Repo.Name(file)}: {line.Trim()}";

        Assert.Empty(offenders);
    }

    [GeneratedRegex(@"^\s*#pragma warning disable(?!.*//\s*\S)")]
    private static partial Regex PragmaWithoutReason();

    [GeneratedRegex(@"checkov:skip=\w+\s*(:\s*)?$")]
    private static partial Regex CheckovSkipWithoutReason();

    [GeneratedRegex(@"\[(Fact|Theory|InlineData)\b.*\b(Skip|Explicit)\w*\s*=")]
    private static partial Regex SkippedTest();
}
