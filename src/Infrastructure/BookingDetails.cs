using Domain;

namespace Infrastructure;

/// <summary>The details a customer gives to ask for a visit, each already checked by its Domain type.</summary>
public sealed record BookingDetails(
    PersonName Name,
    EmailAddress Email,
    PhoneNumber Phone,
    AddressLine Line1,
    AddressLine? Line2,
    AddressLine Town,
    MessageText? AccessNotes);
