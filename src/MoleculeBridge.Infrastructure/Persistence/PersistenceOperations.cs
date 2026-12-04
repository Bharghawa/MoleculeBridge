using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Infrastructure.Persistence;

public static class PersistenceOperations
{
    /// <summary>
    /// Runs <paramref name="work"/> in one database transaction. On any exception the transaction
    /// is rolled back and tracked changes are discarded, so a failed import leaves nothing behind.
    /// </summary>
    public static async Task<T> ExecuteInTransactionAsync<T>(
        this MoleculeBridgeDbContext context,
        Func<CancellationToken, Task<T>> work,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await work(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            context.ChangeTracker.Clear();
            throw;
        }
    }

    /// <summary>Finds a batch that already has the same import identity (dataset, file SHA-256, mapping version, kind).</summary>
    public static Task<ImportBatch?> FindExistingImportAsync(
        this MoleculeBridgeDbContext context,
        Guid sourceDatasetId,
        string sourceFileSha256,
        string mappingVersion,
        ImportKind kind,
        CancellationToken cancellationToken = default) =>
        context.ImportBatches.AsNoTracking().SingleOrDefaultAsync(
            b => b.SourceDatasetId == sourceDatasetId
                 && b.SourceFileSha256 == sourceFileSha256
                 && b.MappingVersion == mappingVersion
                 && b.Kind == kind,
            cancellationToken);
}
