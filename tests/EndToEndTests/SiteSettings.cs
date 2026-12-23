using Microsoft.Extensions.Configuration;

namespace EndToEndTests;

/// <summary>What scripts/test-image.sh tells the tests, through ENDTOEND_SITE and ENDTOEND_RESULTS.</summary>
public sealed class SiteSettings
{
    /// <summary>The address of the running website, such as http://127.0.0.1:49153.</summary>
    public Uri? Site { get; init; }

    /// <summary>The folder for the screenshots of failed tests.</summary>
    public string Results { get; init; } = Path.Combine(Path.GetTempPath(), "end-to-end");

    public static SiteSettings Read() =>
        new ConfigurationBuilder().AddEnvironmentVariables("ENDTOEND_").Build().Get<SiteSettings>() ?? new SiteSettings();
}
