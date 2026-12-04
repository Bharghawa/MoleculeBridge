using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Infrastructure.Fixtures;

/// <summary>
/// Deterministic, entirely SYNTHETIC demonstration data. All records are classified as
/// <see cref="DataClassification.Synthetic"/> and labelled "[SYNTHETIC]". The values are invented
/// to exercise persistence and future rule paths. They are not experimental evidence and must
/// never be aggregated with public historical (CACHE) records.
/// </summary>
public static class SyntheticDemoFixture
{
    public const string Label = "[SYNTHETIC]";
    public const string DatasetKey = "synthetic-demo-fixture-v1";
    public const string ProgramKey = "SYN-DEMO";
    public const string IdentifierNamespace = "SYNTHETIC-DEMO:compound-id";
    public const string RuleSetVersion = "synthetic-fixture/1";

    /// <summary>Fixed reference time, so every build of the fixture produces identical timestamps.</summary>
    public static readonly DateTimeOffset T0 = new(2025, 1, 6, 9, 0, 0, TimeSpan.Zero);

    private const DataClassification Synthetic = DataClassification.Synthetic;

    public static SyntheticDemoData Build()
    {
        var d = new SyntheticDemoData();

        d.Dataset = new SourceDataset
        {
            Id = Id("dataset"),
            Key = DatasetKey,
            Name = $"{Label} MoleculeBridge demonstration fixture",
            DataClassification = Synthetic,
            Publisher = "MoleculeBridge (generated test fixture)",
            License = "Synthetic test data generated for MoleculeBridge; no third-party data or rights.",
            Attribution = "Generated deterministically by MoleculeBridge for software testing. Not experimental evidence.",
            KnownLimitations = "Invented values. Not suitable for scientific conclusions or model performance claims.",
            CreatedAt = T0,
        };

        var targetA = new ScientificTarget
        {
            Id = Id("target/A"), Key = "SYN-TGT-A", Symbol = "SYNKA", Name = $"{Label} Kinase A",
            ConstructDescription = $"{Label} catalytic-domain construct v1", ConstructReference = "SYN-CONSTRUCT-A1",
            DataClassification = Synthetic,
        };
        var targetB = new ScientificTarget
        {
            Id = Id("target/B"), Key = "SYN-TGT-B", Symbol = "SYNKB", Name = $"{Label} Kinase B (off-target)",
            ConstructDescription = $"{Label} full-length construct v1", ConstructReference = "SYN-CONSTRUCT-B1",
            DataClassification = Synthetic,
        };
        d.Targets.AddRange([targetA, targetB]);

        d.Program = new ResearchProgram
        {
            Id = Id("program"), Key = ProgramKey, Name = $"{Label} Demonstration kinase program",
            Description = "Synthetic program used to exercise MoleculeBridge persistence and evidence rules.",
            DataClassification = Synthetic, Status = ProgramStatus.Active, PrimaryTargetId = targetA.Id, CreatedAt = T0,
        };
        var cycle1 = new DiscoveryCycle { Id = Id("cycle/1"), ResearchProgramId = d.Program.Id, SourceRoundKey = "SYN-C1", Name = $"{Label} Cycle 1", SequenceNumber = 1, StartedAt = T0 };
        var cycle2 = new DiscoveryCycle { Id = Id("cycle/2"), ResearchProgramId = d.Program.Id, SourceRoundKey = "SYN-C2", Name = $"{Label} Cycle 2", SequenceNumber = 2, StartedAt = T0.AddDays(20) };
        d.Cycles.AddRange([cycle1, cycle2]);

        d.Provider = new ModelProvider { Id = Id("provider"), Name = $"{Label} Simulated Provider", DataClassification = Synthetic };
        var modelComplete = new ModelVersion
        {
            Id = Id("model/complete"), ModelProviderId = d.Provider.Id, ModelName = $"{Label} SimAffinity", Version = "1.0.0",
            ScoreType = ScoreType.PActivity, ScoreDirection = ScoreDirection.HigherIsBetter, Endpoint = "KD", ScoreUnit = "pKD",
            ReleasedAt = T0.AddDays(-30), DataClassification = Synthetic,
        };
        // Missing model metadata: no version, score type or direction declared.
        var modelIncomplete = new ModelVersion
        {
            Id = Id("model/incomplete"), ModelProviderId = d.Provider.Id, ModelName = $"{Label} SimAffinity-Unregistered",
            DataClassification = Synthetic,
        };
        d.ModelVersions.AddRange([modelComplete, modelIncomplete]);

        var assayKd = new AssayDefinition
        {
            Id = Id("assay/spr-kd"), Key = "SYN-SPR-KD", Name = $"{Label} SPR binding affinity", Method = "SPR", Endpoint = "KD",
            ProtocolVersion = "SYN-PROTOCOL-1.0", ScientificTargetId = targetA.Id, DefaultUnit = "nM", DataClassification = Synthetic,
        };
        var assayIc50 = new AssayDefinition
        {
            Id = Id("assay/biochem-ic50"), Key = "SYN-BIOCHEM-IC50", Name = $"{Label} Biochemical inhibition", Method = "Biochemical", Endpoint = "IC50",
            ProtocolVersion = "SYN-PROTOCOL-2.0", ScientificTargetId = targetA.Id, DefaultUnit = "µM", DataClassification = Synthetic,
        };
        // Missing protocol version is intentional.
        var assayPct = new AssayDefinition
        {
            Id = Id("assay/spr-pct"), Key = "SYN-SPR-PCTBIND", Name = $"{Label} SPR single-concentration percent binding", Method = "SPR",
            Endpoint = "PercentBinding", ScientificTargetId = targetA.Id, DefaultUnit = "%", DataClassification = Synthetic,
        };
        d.Assays.AddRange([assayKd, assayIc50, assayPct]);

        for (var n = 1; n <= 12; n++)
        {
            var code = $"SYN-{n:0000}";
            var compound = new Compound { Id = Id($"compound/{code}"), DisplayLabel = $"{Label} {code}", DataClassification = Synthetic, CreatedAt = T0 };
            compound.Identifiers.Add(new CompoundIdentifier
            {
                Id = Id($"identifier/{code}"), CompoundId = compound.Id, Namespace = IdentifierNamespace, ExternalId = code, SourceDatasetId = d.Dataset.Id,
            });
            d.Compounds.Add(compound);
        }

        Compound C(int n) => d.Compounds[n - 1];

        // Nominations are kept separate from numerical predictions and carry no score.
        for (var n = 1; n <= 10; n++)
        {
            d.Nominations.Add(new CompoundNomination
            {
                Id = Id($"nomination/{n}"), ResearchProgramId = d.Program.Id, DiscoveryCycleId = cycle1.Id, CompoundId = C(n).Id,
                NominatedBy = $"{Label} Team Alpha", SourceNominationId = $"SYN-NOM-{n:000}", NominatedAt = T0.AddHours(n), RecordedAt = T0.AddDays(1),
                DataClassification = Synthetic,
            });
        }

        d.Nominations.Add(new CompoundNomination
        {
            Id = Id("nomination/11"), ResearchProgramId = d.Program.Id, DiscoveryCycleId = cycle2.Id, CompoundId = C(11).Id,
            NominatedBy = $"{Label} Team Beta", SourceNominationId = "SYN-NOM-011", RecordedAt = T0.AddDays(21), DataClassification = Synthetic,
        });

        BuildPredictions(d, cycle1, cycle2, modelComplete, modelIncomplete, targetA);
        BuildExperiments(d, cycle1, cycle2, assayKd, assayIc50, assayPct, targetA, targetB);
        BuildPlansAndReview(d);

        d.AuditEvents.Add(new AuditEvent
        {
            Id = Id("audit/seed"), OccurredAt = T0, Actor = "MoleculeBridge synthetic fixture", Action = "fixture.seeded",
            EntityType = nameof(SourceDataset), EntityId = d.Dataset.Id.ToString(), Reason = $"{Label} Deterministic demonstration data",
        });

        return d;
    }

    private static void BuildPredictions(SyntheticDemoData d, DiscoveryCycle cycle1, DiscoveryCycle cycle2, ModelVersion complete, ModelVersion incomplete, ScientificTarget targetA)
    {
        // pKD is unitless; the unit column records the declared scale.
        (int Compound, string Value)[] cycle1Values =
            [(1, "7.0"), (2, "6.2"), (3, "5.5"), (4, "8.0"), (5, "6.8"), (6, "7.4"), (7, "6.0"), (8, "5.0")];
        var rows = cycle1Values.Select(v => new[] { $"SYN-{v.Compound:0000}", "KD", "SPR", "SYN-TGT-A", v.Value, "pKD", "=", T0.AddDays(1).ToString("O") }).ToList();
        (int Compound, string Value)[] cycle2Values = [(11, "0.73"), (12, "0.41")];
        rows.AddRange(cycle2Values.Select(v => new[] { $"SYN-{v.Compound:0000}", "", "", "", v.Value, "", "", "" }));

        var batch = AddImportBatch(d, "predictions", "synthetic_predictions_v1.csv", "synthetic-predictions/1", ImportKind.Predictions,
            ["compound_id", "endpoint", "assay_context", "target_key", "value", "unit", "qualifier", "predicted_at"], rows, cycleId: null);

        var withModel = new PredictionBatch
        {
            Id = Id("prediction-batch/1"), ResearchProgramId = d.Program.Id, DiscoveryCycleId = cycle1.Id, ModelVersionId = complete.Id, ImportBatchId = batch.Id,
            Label = $"{Label} SimAffinity 1.0.0 cycle 1 predictions", SubmittedAt = T0.AddDays(1), RecordedAt = T0.AddDays(1), DataClassification = Synthetic,
        };
        // Missing model metadata: the model version is registered without version or score semantics, and there are no prediction timestamps.
        var withoutMetadata = new PredictionBatch
        {
            Id = Id("prediction-batch/2"), ResearchProgramId = d.Program.Id, DiscoveryCycleId = cycle2.Id, ModelVersionId = incomplete.Id, ImportBatchId = batch.Id,
            Label = $"{Label} Unversioned model cycle 2 predictions", RecordedAt = T0.AddDays(21), DataClassification = Synthetic,
        };
        d.PredictionBatches.AddRange([withModel, withoutMetadata]);

        for (var i = 0; i < cycle1Values.Length; i++)
        {
            var (n, text) = cycle1Values[i];
            d.Predictions.Add(new PredictionRecord
            {
                Id = Id($"prediction/{n}/r1"), PredictionBatchId = withModel.Id, CompoundId = d.Compounds[n - 1].Id,
                CompoundNominationId = d.Nominations[n - 1].Id, ScientificTargetId = targetA.Id, AssayContext = "SPR", Endpoint = "KD",
                ScoreType = ScoreType.PActivity, Origin = PredictionOrigin.SyntheticFixture, OriginalValueText = text, PredictedValue = double.Parse(text, System.Globalization.CultureInfo.InvariantCulture),
                Unit = "pKD", Qualifier = MeasurementQualifier.EqualTo, PredictedAt = T0.AddDays(1), RecordedAt = T0.AddDays(1),
                RawSourceRecordId = d.RawRecords.Single(r => r.ImportBatchId == batch.Id && r.RowNumber == i + 2).Id, SourceColumnReference = "value [column 5]",
                DataClassification = Synthetic,
            });
        }

        for (var i = 0; i < cycle2Values.Length; i++)
        {
            var (n, text) = cycle2Values[i];
            d.Predictions.Add(new PredictionRecord
            {
                Id = Id($"prediction/{n}/r1"), PredictionBatchId = withoutMetadata.Id, CompoundId = d.Compounds[n - 1].Id,
                CompoundNominationId = n == 11 ? d.Nominations[10].Id : null, ScoreType = ScoreType.Unknown, OriginalValueText = text,
                Origin = PredictionOrigin.SyntheticFixture,
                PredictedValue = double.Parse(text, System.Globalization.CultureInfo.InvariantCulture), RecordedAt = T0.AddDays(21),
                RawSourceRecordId = d.RawRecords.Single(r => r.ImportBatchId == batch.Id && r.RowNumber == cycle1Values.Length + i + 2).Id,
                SourceColumnReference = "value [column 5]", DataClassification = Synthetic,
            });
        }

        // Superseded revision: the original SYN-0003 prediction is preserved and a correction supersedes it.
        var original = d.Predictions.Single(p => p.Id == Id("prediction/3/r1"));
        var revision = original.CreateRevision($"{Label} Provider-submitted correction of a transcription error", T0.AddDays(3), r =>
        {
            r.OriginalValueText = "5.8";
            r.PredictedValue = 5.8;
        });
        revision.Id = Id("prediction/3/r2");
        d.Predictions.Add(revision);
    }

    private static void BuildExperiments(SyntheticDemoData d, DiscoveryCycle cycle1, DiscoveryCycle cycle2,
        AssayDefinition kd, AssayDefinition ic50, AssayDefinition pct, ScientificTarget targetA, ScientificTarget targetB)
    {
        var specs = new List<ExperimentSpec>
        {
            new(1, kd, targetA, cycle1, 1, "100", "nM", MeasurementQualifier.EqualTo, ExperimentalOutcomeStatus.Measured, null),
            new(2, kd, targetA, cycle1, 1, "0.5", "µM", MeasurementQualifier.EqualTo, ExperimentalOutcomeStatus.Measured, null),
            new(3, kd, targetA, cycle1, 1, "2E-6", "M", MeasurementQualifier.EqualTo, ExperimentalOutcomeStatus.Measured, null),
            // Legitimate experimental replicates of the same compound and assay.
            new(4, kd, targetA, cycle1, 1, "12", "nM", MeasurementQualifier.EqualTo, ExperimentalOutcomeStatus.Measured, null),
            new(4, kd, targetA, cycle1, 2, "15", "nM", MeasurementQualifier.EqualTo, ExperimentalOutcomeStatus.Measured, null),
            new(4, kd, targetA, cycle1, 3, "11", "nM", MeasurementQualifier.EqualTo, ExperimentalOutcomeStatus.Measured, null),
            // Incompatible endpoint: IC50 cannot be compared with a KD prediction.
            new(5, ic50, targetA, cycle1, 1, "0.8", "uM", MeasurementQualifier.EqualTo, ExperimentalOutcomeStatus.Measured, null),
            // Target mismatch: measured against the off-target construct.
            new(6, kd, targetB, cycle1, 1, "250", "nM", MeasurementQualifier.EqualTo, ExperimentalOutcomeStatus.Measured, null),
            // Missing measurements: pending and failed results are not inactive.
            new(7, kd, targetA, cycle1, null, null, null, null, ExperimentalOutcomeStatus.Pending, $"{Label} Awaiting measurement"),
            new(8, kd, targetA, cycle1, null, "QC failed: no binding curve", null, null, ExperimentalOutcomeStatus.Failed, $"{Label} Assay quality control failure"),
            // Censored value: the bound is kept together with its qualifier.
            new(9, kd, targetA, cycle1, 1, "10", "µM", MeasurementQualifier.GreaterThan, ExperimentalOutcomeStatus.Measured, null),
            // SYN-0010 is nominated but has no experimental row at all.
            new(11, pct, targetA, cycle2, 1, "45", "%", MeasurementQualifier.EqualTo, ExperimentalOutcomeStatus.Measured, null),
            new(12, kd, targetA, cycle2, null, null, null, null, ExperimentalOutcomeStatus.Unavailable, $"{Label} Sample unavailable"),
        };

        var rows = specs.Select(s => new[]
        {
            $"SYN-{s.Compound:0000}", s.Assay.Key, s.Target.Key, s.Replicate?.ToString() ?? "", s.ValueText ?? "", s.Unit ?? "",
            s.Qualifier is null ? "" : s.Qualifier.ToString()!, s.Status.ToString(),
        }).ToList();
        var batch = AddImportBatch(d, "experiments", "synthetic_experiments_v1.csv", "synthetic-experiments/1", ImportKind.ExperimentalResults,
            ["compound_id", "assay_key", "target_key", "replicate", "value", "unit", "qualifier", "status"], rows, cycleId: null);

        for (var i = 0; i < specs.Count; i++)
        {
            var s = specs[i];
            double? value = s.Status == ExperimentalOutcomeStatus.Measured
                ? double.Parse(s.ValueText!, System.Globalization.CultureInfo.InvariantCulture)
                : null;
            var normalized = ConcentrationNormalizer.TryToMolar(value, s.Unit);
            var isCycle1 = s.Cycle.Id == cycle1.Id;
            d.Experiments.Add(new ExperimentalResult
            {
                Id = Id($"experiment/row/{i + 2}"), ResearchProgramId = d.Program.Id, DiscoveryCycleId = s.Cycle.Id, CompoundId = d.Compounds[s.Compound - 1].Id,
                AssayDefinitionId = s.Assay.Id, ScientificTargetId = s.Target.Id, ImportBatchId = batch.Id,
                RawSourceRecordId = d.RawRecords.Single(r => r.ImportBatchId == batch.Id && r.RowNumber == i + 2).Id, SourceColumnReference = "value [column 5]",
                ReplicateNumber = s.Replicate, ReplicateReference = s.Replicate is null ? null : $"SYN-{s.Compound:0000}-R{s.Replicate}",
                OriginalValueText = s.ValueText, OriginalValue = value, OriginalUnit = s.Unit, Qualifier = s.Qualifier,
                NormalizedValue = normalized, NormalizedUnit = normalized is null ? null : ConcentrationNormalizer.MolarUnit,
                NormalizationMethod = normalized is null ? null : ConcentrationNormalizer.MethodVersion,
                OutcomeStatus = s.Status,
                MeasuredAt = s.Status == ExperimentalOutcomeStatus.Measured && isCycle1 ? T0.AddDays(8) : null,
                // Availability is known for cycle 1 only. Cycle 2 availability stays unknown (null).
                AvailableAt = isCycle1 && s.Status != ExperimentalOutcomeStatus.Pending ? T0.AddDays(10) : null,
                RecordedAt = T0.AddDays(10), Notes = s.Notes, DataClassification = Synthetic,
            });
        }
    }

    private static void BuildPlansAndReview(SyntheticDemoData d)
    {
        var v1 = new EvaluationPlan
        {
            Id = Id("plan/v1"), ResearchProgramId = d.Program.Id, PlanKey = "SYN-KD-PRIMARY", Version = 1, Endpoint = "KD",
            AssayContext = "SPR; SYN-PROTOCOL-1.0; target SYN-TGT-A / SYN-CONSTRUCT-A1",
            CohortDefinition = $"{Label} Cycle 1 nominations of Team Alpha",
            OutcomeDefinition = $"{Label} Hit when measured KD is at or below the threshold; censored, pending, failed and unavailable results are not inactive.",
            Threshold = 1e-6, ThresholdUnit = "M", ThresholdQualifier = MeasurementQualifier.LessThanOrEqualTo,
            ReplicatePolicy = $"{Label} Not defined; replicates are reported individually and no aggregate is computed.",
            PlanJson = """{"nominationCohortComplete":true}""",
            CreatedAt = T0.AddDays(4),
        };
        v1.Freeze(T0.AddDays(5));
        var v2 = v1.CreateNextVersion($"{Label} Demonstration change: tighten the threshold to 500 nM", T0.AddDays(12));
        v2.Id = Id("plan/v2");
        v2.Threshold = 5e-7;
        d.Plans.AddRange([v1, v2]);

        ExperimentalResult Result(int compound) => d.Experiments.First(e => e.CompoundId == d.Compounds[compound - 1].Id);
        PredictionRecord Prediction(int compound) => d.Predictions.First(p => p.CompoundId == d.Compounds[compound - 1].Id && p.RevisionNumber == 1);

        // Expected fixture reconciliations. They were written by hand to exercise the schema; no reconciliation engine produced them.
        var matched = Reconciliation("matched-1", v1, Prediction(1), Result(1), MatchState.Matched, EligibilityStatus.Eligible, null, "Same compound, target, construct, assay and endpoint.");
        var endpoint = Reconciliation("endpoint-5", v1, Prediction(5), Result(5), MatchState.Incompatible, EligibilityStatus.Ineligible, "R06", "KD prediction cannot be compared with an IC50 measurement.");
        var target = Reconciliation("target-6", v1, Prediction(6), Result(6), MatchState.Incompatible, EligibilityStatus.Ineligible, "R04", "Measurement target SYN-TGT-B differs from predicted target SYN-TGT-A.");
        d.Reconciliations.AddRange([matched, endpoint, target]);

        var endpointFinding = Finding("R06", FindingSeverity.Blocking, "Endpoint mismatch: KD vs IC50.", "KD", "IC50", reconciliation: endpoint);
        var targetFinding = Finding("R04", FindingSeverity.Blocking, "Target mismatch blocks comparison.", "SYN-TGT-A", "SYN-TGT-B", reconciliation: target);
        var metadataFinding = Finding("R10", FindingSeverity.Warning, "Model version and score semantics are missing; no model-specific numeric conclusion.", "declared version and score type", "null / Unknown",
            prediction: d.Predictions.Single(p => p.Id == Id("prediction/11/r1")));
        var pendingFinding = Finding("R14", FindingSeverity.Information, "Result pending; not treated as inactive.", "Measured", "Pending",
            experiment: Result(7));
        d.Findings.AddRange([endpointFinding, targetFinding, metadataFinding, pendingFinding]);

        d.Reviews.Add(new ReviewDecision
        {
            Id = Id("review/target-6"), ValidationFindingId = targetFinding.Id, ReviewerName = $"{Label} Reviewer A", ReviewerRole = "Synthetic demonstration reviewer",
            Decision = ReviewDecisionType.Accept, Reason = $"{Label} Confirmed the target mismatch; the comparison stays blocked.",
            EvidenceReference = "synthetic_experiments_v1.csv row 9", DecidedAt = T0.AddDays(13),
        });

        var run = new EvaluationRun
        {
            Id = Id("evaluation-run/1"), EvaluationPlanId = v1.Id, EngineVersion = "not-implemented/fixture-only", RuleSetVersion = RuleSetVersion,
            Status = EvaluationRunStatus.Created, CreatedAt = T0.AddDays(14), DataClassification = Synthetic,
            Notes = $"{Label} Records exact inputs and plan version only; no metrics are computed in this phase.",
            InputHash = string.Empty,
        };
        run.Inputs.Add(new EvaluationRunInput { Id = Id("evaluation-input/1"), EvaluationRunId = run.Id, Role = EvaluationInputRole.ReconciliationResult, ReconciliationResultId = matched.Id, Included = true });
        run.Inputs.Add(new EvaluationRunInput { Id = Id("evaluation-input/2"), EvaluationRunId = run.Id, Role = EvaluationInputRole.ReconciliationResult, ReconciliationResultId = endpoint.Id, Included = false, ExclusionReason = "R06 incompatible endpoint" });
        run.Inputs.Add(new EvaluationRunInput { Id = Id("evaluation-input/3"), EvaluationRunId = run.Id, Role = EvaluationInputRole.ReconciliationResult, ReconciliationResultId = target.Id, Included = false, ExclusionReason = "R04 target mismatch" });
        run.InputHash = ComputeInputHash(v1, run.Inputs);
        d.EvaluationRuns.Add(run);
    }

    /// <summary>Hash over the plan version and the ordered input references. A different plan version or input set produces a different hash.</summary>
    public static string ComputeInputHash(EvaluationPlan plan, IEnumerable<EvaluationRunInput> inputs)
    {
        var lines = inputs
            .Select(i => $"{i.Role}|{i.CompoundNominationId ?? i.PredictionRecordId ?? i.ExperimentalResultId ?? i.ReconciliationResultId}|{i.Included}")
            .Order(StringComparer.Ordinal);
        return EvidenceHash.Sha256Hex($"plan:{plan.Id}|{plan.PlanKey}|v{plan.Version}\n{string.Join('\n', lines)}");
    }

    private static ReconciliationResult Reconciliation(string key, EvaluationPlan plan, PredictionRecord prediction, ExperimentalResult result,
        MatchState state, EligibilityStatus eligibility, string? code, string reason) => new()
    {
        Id = Id($"reconciliation/{key}"), EvaluationPlanId = plan.Id, RuleSetVersion = RuleSetVersion, CompoundNominationId = prediction.CompoundNominationId,
        PredictionRecordId = prediction.Id, ExperimentalResultId = result.Id, MatchState = state, Eligibility = eligibility, ReasonCode = code,
        Reason = $"{Label} {reason}", CreatedAt = T0.AddDays(13), DataClassification = Synthetic,
    };

    private static ValidationFinding Finding(string rule, FindingSeverity severity, string message, string expected, string actual,
        ReconciliationResult? reconciliation = null, PredictionRecord? prediction = null, ExperimentalResult? experiment = null) => new()
    {
        Id = Id($"finding/{rule}/{reconciliation?.Id ?? prediction?.Id ?? experiment?.Id}"), RuleCode = rule, RuleVersion = RuleSetVersion,
        Severity = severity, Message = $"{Label} {message}", ExpectedValue = expected, ActualValue = actual,
        ReconciliationResultId = reconciliation?.Id, PredictionRecordId = prediction?.Id, ExperimentalResultId = experiment?.Id, CreatedAt = T0.AddDays(13),
    };

    private static ImportBatch AddImportBatch(SyntheticDemoData d, string key, string fileName, string mappingVersion, ImportKind kind,
        string[] header, IReadOnlyList<string[]> rows, Guid? cycleId)
    {
        var fileText = string.Join('\n', new[] { header }.Concat(rows).Select(r => string.Join(',', r))) + "\n";
        var fileBytes = Encoding.UTF8.GetBytes(fileText);
        var batch = new ImportBatch
        {
            Id = Id($"import/{key}"), SourceDatasetId = d.Dataset.Id, ResearchProgramId = d.Program.Id, DiscoveryCycleId = cycleId, Kind = kind,
            SourceFileName = fileName, SourceFileSha256 = EvidenceHash.Sha256Hex(fileBytes), SourceFileSizeBytes = fileBytes.Length,
            MappingVersion = mappingVersion, Status = ImportBatchStatus.Committed, SourceRowCount = rows.Count, AcceptedRowCount = rows.Count, RejectedRowCount = 0,
            StartedAt = T0.AddDays(1), CompletedAt = T0.AddDays(1), ImportedBy = "MoleculeBridge synthetic fixture",
        };
        d.ImportBatches.Add(batch);
        d.SyntheticFiles[fileName] = fileText;

        for (var i = 0; i < rows.Count; i++)
        {
            var json = JsonSerializer.Serialize(rows[i]);
            d.RawRecords.Add(new RawSourceRecord
            {
                Id = Id($"raw/{key}/{i + 2}"), ImportBatchId = batch.Id, RowNumber = i + 2, ColumnRange = $"1-{header.Length}",
                RawContentJson = json, RawContentSha256 = EvidenceHash.Sha256Hex(json), ParseStatus = RawRecordParseStatus.Parsed,
            });
        }

        return batch;
    }

    /// <summary>Stable GUID derived from a fixture-relative name.</summary>
    public static Guid Id(string name)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"moleculebridge/synthetic-demo/{name}"));
        var bytes = hash.AsSpan(0, 16).ToArray();
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x80); // version 8 (custom), per RFC 9562
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // RFC variant
        return new Guid(bytes);
    }

    private sealed record ExperimentSpec(int Compound, AssayDefinition Assay, ScientificTarget Target, DiscoveryCycle Cycle, int? Replicate,
        string? ValueText, string? Unit, MeasurementQualifier? Qualifier, ExperimentalOutcomeStatus Status, string? Notes);
}

/// <summary>An in-memory graph of the synthetic fixture records.</summary>
public sealed class SyntheticDemoData
{
    public SourceDataset Dataset { get; set; } = null!;
    public ResearchProgram Program { get; set; } = null!;
    public ModelProvider Provider { get; set; } = null!;
    public List<ScientificTarget> Targets { get; } = [];
    public List<DiscoveryCycle> Cycles { get; } = [];
    public List<ModelVersion> ModelVersions { get; } = [];
    public List<AssayDefinition> Assays { get; } = [];
    public List<Compound> Compounds { get; } = [];
    public List<CompoundNomination> Nominations { get; } = [];
    public List<ImportBatch> ImportBatches { get; } = [];
    public List<RawSourceRecord> RawRecords { get; } = [];
    public List<PredictionBatch> PredictionBatches { get; } = [];
    public List<PredictionRecord> Predictions { get; } = [];
    public List<ExperimentalResult> Experiments { get; } = [];
    public List<EvaluationPlan> Plans { get; } = [];
    public List<ReconciliationResult> Reconciliations { get; } = [];
    public List<ValidationFinding> Findings { get; } = [];
    public List<ReviewDecision> Reviews { get; } = [];
    public List<EvaluationRun> EvaluationRuns { get; } = [];
    public List<AuditEvent> AuditEvents { get; } = [];

    /// <summary>The generated synthetic source file text, keyed by file name. The import batch checksums are computed from these bytes.</summary>
    public Dictionary<string, string> SyntheticFiles { get; } = new(StringComparer.Ordinal);
}
