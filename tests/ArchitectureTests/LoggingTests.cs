using System.Reflection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ArchitectureTests;

public sealed class LoggingTests
{
    private static readonly string[] PersonalData =
        ["email", "phone", "mobile", "address", "postcode", "firstname", "lastname", "fullname", "customername", "password", "token"];

    // SEC-7: CA1848 sends all logging through LoggerMessage methods, so checking their parameters is enough.
    [Fact]
    public void LogMethods_DoNotTakePersonalData()
    {
        IEnumerable<string> offenders =
            from assembly in new[] { typeof(Program).Assembly, typeof(Infrastructure.AppDbContext).Assembly }
            from type in assembly.GetTypes()
            from method in type.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            where method.GetCustomAttribute<LoggerMessageAttribute>() is not null
            from parameter in method.GetParameters()
            where PersonalData.Any(word => parameter.Name!.Contains(word, StringComparison.OrdinalIgnoreCase))
            select $"{type.Name}.{method.Name}({parameter.Name})";

        Assert.Empty(offenders);
    }
}
