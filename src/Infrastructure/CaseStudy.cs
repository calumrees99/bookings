using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

[Index(nameof(Slug), IsUnique = true)]
public sealed class CaseStudy
{
    public int Id { get; init; }

    /// <summary>The last part of the page's address, such as "garden-office-sockets".</summary>
    [MaxLength(100)]
    public required string Slug { get; set; }

    [MaxLength(100)]
    public required string Title { get; set; }

    [MaxLength(300)]
    public required string Summary { get; set; }

    [MaxLength(4000)]
    public required string Story { get; set; }

    /// <summary>A town or area, never an address.</summary>
    [MaxLength(100)]
    public required string Area { get; set; }

    /// <summary>Empty while the case study is a draft.</summary>
    public DateTimeOffset? PublishedAt { get; set; }

    public ICollection<CaseStudyPhoto> Photos { get; } = [];
}
