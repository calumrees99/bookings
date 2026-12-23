namespace Infrastructure;

/// <summary>What happened to a booking request. <see cref="Booking"/> is set when it was requested, now or before.</summary>
public sealed record BookingResult(BookingOutcome Outcome, StoredBooking? Booking);
