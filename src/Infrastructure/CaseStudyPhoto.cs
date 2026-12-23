using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

[Index(nameof(CaseStudyId), nameof(Position), IsUnique = true)]
public sealed class CaseStudyPhoto
{
    public int Id { get; init; }

    public int CaseStudyId { get; init; }

    /// <summary>The place in the case study, counting from 1. It is also the last part of the photo's address.</summary>
    public required int Position { get; set; }

    /// <summary>Says what the photo shows, for people who cannot see it. The database refuses a blank one.</summary>
    [MaxLength(300)]
    public required string Description { get; set; }

    /// <summary>Such as "image/png".</summary>
    [MaxLength(50)]
    public required string ContentType { get; set; }

    public required byte[] Content { get; set; }
}
