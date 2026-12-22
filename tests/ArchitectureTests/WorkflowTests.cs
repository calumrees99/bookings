using Xunit;
using YamlDotNet.RepresentationModel;

namespace ArchitectureTests;

public sealed class WorkflowTests
{
    // GHA-6
    [Fact]
    public void Jobs_SetATimeout()
    {
        IEnumerable<string> offenders =
            from workflow in Workflows()
            from job in Map(workflow.Root, "jobs").Children
            where !Has(job.Value, "timeout-minutes") && !Has(job.Value, "uses")
            select $"{workflow.Name}: {job.Key}";

        Assert.Empty(offenders);
    }

    // GHA-4 and GHA-8
    [Theory]
    [InlineData("creds:")]
    [InlineData("client-secret")]
    [InlineData("ARM_CLIENT_SECRET")]
    [InlineData("ARM_ACCESS_KEY")]
    public void Workflows_DoNotUseStoredAzureSecrets(string forbidden)
    {
        Assert.All(Workflows(), workflow => Assert.DoesNotContain(forbidden, workflow.Text, StringComparison.OrdinalIgnoreCase));
    }

    // GHA-8
    [Fact]
    public void Workflows_DoNotUploadTerraformPlansOrState()
    {
        IEnumerable<string> offenders =
            from workflow in Workflows()
            from job in Map(workflow.Root, "jobs").Children
            where Has(job.Value, "steps")
            from step in ((YamlSequenceNode)((YamlMappingNode)job.Value).Children["steps"]).OfType<YamlMappingNode>()
            where Has(step, "uses") && step.Children["uses"].ToString().Contains("upload-artifact", StringComparison.Ordinal)
            let path = Map(step, "with").Children.TryGetValue("path", out YamlNode? value) ? value.ToString() : ""
            where path.Contains("tfplan", StringComparison.OrdinalIgnoreCase)
                || path.Contains("tfstate", StringComparison.OrdinalIgnoreCase)
                || path.Contains("infra", StringComparison.OrdinalIgnoreCase)
            select $"{workflow.Name}: {path}";

        Assert.Empty(offenders);
    }

    private static List<Workflow> Workflows() =>
        [.. Repo.Files(".github/workflows", "*.yml").Concat(Repo.Files(".github/workflows", "*.yaml")).Select(Parse)];

    private static Workflow Parse(string file)
    {
        string text = File.ReadAllText(file);
        YamlStream yaml = [];
        using StringReader reader = new(text);
        yaml.Load(reader);
        return new Workflow(Repo.Name(file), text, (YamlMappingNode)yaml.Documents[0].RootNode);
    }

    private static bool Has(YamlNode node, string key) => ((YamlMappingNode)node).Children.ContainsKey(key);

    private static YamlMappingNode Map(YamlMappingNode node, string key) =>
        node.Children.TryGetValue(key, out YamlNode? value) ? (YamlMappingNode)value : [];

    private sealed record Workflow(string Name, string Text, YamlMappingNode Root);
}
