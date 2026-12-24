using Domain;
using Xunit;

namespace UnitTests;

public sealed class AccountPasswordTests
{
    // I97.6
    [Fact]
    public void Check_11Characters_IsTooShort() => Assert.Equal(PasswordProblem.TooShort, AccountPassword.Check(new string('k', 11)));

    // I97.6: whatever the capitals.
    [Theory]
    [InlineData("password1234")]
    [InlineData("PassWord1234")]
    [InlineData("qwerty123456")]
    public void Check_OnTheCommonList_IsCommon(string password) => Assert.Equal(PasswordProblem.Common, AccountPassword.Check(password));

    [Theory]
    [InlineData(12)]
    [InlineData(128)]
    public void Check_12To128Characters_IsAllowed(int length) =>
        Assert.Null(AccountPassword.Check(string.Concat(Enumerable.Range(0, length).Select(index => (char)('a' + (index * 7 % 26))))));

    [Fact]
    public void Check_129Characters_IsTooLong() => Assert.Equal(PasswordProblem.TooLong, AccountPassword.Check(new string('k', 129)));

    // An emoji is two UTF-16 units but one character, so twelve of them are enough.
    [Fact]
    public void Check_CountsCharacters_NotUtf16Units()
    {
        Assert.Null(AccountPassword.Check(string.Concat(Enumerable.Repeat("\U0001F511", 12))));
        Assert.Equal(PasswordProblem.TooShort, AccountPassword.Check(string.Concat(Enumerable.Repeat("\U0001F511", 11))));
    }

    [Fact]
    public void Check_Null_Throws() => Assert.Throws<ArgumentNullException>(() => AccountPassword.Check(null!));
}
