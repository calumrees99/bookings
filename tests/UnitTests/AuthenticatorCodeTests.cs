using System.Globalization;
using System.Text;
using Domain;
using Xunit;

namespace UnitTests;

public sealed class AuthenticatorCodeTests
{
    // The SHA-1 key from RFC 6238 appendix B: the ASCII digits 1 to 0, twice.
    private static readonly byte[] RfcKey = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("1234567890", 2)));

    private static readonly DateTimeOffset Now = new(2027, 1, 7, 10, 0, 15, TimeSpan.Zero);

    // I97.1: every SHA-1 row of the table in RFC 6238 appendix B, which gives eight digits.
    [Theory]
    [InlineData(59L, "94287082")]
    [InlineData(1111111109L, "07081804")]
    [InlineData(1111111111L, "14050471")]
    [InlineData(1234567890L, "89005924")]
    [InlineData(2000000000L, "69279037")]
    [InlineData(20000000000L, "65353130")]
    public void At_RfcTestValues_MatchExactly(long seconds, string expected)
    {
        DateTimeOffset time = DateTimeOffset.FromUnixTimeSeconds(seconds);

        Assert.Equal(expected, AuthenticatorCode.At(RfcKey, time, digits: 8));
        Assert.Equal(expected[^6..], AuthenticatorCode.At(RfcKey, time));
    }

    // I97.1
    [Theory]
    [InlineData(5)]
    [InlineData(9)]
    public void At_DigitsOutsideTheRfc_AreRefused(int digits) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => AuthenticatorCode.At(RfcKey, Now, digits));

    [Theory]
    [InlineData(-30)]
    [InlineData(0)]
    [InlineData(30)]
    public void Matches_TheCodeForNowOrTheStepEitherSide_IsTrue(int offsetSeconds)
    {
        string code = AuthenticatorCode.At(RfcKey, Now.AddSeconds(offsetSeconds));

        Assert.True(AuthenticatorCode.Matches(RfcKey, code, Now));
    }

    [Fact]
    public void Matches_WithSpaceInTheMiddle_IsTrue()
    {
        string code = AuthenticatorCode.At(RfcKey, Now);

        Assert.True(AuthenticatorCode.Matches(RfcKey, $" {code[..3]} {code[3..]} ", Now));
    }

    [Theory]
    [InlineData(-60)]
    [InlineData(60)]
    public void Matches_TheCodeTwoStepsAway_IsFalse(int offsetSeconds)
    {
        string code = AuthenticatorCode.At(RfcKey, Now.AddSeconds(offsetSeconds));

        Assert.False(AuthenticatorCode.Matches(RfcKey, code, Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12345a")]
    [InlineData("١٢٣٤٥٦")]
    public void Matches_NotSixDigits_IsFalse(string? code) => Assert.False(AuthenticatorCode.Matches(RfcKey, code, Now));

    [Fact]
    public void Matches_ACodeOneAwayFromTheRightOne_IsFalse()
    {
        int right = int.Parse(AuthenticatorCode.At(RfcKey, Now), CultureInfo.InvariantCulture);
        string wrong = ((right + 1) % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

        Assert.False(AuthenticatorCode.Matches(RfcKey, wrong, Now));
    }
}
