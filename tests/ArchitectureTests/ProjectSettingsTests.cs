using System.Xml.Linq;
using Xunit;

namespace ArchitectureTests;

/// <summary>
/// Warnings, analysis, nullable checks and package audits are set once, in the root Directory.Build.props, which needs
/// the owner's approval to change. A project file below it must not set them again, because it could set them lower.
/// </summary>
public sealed class ProjectSettingsTests
{
    private static readonly HashSet<string> Settings = new(StringComparer.OrdinalIgnoreCase)
    {
        "NoWarn", "WarningsNotAsErrors", "TreatWarningsAsErrors", "WarningLevel", "MSBuildWarningsAsMessages",
        "MSBuildTreatWarningsAsErrors", "CodeAnalysisTreatWarningsAsErrors", "Nullable", "RunAnalyzers",
        "RunAnalyzersDuringBuild", "EnableNETAnalyzers", "EnforceCodeStyleInBuild", "CodeAnalysisRuleSet",
        "GenerateDocumentationFile", "MeziantouAnalysisMode", "NuGetAudit", "NuGetAuditMode", "NuGetAuditLevel",
        "NuGetAuditSuppress",
    };

    // I55.4
    [Fact]
    public void ProjectFiles_DoNotChangeChecks()
    {
        IEnumerable<string> offenders =
            from file in Repo.Files("src", "*").Concat(Repo.Files("tests", "*"))
            where Path.GetExtension(file) is ".csproj" or ".props" or ".targets"
            from setting in ChecksChangedBy(File.ReadAllText(file))
            select $"{Repo.Name(file)}: {setting}";

        Assert.Empty(offenders);
    }

    // I55.4
    [Theory]
    [InlineData("<Project><PropertyGroup><NoWarn>$(NoWarn);CA1062</NoWarn></PropertyGroup></Project>", "NoWarn")]
    [InlineData("<Project><PropertyGroup><TreatWarningsAsErrors>false</TreatWarningsAsErrors></PropertyGroup></Project>", "TreatWarningsAsErrors")]
    [InlineData("<Project><PropertyGroup><WarningLevel>0</WarningLevel></PropertyGroup></Project>", "WarningLevel")]
    [InlineData("<Project><PropertyGroup><Nullable>disable</Nullable></PropertyGroup></Project>", "Nullable")]
    [InlineData("<Project><PropertyGroup><AnalysisLevel>none</AnalysisLevel></PropertyGroup></Project>", "AnalysisLevel")]
    [InlineData("<Project><PropertyGroup><AnalysisModeSecurity>None</AnalysisModeSecurity></PropertyGroup></Project>", "AnalysisModeSecurity")]
    [InlineData("<Project><PropertyGroup><RunAnalyzers>false</RunAnalyzers></PropertyGroup></Project>", "RunAnalyzers")]
    [InlineData("<Project><PropertyGroup><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>", "NuGetAudit")]
    [InlineData("<Project><ItemGroup><NuGetAuditSuppress Include=\"https://example.com/advisory\" /></ItemGroup></Project>", "NuGetAuditSuppress")]
    [InlineData("<Project><ItemGroup><PackageReference Include=\"A\" NoWarn=\"NU1903\" /></ItemGroup></Project>", "NoWarn")]
    [InlineData("<Project><ItemGroup><PackageReference Include=\"A\"><NoWarn>NU1904</NoWarn></PackageReference></ItemGroup></Project>", "NoWarn")]
    public void SettingThatLowersACheck_IsFound(string project, string setting)
    {
        Assert.Equal([setting], ChecksChangedBy(project));
    }

    // I55.4
    [Fact]
    public void OrdinaryProject_IsNotFlagged()
    {
        const string project = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="xunit.v3" />
                <ProjectReference Include="../../src/Domain/Domain.csproj" />
              </ItemGroup>
            </Project>
            """;

        Assert.Empty(ChecksChangedBy(project));
    }

    private static IEnumerable<string> ChecksChangedBy(string project) =>
        from element in XDocument.Parse(project).Descendants()
        from name in element.Attributes().Select(attribute => attribute.Name.LocalName).Prepend(element.Name.LocalName)
        where Settings.Contains(name) || name.StartsWith("AnalysisLevel", StringComparison.OrdinalIgnoreCase) || name.StartsWith("AnalysisMode", StringComparison.OrdinalIgnoreCase)
        select name;
}
