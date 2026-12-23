using Domain;

namespace Web;

/// <summary>The week of free times to show, or null when there are none in the <paramref name="FurthestAheadDays"/>.</summary>
public sealed record QuoteWeek(FreeWeek? Week, int FurthestAheadDays);
