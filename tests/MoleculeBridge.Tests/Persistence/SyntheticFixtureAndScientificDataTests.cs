using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Infrastructure.Fixtures;
using static MoleculeBridge.Infrastructure.Fixtures.SyntheticDemoFixture;

namespace MoleculeBridge.Tests.Persistence;

public class SyntheticFixtureAndScientificDataTests
{
    [Fact]
    public void Fixture_is_deterministic()
    {
        var a = Build();
        var b = Build();
        Assert.Equal(a.Compounds.Select(c => c.Id), b.Compounds.Select(c => c.Id));
        Assert.Equal(a.Predictions.Select(p => (p.Id, p.PredictedValue)), b.Predictions.Select(p => (p.Id, p.PredictedValue)));
        Assert.Equal(a.Experiments.Select(e => (e.Id, e.NormalizedValue)), b.Experiments.Select(e => (e.Id, e.NormalizedValue)));
        Assert.Equal(a.ImportBatches.Select(i => i.SourceFileSha256), b.ImportBatches.Select(i => i.SourceFileSha256));
        Assert.Equal(a.EvaluationRuns.Single().InputHash, b.EvaluationRuns.Single().InputHash);
    }

    [Fact]
    public async Task Seeded_fixture_covers_the_required_scenarios()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await using var context = db.CreateContext();

        var program = await context.ResearchPrograms.Include(p => p.Cycles).Include(p => p.PrimaryTarget).SingleAsync();
        Assert.Equal(2, program.Cycles.Count);
        Assert.Equal("SYN-TGT-A", program.PrimaryTarget!.Key);
        Assert.True(await context.Compounds.CountAsync() >= 10);

        var models = await context.ModelVersions.Include(m => m.ModelProvider).ToListAsync();
        Assert.Equal(2, models.Count);
        Assert.Single(models, m => m.HasCompleteMetadata);
        var incomplete = models.Single(m => !m.HasCompleteMetadata);
        Assert.Null(incomplete.Version);
        Assert.Equal(ScoreType.Unknown, incomplete.ScoreType);

        // Nominations are separate from numerical predictions: SYN-0009 and SYN-0010 are nominated but carry no prediction.
        Assert.Equal(11, await context.CompoundNominations.CountAsync());
        var unpredicted = await context.CompoundNominations.Where(n => !context.PredictionRecords.Any(p => p.CompoundNominationId == n.Id))
            .Select(n => n.Compound!.DisplayLabel).ToListAsync();
        Assert.Equal(2, unpredicted.Count);

        // Superseded revision, endpoint mismatch, target mismatch and unit diversity.
        Assert.Equal(1, await context.PredictionRecords.CountAsync(p => p.SupersedesPredictionId != null));
        var results = await context.ExperimentalResults.Include(r => r.AssayDefinition).Include(r => r.ScientificTarget).ToListAsync();
        Assert.Contains(results, r => r.AssayDefinition!.Endpoint == "IC50");
        Assert.Contains(results, r => r.ScientificTarget!.Key == "SYN-TGT-B");
        Assert.Superset(new HashSet<string> { "nM", "µM", "uM", "M", "%" }, results.Where(r => r.OriginalUnit != null).Select(r => r.OriginalUnit!).ToHashSet());
        Assert.Equal(5, results.Select(r => r.OriginalUnit).OfType<string>().Distinct().Count());
    }

    [Fact]
    public async Task Every_synthetic_record_is_classified_and_labelled_and_isolated_from_historical_data()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await using var context = db.CreateContext();
        var fixture = Build();

        Assert.All(fixture.Compounds, c => Assert.Equal(DataClassification.Synthetic, c.DataClassification));
        Assert.All(fixture.Predictions, p => Assert.Equal(DataClassification.Synthetic, p.DataClassification));
        Assert.All(fixture.Experiments, e => Assert.Equal(DataClassification.Synthetic, e.DataClassification));
        Assert.All(fixture.Compounds, c => Assert.StartsWith(Label, c.DisplayLabel));
        Assert.StartsWith(Label, fixture.Program.Name);
        Assert.StartsWith(Label, fixture.Dataset.Name);

        // Simulate a historical dataset with one result; a classification filter keeps the populations separate.
        var target = await context.ScientificTargets.FirstAsync();
        var historical = new SourceDataset { Key = "historical-test-only", Name = "Historical test placeholder", DataClassification = DataClassification.PublicHistorical };
        var compound = new Compound { DisplayLabel = "historical placeholder", DataClassification = DataClassification.PublicHistorical, CreatedAt = T0 };
        var assay = await context.AssayDefinitions.FirstAsync();
        context.AddRange(historical, compound);
        context.ExperimentalResults.Add(new ExperimentalResult
        {
            ResearchProgramId = fixture.Program.Id, CompoundId = compound.Id, AssayDefinitionId = assay.Id, ScientificTargetId = target.Id,
            OriginalValueText = "1", OriginalValue = 1, OriginalUnit = "µM", Qualifier = MeasurementQualifier.EqualTo,
            OutcomeStatus = ExperimentalOutcomeStatus.Measured, RecordedAt = T0, DataClassification = DataClassification.PublicHistorical,
        });
        await context.SaveChangesAsync();

        var synthetic = await context.ExperimentalResults.Where(r => r.DataClassification == DataClassification.Synthetic).CountAsync();
        var publicHistorical = await context.ExperimentalResults.Where(r => r.DataClassification == DataClassification.PublicHistorical).CountAsync();
        Assert.Equal(fixture.Experiments.Count, synthetic);
        Assert.Equal(1, publicHistorical);

        // Classification is stored as a readable string and constrained to known values.
        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() =>
            context.Database.ExecuteSqlRawAsync("UPDATE Compounds SET DataClassification = 'Real' WHERE DisplayLabel = 'historical placeholder'"));
    }

    [Fact]
    public async Task Missing_measurements_stay_null_and_are_never_zero_or_inactive()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await using var context = db.CreateContext();

        var byCompound = await context.ExperimentalResults.Include(r => r.Compound).ToListAsync();
        foreach (var (code, status) in new[] { ("SYN-0007", ExperimentalOutcomeStatus.Pending), ("SYN-0008", ExperimentalOutcomeStatus.Failed), ("SYN-0012", ExperimentalOutcomeStatus.Unavailable) })
        {
            var result = byCompound.Single(r => r.Compound!.DisplayLabel.EndsWith(code));
            Assert.Equal(status, result.OutcomeStatus);
            Assert.Null(result.OriginalValue);
            Assert.Null(result.NormalizedValue);
            Assert.Null(result.Qualifier);
        }

        // Nominated SYN-0010 has no experimental row at all.
        Assert.DoesNotContain(byCompound, r => r.CompoundId == Id("compound/SYN-0010"));
        Assert.True(await context.CompoundNominations.AnyAsync(n => n.CompoundId == Id("compound/SYN-0010")));

        // Percent binding is preserved but not normalized to molar; unknown availability stays null.
        var percent = byCompound.Single(r => r.CompoundId == Id("compound/SYN-0011"));
        Assert.Equal(45, percent.OriginalValue);
        Assert.Null(percent.NormalizedValue);
        Assert.Null(percent.AvailableAt);

        // Missing protocol version and prediction timestamps remain null.
        Assert.Null((await context.AssayDefinitions.SingleAsync(a => a.Key == "SYN-SPR-PCTBIND")).ProtocolVersion);
        Assert.Null((await context.PredictionRecords.SingleAsync(p => p.Id == Id("prediction/11/r1"))).PredictedAt);

        // The database refuses a pending result that carries a value.
        var pending = byCompound.Single(r => r.CompoundId == Id("compound/SYN-0007"));
        context.ExperimentalResults.Add(new ExperimentalResult
        {
            ResearchProgramId = pending.ResearchProgramId, CompoundId = pending.CompoundId, AssayDefinitionId = pending.AssayDefinitionId,
            OriginalValue = 0, OutcomeStatus = ExperimentalOutcomeStatus.Pending, RecordedAt = T0, DataClassification = DataClassification.Synthetic,
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Original_and_normalized_values_are_both_preserved_with_qualifiers()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await using var context = db.CreateContext();

        var c1 = await context.ExperimentalResults.SingleAsync(r => r.CompoundId == Id("compound/SYN-0001"));
        Assert.Equal("100", c1.OriginalValueText);
        Assert.Equal("nM", c1.OriginalUnit);
        Assert.Equal(1e-7, c1.NormalizedValue!.Value, 1e-18);
        Assert.Equal("M", c1.NormalizedUnit);
        Assert.Equal("concentration-to-molar/1", c1.NormalizationMethod);

        var c9 = await context.ExperimentalResults.SingleAsync(r => r.CompoundId == Id("compound/SYN-0009"));
        Assert.Equal(MeasurementQualifier.GreaterThan, c9.Qualifier);
        Assert.Equal(1e-5, c9.NormalizedValue!.Value, 1e-18);

        var c2 = await context.ExperimentalResults.SingleAsync(r => r.CompoundId == Id("compound/SYN-0002"));
        Assert.Equal("µM", c2.OriginalUnit);
        Assert.Equal(5e-7, c2.NormalizedValue!.Value, 1e-18);
    }

    [Fact]
    public async Task Timestamps_round_trip_as_utc_instants()
    {
        await using var db = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        var local = new DateTimeOffset(2025, 3, 1, 10, 30, 15, 123, TimeSpan.FromHours(-5)).AddTicks(4567);
        var id = Guid.NewGuid();
        await using (var context = db.CreateContext())
        {
            context.SourceDatasets.Add(new SourceDataset { Id = id, Key = "time-test", Name = "Time test", DataClassification = DataClassification.Synthetic, RetrievedAt = local });
            await context.SaveChangesAsync();
        }

        await using var verify = db.CreateContext();
        var stored = await verify.SourceDatasets.SingleAsync(s => s.Id == id);
        Assert.Equal(local.UtcDateTime, stored.RetrievedAt!.Value.UtcDateTime);
        Assert.Equal(TimeSpan.Zero, stored.RetrievedAt.Value.Offset);
    }

    [Fact]
    public async Task Relational_and_check_constraints_reject_invalid_scientific_records()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();

        await AssertRejectedAsync(db, "UNIQUE constraint failed: CompoundIdentifiers", c => c.CompoundIdentifiers.Add(new CompoundIdentifier
        {
            CompoundId = Id("compound/SYN-0002"), Namespace = IdentifierNamespace, ExternalId = "SYN-0001",
        }));
        await AssertRejectedAsync(db, "FOREIGN KEY constraint failed", c => c.CompoundNominations.Add(new CompoundNomination
        {
            ResearchProgramId = Id("program"), DiscoveryCycleId = Guid.NewGuid(), CompoundId = Id("compound/SYN-0001"), DataClassification = DataClassification.Synthetic,
        }));
        await AssertRejectedAsync(db, "CK_ExperimentalResults_", c => c.ExperimentalResults.Add(new ExperimentalResult
        {
            ResearchProgramId = Id("program"), CompoundId = Id("compound/SYN-0001"), AssayDefinitionId = Id("assay/spr-kd"),
            OriginalValue = 0, OriginalUnit = "nM", NormalizedValue = 0, NormalizedUnit = "M",
            OutcomeStatus = ExperimentalOutcomeStatus.Measured, RecordedAt = T0, DataClassification = DataClassification.Synthetic,
        }));
        await AssertRejectedAsync(db, "CK_ExperimentalResults_", c => c.ExperimentalResults.Add(new ExperimentalResult
        {
            ResearchProgramId = Id("program"), CompoundId = Id("compound/SYN-0001"), AssayDefinitionId = Id("assay/spr-kd"),
            NormalizedValue = 1e-7, OutcomeStatus = ExperimentalOutcomeStatus.Measured, RecordedAt = T0, DataClassification = DataClassification.Synthetic,
        }));
        await AssertRejectedAsync(db, "CK_ImportBatches_", c => c.ImportBatches.Add(new ImportBatch
        {
            SourceDatasetId = Id("dataset"), Kind = ImportKind.Predictions, SourceFileName = "x.csv", SourceFileSha256 = "not-a-sha",
            MappingVersion = "m/1", StartedAt = T0,
        }));
        await AssertRejectedAsync(db, "CK_RawSourceRecords_", c => c.RawSourceRecords.Add(new RawSourceRecord
        {
            ImportBatchId = Id("import/predictions"), RowNumber = 0, RawContentJson = "[]", RawContentSha256 = EvidenceHash.Sha256Hex("[]"),
        }));
        await AssertRejectedAsync(db, "CK_ValidationFindings_", c => c.ValidationFindings.Add(new ValidationFinding
        {
            RuleCode = "R99", RuleVersion = "test", Message = "No affected record", CreatedAt = T0,
        }));
    }

    private static async Task AssertRejectedAsync(SqliteTestDatabase db, string expected, Action<Infrastructure.Persistence.MoleculeBridgeDbContext> add)
    {
        await using var context = db.CreateContext();
        add(context);
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }
}
