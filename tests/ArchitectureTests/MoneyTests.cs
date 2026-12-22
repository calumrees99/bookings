using Domain;
using Xunit;

namespace ArchitectureTests;

public sealed class MoneyTests
{
    private static readonly string[] MoneyWords = ["price", "cost", "amount", "total", "rate", "fee", "deposit"];

    // APP-8
    [Fact]
    public void Domain_MoneyProperties_UseTheMoneyType()
    {
        IEnumerable<string> offenders =
            from type in typeof(Money).Assembly.GetTypes()
            from property in type.GetProperties()
            where property.PropertyType == typeof(decimal) || property.PropertyType == typeof(double) || property.PropertyType == typeof(float)
            where MoneyWords.Any(word => property.Name.Contains(word, StringComparison.OrdinalIgnoreCase))
            select $"{type.Name}.{property.Name}";

        Assert.Empty(offenders);
    }
}
