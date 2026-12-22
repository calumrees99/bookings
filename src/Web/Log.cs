namespace Web;

internal static partial class Log
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Booking {BookingId} viewed")]
    public static partial void BookingViewed(ILogger logger, Guid bookingId);
}
