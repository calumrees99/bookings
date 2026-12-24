using System.Xml.Linq;
using Xunit;

namespace ArchitectureTests;

public sealed class LayerTests
{
    // APP-6
    [Theory]
    [InlineData("Domain", "")]
    [InlineData("Infrastructure", "Domain")]
    [InlineData("Web", "Domain,Infrastructure")]
    public void Project_References_OnlyAllowedLayers(string project, string allowed)
    {
        XDocument file = Load(project);
        IEnumerable<string> references = file.Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value.Replace('\\', '/')));

        Assert.Empty(references.Except(allowed.Split(',')));
    }

    // APP-6
    [Fact]
    public void Domain_HasNoPackages()
    {
        Assert.Empty(Load("Domain").Descendants("PackageReference"));
        Assert.Empty(Load("Domain").Descendants("FrameworkReference"));
    }

    // I111: the end-to-end tests are given only the address of a running website, so they cannot lean on its code.
    [Fact]
    public void EndToEndTests_ReferenceNoProject()
    {
        XDocument file = XDocument.Load(Path.Combine(Repo.Root, "tests", "EndToEndTests", "EndToEndTests.csproj"));

        Assert.Empty(file.Descendants("ProjectReference"));
    }

    // TST-4
    [Fact]
    public void Tests_DoNotUseInMemoryDatabase()
    {
        string packages = File.ReadAllText(Path.Combine(Repo.Root, "Directory.Packages.props"));

        Assert.DoesNotContain("EntityFrameworkCore.InMemory", packages, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("EntityFrameworkCore.Sqlite", packages, StringComparison.OrdinalIgnoreCase);
    }

    private static XDocument Load(string project) =>
        XDocument.Load(Path.Combine(Repo.Root, "src", project, $"{project}.csproj"));
}
