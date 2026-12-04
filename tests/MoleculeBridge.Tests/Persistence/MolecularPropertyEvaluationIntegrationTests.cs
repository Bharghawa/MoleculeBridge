using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Persistence;
using MoleculeBridge.Infrastructure.Validation;

namespace MoleculeBridge.Tests.Persistence;

public sealed class MolecularPropertyEvaluationIntegrationTests
{
    [Fact]
    public async Task Synthetic_log_solubility_pairs_pass_validation_reconciliation_and_exact_scale_metrics()
    {
        await using var db = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        var fixture = await SeedPropertyEvidenceAsync(db);
        var reconciliationService = new ScientificReconciliationService(new TestFactory(db),
            new ReconciliationEngine(new ScientificValidationEngine()));
        var request = new ReconciliationRequest(
            ReconciliationWorkflow.PredictionToExperiment,
            fixture.ProgramId,
            fixture.CycleId,
            DataClassification.Synthetic,
            fixture.PlanId,
            fixture.PredictionBatchId,
            fixture.ModelVersionId,
            [],
            [],
            fixture.ExperimentalImportBatchId,
            [],
            RevisionSelectionPolicy.CurrentOnly,
            ScientificValidationEngine.RuleSetVersion,
            ReconciliationPolicy.CurrentVersion);

        var preview = await reconciliationService.PreviewAsync(request, 0, 100, default);
        Assert.Equal(6, preview.Summary.AbsoluteErrorEligiblePairCount);
        Assert.All(preview.Results.Where(result => result.MatchState == MatchState.Matched),
            result => Assert.Equal(EligibilityStatus.Eligible, result.AbsoluteErrorEligibility.Status));

        var reconciliation = await reconciliationService.RunAsync(request, default);
        var evaluationService = new ScientificEvaluationService(new TestFactory(db), new EvaluationEngine());
        var evaluation = await evaluationService.RunAsync(new EvaluationRequest(
            reconciliation.Id,
            fixture.PlanId,
            DataClassification.Synthetic,
            ScientificEvaluationRules.CurrentVersion), default);
        var report = await evaluationService.GetMetricsAsync(evaluation.Id, default);

        Assert.NotNull(report);
        Assert.Equal(DataClassification.Synthetic, report.DataClassification);
        Assert.Equal(6, report.AbsoluteErrorEligiblePairCount);
        var mae = Assert.Single(report.Metrics, metric => metric.Name == "MAE");
        Assert.Equal("log10(mol/L)", mae.Unit);
        Assert.Equal(6, mae.Numerator);
        Assert.Equal(6, mae.Denominator);
        Assert.Equal(0.25, mae.Value!.Value, precision: 12);
    }

    private static async Task<PropertyFixtureIds> SeedPropertyEvidenceAsync(SqliteTestDatabase db)
    {
        var now = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var dataset = new SourceDataset
        {
            Key = "synthetic-property-golden",
            Name = "[SYNTHETIC] log-solubility golden scenario",
            DataClassification = DataClassification.Synthetic,
            Publisher = "MoleculeBridge synthetic test",
            License = "Synthetic test data",
            Attribution = "Deterministic software test fixture",
            CreatedAt = now,
        };
        var program = new ResearchProgram
        {
            Key = "SYN-PROPERTY",
            Name = "[SYNTHETIC] Target-independent property program",
            DataClassification = DataClassification.Synthetic,
            Status = ProgramStatus.Active,
            CreatedAt = now,
        };
        var cycle = new DiscoveryCycle
        {
            ResearchProgram = program,
            SourceRoundKey = "SYN-ESOL-TEST",
            Name = "[SYNTHETIC] ESOL test partition",
        };
        var provider = new ModelProvider
        {
            Name = "[SYNTHETIC] MoleculeBridge local C# model",
            DataClassification = DataClassification.Synthetic,
        };
        var model = new ModelVersion
        {
            ModelProvider = provider,
            ModelName = "[SYNTHETIC] TrainingMean",
            Version = "synthetic-mean-v1",
            ScoreType = ScoreType.MolecularProperty,
            ScoreDirection = ScoreDirection.Unknown,
            Endpoint = AqueousSolubilityEndpoint.Endpoint,
            ScoreUnit = AqueousSolubilityEndpoint.Unit,
            ModelMetadataJson = "{\"synthetic\":true,\"seed\":42}",
            DataClassification = DataClassification.Synthetic,
        };
        var plan = new EvaluationPlan
        {
            ResearchProgram = program,
            PlanKey = "synthetic-log-solubility",
            Endpoint = AqueousSolubilityEndpoint.Endpoint,
            AssayContext = "Target-independent molecular property",
            ReplicatePolicy = "Keep source observations as separate rows; no aggregation",
            PlanJson = "{}",
            CreatedAt = now,
        };
        plan.Freeze(now);

        var predictionImport = CreateImport(dataset, program, cycle, ImportKind.Predictions, "synthetic-predictions.csv", now);
        var experimentalImport = CreateImport(dataset, program, cycle, ImportKind.ExperimentalResults, "synthetic-experiments.csv", now);
        var compounds = Enumerable.Range(1, 6).Select(index => new Compound
        {
            DisplayLabel = $"[SYNTHETIC] PROPERTY-{index:000}",
            DataClassification = DataClassification.Synthetic,
            CreatedAt = now,
        }).ToArray();
        var identifiers = compounds.Select((compound, index) => new CompoundIdentifier
        {
            Compound = compound,
            Namespace = "synthetic-property-golden",
            ExternalId = $"PROPERTY-{index + 1:000}",
            MappingStatus = IdentifierMappingStatus.Reviewed,
        }).ToArray();
        var assay = new AssayDefinition
        {
            Key = "synthetic:log-solubility",
            Name = "[SYNTHETIC] Log solubility",
            ContextKind = ScientificContextKind.MolecularProperty,
            Method = null,
            Endpoint = AqueousSolubilityEndpoint.Endpoint,
            ProtocolVersion = null,
            ScientificTargetId = null,
            DefaultUnit = AqueousSolubilityEndpoint.Unit,
            DataClassification = DataClassification.Synthetic,
        };
        var predictionBatch = new PredictionBatch
        {
            ResearchProgram = program,
            DiscoveryCycle = cycle,
            ModelVersion = model,
            ImportBatch = predictionImport,
            Label = "[SYNTHETIC] TrainingMean test-partition outputs",
            RecordedAt = now.AddDays(1),
            DataClassification = DataClassification.Synthetic,
        };
        var predictionRawRows = Enumerable.Range(1, 6).Select(index => CreateRaw(predictionImport, index + 1,
            $"[\"PROPERTY-{index:000}\",\"-1.0\"]")).ToArray();
        var experimentRawRows = Enumerable.Range(1, 6).Select(index => CreateRaw(experimentalImport, index + 1,
            $"[\"PROPERTY-{index:000}\",\"-1.25\"]")).ToArray();
        var predictionIds = new List<Guid>();
        var experimentalIds = new List<Guid>();
        var predictions = Enumerable.Range(1, 6).Select(index =>
        {
            var prediction = new PredictionRecord
            {
                PredictionBatch = predictionBatch,
                Compound = compounds[index - 1],
                Endpoint = AqueousSolubilityEndpoint.Endpoint,
                ScoreType = ScoreType.MolecularProperty,
                Origin = PredictionOrigin.SyntheticFixture,
                OriginalValueText = "-1.0",
                PredictedValue = -1.0,
                Unit = AqueousSolubilityEndpoint.Unit,
                Qualifier = MeasurementQualifier.EqualTo,
                PredictedAt = now.AddDays(1),
                RecordedAt = now.AddDays(1),
                RawSourceRecord = predictionRawRows[index - 1],
                SourceColumnReference = "predicted_value [column 5]",
                SourcePredictionIdentifier = $"synthetic-property-{index}",
                DataClassification = DataClassification.Synthetic,
            };
            predictionIds.Add(prediction.Id);
            return prediction;
        }).ToArray();
        var experiments = Enumerable.Range(1, 6).Select(index =>
        {
            var result = new ExperimentalResult
            {
                ResearchProgram = program,
                DiscoveryCycle = cycle,
                Compound = compounds[index - 1],
                AssayDefinition = assay,
                ImportBatch = experimentalImport,
                RawSourceRecord = experimentRawRows[index - 1],
                SourceColumnReference = "measured log solubility [column 10]",
                OriginalValueText = "-1.25",
                OriginalValue = -1.25,
                OriginalUnit = AqueousSolubilityEndpoint.Unit,
                Qualifier = MeasurementQualifier.EqualTo,
                OutcomeStatus = ExperimentalOutcomeStatus.Measured,
                MeasuredAt = now.AddDays(2),
                AvailableAt = now.AddDays(2),
                RecordedAt = now.AddDays(2),
                DataClassification = DataClassification.Synthetic,
            };
            experimentalIds.Add(result.Id);
            return result;
        }).ToArray();

        await using var context = db.CreateContext();
        context.SourceDatasets.Add(dataset);
        context.ResearchPrograms.Add(program);
        context.DiscoveryCycles.Add(cycle);
        context.ModelProviders.Add(provider);
        context.ModelVersions.Add(model);
        context.EvaluationPlans.Add(plan);
        context.ImportBatches.AddRange(predictionImport, experimentalImport);
        context.CompoundIdentifiers.AddRange(identifiers);
        context.AssayDefinitions.Add(assay);
        context.PredictionBatches.Add(predictionBatch);
        context.RawSourceRecords.AddRange(predictionRawRows);
        context.RawSourceRecords.AddRange(experimentRawRows);
        context.PredictionRecords.AddRange(predictions);
        context.ExperimentalResults.AddRange(experiments);
        await context.SaveChangesAsync();

        return new PropertyFixtureIds(
            program.Id,
            cycle.Id,
            plan.Id,
            predictionBatch.Id,
            model.Id,
            predictionImport.Id,
            experimentalImport.Id,
            predictionIds,
            experimentalIds);
    }

    private static ImportBatch CreateImport(
        SourceDataset dataset,
        ResearchProgram program,
        DiscoveryCycle cycle,
        ImportKind kind,
        string fileName,
        DateTimeOffset now) =>
        new()
        {
            SourceDataset = dataset,
            ResearchProgram = program,
            DiscoveryCycle = cycle,
            Kind = kind,
            SourceFileName = fileName,
            SourceFileSha256 = new string(kind == ImportKind.Predictions ? 'a' : 'b', 64),
            MappingVersion = "synthetic-property-golden/1",
            Status = ImportBatchStatus.Committed,
            SourceRowCount = 6,
            AcceptedRowCount = 6,
            RejectedRowCount = 0,
            StagedRawRecordCount = 6,
            MappedRecordCount = 6,
            StagedOnlyRecordCount = 0,
            StartedAt = now,
            CompletedAt = now,
        };

    private static RawSourceRecord CreateRaw(ImportBatch batch, int row, string content)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        return new RawSourceRecord
        {
            ImportBatch = batch,
            RowNumber = row,
            RawContentJson = content,
            RawContentSha256 = hash,
            ParseStatus = RawRecordParseStatus.Parsed,
        };
    }

    private sealed record PropertyFixtureIds(
        Guid ProgramId,
        Guid CycleId,
        Guid PlanId,
        Guid PredictionBatchId,
        Guid ModelVersionId,
        Guid PredictionImportBatchId,
        Guid ExperimentalImportBatchId,
        IReadOnlyList<Guid> PredictionIds,
        IReadOnlyList<Guid> ExperimentalIds);

    private sealed class TestFactory(SqliteTestDatabase db) : IDbContextFactory<MoleculeBridgeDbContext>
    {
        public MoleculeBridgeDbContext CreateDbContext() => db.CreateContext();
        public Task<MoleculeBridgeDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
