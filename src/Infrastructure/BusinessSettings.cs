using System.ComponentModel.DataAnnotations;
using Domain;

namespace Infrastructure;

public sealed class BusinessSettings
{
    public int Id { get; init; }

    [MaxLength(100)]
    public required string BusinessName { get; set; }

    /// <summary>As visitors see it, such as "07700 900000".</summary>
    [MaxLength(20)]
    public required string Phone { get; set; }

    /// <summary>Where emails for the electrician go, such as a new booking request.</summary>
    [MaxLength(EmailAddress.MostCharacters)]
    public string ElectricianEmail { get; set; } = "electrician@example.com";

    /// <summary>Where drives start, in standard form, such as "ZZ1 1AA".</summary>
    [MaxLength(8)]
    public required string BasePostcode { get; set; }

    /// <summary>When true, estimates include VAT and say so.</summary>
    public bool VatRegistered { get; set; }

    /// <summary>Day names in English, separated by commas, such as "Monday,Tuesday".</summary>
    [MaxLength(70)]
    public string WorkingDays { get; set; } = string.Join(',', DiarySettings.Default.WorkingDays.Order());

    /// <summary>UK time.</summary>
    public TimeOnly DayStarts { get; set; } = DiarySettings.Default.DayStarts;

    /// <summary>UK time. A visit must end by then.</summary>
    public TimeOnly DayEnds { get; set; } = DiarySettings.Default.DayEnds;

    public int StartEveryMinutes { get; set; } = (int)DiarySettings.Default.StartEvery.TotalMinutes;

    public int ShortestNoticeMinutes { get; set; } = (int)DiarySettings.Default.ShortestNotice.TotalMinutes;

    public int FurthestAheadDays { get; set; } = DiarySettings.Default.FurthestAheadDays;

    public int SetUpGapMinutes { get; set; } = (int)DiarySettings.Default.SetUpGap.TotalMinutes;

    public DiarySettings ToDiarySettings() => new()
    {
        WorkingDays = WorkingDays.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Enum.Parse<DayOfWeek>)
            .ToHashSet(),
        DayStarts = DayStarts,
        DayEnds = DayEnds,
        StartEvery = TimeSpan.FromMinutes(StartEveryMinutes),
        ShortestNotice = TimeSpan.FromMinutes(ShortestNoticeMinutes),
        FurthestAheadDays = FurthestAheadDays,
        SetUpGap = TimeSpan.FromMinutes(SetUpGapMinutes),
    };
}
