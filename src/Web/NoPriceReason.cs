namespace Web;

/// <summary>Why a quote led to the enquiry form instead of a price. Sent back by the browser as its name.</summary>
public enum NoPriceReason
{
    UnitsOutOfRange,
    BathOrShowerRoom,
    OutsideServiceArea,
    UnknownPostcode,
}
