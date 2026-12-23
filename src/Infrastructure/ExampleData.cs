using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>Invented case studies for a local copy. They are not in a migration, so a real database never gets them.</summary>
public static class ExampleData
{
    public static async Task AddCaseStudiesAsync(AppDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(clock);
        if (await database.CaseStudies.AnyAsync(cancellationToken))
        {
            return;
        }

        DateTimeOffset now = clock.GetUtcNow();
        database.CaseStudies.AddRange(
            new CaseStudy
            {
                Slug = "brighter-kitchen-lights",
                Title = "Brighter lights for a dark kitchen",
                Summary = "Six new light fittings, fitted in one visit.",
                Story = "The old fittings left the worktops in shadow. We replaced all six, tested the circuit and left the room tidy the same afternoon.",
                Area = "Exampleton",
                PublishedAt = now.AddDays(-30),
            },
            new CaseStudy
            {
                Slug = "home-office-sockets",
                Title = "More sockets for a home office",
                Summary = "Three double sockets, so the extension leads could go.",
                Story = "A spare room had one socket for a whole desk of equipment. We added three double sockets to the existing circuit and tested each one.",
                Area = "Sampleford",
                PublishedAt = now.AddDays(-7),
            },
            new CaseStudy
            {
                Slug = "new-fuse-box",
                Title = "A new fuse box for an older house",
                Summary = "A draft that visitors cannot see yet.",
                Story = "This story is still being written.",
                Area = "Exampleton",
            });
        await database.SaveChangesAsync(cancellationToken);
    }
}
