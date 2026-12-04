using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Infrastructure.Persistence;
using MoleculeBridge.Web.Services;

namespace MoleculeBridge.Tests.Persistence;

public sealed class WorkspaceQueryServiceTests
{
    [Fact]
    public async Task Dashboard_and_evidence_queries_keep_classifications_separate()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var service = new WorkspaceQueryService(new TestFactory(database));

        var syntheticDashboard = await service.GetDashboardAsync(DataClassification.Synthetic, CancellationToken.None);
        var historicalDashboard = await service.GetDashboardAsync(DataClassification.PublicHistorical, CancellationToken.None);
        var syntheticRows = await service.GetEvidenceRowsAsync(DataClassification.Synthetic, null, 200, CancellationToken.None);
        var historicalRows = await service.GetEvidenceRowsAsync(DataClassification.PublicHistorical, null, 200, CancellationToken.None);

        Assert.True(syntheticDashboard.CompoundCount >= 10);
        Assert.True(syntheticDashboard.PredictionCount > 0);
        Assert.True(syntheticDashboard.NominationCount > 0);
        Assert.True(syntheticDashboard.ExperimentalResultCount > 0);
        Assert.True(syntheticDashboard.OpenFindingCount > 0);
        Assert.Equal(0, syntheticDashboard.ReconciliationRunCount);
        Assert.Equal(1, syntheticDashboard.EvaluationRunCount);
        Assert.Equal(0, syntheticDashboard.CompletedEvaluationRunCount);
        Assert.Null(syntheticDashboard.LatestEvaluationRunId);
        Assert.Equal(0, historicalDashboard.CompoundCount);
        Assert.Equal(0, historicalDashboard.PredictionCount);
        Assert.Empty(historicalRows);
        Assert.All(syntheticRows, row => Assert.Equal(DataClassification.Synthetic, row.DataClassification));
        Assert.Contains(syntheticRows, row => row.RecordType == "Computational nomination" && row.Value == "No numerical prediction");
        Assert.Contains(syntheticRows, row => row.RecordType.Contains("prediction", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(syntheticRows, row => row.RecordType == "Experimental result");
    }

    [Fact]
    public async Task Evidence_pagination_is_stable_complete_and_applies_filters_before_paging()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var service = new WorkspaceQueryService(new TestFactory(database));
        var all = await service.GetEvidenceRowsAsync(DataClassification.Synthetic, null, 200, default);
        var ids = new List<Guid>();
        for (var offset = 0; offset < all.Count; offset += 7)
        {
            var page = await service.GetEvidencePageAsync(DataClassification.Synthetic, null, null, offset, 7, default);
            Assert.Equal(all.Count, page.TotalResults);
            ids.AddRange(page.Results.Select(row => row.RecordId));
        }
        Assert.Equal(all.Select(row => row.RecordId), ids);
        Assert.Equal(ids.Count, ids.Distinct().Count());
        var filtered = await service.GetEvidencePageAsync(DataClassification.Synthetic, "SYN-", "experiments", 0, 1, default);
        Assert.True(filtered.TotalResults > 1);
        Assert.True(filtered.HasMore);
        Assert.All(filtered.Results, row => Assert.Equal("Experimental result", row.RecordType));
        var empty = await service.GetEvidencePageAsync(DataClassification.PublicHistorical, null, "experiments", 0, 7, default);
        Assert.Equal(0, empty.TotalResults);
        Assert.Empty(empty.Results);
    }

    [Fact]
    public async Task Workspace_selectors_expose_persisted_program_cycles_plans_and_batches()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var service = new WorkspaceQueryService(new TestFactory(database));
        var programs = await service.GetProgramsAsync(DataClassification.Synthetic, CancellationToken.None);
        var program = Assert.Single(programs);
        var cycles = await service.GetCyclesAsync(program.Id, CancellationToken.None);
        var plans = await service.GetPlansAsync(program.Id, CancellationToken.None);
        var cycle = Assert.Single(cycles, item => item.SequenceNumber == 1);
        var predictionBatches = await service.GetPredictionBatchesAsync(program.Id, cycle.Id, DataClassification.Synthetic, CancellationToken.None);
        var experimentalBatches = await service.GetImportBatchesAsync(program.Id, null, ImportKind.ExperimentalResults, DataClassification.Synthetic, CancellationToken.None);
        var experimentalBatch = Assert.Single(experimentalBatches);
        var observations = await service.GetExperimentalResultsAsync(program.Id, cycle.Id, experimentalBatch.Id, DataClassification.Synthetic, CancellationToken.None);

        Assert.Equal(2, cycles.Count);
        Assert.Contains(plans, plan => plan.Status == EvaluationPlanStatus.Frozen && plan.Version == 1);
        Assert.NotEmpty(predictionBatches);
        Assert.NotEmpty(experimentalBatches);
        Assert.Equal(11, observations.Count);
    }

    private sealed class TestFactory(SqliteTestDatabase database) : IDbContextFactory<MoleculeBridgeDbContext>
    {
        public MoleculeBridgeDbContext CreateDbContext() => database.CreateContext();

        public Task<MoleculeBridgeDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(database.CreateContext());
        }
    }
}
