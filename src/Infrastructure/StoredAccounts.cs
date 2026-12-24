using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>Saves the one account. See <see cref="StoredAccount"/>.</summary>
public sealed class StoredAccounts(AppDbContext database)
{
    // SQL Server's number for a second row with the same primary key.
    private const int DuplicateKey = 2627;

    public Task<bool> ExistsAsync(CancellationToken cancellationToken) => database.Accounts.AnyAsync(cancellationToken);

    /// <summary>False, with nothing changed, when an account already exists, even one saved a moment ago by someone else.</summary>
    public async Task<bool> AddAsync(StoredAccount account, CancellationToken cancellationToken)
    {
        database.Accounts.Add(account);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: DuplicateKey })
        {
            database.ChangeTracker.Clear();
            return false;
        }
    }

    /// <summary>Deletes any account and its recovery codes and saves this one in their place, all at once.</summary>
    public async Task ReplaceAsync(StoredAccount account, CancellationToken cancellationToken)
    {
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await database.Database.BeginTransactionAsync(cancellationToken);
        await database.RecoveryCodes.ExecuteDeleteAsync(cancellationToken);
        await database.Accounts.ExecuteDeleteAsync(cancellationToken);
        database.Accounts.Add(account);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
