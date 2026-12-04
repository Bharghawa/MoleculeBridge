using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Persistence;
using MoleculeBridge.Infrastructure.Validation;
using static MoleculeBridge.Infrastructure.Fixtures.SyntheticDemoFixture;

namespace MoleculeBridge.Tests.Persistence;

public sealed class ScientificValidationServiceTests
{
    private static readonly ScientificValidationRequest SyntheticRequest =
        new(DataClassification.Synthetic, Id("program"), null, Id("plan/v1"));

    [Fact]
    public async Task Preview_is_read_only_and_repeated_runs_preserve_versioned_findings_and_original_evidence()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var service = CreateService(db);
        await using var before = db.CreateContext();
        var originalFindings = await before.ValidationFindings.CountAsync();
        var predictionCount = await before.PredictionRecords.CountAsync();
        var reconciliationCount = await before.ReconciliationResults.CountAsync();
        var preview = await service.PreviewAsync(SyntheticRequest, default);
        var replay = await service.PreviewAsync(SyntheticRequest, default);
        Assert.Equal(preview.InputHash, replay.InputHash);
        Assert.Equal(0, await before.ValidationRuns.CountAsync());
        Assert.Equal(originalFindings, await before.ValidationFindings.CountAsync());

        var first = await service.RunAsync(SyntheticRequest, default);
        var second = await service.RunAsync(SyntheticRequest, default);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(preview.InputHash, first.InputHash);
        Assert.Equal(first.InputHash, second.InputHash);
        var expectedCount = preview.Result.Findings.Count;

        await using var verify = db.CreateContext();
        Assert.Equal(originalFindings + 2 * expectedCount, await verify.ValidationFindings.CountAsync());
        var persisted = await verify.ValidationFindings.Where(f => f.ValidationRunId == first.Id).ToListAsync();
        Assert.Equal(expectedCount, persisted.Count);
        Assert.Equal(expectedCount, persisted.Select(f => f.FindingKey).Distinct().Count());
        Assert.All(persisted, finding =>
        {
            Assert.Equal("1.0", finding.RuleVersion);
            Assert.Equal(Id("plan/v1"), finding.EvaluationPlanId);
            Assert.False(string.IsNullOrWhiteSpace(finding.RecommendedAction));
            Assert.False(string.IsNullOrWhiteSpace(finding.EvidenceReferencesJson));
        });
        Assert.Equal(predictionCount, await verify.PredictionRecords.CountAsync());
        Assert.Equal(reconciliationCount, await verify.ReconciliationResults.CountAsync());
        Assert.True(first.BlockedCount + first.ReviewRequiredCount > 0);

        var filtered = await service.GetFindingsAsync(
            new ValidationFindingQuery(Id("program"), null, first.Id, "V08", null, null, DataClassification.Synthetic, 200), default);
        Assert.NotEmpty(filtered);
        Assert.All(filtered, finding => Assert.Equal("V08", finding.RuleCode));
        Assert.NotNull(await service.GetFindingAsync(filtered[0].Id, default));
    }

    [Fact]
    public async Task Run_findings_and_run_snapshots_cannot_be_modified_or_deleted()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var service = CreateService(db);
        var run = await service.RunAsync(SyntheticRequest, default);
        await using (var context = db.CreateContext())
        {
            var finding = await context.ValidationFindings.FirstAsync(f => f.ValidationRunId == run.Id);
            finding.Status = FindingStatus.Dismissed;
            await Assert.ThrowsAsync<EvidenceImmutabilityException>(() => context.SaveChangesAsync());
        }
        await using (var context = db.CreateContext())
        {
            await Assert.ThrowsAsync<SqliteException>(() => context.ValidationFindings
                .Where(f => f.ValidationRunId == run.Id).ExecuteUpdateAsync(s => s.SetProperty(f => f.Outcome, ValidationOutcome.Passed)));
            await Assert.ThrowsAsync<SqliteException>(() => context.ValidationFindings
                .Where(f => f.ValidationRunId == run.Id).ExecuteDeleteAsync());
            await Assert.ThrowsAsync<SqliteException>(() => context.ValidationRuns
                .Where(r => r.Id == run.Id).ExecuteDeleteAsync());
        }
    }

    [Fact]
    public async Task Cross_classification_scope_is_blocked_and_persisted_without_hiding_conflicts()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var service = CreateService(db);
        var request = SyntheticRequest with { DataClassification = DataClassification.PublicHistorical };
        var preview = await service.PreviewAsync(request, default);
        Assert.Contains(preview.Result.Findings, f => f.RuleCode == "V02" && f.Outcome == ValidationOutcome.Blocked);
        var run = await service.RunAsync(request, default);
        Assert.Equal(ValidationOutcome.Blocked, run.OverallOutcome);
    }

    [Fact]
    public async Task Input_hash_changes_when_mutable_assay_metadata_changes()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var service = CreateService(db);
        var original = await service.PreviewAsync(SyntheticRequest, default);
        await using (var context = db.CreateContext())
        {
            var assay = await context.AssayDefinitions.FirstAsync();
            assay.ProtocolVersion = "corrected-source-protocol";
            await context.SaveChangesAsync();
        }
        var revised = await service.PreviewAsync(SyntheticRequest, default);
        Assert.NotEqual(original.InputHash, revised.InputHash);
    }

    [Fact]
    public async Task Program_filter_cannot_hide_a_historical_partner_of_an_existing_synthetic_association()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        Guid partnerId;
        await using (var context = db.CreateContext())
        {
            var original = await context.ExperimentalResults.FirstAsync();
            var program = new ResearchProgram
            {
                Key = "PUBLIC-OUTSIDE-SCOPE", Name = "Public historical isolation regression",
                DataClassification = DataClassification.PublicHistorical,
            };
            var cycle = new DiscoveryCycle
            {
                ResearchProgram = program, SourceRoundKey = "public-cycle", Name = "Historical cycle",
            };
            var result = new ExperimentalResult
            {
                ResearchProgram = program, DiscoveryCycle = cycle,
                CompoundId = original.CompoundId, AssayDefinitionId = original.AssayDefinitionId,
                ScientificTargetId = original.ScientificTargetId,
                OutcomeStatus = ExperimentalOutcomeStatus.Unavailable,
                DataClassification = DataClassification.PublicHistorical,
            };
            partnerId = result.Id;
            context.ExperimentalResults.Add(result);
            context.ReconciliationResults.Add(new ReconciliationResult
            {
                EvaluationPlanId = Id("plan/v1"),
                PredictionRecordId = await context.PredictionRecords.Select(p => p.Id).FirstAsync(),
                ExperimentalResult = result, RuleSetVersion = "isolation-regression/1",
                MatchState = MatchState.Incompatible, Eligibility = EligibilityStatus.Ineligible,
                DataClassification = DataClassification.Synthetic,
            });
            await context.SaveChangesAsync();
        }

        var preview = await CreateService(db).PreviewAsync(SyntheticRequest, default);
        Assert.Contains(preview.Result.Findings, f => f.RuleCode == "V02" && f.Outcome == ValidationOutcome.Blocked
            && f.Evidence.Any(e => e.RecordType == nameof(ExperimentalResult) && e.RecordId == partnerId));
    }

    [Fact]
    public async Task Accepting_a_review_does_not_remove_a_hard_scientific_block()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var service = CreateService(db);
        var run = await service.RunAsync(SyntheticRequest, default);
        await using (var context = db.CreateContext())
        {
            var blocked = await context.ValidationFindings.FirstAsync(f => f.ValidationRunId == run.Id && f.Outcome == ValidationOutcome.Blocked);
            context.ReviewDecisions.Add(new ReviewDecision
            {
                ValidationFindingId = blocked.Id,
                ReviewerName = "[SYNTHETIC] Test reviewer",
                Reason = "Synthetic test attempting acceptance; it must not change rule execution.",
                Decision = ReviewDecisionType.Accept,
                DecidedAt = DateTimeOffset.UtcNow,
            });
            await context.SaveChangesAsync();
        }
        var reviewed = await service.PreviewAsync(SyntheticRequest, default);
        Assert.Equal(run.BlockedCount, reviewed.Result.BlockedCount);
        Assert.Equal(ValidationOutcome.Blocked, reviewed.Result.OverallOutcome);
    }

    private static ScientificValidationService CreateService(SqliteTestDatabase db) =>
        new(new TestFactory(db), new ScientificValidationEngine());

    private sealed class TestFactory(SqliteTestDatabase db) : IDbContextFactory<MoleculeBridgeDbContext>
    {
        public MoleculeBridgeDbContext CreateDbContext() => db.CreateContext();
    }
}
