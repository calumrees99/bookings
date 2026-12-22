using System.Text.RegularExpressions;
using Xunit;

namespace ArchitectureTests;

public sealed partial class InfrastructureTests
{
    // CON-1
    [Fact]
    public void Dockerfiles_PinBaseImagesByDigest()
    {
        IEnumerable<string> offenders =
            from file in Repo.Files(".", "Dockerfile*")
            let stages = StageName().Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase)
            from line in File.ReadLines(file)
            let image = BaseImage().Match(line)
            where image.Success && !stages.Contains(image.Groups[1].Value) && !image.Groups[1].Value.Contains("@sha256:", StringComparison.Ordinal)
            select $"{Repo.Name(file)}: {line.Trim()}";

        Assert.Empty(offenders);
    }

    // IAC-4
    [Fact]
    public void Terraform_DoesNotHoldSecrets()
    {
        IEnumerable<string> offenders =
            from line in TerraformLines()
            where SecretArgument().IsMatch(line.Text) || SecretResource().IsMatch(line.Text)
            select $"{line.File}: {line.Text.Trim()}";

        Assert.Empty(offenders);
    }

    // IAC-6
    [Fact]
    public void Terraform_ResourceTypes_AreOnTheApprovedList()
    {
        HashSet<string> allowed = [.. File.ReadLines(Path.Combine(Repo.Root, "infra", "allowed-resource-types.txt")).Select(line => line.Trim())];
        IEnumerable<string> offenders =
            from line in TerraformLines()
            let resource = AzureResource().Match(line.Text)
            where resource.Success && !allowed.Contains(resource.Groups[1].Value)
            select $"{line.File}: {resource.Groups[1].Value}";

        Assert.Empty(offenders);
    }

    // NAM-4
    [Fact]
    public void Terraform_ResourceNames_ComeFromSharedLocals()
    {
        IEnumerable<string> offenders =
            from file in Repo.Files("infra", "*.tf")
            from block in AzureResourceBlock().Matches(File.ReadAllText(file))
            where LiteralName().IsMatch(block.Groups[2].Value)
            select $"{Repo.Name(file)}: {block.Groups[1].Value}";

        Assert.Empty(offenders);
    }

    private static IEnumerable<(string File, string Text)> TerraformLines() =>
        from file in Repo.Files("infra", "*.tf")
        from line in File.ReadLines(file)
        select (Repo.Name(file), line);

    [GeneratedRegex(@"^FROM\s+\S+.*\s+AS\s+(\S+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex StageName();

    [GeneratedRegex(@"^FROM\s+(?:--\S+\s+)*(\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex BaseImage();

    [GeneratedRegex(@"^\s*(?!\w*_wo(_version)?\s*=)\w*(password|secret|access_key|connection_string)\w*\s*=(?!\s*false\b)", RegexOptions.IgnoreCase)]
    private static partial Regex SecretArgument();

    [GeneratedRegex(@"^\s*resource\s+""(random_password|tls_private_key|azurerm_key_vault_secret)""")]
    private static partial Regex SecretResource();

    [GeneratedRegex(@"^\s*resource\s+""(azurerm_\w+)""")]
    private static partial Regex AzureResource();

    [GeneratedRegex(@"^resource\s+""(azurerm_\w+)""[^\n]*\{\n(.*?)^\}", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex AzureResourceBlock();

    [GeneratedRegex(@"^  name\s*=\s*""", RegexOptions.Multiline)]
    private static partial Regex LiteralName();
}
