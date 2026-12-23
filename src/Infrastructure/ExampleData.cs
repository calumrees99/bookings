using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>Invented case studies, with drawings in place of photos, and invented postcodes, for a local copy. They are not in a migration, so a real database never gets them.</summary>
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
                Photos =
                {
                    await DrawingAsync(1, "kitchen-before.png", "Before: a dim kitchen with the worktop in shadow.", cancellationToken),
                    await DrawingAsync(2, "kitchen-after.png", "After: six new lights shining on the same worktop.", cancellationToken),
                },
            },
            new CaseStudy
            {
                Slug = "home-office-sockets",
                Title = "More sockets for a home office",
                Summary = "Three double sockets, so the extension leads could go.",
                Story = "A spare room had one socket for a whole desk of equipment. We added three double sockets to the existing circuit and tested each one.",
                Area = "Sampleford",
                PublishedAt = now.AddDays(-7),
                Photos =
                {
                    await DrawingAsync(1, "office-before.png", "Before: a desk with four cables running to one extension lead on the floor.", cancellationToken),
                    await DrawingAsync(2, "office-after.png", "After: three double sockets on the wall behind the desk, and a clear floor.", cancellationToken),
                },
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

    /// <summary>Adds each invented postcode that is not there yet, so a copy that already has case studies still gets them.</summary>
    public static async Task AddPostcodesAsync(AppDbContext database, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(database);
        List<string> stored = await database.Postcodes.Select(row => row.Postcode).ToListAsync(cancellationToken);
        PostcodeLocation[] invented =
        [
            new() { Postcode = "ZZ1 1AA", Latitude = 53.80000, Longitude = -1.55000 },
            new() { Postcode = "ZZ1 1AB", Latitude = 53.84047, Longitude = -1.55000 },
            new() { Postcode = "ZZ1 1AD", Latitude = 53.88094, Longitude = -1.55000 },
            new() { Postcode = "ZZ1 1AE", Latitude = 53.71906, Longitude = -1.55000 },
            new() { Postcode = "ZZ1 1AF", Latitude = 53.97087, Longitude = -1.55000 },
            new() { Postcode = "ZZ1 1AG", Latitude = 53.97986, Longitude = -1.55000 },
        ];
        database.Postcodes.AddRange(invented.Where(row => !stored.Contains(row.Postcode)));
        await database.SaveChangesAsync(cancellationToken);
    }

    private static async Task<CaseStudyPhoto> DrawingAsync(int position, string file, string description, CancellationToken cancellationToken)
    {
        await using Stream drawing = typeof(ExampleData).Assembly.GetManifestResourceStream(file)
            ?? throw new InvalidOperationException($"The drawing {file} is not in the build.");
        using MemoryStream content = new();
        await drawing.CopyToAsync(content, cancellationToken);
        return new CaseStudyPhoto { Position = position, Description = description, ContentType = "image/png", Content = content.ToArray() };
    }
}
