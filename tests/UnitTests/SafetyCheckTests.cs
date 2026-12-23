using Domain;
using Xunit;

namespace UnitTests;

public sealed class SafetyCheckTests
{
    // S2.1
    [Fact]
    public void Assess_EachDangerSignAlone_IsDanger()
    {
        Assert.Equal(7, SafetyCheck.DangerSigns.Count);
        Assert.All(SafetyCheck.DangerSigns, sign => Assert.Equal(SafetyResult.Danger, SafetyCheck.Assess([sign], noneApply: false)));
    }

    // I32.2, and an answer the form does not offer, which must not count as safe.
    [Theory]
    [InlineData("Exposed wires", true)]
    [InlineData("Not on the list", true)]
    [InlineData("Not on the list", false)]
    public void Assess_AnythingTicked_IsDanger(string sign, bool noneApply) =>
        Assert.Equal(SafetyResult.Danger, SafetyCheck.Assess([sign], noneApply));

    // S2.3, I32.3
    [Theory]
    [InlineData(false, SafetyResult.Unanswered)]
    [InlineData(true, SafetyResult.Clear)]
    public void Assess_NoDangerSigns_NeedsNoneApply(bool noneApply, SafetyResult expected) =>
        Assert.Equal(expected, SafetyCheck.Assess([], noneApply));
}
