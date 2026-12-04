using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Ingestion;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Infrastructure.Ingestion;

public sealed class ImportQueryService(IDbContextFactory<MoleculeBridgeDbContext> contextFactory) : IImportQueryService
{
    public async Task<IReadOnlyList<ImportBatchListItem>> ListAsync(int take = 50, CancellationToken cancellationToken = default)
    {
        var boundedTake = Math.Clamp(take, 1, 100);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var batches = await context.ImportBatches.AsNoTracking()
            .Include(b => b.SourceDataset)
            .OrderByDescending(b => b.StartedAt)
            .ThenBy(b => b.Id)
            .Take(boundedTake)
            .ToListAsync(cancellationToken);
        return batches.Select(ToItem).ToArray();
    }

    public async Task<ImportBatchListItem?> GetAsync(Guid importBatchId, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var batch = await context.ImportBatches.AsNoTracking()
            .Include(b => b.SourceDataset)
            .SingleOrDefaultAsync(b => b.Id == importBatchId, cancellationToken);
        return batch is null ? null : ToItem(batch);
    }

    public async Task<IReadOnlyList<ImportFindingItem>?> GetFindingsAsync(
        Guid importBatchId,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        if (!await context.ImportBatches.AsNoTracking().AnyAsync(b => b.Id == importBatchId, cancellationToken))
        {
            return null;
        }

        return await context.ValidationFindings.AsNoTracking()
            .Where(f => f.ImportBatchId == importBatchId)
            .Include(f => f.RawSourceRecord)
            .OrderBy(f => f.RawSourceRecord == null ? 0 : f.RawSourceRecord.RowNumber)
            .ThenBy(f => f.RuleCode)
            .Select(f => new ImportFindingItem(
                f.Id, f.RuleCode, f.RuleVersion, f.Severity, f.Status, f.Message, f.ExpectedValue, f.ActualValue,
                f.RawSourceRecord == null ? null : f.RawSourceRecord.RowNumber, f.CreatedAt))
            .ToArrayAsync(cancellationToken);
    }

    private static ImportBatchListItem ToItem(MoleculeBridge.Core.Domain.ImportBatch batch) => new(
        batch.Id,
        batch.SourceFileName,
        batch.SourceFileSha256,
        batch.SourceDataset!.Key,
        batch.SourceDataset.DataClassification,
        batch.Kind,
        batch.Status,
        batch.MappingVersion,
        batch.SourceRowCount ?? 0,
        batch.AcceptedRowCount ?? 0,
        batch.RejectedRowCount ?? 0,
        batch.StagedRawRecordCount ?? 0,
        batch.MappedRecordCount ?? 0,
        batch.StagedOnlyRecordCount ?? 0,
        batch.StartedAt,
        batch.CompletedAt);
}
