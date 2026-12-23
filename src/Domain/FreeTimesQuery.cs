namespace Domain;

/// <summary>Everything the free time rules need: a visit of a length at the customer's place, and the diary around it.</summary>
public sealed record FreeTimesQuery(
    TimeSpan VisitLength,
    string Place,
    TimeProvider Clock,
    DiarySettings Settings,
    IReadOnlyList<DiaryEntry> Diary,
    IDriveTimes Drives);
