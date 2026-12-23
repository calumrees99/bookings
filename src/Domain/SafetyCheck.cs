namespace Domain;

/// <summary>The questions that come before any quote. A qualified electrician must approve the list before real use.</summary>
public static class SafetyCheck
{
    public static IReadOnlyList<string> DangerSigns { get; } =
    [
        "A burning smell",
        "Sparks or scorch marks",
        "A buzzing noise",
        "An electric shock",
        "Water near electrics",
        "Exposed wires",
        "A total loss of power",
    ];

    /// <summary>Anything ticked counts as danger, even beside "none apply" or if it is not on the list.</summary>
    public static SafetyResult Assess(IReadOnlyCollection<string> ticked, bool noneApply)
    {
        ArgumentNullException.ThrowIfNull(ticked);
        if (ticked.Count > 0)
        {
            return SafetyResult.Danger;
        }

        return noneApply ? SafetyResult.Clear : SafetyResult.Unanswered;
    }
}
