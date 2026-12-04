using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Infrastructure.Fixtures;
using MoleculeBridge.Infrastructure.Persistence;
using static MoleculeBridge.Infrastructure.Fixtures.SyntheticDemoFixture;

namespace MoleculeBridge.Tests.Persistence;

public class EvidenceAndRevisionTests
{
    [Fact]
    public async Task Prediction_correction_creates_a_revision_and_preserves_the_original()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var originalId = Id("prediction/1/r1");

        await using (var context = db.CreateContext())
        {
            var original = await context.PredictionRecords.SingleAsync(p => p.Id == originalId);
            context.PredictionRecords.Add(original.CreateRevision("Provider corrected the value", T0.AddDays(30), r => r.PredictedValue = 7.3));
            await context.SaveChangesAsync();
        }

        await using var verify = db.CreateContext();
        var chain = await verify.PredictionRecords.Where(p => p.Id == originalId || p.SupersedesPredictionId == originalId)
            .OrderBy(p => p.RevisionNumber).ToListAsync();
        Assert.Equal(2, chain.Count);
        Assert.Equal(7.0, chain[0].PredictedValue);
        Assert.Equal("7.0", chain[0].OriginalValueText);
        Assert.Null(chain[0].RevisionReason);
        Assert.Equal(7.3, chain[1].PredictedValue);
        Assert.Equal(2, chain[1].RevisionNumber);
        Assert.Equal("Provider corrected the value", chain[1].RevisionReason);

        // The current revision is the record that nothing supersedes.
        var current = await verify.PredictionRecords
            .Where(p => p.CompoundId == chain[0].CompoundId && !verify.PredictionRecords.Any(n => n.SupersedesPredictionId == p.Id))
            .SingleAsync();
        Assert.Equal(chain[1].Id, current.Id);
    }

    [Fact]
    public async Task Original_prediction_cannot_be_modified_or_deleted_through_ef_or_raw_sql()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var originalId = Id("prediction/3/r1");

        await using (var context = db.CreateContext())
        {
            var original = await context.PredictionRecords.SingleAsync(p => p.Id == originalId);
            original.PredictedValue = 9.9;
            await Assert.ThrowsAsync<EvidenceImmutabilityException>(() => context.SaveChangesAsync());
        }

        await using (var context = db.CreateContext())
        {
            context.PredictionRecords.Remove(await context.PredictionRecords.SingleAsync(p => p.Id == originalId));
            await Assert.ThrowsAsync<EvidenceImmutabilityException>(() => context.SaveChangesAsync());
        }

        await using (var context = db.CreateContext())
        {
            // Bulk updates bypass the change tracker; the database trigger still blocks them.
            var ex = await Assert.ThrowsAsync<SqliteException>(() =>
                context.PredictionRecords.Where(p => p.Id == originalId).ExecuteUpdateAsync(s => s.SetProperty(p => p.PredictedValue, 9.9)));
            Assert.Contains("append-only", ex.Message);
            await Assert.ThrowsAsync<SqliteException>(() => context.ExperimentalResults.ExecuteDeleteAsync());
        }

        await using var verify = db.CreateContext();
        Assert.Equal(5.5, (await verify.PredictionRecords.SingleAsync(p => p.Id == originalId)).PredictedValue);
    }

    [Fact]
    public async Task A_prediction_can_be_superseded_only_once_and_a_revision_requires_a_reason()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();

        await using (var context = db.CreateContext())
        {
            // The fixture has already superseded SYN-0003 r1. A second, branching revision violates the linear-chain index.
            var original = await context.PredictionRecords.AsNoTracking().SingleAsync(p => p.Id == Id("prediction/3/r1"));
            context.PredictionRecords.Add(original.CreateRevision("Competing correction", T0.AddDays(40), r => r.PredictedValue = 6.1));
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        await using (var context = db.CreateContext())
        {
            var original = await context.PredictionRecords.AsNoTracking().SingleAsync(p => p.Id == Id("prediction/2/r1"));
            var revision = original.CreateRevision("placeholder", T0.AddDays(40), _ => { });
            revision.RevisionReason = "   ";
            context.PredictionRecords.Add(revision);
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        Assert.Throws<ArgumentException>(() => new PredictionRecord().CreateRevision(" ", T0, _ => { }));
    }

    [Fact]
    public async Task Frozen_evaluation_plan_is_immutable_and_changes_create_new_versions()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();

        await using (var context = db.CreateContext())
        {
            var frozen = await context.EvaluationPlans.SingleAsync(p => p.Id == Id("plan/v1"));
            frozen.Threshold = 1e-5;
            await Assert.ThrowsAsync<EvidenceImmutabilityException>(() => context.SaveChangesAsync());
        }

        await using (var context = db.CreateContext())
        {
            var trigger = await Assert.ThrowsAsync<SqliteException>(() =>
                context.EvaluationPlans.Where(p => p.Id == Id("plan/v1")).ExecuteUpdateAsync(s => s.SetProperty(p => p.Threshold, 1e-5)));
            Assert.Contains("Frozen evaluation plans", trigger.Message);
        }

        await using (var context = db.CreateContext())
        {
            // A draft plan can still be edited and then frozen.
            var draft = await context.EvaluationPlans.SingleAsync(p => p.Id == Id("plan/v2"));
            draft.ReplicatePolicy = "Report each replicate individually";
            draft.Freeze(T0.AddDays(15));
            await context.SaveChangesAsync();

            var v3 = draft.CreateNextVersion("Add baseline rule", T0.AddDays(16));
            v3.BaselineRule = "Identical eligible population";
            context.EvaluationPlans.Add(v3);
            await context.SaveChangesAsync();
        }

        await using (var context = db.CreateContext())
        {
            var versions = await context.EvaluationPlans.Where(p => p.PlanKey == "SYN-KD-PRIMARY").OrderBy(p => p.Version).ToListAsync();
            Assert.Equal([1, 2, 3], versions.Select(v => v.Version));
            Assert.Equal(1e-6, versions[0].Threshold);
            Assert.Equal(5e-7, versions[1].Threshold);
            Assert.Equal(versions[0].Id, versions[1].SupersedesPlanId);
            Assert.Equal(versions[1].Id, versions[2].SupersedesPlanId);
            Assert.All(versions.Take(2), v => Assert.Equal(EvaluationPlanStatus.Frozen, v.Status));

            // Two plans cannot claim the same version number.
            context.EvaluationPlans.Add(new EvaluationPlan
            {
                ResearchProgramId = versions[0].ResearchProgramId, PlanKey = "SYN-KD-PRIMARY", Version = 2, Endpoint = "KD",
                SupersedesPlanId = versions[2].Id, ChangeReason = "Duplicate version", CreatedAt = T0,
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Evaluation_run_references_exact_plan_version_and_input_records()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await using var context = db.CreateContext();

        var run = await context.EvaluationRuns.Include(r => r.EvaluationPlan).Include(r => r.Inputs).SingleAsync();
        Assert.Equal(1, run.EvaluationPlan!.Version);
        Assert.Equal(EvaluationPlanStatus.Frozen, run.EvaluationPlan.Status);
        Assert.Equal(3, run.Inputs.Count);
        Assert.Single(run.Inputs, i => i.Included);
        Assert.All(run.Inputs.Where(i => !i.Included), i => Assert.False(string.IsNullOrWhiteSpace(i.ExclusionReason)));
        Assert.Equal(ComputeInputHash(run.EvaluationPlan, run.Inputs), run.InputHash);

        var v2 = await context.EvaluationPlans.SingleAsync(p => p.Id == Id("plan/v2"));
        Assert.NotEqual(run.InputHash, ComputeInputHash(v2, run.Inputs));

        // An excluded input without a reason, or an input that references two record types, is rejected.
        context.EvaluationRunInputs.Add(new EvaluationRunInput { EvaluationRunId = run.Id, Role = EvaluationInputRole.Prediction, PredictionRecordId = Id("prediction/1/r1"), Included = false });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();
        context.EvaluationRunInputs.Add(new EvaluationRunInput
        {
            EvaluationRunId = run.Id, Role = EvaluationInputRole.Prediction, PredictionRecordId = Id("prediction/1/r1"),
            ExperimentalResultId = Id("experiment/row/2"), Included = true,
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Duplicate_import_batch_is_detected_and_rejected_but_a_new_mapping_version_is_allowed()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        ImportBatch existing;
        await using (var context = db.CreateContext())
        {
            existing = await context.ImportBatches.AsNoTracking().SingleAsync(b => b.Id == Id("import/experiments"));
            var found = await context.FindExistingImportAsync(existing.SourceDatasetId, existing.SourceFileSha256, existing.MappingVersion, existing.Kind);
            Assert.Equal(existing.Id, found?.Id);

            context.ImportBatches.Add(CopyOf(existing, existing.MappingVersion));
            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
            Assert.Contains("UNIQUE", ex.InnerException!.Message);
        }

        await using (var context = db.CreateContext())
        {
            context.ImportBatches.Add(CopyOf(existing, "synthetic-experiments/2"));
            await context.SaveChangesAsync();
            Assert.Equal(2, await context.ImportBatches.CountAsync(b => b.SourceFileSha256 == existing.SourceFileSha256));
        }

        static ImportBatch CopyOf(ImportBatch b, string mappingVersion) => new()
        {
            SourceDatasetId = b.SourceDatasetId, Kind = b.Kind, SourceFileName = b.SourceFileName, SourceFileSha256 = b.SourceFileSha256,
            SourceFileSizeBytes = b.SourceFileSizeBytes, MappingVersion = mappingVersion, StartedAt = T0.AddDays(50),
        };
    }

    [Fact]
    public async Task Import_batch_checksum_cannot_be_changed_but_status_can()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await using (var context = db.CreateContext())
        {
            var batch = await context.ImportBatches.SingleAsync(b => b.Id == Id("import/predictions"));
            batch.SourceFileSha256 = new string('a', 64);
            await Assert.ThrowsAsync<EvidenceImmutabilityException>(() => context.SaveChangesAsync());
        }

        await using (var context = db.CreateContext())
        {
            await Assert.ThrowsAsync<SqliteException>(() => context.ImportBatches.Where(b => b.Id == Id("import/predictions"))
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.SourceFileSha256, new string('a', 64))));

            var batch = await context.ImportBatches.SingleAsync(b => b.Id == Id("import/predictions"));
            batch.Status = ImportBatchStatus.RolledBack;
            await context.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Legitimate_replicates_and_identical_raw_rows_are_all_preserved()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await using var context = db.CreateContext();

        var replicates = await context.ExperimentalResults
            .Where(r => r.CompoundId == Id("compound/SYN-0004")).OrderBy(r => r.ReplicateNumber).ToListAsync();
        Assert.Equal([1, 2, 3], replicates.Select(r => r.ReplicateNumber!.Value));
        Assert.Equal([12d, 15d, 11d], replicates.Select(r => r.OriginalValue!.Value));
        Assert.Single(replicates.Select(r => r.AssayDefinitionId).Distinct());

        // A source file may contain byte-identical rows (for example repeated measurements without a replicate label). Both are kept.
        var batch = await context.ImportBatches.SingleAsync(b => b.Id == Id("import/experiments"));
        const string json = "[\"SYN-0004\",\"SYN-SPR-KD\",\"SYN-TGT-A\",\"\",\"13\",\"nM\",\"EqualTo\",\"Measured\"]";
        var rowA = new RawSourceRecord { ImportBatchId = batch.Id, RowNumber = 100, RawContentJson = json, RawContentSha256 = EvidenceHash.Sha256Hex(json) };
        var rowB = new RawSourceRecord { ImportBatchId = batch.Id, RowNumber = 101, RawContentJson = json, RawContentSha256 = EvidenceHash.Sha256Hex(json) };
        context.RawSourceRecords.AddRange(rowA, rowB);
        foreach (var raw in new[] { rowA, rowB })
        {
            context.ExperimentalResults.Add(new ExperimentalResult
            {
                ResearchProgramId = replicates[0].ResearchProgramId, CompoundId = replicates[0].CompoundId, AssayDefinitionId = replicates[0].AssayDefinitionId,
                RawSourceRecordId = raw.Id, OriginalValueText = "13", OriginalValue = 13, OriginalUnit = "nM", Qualifier = MeasurementQualifier.EqualTo,
                OutcomeStatus = ExperimentalOutcomeStatus.Measured, RecordedAt = T0.AddDays(60), DataClassification = DataClassification.Synthetic,
            });
        }

        await context.SaveChangesAsync();
        Assert.Equal(5, await context.ExperimentalResults.CountAsync(r => r.CompoundId == Id("compound/SYN-0004")));
        Assert.Equal(2, await context.RawSourceRecords.CountAsync(r => r.RawContentSha256 == rowA.RawContentSha256));

        // The same physical row cannot be staged twice within one batch.
        context.RawSourceRecords.Add(new RawSourceRecord { ImportBatchId = batch.Id, RowNumber = 100, RawContentJson = json, RawContentSha256 = EvidenceHash.Sha256Hex(json) });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Experimental_result_traces_to_original_file_row_column_and_checksum()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await using var context = db.CreateContext();
        var fixture = Build();

        var result = await context.ExperimentalResults
            .Include(r => r.RawSourceRecord).ThenInclude(raw => raw!.ImportBatch).ThenInclude(b => b!.SourceDataset)
            .SingleAsync(r => r.CompoundId == Id("compound/SYN-0006"));

        var raw = result.RawSourceRecord!;
        var batch = raw.ImportBatch!;
        Assert.Equal("value [column 5]", result.SourceColumnReference);
        Assert.Equal(9, raw.RowNumber);
        Assert.Null(raw.SheetName);
        Assert.Equal(EvidenceHash.Sha256Hex(raw.RawContentJson), raw.RawContentSha256);
        Assert.Equal("synthetic_experiments_v1.csv", batch.SourceFileName);
        Assert.Equal(EvidenceHash.Sha256Hex(fixture.SyntheticFiles[batch.SourceFileName]), batch.SourceFileSha256);
        Assert.Equal(fixture.SyntheticFiles[batch.SourceFileName].Split('\n')[raw.RowNumber - 1], string.Join(',', System.Text.Json.JsonSerializer.Deserialize<string[]>(raw.RawContentJson)!));
        Assert.Equal(DatasetKey, batch.SourceDataset!.Key);
        Assert.NotNull(batch.SourceDataset.License);
        Assert.NotNull(batch.SourceDataset.Attribution);
    }

    [Fact]
    public async Task Review_decisions_and_audit_events_are_append_only_and_require_reviewer_and_reason()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await using (var context = db.CreateContext())
        {
            var review = await context.ReviewDecisions.Include(r => r.ValidationFinding).SingleAsync();
            Assert.Equal("R04", review.ValidationFinding!.RuleCode);
            Assert.False(string.IsNullOrWhiteSpace(review.ReviewerName));
            Assert.False(string.IsNullOrWhiteSpace(review.Reason));
            Assert.Equal(T0.AddDays(13), review.DecidedAt);

            review.Reason = "Changed my mind";
            await Assert.ThrowsAsync<EvidenceImmutabilityException>(() => context.SaveChangesAsync());
        }

        await using (var context = db.CreateContext())
        {
            context.ReviewDecisions.Add(new ReviewDecision
            {
                ValidationFindingId = Id("finding/R06/" + Id("reconciliation/endpoint-5")), ReviewerName = "Reviewer B",
                Decision = ReviewDecisionType.Reject, Reason = "", DecidedAt = T0.AddDays(20),
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        await using (var context = db.CreateContext())
        {
            await Assert.ThrowsAsync<SqliteException>(() => context.AuditEvents.ExecuteDeleteAsync());
            Assert.Equal(1, await context.AuditEvents.CountAsync());
        }
    }
}
