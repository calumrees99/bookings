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

    [LoggerMessage(EventId = 9, Level = LogLevel.Information, Message = "Booking {BookingId} requested for estimate {EstimateId}")]
    public static partial void BookingRequested(ILogger logger, Guid bookingId, Guid estimateId);

    [LoggerMessage(EventId = 10, Level = LogLevel.Information, Message = "Booking {BookingId} shown again, because estimate {EstimateId} already made it")]
    public static partial void BookingRepeated(ILogger logger, Guid bookingId, Guid estimateId);

    [LoggerMessage(EventId = 11, Level = LogLevel.Information, Message = "Booking not made for estimate {EstimateId}, because {Outcome}")]
    public static partial void BookingRefused(ILogger logger, Guid estimateId, Infrastructure.BookingOutcome outcome);

    [LoggerMessage(EventId = 12, Level = LogLevel.Information, Message = "Booking not made for estimate {EstimateId}, because its internet address sent too many")]
    public static partial void BookingLimited(ILogger logger, Guid estimateId);

    [LoggerMessage(EventId = 13, Level = LogLevel.Information, Message = "{Count} internet addresses of booking requests deleted")]
    public static partial void SendersDeleted(ILogger logger, int count);

    [LoggerMessage(EventId = 14, Level = LogLevel.Warning, Message = "Internet addresses of booking requests not deleted, and will be tried again")]
    public static partial void SendersNotDeleted(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 15, Level = LogLevel.Information, Message = "Message {MessageId} ({Code}) for booking {BookingId} sent, and marked as sent: {Marked}")]
    public static partial void MessageSent(ILogger logger, Guid messageId, Infrastructure.MessageCode code, Guid bookingId, bool marked);

    [LoggerMessage(EventId = 16, Level = LogLevel.Warning, Message = "Message {MessageId} ({Code}) for booking {BookingId} not sent, because of {Reason}. It stays waiting")]
    public static partial void MessageNotSent(ILogger logger, Guid messageId, Infrastructure.MessageCode code, Guid bookingId, string reason);

    [LoggerMessage(EventId = 17, Level = LogLevel.Warning, Message = "Waiting messages not checked, because of {Reason}, and will be checked again")]
    public static partial void MessagesNotChecked(ILogger logger, string reason);
}
