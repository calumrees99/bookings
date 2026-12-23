using Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Web;

internal static class CaseStudyPhotos
{
    /// <summary>Sends one photo. A draft's photo looks the same as one that was never there.</summary>
    public static async Task<Results<FileContentHttpResult, NotFound>> GetAsync(
        string slug, int position, AppDbContext database, CancellationToken cancellationToken)
    {
        CaseStudyPhoto? photo = await database.CaseStudies
            .AsNoTracking()
            .Where(caseStudy => caseStudy.Slug == slug && caseStudy.PublishedAt != null)
            .SelectMany(caseStudy => caseStudy.Photos)
            .SingleOrDefaultAsync(photo => photo.Position == position, cancellationToken);
        return photo is null ? TypedResults.NotFound() : TypedResults.File(photo.Content, photo.ContentType);
    }
}
