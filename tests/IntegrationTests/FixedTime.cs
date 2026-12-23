namespace IntegrationTests;

/// <summary>A clock that always says the same time, so that a test can check the time an app stored.</summary>
public sealed class FixedTime(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
}
