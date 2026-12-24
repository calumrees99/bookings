using Domain;
using Xunit;

namespace UnitTests;

public sealed class AuthenticatorKeyTests
{
    // RFC 4648 section 10 gives "foobar" as "MZXW6YTBOI". Twenty bytes of it make 32 letters.
    private const string FoobarLetters = "MZXW6YTBOJTG633CMFZGM33PMJQXEZTP";

    [Fact]
    public void New_Is20RandomBytes_In32Letters()
    {
        AuthenticatorKey first = AuthenticatorKey.New();
        AuthenticatorKey second = AuthenticatorKey.New();

        Assert.Equal(AuthenticatorKey.Bytes, first.Value.Length);
        Assert.Matches("^[A-Z2-7]{32}$", first.Text);
        Assert.NotEqual(first.Text, second.Text);
    }

    [Fact]
    public void Text_IsRfc4648Base32()
    {
        AuthenticatorKey key = AuthenticatorKey.FromText(FoobarLetters)!;

        Assert.Equal("foobarfoobarfoobarfo"u8.ToArray(), key.Value.ToArray());
        Assert.Equal(FoobarLetters, key.Text);
    }

    [Fact]
    public void FromText_IgnoresSpacesAndCapitals()
    {
        AuthenticatorKey key = AuthenticatorKey.New();
        string typed = string.Join(' ', key.Text.ToLowerInvariant().Chunk(4).Select(letters => new string(letters)));

        Assert.Equal(key.Text, AuthenticatorKey.FromText(typed)?.Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("MZXW6YTBOJTG633CMFZGM33PMJQXEZT")]
    [InlineData("MZXW6YTBOJTG633CMFZGM33PMJQXEZTPA")]
    [InlineData("MZXW6YTBOJTG633CMFZGM33PMJQXEZT1")]
    public void FromText_Not32Base32Letters_IsNull(string? text) => Assert.Null(AuthenticatorKey.FromText(text));

    [Fact]
    public void AddressFor_IsAnOtpauthAddress_WithTheSettingsOfTheCodes()
    {
        AuthenticatorKey key = AuthenticatorKey.FromText(FoobarLetters)!;

        Assert.Equal(
            $"otpauth://totp/Example%20Electrical:owner%40example.com?secret={FoobarLetters}&issuer=Example%20Electrical&algorithm=SHA1&digits=6&period=30",
            key.AddressFor("Example Electrical", "owner@example.com"));
    }
}
