using System.ComponentModel.DataAnnotations;

namespace Infrastructure;

public sealed class BusinessSettings
{
    public int Id { get; init; }

    [MaxLength(100)]
    public required string BusinessName { get; set; }

    /// <summary>As visitors see it, such as "07700 900000".</summary>
    [MaxLength(20)]
    public required string Phone { get; set; }

    /// <summary>Where drives start, in standard form, such as "ZZ1 1AA".</summary>
    [MaxLength(8)]
    public required string BasePostcode { get; set; }

    /// <summary>When true, estimates include VAT and say so.</summary>
    public bool VatRegistered { get; set; }
}
