using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Infrastructure.Fixtures;

/// <summary>Seeds the SYNTHETIC demonstration fixture inside one transaction. It is idempotent: an existing fixture dataset is left as-is.</summary>
public static class SyntheticDemoSeeder
{
    public static async Task<bool> SeedAsync(MoleculeBridgeDbContext context, CancellationToken cancellationToken = default)
    {
        if (await context.SourceDatasets.AnyAsync(s => s.Key == SyntheticDemoFixture.DatasetKey, cancellationToken))
        {
            return false;
        }

        var data = SyntheticDemoFixture.Build();
        return await context.ExecuteInTransactionAsync(async ct =>
        {
            context.Add(data.Dataset);
            context.AddRange(data.Targets);
            context.Add(data.Program);
            context.AddRange(data.Cycles);
            context.Add(data.Provider);
            context.AddRange(data.ModelVersions);
            context.AddRange(data.Assays);
            context.AddRange(data.Compounds);
            context.AddRange(data.ImportBatches);
            context.AddRange(data.RawRecords);
            context.AddRange(data.Nominations);
            context.AddRange(data.PredictionBatches);
            context.AddRange(data.Predictions);
            context.AddRange(data.Experiments);
            context.AddRange(data.Plans);
            context.AddRange(data.Reconciliations);
            context.AddRange(data.Findings);
            context.AddRange(data.Reviews);
            context.AddRange(data.EvaluationRuns);
            context.AddRange(data.AuditEvents);
            await context.SaveChangesAsync(ct);
            return true;
        }, cancellationToken);
    }
}
