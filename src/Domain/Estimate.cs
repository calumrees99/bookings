namespace Domain;

public sealed record Estimate(Money Low, Money High, TimeSpan Visit);
