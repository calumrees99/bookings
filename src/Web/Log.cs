namespace Web;

internal static partial class Log
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Booking {BookingId} viewed")]
    public static partial void BookingViewed(ILogger logger, Guid bookingId);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Enquiry {EnquiryId} received")]
    public static partial void EnquiryReceived(ILogger logger, Guid enquiryId);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "Enquiry not stored, because its hidden trap field was filled in")]
    public static partial void EnquiryTrapped(ILogger logger);

    [LoggerMessage(EventId = 4, Level = LogLevel.Information, Message = "Enquiry not stored, because its internet address sent too many")]
    public static partial void EnquiryLimited(ILogger logger);

    [LoggerMessage(EventId = 5, Level = LogLevel.Information, Message = "Estimate {EstimateId} saved")]
    public static partial void EstimateSaved(ILogger logger, Guid estimateId);

    [LoggerMessage(EventId = 6, Level = LogLevel.Information, Message = "Hold {HoldId} made for estimate {EstimateId}")]
    public static partial void HoldMade(ILogger logger, Guid holdId, Guid estimateId);

    [LoggerMessage(EventId = 7, Level = LogLevel.Information, Message = "Hold not made for estimate {EstimateId}, because the time is not free")]
    public static partial void HoldRefused(ILogger logger, Guid estimateId);

    [LoggerMessage(EventId = 8, Level = LogLevel.Information, Message = "Hold not made for estimate {EstimateId}, because its internet address sent too many")]
    public static partial void HoldLimited(ILogger logger, Guid estimateId);
}
