using Domain;
using Xunit;

namespace UnitTests;

public sealed class RecoveryCodesTests
{
    [Fact]
    public void New_IsTenDifferentCodes_InTwoHalves()
    {
        IReadOnlyList<string> codes = RecoveryCodes.New();

        Assert.Equal(RecoveryCodes.Count, codes.Count);
        Assert.All(codes, code => Assert.Matches("^[a-hjkmnp-z2-7]{5}-[a-hjkmnp-z2-7]{5}$", code));
        Assert.Equal(codes.Count, codes.Distinct(StringComparer.Ordinal).Count());
    }
}
