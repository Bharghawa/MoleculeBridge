using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Infrastructure.Fixtures;

public static class SyntheticPropertyGoldenSeeder
{
    public const string DatasetKey = "synthetic-property-golden";
    public const string ProgramKey = "SYN-PROPERTY-GOLDEN";
    private const string MappingVersion = "synthetic-property-golden/1";
    private static readonly DateTimeOffset CreatedAt = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static async Task<bool> SeedAsync(
        MoleculeBridgeDbContext context,
        CancellationToken cancellationToken = default)
    {
        if (await context.SourceDatasets.AnyAsync(dataset => dataset.Key == DatasetKey, cancellationToken))
        {
            return false;
        }

        var fixture = Build();
        return await context.ExecuteInTransactionAsync(async ct =>
        {
            context.SourceDatasets.Add(fixture.Dataset);
            context.ResearchPrograms.Add(fixture.Program);
            context.DiscoveryCycles.Add(fixture.Cycle);
            context.ModelProviders.Add(fixture.Provider);
            context.ModelVersions.Add(fixture.ModelVersion);
            context.EvaluationPlans.Add(fixture.Plan);
            context.AssayDefinitions.Add(fixture.Assay);
            context.ImportBatches.AddRange(fixture.PredictionImport, fixture.ExperimentalImport);
            context.Compounds.AddRange(fixture.Compounds);
            context.CompoundIdentifiers.AddRange(fixture.Identifiers);
            context.PredictionBatches.Add(fixture.PredictionBatch);
            context.RawSourceRecords.AddRange(fixture.RawRecords);
            context.PredictionRecords.AddRange(fixture.Predictions);
            context.ExperimentalResults.AddRange(fixture.ExperimentalResults);
            await context.SaveChangesAsync(ct);
            return true;
        }, cancellationToken);
    }

    private static SyntheticPropertyGoldenData Build()
    {
        var dataset = new SourceDataset
        {
            Id = Id("dataset"),
            Key = DatasetKey,
            Name = "[SYNTHETIC] Independent log-solubility golden scenario",
            DataClassification = DataClassification.Synthetic,
            Publisher = "MoleculeBridge synthetic demo fixture",
            License = "Synthetic demonstration data; not experimental evidence.",
            Attribution = "Deterministic local fixture generated for application workflow verification.",
            KnownLimitations = "Six fixed synthetic pairs demonstrate exact-scale evaluation only; they are not prospective evidence.",
            CreatedAt = CreatedAt,
        };
        var program = new ResearchProgram
        {
            Id = Id("program"),
            Key = ProgramKey,
            Name = "[SYNTHETIC] Log-solubility workflow demonstration",
            Description = "Independent target-free molecular-property example; separate from historical and potency evidence.",
            DataClassification = DataClassification.Synthetic,
            Status = ProgramStatus.Active,
            CreatedAt = CreatedAt,
        };
        var cycle = new DiscoveryCycle
        {
            Id = Id("cycle"),
            ResearchProgramId = program.Id,
            SourceRoundKey = "SYNTHETIC-LOGSOL-1",
            Name = "[SYNTHETIC] Log-solubility evaluation cohort",
            SequenceNumber = 1,
        };
        var provider = new ModelProvider
        {
            Id = Id("provider"),
            Name = "[SYNTHETIC] MoleculeBridge local model",
            Description = "Deterministic fixture outputs only.",
            DataClassification = DataClassification.Synthetic,
        };
        var modelVersion = new ModelVersion
        {
            Id = Id("model"),
            ModelProviderId = provider.Id,
            ModelName = "[SYNTHETIC] TrainingMean",
            Version = "synthetic-mean-v1",
            ScoreType = ScoreType.MolecularProperty,
            ScoreDirection = ScoreDirection.Unknown,
            Endpoint = AqueousSolubilityEndpoint.Endpoint,
            ScoreUnit = AqueousSolubilityEndpoint.Unit,
            ModelMetadataJson = """{"synthetic":true,"purpose":"workflow-verification"}""",
            DataClassification = DataClassification.Synthetic,
        };
        var plan = new EvaluationPlan
        {
            Id = Id("plan"),
            ResearchProgramId = program.Id,
            PlanKey = "SYN-LOGSOL-GOLDEN",
            Version = 1,
            Endpoint = AqueousSolubilityEndpoint.Endpoint,
            AssayContext = "Target-independent synthetic molecular property.",
            CohortDefinition = "Six fixed synthetic compounds with exact prediction-observation pairing.",
            OutcomeDefinition = "No biological activity or hit outcome is defined.",
            ReplicatePolicy = "One synthetic observation per compound; no aggregation.",
            PlanJson = "{}",
            CreatedAt = CreatedAt,
        };
        plan.Freeze(CreatedAt);
        var assay = new AssayDefinition
        {
            Id = Id("assay"),
            Key = "synthetic:log-solubility-golden",
            Name = "[SYNTHETIC] Log-solubility observation",
            ContextKind = ScientificContextKind.MolecularProperty,
            Endpoint = AqueousSolubilityEndpoint.Endpoint,
            DefaultUnit = AqueousSolubilityEndpoint.Unit,
            Description = "Synthetic software test fixture; not a laboratory measurement.",
            DataClassification = DataClassification.Synthetic,
        };

        var predictionRows = Enumerable.Range(1, 6)
            .Select(index => new[] { $"PROPERTY-{index:000}", "-1.0" })
            .ToArray();
        var experimentRows = Enumerable.Range(1, 6)
            .Select(index => new[] { $"PROPERTY-{index:000}", "-1.25" })
            .ToArray();
        var predictionFile = CreateCsv("compound_id,predicted_value", predictionRows);
        var experimentalFile = CreateCsv("compound_id,measured_value", experimentRows);
        var predictionImport = CreateImport(dataset, program, cycle, ImportKind.Predictions, "synthetic-property-predictions.csv", predictionFile);
        var experimentalImport = CreateImport(dataset, program, cycle, ImportKind.ExperimentalResults, "synthetic-property-observations.csv", experimentalFile);

        var compounds = Enumerable.Range(1, 6).Select(index => new Compound
        {
            Id = Id($"compound/{index}"),
            DisplayLabel = $"[SYNTHETIC] PROPERTY-{index:000}",
            DataClassification = DataClassification.Synthetic,
            CreatedAt = CreatedAt,
        }).ToArray();
        var identifiers = compounds.Select((compound, index) => new CompoundIdentifier
        {
            Id = Id($"identifier/{index + 1}"),
            CompoundId = compound.Id,
            Namespace = DatasetKey,
            ExternalId = $"PROPERTY-{index + 1:000}",
            MappingStatus = IdentifierMappingStatus.Reviewed,
            SourceDatasetId = dataset.Id,
        }).ToArray();
        var predictionBatch = new PredictionBatch
        {
            Id = Id("prediction-batch"),
            ResearchProgramId = program.Id,
            DiscoveryCycleId = cycle.Id,
            ModelVersionId = modelVersion.Id,
            ImportBatchId = predictionImport.Id,
            Label = "[SYNTHETIC] TrainingMean held-out examples",
            RecordedAt = CreatedAt.AddDays(1),
            DataClassification = DataClassification.Synthetic,
        };

        var rawRecords = new List<RawSourceRecord>();
        var predictions = new List<PredictionRecord>();
        var experiments = new List<ExperimentalResult>();
        for (var index = 0; index < 6; index++)
        {
            var rowNumber = index + 2;
            var compound = compounds[index];
            var predictionRawJson = JsonSerializer.Serialize(predictionRows[index]);
            var experimentRawJson = JsonSerializer.Serialize(experimentRows[index]);
            var predictionRaw = CreateRaw("prediction", index, predictionImport.Id, rowNumber, predictionRawJson);
            var experimentRaw = CreateRaw("experiment", index, experimentalImport.Id, rowNumber, experimentRawJson);
            rawRecords.AddRange([predictionRaw, experimentRaw]);

            predictions.Add(new PredictionRecord
            {
                Id = Id($"prediction/{index + 1}"),
                PredictionBatchId = predictionBatch.Id,
                CompoundId = compound.Id,
                Endpoint = AqueousSolubilityEndpoint.Endpoint,
                ScoreType = ScoreType.MolecularProperty,
                Origin = PredictionOrigin.SyntheticFixture,
                OriginalValueText = "-1.0",
                PredictedValue = -1.0,
                Unit = AqueousSolubilityEndpoint.Unit,
                Qualifier = MeasurementQualifier.EqualTo,
                PredictedAt = CreatedAt.AddDays(1),
                RecordedAt = CreatedAt.AddDays(1),
                RawSourceRecordId = predictionRaw.Id,
                SourceColumnReference = "predicted_value [column 2]",
                SourcePredictionIdentifier = $"synthetic-property-{index + 1}",
                DataClassification = DataClassification.Synthetic,
            });
            experiments.Add(new ExperimentalResult
            {
                Id = Id($"result/{index + 1}"),
                ResearchProgramId = program.Id,
                DiscoveryCycleId = cycle.Id,
                CompoundId = compound.Id,
                AssayDefinitionId = assay.Id,
                ImportBatchId = experimentalImport.Id,
                RawSourceRecordId = experimentRaw.Id,
                SourceColumnReference = "measured_value [column 2]",
                OriginalValueText = "-1.25",
                OriginalValue = -1.25,
                OriginalUnit = AqueousSolubilityEndpoint.Unit,
                Qualifier = MeasurementQualifier.EqualTo,
                OutcomeStatus = ExperimentalOutcomeStatus.Measured,
                MeasuredAt = CreatedAt.AddDays(2),
                AvailableAt = CreatedAt.AddDays(2),
                RecordedAt = CreatedAt.AddDays(2),
                DataClassification = DataClassification.Synthetic,
            });
        }

        return new SyntheticPropertyGoldenData(
            dataset, program, cycle, provider, modelVersion, plan, assay,
            predictionImport, experimentalImport, compounds, identifiers,
            predictionBatch, rawRecords, predictions, experiments);
    }

    private static ImportBatch CreateImport(
        SourceDataset dataset,
        ResearchProgram program,
        DiscoveryCycle cycle,
        ImportKind kind,
        string fileName,
        byte[] file)
    {
        var checksum = EvidenceHash.Sha256Hex(file);
        return new ImportBatch
        {
            Id = Id($"import/{kind}"),
            SourceDatasetId = dataset.Id,
            ResearchProgramId = program.Id,
            DiscoveryCycleId = cycle.Id,
            Kind = kind,
            SourceFileName = fileName,
            SourceFileSha256 = checksum,
            SourceFileSizeBytes = file.LongLength,
            MappingVersion = MappingVersion,
            Status = ImportBatchStatus.Committed,
            SourceRowCount = 6,
            AcceptedRowCount = 6,
            RejectedRowCount = 0,
            StagedRawRecordCount = 6,
            MappedRecordCount = 6,
            StagedOnlyRecordCount = 0,
            StartedAt = CreatedAt,
            CompletedAt = CreatedAt,
            ImportedBy = "MoleculeBridge synthetic demo fixture",
        };
    }

    private static RawSourceRecord CreateRaw(string kind, int index, Guid batchId, int rowNumber, string rawJson) => new()
    {
        Id = Id($"raw/{kind}/{index + 1}"),
        ImportBatchId = batchId,
        RowNumber = rowNumber,
        ColumnRange = "1-2",
        RawContentJson = rawJson,
        RawContentSha256 = EvidenceHash.Sha256Hex(Encoding.UTF8.GetBytes(rawJson)),
        ParseStatus = RawRecordParseStatus.Parsed,
    };

    private static byte[] CreateCsv(string header, IReadOnlyList<string[]> rows)
    {
        var content = string.Join('\n', new[] { header }.Concat(rows.Select(row => string.Join(',', row)))) + "\n";
        return Encoding.UTF8.GetBytes(content);
    }

    private static Guid Id(string name)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"moleculebridge/synthetic-property-golden/{name}"))[..16];
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x80);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes);
    }

    private sealed record SyntheticPropertyGoldenData(
        SourceDataset Dataset,
        ResearchProgram Program,
        DiscoveryCycle Cycle,
        ModelProvider Provider,
        ModelVersion ModelVersion,
        EvaluationPlan Plan,
        AssayDefinition Assay,
        ImportBatch PredictionImport,
        ImportBatch ExperimentalImport,
        IReadOnlyList<Compound> Compounds,
        IReadOnlyList<CompoundIdentifier> Identifiers,
        PredictionBatch PredictionBatch,
        IReadOnlyList<RawSourceRecord> RawRecords,
        IReadOnlyList<PredictionRecord> Predictions,
        IReadOnlyList<ExperimentalResult> ExperimentalResults);
}
