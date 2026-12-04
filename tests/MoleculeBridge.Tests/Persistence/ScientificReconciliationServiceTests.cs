using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Fixtures;
using MoleculeBridge.Infrastructure.Persistence;
using MoleculeBridge.Infrastructure.Validation;

namespace MoleculeBridge.Tests.Persistence;

public sealed class ScientificReconciliationServiceTests
{
    [Fact]
    public async Task Prediction_preview_and_run_are_deterministic_paginated_and_preserve_superseded_evidence()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await MarkSyntheticIdentifiersReviewedAsync(db);
        var service = CreateService(db);
        var request = await PredictionRequestAsync(db);

        await using var before = db.CreateContext();
        var validationRunCount = await before.ValidationRuns.CountAsync();
        var reconciliationRunCount = await before.ReconciliationRuns.CountAsync();
        var firstPage = await service.PreviewAsync(request, 0, 3, default);
        var repeatPreview = await service.PreviewAsync(request, 0, 3, default);
        var secondPage = await service.PreviewAsync(request, 3, 3, default);

        Assert.Equal(firstPage.InputHash, repeatPreview.InputHash);
        Assert.Equal(firstPage.InputHash, secondPage.InputHash);
        Assert.True(firstPage.HasMore);
        Assert.Equal(firstPage.TotalResults, secondPage.TotalResults);
        Assert.Empty(firstPage.Results.Select(r => r.CandidateId).Intersect(secondPage.Results.Select(r => r.CandidateId)));
        Assert.Equal(validationRunCount, await before.ValidationRuns.CountAsync());
        Assert.Equal(reconciliationRunCount, await before.ReconciliationRuns.CountAsync());

        var fullPreview = await service.PreviewAsync(request, 0, 200, default);
        var replicateResults = fullPreview.Results.Where(r => r.CompoundId == SyntheticDemoFixture.Id("compound/SYN-0004")).ToArray();
        Assert.Equal(3, replicateResults.Length);
        Assert.All(replicateResults, result => Assert.Equal(MatchState.MultipleCandidateMatches, result.MatchState));
        Assert.All(replicateResults, result => Assert.NotNull(result.DerivedComparison));

        var endpointMismatch = fullPreview.Results.Single(result =>
            result.PredictionRecordId == SyntheticDemoFixture.Id("prediction/5/r1"));
        Assert.Equal(MatchState.Incompatible, endpointMismatch.MatchState);
        Assert.Equal(EligibilityStatus.Ineligible, endpointMismatch.AbsoluteErrorEligibility.Status);
        Assert.Equal("SCIENTIFIC_VALIDATION_BLOCKED", endpointMismatch.AbsoluteErrorEligibility.ReasonCode);

        var targetMismatch = fullPreview.Results.Single(result =>
            result.PredictionRecordId == SyntheticDemoFixture.Id("prediction/6/r1"));
        Assert.Equal(MatchState.Incompatible, targetMismatch.MatchState);
        var pendingObservation = fullPreview.Results.Single(result =>
            result.PredictionRecordId == SyntheticDemoFixture.Id("prediction/7/r1"));
        Assert.Equal(EligibilityStatus.Unknown, pendingObservation.AbsoluteErrorEligibility.Status);
        Assert.Equal(EligibilityStatus.Unknown, pendingObservation.ExperimentalOutcomeEligibility.Status);
        Assert.Contains("not an inactive", pendingObservation.ExperimentalOutcomeEligibility.Explanation, StringComparison.OrdinalIgnoreCase);

        var firstRun = await service.RunAsync(request, default);
        var repeatedRun = await service.RunAsync(request, default);
        Assert.Equal(firstPage.InputHash, firstRun.InputHash);
        Assert.Equal(firstRun.InputHash, repeatedRun.InputHash);
        Assert.False(firstRun.RepeatedInput);
        Assert.True(repeatedRun.RepeatedInput);
        Assert.Equal(firstRun.Id, repeatedRun.DuplicateOfRunId);

        var persistedPage = await service.GetResultsAsync(
            new ReconciliationResultQuery(firstRun.Id, null, null, null, 0, 4), default);
        Assert.NotNull(persistedPage);
        Assert.True(persistedPage.HasMore);
        Assert.Equal(fullPreview.TotalResults, persistedPage.TotalResults);
        Assert.Equal(4, persistedPage.Results.Count);

        Assert.Contains(fullPreview.Results, result =>
            result.MatchState == MatchState.Excluded
            && result.PredictionRecordId == SyntheticDemoFixture.Id("prediction/3/r1"));

        await using var verify = db.CreateContext();
        var savedSuperseded = await verify.ReconciliationResults.SingleAsync(result =>
            result.ReconciliationRunId == firstRun.Id
            && result.PredictionRecordId == SyntheticDemoFixture.Id("prediction/3/r1"));
        Assert.Equal(MatchState.Excluded, savedSuperseded.MatchState);
        Assert.Equal(SyntheticDemoFixture.Id("compound/SYN-0003"), savedSuperseded.CompoundId);
        Assert.True(await verify.PredictionRecords.AnyAsync(record => record.Id == savedSuperseded.PredictionRecordId));
        Assert.NotNull(await service.GetResultAsync(savedSuperseded.Id, default));
        Assert.Equal(2, await verify.ReconciliationRuns.CountAsync());
        Assert.Equal(2, await verify.ValidationRuns.CountAsync(run =>
            run.Id == firstRun.ValidationRunId || run.Id == repeatedRun.ValidationRunId));
        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() => verify.ReconciliationRuns
            .Where(run => run.Id == firstRun.Id).ExecuteDeleteAsync());
        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() => verify.ReconciliationResults
            .Where(result => result.ReconciliationRunId == firstRun.Id).ExecuteDeleteAsync());

        var runPage = await service.GetRunsAsync(new ReconciliationRunQuery(
            SyntheticDemoFixture.Id("program"), SyntheticDemoFixture.Id("cycle/1"), DataClassification.Synthetic,
            SyntheticDemoFixture.Id("model/complete"), null, null, null, 0, 1), default);
        Assert.Equal(2, runPage.TotalResults);
        Assert.True(runPage.HasMore);
        Assert.Single(runPage.Results);
        Assert.True(runPage.Results[0].RepeatedInput);
    }

    [Fact]
    public async Task Nomination_workflow_keeps_nominations_separate_from_scores_and_missing_results_unknown()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await MarkSyntheticIdentifiersReviewedAsync(db);
        var service = CreateService(db);
        await using var context = db.CreateContext();
        var experimentId = await context.ExperimentalResults
            .Where(result => result.CompoundId == SyntheticDemoFixture.Id("compound/SYN-0001")
                && result.DiscoveryCycleId == SyntheticDemoFixture.Id("cycle/1"))
            .Select(result => result.Id).SingleAsync();

        var request = new ReconciliationRequest(
            ReconciliationWorkflow.NominationToExperiment,
            SyntheticDemoFixture.Id("program"),
            SyntheticDemoFixture.Id("cycle/1"),
            DataClassification.Synthetic,
            SyntheticDemoFixture.Id("plan/v1"),
            null,
            null,
            [],
            [SyntheticDemoFixture.Id("nomination/1")],
            null,
            [experimentId],
            RevisionSelectionPolicy.CurrentOnly,
            ScientificValidationEngine.RuleSetVersion,
            ReconciliationPolicy.CurrentVersion);

        var preview = await service.PreviewAsync(request, 0, 20, default);
        var pair = Assert.Single(preview.Results, result => result.CompoundNominationId == SyntheticDemoFixture.Id("nomination/1")
            && result.ExperimentalResultId == experimentId);
        Assert.Null(pair.PredictionRecordId);
        Assert.Equal(EligibilityStatus.Ineligible, pair.AbsoluteErrorEligibility.Status);
        Assert.Equal("NOMINATION_HAS_NO_NUMERICAL_PREDICTION", pair.AbsoluteErrorEligibility.ReasonCode);
        Assert.Equal(EligibilityStatus.Ineligible, pair.RankingEligibility.Status);

        var missingObservation = request with { ExperimentalResultIds = [SyntheticDemoFixture.Id("experiment/row/9")] };
        var noMatch = await service.PreviewAsync(missingObservation, 0, 20, default);
        Assert.Contains(noMatch.Results, result => result.MatchState == MatchState.UnmatchedNomination
            && result.CompoundNominationId == SyntheticDemoFixture.Id("nomination/1"));
        Assert.Contains(noMatch.Results, result => result.MatchState == MatchState.UnmatchedExperimentalObservation);
        Assert.All(noMatch.Results.Where(result => result.MatchState is MatchState.UnmatchedNomination or MatchState.UnmatchedExperimentalObservation),
            result => Assert.Equal(EligibilityStatus.Unknown, result.ExperimentalOutcomeEligibility.Status));
    }

    [Fact]
    public async Task Raw_only_import_rows_are_excluded_without_becoming_predictions_or_experiments()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var rawBatchId = Guid.NewGuid();
        var rawRecordId = Guid.NewGuid();
        await using (var context = db.CreateContext())
        {
            context.ImportBatches.Add(new ImportBatch
            {
                Id = rawBatchId,
                SourceDatasetId = SyntheticDemoFixture.Id("dataset"),
                ResearchProgramId = SyntheticDemoFixture.Id("program"),
                Kind = ImportKind.RawSourceRecords,
                SourceFileName = "[SYNTHETIC] raw-only source.csv",
                SourceFileSha256 = EvidenceHash.Sha256Hex("synthetic raw-only file"),
                SourceFileSizeBytes = 24,
                MappingVersion = "synthetic-raw-only/1",
                Status = ImportBatchStatus.Committed,
                StartedAt = SyntheticDemoFixture.T0,
            });
            context.RawSourceRecords.Add(new RawSourceRecord
            {
                Id = rawRecordId,
                ImportBatchId = rawBatchId,
                RowNumber = 2,
                RawContentJson = "{\"compound_id\":\"unmapped\"}",
                RawContentSha256 = EvidenceHash.Sha256Hex("{\"compound_id\":\"unmapped\"}"),
                ParseStatus = RawRecordParseStatus.Parsed,
            });
            await context.SaveChangesAsync();
        }

        var request = (await PredictionRequestAsync(db)) with { ExperimentalImportBatchId = rawBatchId, ExperimentalResultIds = [] };
        var preview = await CreateService(db).PreviewAsync(request, 0, 200, default);
        Assert.Equal(1, preview.Summary.RawOnlyRecordsConsidered);
        Assert.Contains(preview.Results, result => result.MatchState == MatchState.Excluded
            && result.RawSourceRecordId == rawRecordId && result.PredictionRecordId is null && result.ExperimentalResultId is null);
        Assert.All(preview.Results.Where(result => result.RawSourceRecordId == rawRecordId),
            result => Assert.Contains("RAW_ONLY_UNMAPPED", result.ReasonCode, StringComparison.Ordinal));

        var run = await CreateService(db).RunAsync(request, default);
        await using var verify = db.CreateContext();
        Assert.False(await verify.PredictionRecords.AnyAsync(record => record.RawSourceRecordId == rawRecordId));
        Assert.False(await verify.ExperimentalResults.AnyAsync(result => result.RawSourceRecordId == rawRecordId));
        Assert.True(await verify.ReconciliationResults.AnyAsync(result =>
            result.ReconciliationRunId == run.Id && result.RawSourceRecordId == rawRecordId
            && result.PredictionRecordId == null && result.ExperimentalResultId == null));
    }

    [Fact]
    public async Task Conflicting_identifier_on_an_unrelated_compound_does_not_create_a_candidate_pair()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await using var context = db.CreateContext();
        var unrelatedCompoundId = SyntheticDemoFixture.Id("compound/SYN-0002");
        await context.CompoundIdentifiers
            .Where(identifier => identifier.CompoundId == unrelatedCompoundId)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(identifier => identifier.MappingStatus, IdentifierMappingStatus.Conflict));
        var unrelatedExperimentId = await context.ExperimentalResults
            .Where(result => result.CompoundId == unrelatedCompoundId
                && result.DiscoveryCycleId == SyntheticDemoFixture.Id("cycle/1"))
            .Select(result => result.Id).SingleAsync();

        var request = new ReconciliationRequest(
            ReconciliationWorkflow.PredictionToExperiment,
            SyntheticDemoFixture.Id("program"),
            SyntheticDemoFixture.Id("cycle/1"),
            DataClassification.Synthetic,
            SyntheticDemoFixture.Id("plan/v1"),
            null,
            SyntheticDemoFixture.Id("model/complete"),
            [SyntheticDemoFixture.Id("prediction/1/r1")],
            [],
            null,
            [unrelatedExperimentId],
            RevisionSelectionPolicy.ExplicitRecords,
            ScientificValidationEngine.RuleSetVersion,
            ReconciliationPolicy.CurrentVersion);

        var preview = await CreateService(db).PreviewAsync(request, 0, 20, default);
        Assert.Equal(0, preview.Summary.CandidatePairCount);
        Assert.Contains(preview.Results, result => result.MatchState == MatchState.UnmatchedPrediction
            && result.PredictionRecordId == SyntheticDemoFixture.Id("prediction/1/r1"));
        Assert.Contains(preview.Results, result => result.MatchState == MatchState.UnmatchedExperimentalObservation
            && result.ExperimentalResultId == unrelatedExperimentId);
        Assert.DoesNotContain(preview.Results, result =>
            result.PredictionRecordId == SyntheticDemoFixture.Id("prediction/1/r1")
            && result.ExperimentalResultId == unrelatedExperimentId);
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

    private static IReconciliationService CreateService(SqliteTestDatabase db) =>
        new ScientificReconciliationService(new TestFactory(db),
            new ReconciliationEngine(new ScientificValidationEngine()));

    private sealed class TestFactory(SqliteTestDatabase db) : IDbContextFactory<MoleculeBridgeDbContext>
    {
        public MoleculeBridgeDbContext CreateDbContext() => db.CreateContext();
    }
}
