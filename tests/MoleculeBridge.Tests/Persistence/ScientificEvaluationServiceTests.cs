using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Fixtures;
using MoleculeBridge.Infrastructure.Persistence;
using MoleculeBridge.Infrastructure.Validation;

namespace MoleculeBridge.Tests.Persistence;

public sealed class ScientificEvaluationServiceTests
{
    [Fact]
    public async Task Prediction_evaluation_is_read_only_reproducible_persisted_and_exportable()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await MarkSyntheticIdentifiersReviewedAsync(db);
        var reconciliationService = CreateReconciliationService(db);
        var reconciliationRun = await reconciliationService.RunAsync(await PredictionRequestAsync(db), default);
        var service = CreateEvaluationService(db);
        var request = new EvaluationRequest(
            reconciliationRun.Id,
            reconciliationRun.EvaluationPlanId,
            DataClassification.Synthetic,
            ScientificEvaluationRules.CurrentVersion);

        await using var before = db.CreateContext();
        var existingRuns = await before.EvaluationRuns.CountAsync();
        var firstPreview = await service.PreviewAsync(request, default);
        var secondPreview = await service.PreviewAsync(request, default);
        Assert.Equal(firstPreview.InputHash, secondPreview.InputHash);
        Assert.Equal(existingRuns, await before.EvaluationRuns.CountAsync());
        var mae = firstPreview.Metrics.Single(metric => metric.Name == "MAE");
        Assert.Null(mae.Value);
        Assert.Equal("NO_ELIGIBLE_EXACT_PAIRS", mae.UnavailableReason);
        Assert.Contains(firstPreview.EvidenceCompletenessReasons, reason => reason.Code == "MATCH_REQUIRES_REVIEW");

        var firstRun = await service.RunAsync(request, default);
        var repeatedRun = await service.RunAsync(request, default);
        Assert.NotEqual(firstRun.Id, repeatedRun.Id);
        Assert.Equal(firstRun.InputHash, repeatedRun.InputHash);
        Assert.Equal(reconciliationRun.Id, firstRun.ReconciliationRunId);

        var savedMetrics = await service.GetMetricsAsync(firstRun.Id, default);
        Assert.NotNull(savedMetrics);
        Assert.Equal(firstPreview.Metrics.Select(metric => metric.Name), savedMetrics.Metrics.Select(metric => metric.Name));
        var manifest = await service.GetEvidenceAsync(firstRun.Id, default);
        Assert.NotNull(manifest);
        Assert.Equal(reconciliationRun.Id, manifest.ReconciliationRunId);
        Assert.Contains(manifest.Inputs, input => input.Role == EvaluationInputRole.ReconciliationResult);
        Assert.Contains(manifest.Inputs, input => input.SourceFileSha256?.Length == 64 && input.RowNumber is not null);

        var baseline = await service.CompareBaselineAsync(firstRun.Id, repeatedRun.Id, default);
        Assert.NotNull(baseline);
        Assert.False(baseline.Comparable);
        Assert.All(baseline.Metrics, metric => Assert.NotNull(metric.UnavailableReason));
        var legacyError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CompareBaselineAsync(firstRun.Id, SyntheticDemoFixture.Id("evaluation-run/1"), default));
        Assert.Contains("legacy input-only snapshots", legacyError.Message);

        await using var verify = db.CreateContext();
        var persisted = await verify.EvaluationRuns.SingleAsync(run => run.Id == firstRun.Id);
        Assert.Equal(reconciliationRun.Id, persisted.ReconciliationRunId);
        Assert.Equal(EvaluationRunStatus.Completed, persisted.Status);
        Assert.NotEmpty(await verify.EvaluationRunInputs.Where(input => input.EvaluationRunId == firstRun.Id).ToArrayAsync());
        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() => verify.EvaluationRuns
            .Where(run => run.Id == firstRun.Id).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Nomination_evaluation_uses_distinct_compound_denominators_and_preserves_unresolved_replicates()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await MarkSyntheticIdentifiersReviewedAsync(db);
        var reconciliationService = CreateReconciliationService(db);
        var reconciliationRun = await reconciliationService.RunAsync(await NominationRequestAsync(db), default);
        var evaluation = await CreateEvaluationService(db).RunAsync(new EvaluationRequest(
            reconciliationRun.Id,
            reconciliationRun.EvaluationPlanId,
            DataClassification.Synthetic,
            ScientificEvaluationRules.CurrentVersion), default);

        var report = await CreateEvaluationService(db).GetMetricsAsync(evaluation.Id, default);
        Assert.NotNull(report);
        Assert.Equal(10, report.OutcomeCoverage.DistinctNominationCompoundCount);
        Assert.Equal(1, report.OutcomeCoverage.MeasuredDistinctCompoundCount);
        Assert.Equal(0, report.OutcomeCoverage.EvaluableDistinctCompoundCount);
        Assert.Equal(0, report.OutcomeCoverage.HitDistinctCompoundCount);
        Assert.Equal(0.1d, report.OutcomeCoverage.TestedPerNomination.Value);
        Assert.Equal(0d, report.OutcomeCoverage.EvaluablePerNomination.Value);
        Assert.Null(report.OutcomeCoverage.HitsPerEvaluableCompound.Value);
        Assert.Null(report.OutcomeCoverage.HitsPerNomination.Value);
        Assert.Equal("NO_EVALUABLE_OUTCOMES", report.OutcomeCoverage.HitsPerNomination.UnavailableReason);
        Assert.Contains(report.OutcomeCoverage.ExclusionReasons,
            reason => reason.Code == "MULTIPLE_REPLICATES_NO_AGGREGATION_POLICY");
    }

    [Fact]
    public async Task Evaluation_rejects_a_plan_other_than_the_reconciliation_runs_frozen_plan()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var reconciliationRun = await CreateReconciliationService(db).RunAsync(await PredictionRequestAsync(db), default);
        var service = CreateEvaluationService(db);
        var request = new EvaluationRequest(
            reconciliationRun.Id,
            SyntheticDemoFixture.Id("plan/v2"),
            DataClassification.Synthetic,
            ScientificEvaluationRules.CurrentVersion);

        await Assert.ThrowsAsync<ArgumentException>(() => service.PreviewAsync(request, default));
    }

    private static async Task MarkSyntheticIdentifiersReviewedAsync(SqliteTestDatabase db)
    {
        await using var context = db.CreateContext();
        await context.CompoundIdentifiers.ExecuteUpdateAsync(setters =>
            setters.SetProperty(identifier => identifier.MappingStatus, IdentifierMappingStatus.Reviewed));
    }

    private static async Task<ReconciliationRequest> PredictionRequestAsync(SqliteTestDatabase db)
    {
        await using var context = db.CreateContext();
        var experiments = await context.ExperimentalResults
            .Where(result => result.DiscoveryCycleId == SyntheticDemoFixture.Id("cycle/1"))
            .OrderBy(result => result.Id).Select(result => result.Id).ToArrayAsync();
        return new ReconciliationRequest(
            ReconciliationWorkflow.PredictionToExperiment,
            SyntheticDemoFixture.Id("program"),
            SyntheticDemoFixture.Id("cycle/1"),
            DataClassification.Synthetic,
            SyntheticDemoFixture.Id("plan/v1"),
            SyntheticDemoFixture.Id("prediction-batch/1"),
            SyntheticDemoFixture.Id("model/complete"),
            [],
            [],
            null,
            experiments,
            RevisionSelectionPolicy.CurrentOnly,
            ScientificValidationEngine.RuleSetVersion,
            ReconciliationPolicy.CurrentVersion);
    }

    private static async Task<ReconciliationRequest> NominationRequestAsync(SqliteTestDatabase db)
    {
        await using var context = db.CreateContext();
        var experiments = await context.ExperimentalResults
            .Where(result => result.DiscoveryCycleId == SyntheticDemoFixture.Id("cycle/1"))
            .OrderBy(result => result.Id).Select(result => result.Id).ToArrayAsync();
        var nominations = await context.CompoundNominations
            .Where(nomination => nomination.DiscoveryCycleId == SyntheticDemoFixture.Id("cycle/1"))
            .OrderBy(nomination => nomination.Id).Select(nomination => nomination.Id).ToArrayAsync();
        return new ReconciliationRequest(
            ReconciliationWorkflow.NominationToExperiment,
            SyntheticDemoFixture.Id("program"),
            SyntheticDemoFixture.Id("cycle/1"),
            DataClassification.Synthetic,
            SyntheticDemoFixture.Id("plan/v1"),
            null,
            null,
            [],
            nominations,
            null,
            experiments,
            RevisionSelectionPolicy.CurrentOnly,
            ScientificValidationEngine.RuleSetVersion,
            ReconciliationPolicy.CurrentVersion);
    }

    private static IReconciliationService CreateReconciliationService(SqliteTestDatabase db) =>
        new ScientificReconciliationService(new TestFactory(db),
            new ReconciliationEngine(new ScientificValidationEngine()));

    private static IEvaluationService CreateEvaluationService(SqliteTestDatabase db) =>
        new ScientificEvaluationService(new TestFactory(db), new EvaluationEngine());

    private sealed class TestFactory(SqliteTestDatabase db) : IDbContextFactory<MoleculeBridgeDbContext>
    {
        public MoleculeBridgeDbContext CreateDbContext() => db.CreateContext();
    }
}
