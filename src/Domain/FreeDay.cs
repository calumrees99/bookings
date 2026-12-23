namespace Domain;

/// <summary>A day with at least one free start, and its starts in UK time, earliest first.</summary>
public sealed record FreeDay(DateOnly Date, IReadOnlyList<TimeOnly> Starts);
