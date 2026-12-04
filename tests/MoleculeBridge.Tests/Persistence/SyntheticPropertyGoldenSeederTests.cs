using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Fixtures;
using MoleculeBridge.Infrastructure.Persistence;
using MoleculeBridge.Infrastructure.Validation;
using MoleculeBridge.Web.Services;

namespace MoleculeBridge.Tests.Persistence;

public sealed class SyntheticPropertyGoldenSeederTests
{
    [Fact]
    public async Task Independent_synthetic_property_fixture_produces_the_documented_exact_scale_metrics()
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        Guid programId;
        Guid cycleId;
        Guid planId;
        Guid predictionBatchId;
        Guid modelVersionId;
        Guid experimentalImportBatchId;

        await using (var context = database.CreateContext())
        {
            Assert.True(await SyntheticPropertyGoldenSeeder.SeedAsync(context));
            Assert.False(await SyntheticPropertyGoldenSeeder.SeedAsync(context));

            var program = await context.ResearchPrograms.SingleAsync(item => item.Key == SyntheticPropertyGoldenSeeder.ProgramKey);
            programId = program.Id;
            cycleId = await context.DiscoveryCycles.Where(item => item.ResearchProgramId == programId).Select(item => item.Id).SingleAsync();
            planId = await context.EvaluationPlans.Where(item => item.ResearchProgramId == programId).Select(item => item.Id).SingleAsync();
            predictionBatchId = await context.PredictionBatches.Where(item => item.ResearchProgramId == programId).Select(item => item.Id).SingleAsync();
            modelVersionId = await context.ModelVersions.Select(item => item.Id).SingleAsync();
            experimentalImportBatchId = await context.ImportBatches
                .Where(item => item.ResearchProgramId == programId && item.Kind == ImportKind.ExperimentalResults)
                .Select(item => item.Id)
                .SingleAsync();
        }

        var factory = new TestFactory(database);
        var reconciliationService = new ScientificReconciliationService(
            factory,
            new ReconciliationEngine(new ScientificValidationEngine()));
        var reconciliationRequest = new ReconciliationRequest(
            ReconciliationWorkflow.PredictionToExperiment,
            programId,
            cycleId,
            DataClassification.Synthetic,
            planId,
            predictionBatchId,
            modelVersionId,
            [],
            [],
            null,
            await GetExperimentalIdsAsync(database, programId),
            RevisionSelectionPolicy.CurrentOnly,
            ScientificValidationEngine.RuleSetVersion,
            ReconciliationPolicy.CurrentVersion);

        var reconciliationPreview = await reconciliationService.PreviewAsync(reconciliationRequest, 0, 100, CancellationToken.None);
        Assert.Equal(6, reconciliationPreview.Summary.AbsoluteErrorEligiblePairCount);
        Assert.All(reconciliationPreview.Results.Where(result => result.MatchState == MatchState.Matched),
            result => Assert.Equal(EligibilityStatus.Eligible, result.AbsoluteErrorEligibility.Status));

        var reconciliationRun = await reconciliationService.RunAsync(reconciliationRequest, CancellationToken.None);
        var evaluationService = new ScientificEvaluationService(factory, new EvaluationEngine());
        var evaluationRun = await evaluationService.RunAsync(new EvaluationRequest(
            reconciliationRun.Id,
            planId,
            DataClassification.Synthetic,
            ScientificEvaluationRules.CurrentVersion), CancellationToken.None);
        var report = await evaluationService.GetMetricsAsync(evaluationRun.Id, CancellationToken.None);
        var evidence = await evaluationService.GetEvidenceAsync(evaluationRun.Id, CancellationToken.None);

        Assert.NotNull(report);
        Assert.Equal(DataClassification.Synthetic, report.DataClassification);
        Assert.Equal(6, report.AbsoluteErrorEligiblePairCount);
        var mae = Assert.Single(report.Metrics, metric => metric.Name == "MAE");
        Assert.Equal("log10(mol/L)", mae.Unit);
        Assert.Equal(6, mae.Denominator);
        Assert.Equal(0.25, mae.Value!.Value, precision: 12);
        Assert.Equal(0.25, report.Metrics.Single(metric => metric.Name == "RMSE").Value!.Value, 12);
        Assert.Equal(0.25, report.Metrics.Single(metric => metric.Name == "SignedMeanError").Value!.Value, 12);
        Assert.Null(report.Metrics.Single(metric => metric.Name == "Pearson").Value);
        Assert.Null(report.Metrics.Single(metric => metric.Name == "Spearman").Value);
        var workspace = new WorkspaceQueryService(factory);
        var dashboard = await workspace.GetDashboardAsync(DataClassification.Synthetic, default);
        Assert.Equal(1, dashboard.CompletedEvaluationRunCount);
        Assert.Equal(evaluationRun.Id, dashboard.LatestEvaluationRunId);
        Assert.Equal("[SYNTHETIC] TrainingMean", dashboard.LatestEvaluationModel);
        var historical = await workspace.GetDashboardAsync(DataClassification.PublicHistorical, default);
        Assert.Null(historical.LatestEvaluationRunId);
        Assert.NotNull(evidence);
        Assert.Contains(evidence.Inputs, input =>
            input.Role == EvaluationInputRole.ExperimentalResult
            && input.ImportBatchId == experimentalImportBatchId
            && input.SourceFileName == "synthetic-property-observations.csv");
    }

    private static async Task<Guid[]> GetExperimentalIdsAsync(SqliteTestDatabase database, Guid programId)
    {
        await using var context = database.CreateContext();
        return await context.ExperimentalResults.AsNoTracking()
            .Where(item => item.ResearchProgramId == programId)
            .Select(item => item.Id)
            .ToArrayAsync();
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
