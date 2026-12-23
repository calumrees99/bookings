using System.ComponentModel.DataAnnotations;

namespace Web;

/// <summary>Settings for holding times, from the "Holds" section.</summary>
public sealed class HoldOptions
{
    public const string Section = "Holds";

    /// <summary>How many holds one internet address may try in any hour. 20 is guess G8.</summary>
    [Range(1, int.MaxValue)]
    public int PerHour { get; set; } = 20;
}
