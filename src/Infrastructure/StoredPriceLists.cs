using Domain;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>Reads the price list from the database, so that changing it needs no new release.</summary>
public sealed class StoredPriceLists(AppDbContext database)
{
    /// <summary>The highest version.</summary>
    public async Task<PriceList> CurrentAsync(CancellationToken cancellationToken)
    {
        StoredPriceList stored = await database.PriceLists.AsNoTracking()
            .Include(list => list.Jobs)
            .OrderByDescending(list => list.Version)
            .FirstAsync(cancellationToken);
        return stored.ToPriceList();
    }
}
