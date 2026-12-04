using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Tests.Scientific;

public sealed class ScientificValidationEngineTests
{
    private readonly ScientificValidationEngine _engine = new();

    [Fact]
    public void Compound_identity_conflicts_block_and_missing_or_structure_only_identity_requires_review()
    {
        var fixture = new ValidationFixture();
        var second = new Compound
        {
            Id = Guid.NewGuid(),
            DisplayLabel = "same structure, distinct source record",
            InChIKey = fixture.Compound.InChIKey,
            DataClassification = DataClassification.Synthetic,
        };
        var secondIdentifier = new CompoundIdentifier
        {
            Id = Guid.NewGuid(),
            CompoundId = second.Id,
            Namespace = fixture.Identifier.Namespace,
            ExternalId = fixture.Identifier.ExternalId,
            MappingStatus = IdentifierMappingStatus.Reviewed,
        };
        var noIdentifier = new Compound
        {
            Id = Guid.NewGuid(),
            DisplayLabel = "unidentified",
            DataClassification = DataClassification.Synthetic,
        };
        var context = fixture.Context(compounds: [fixture.Compound, second, noIdentifier],
            identifiers: [fixture.Identifier, secondIdentifier]);

        var findings = _engine.Validate(context).Findings;

        Assert.Contains(findings, f => f.RuleCode == "V03" && f.Outcome == ValidationOutcome.Blocked && f.CompoundId == fixture.Compound.Id);
        Assert.Contains(findings, f => f.RuleCode == "V03" && f.Outcome == ValidationOutcome.ReviewRequired && f.CompoundId == noIdentifier.Id);
        Assert.Contains(findings, f => f.RuleCode == "V03" && f.Outcome == ValidationOutcome.ReviewRequired
            && f.CompoundId == second.Id && f.Message.Contains("not merged", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Target_validation_distinguishes_match_mismatch_and_missing_construct()
    {
        var fixture = new ValidationFixture();
        var matching = _engine.Validate(fixture.Context()).Findings;
        Assert.Contains(matching, f => f.RuleCode == "V04" && f.ReconciliationResultId == fixture.Reconciliation.Id
            && f.Outcome == ValidationOutcome.Passed);

        var mismatchedTarget = CopyTarget(fixture.Target);
        mismatchedTarget.ProteinAccession = "SYN-ACCESSION-OTHER";
        var mismatch = _engine.Validate(fixture.Context(
            targets: [fixture.Target, mismatchedTarget],
            experiment: CopyExperiment(fixture.Experiment, e =>
            {
                e.ScientificTargetId = mismatchedTarget.Id;
                e.ScientificTarget = mismatchedTarget;
            }))).Findings;
        Assert.Contains(mismatch, f => f.RuleCode == "V04" && f.Outcome == ValidationOutcome.Blocked);

        var unknownConstruct = CopyTarget(fixture.Target);
        unknownConstruct.ConstructDescription = null;
        unknownConstruct.ConstructReference = null;
        var incomplete = _engine.Validate(fixture.Context(
            targets: [unknownConstruct],
            prediction: CopyPrediction(fixture.Prediction, p =>
            {
                p.ScientificTargetId = unknownConstruct.Id;
                p.ScientificTarget = unknownConstruct;
            }),
            experiment: CopyExperiment(fixture.Experiment, e =>
            {
                e.ScientificTargetId = unknownConstruct.Id;
                e.ScientificTarget = unknownConstruct;
            }))).Findings;
        Assert.Contains(incomplete, f => f.RuleCode == "V04" && f.Outcome == ValidationOutcome.ReviewRequired);
    }

    [Fact]
    public void Endpoint_validation_allows_matching_family_and_blocks_incompatible_endpoints_and_methods()
    {
        var fixture = new ValidationFixture();
        var matching = _engine.Validate(fixture.Context()).Findings;
        Assert.Contains(matching, f => f.RuleCode == "V06" && f.Outcome == ValidationOutcome.Passed);

        var ic50Assay = CopyAssay(fixture.Assay, a => { a.Endpoint = "IC50"; a.Method = "Biochemical"; });
        var incompatible = _engine.Validate(fixture.Context(
            assay: ic50Assay)).Findings;
        Assert.Contains(incompatible, f => f.RuleCode == "V06" && f.Outcome == ValidationOutcome.Blocked);
        Assert.Contains(incompatible, f => f.RuleCode == "V07" && f.Outcome == ValidationOutcome.Blocked);

        var dls = CopyAssay(fixture.Assay, a => a.Method = "DLS");
        var methodMismatch = _engine.Validate(fixture.Context(assay: dls)).Findings;
        Assert.Contains(methodMismatch, f => f.RuleCode == "V07" && f.Outcome == ValidationOutcome.Blocked);
    }

    [Fact]
    public void Compound_pairing_is_checked_only_for_the_existing_reconciliation()
    {
        var fixture = new ValidationFixture();
        var differentCompound = new Compound { Id = Guid.NewGuid(), DisplayLabel = "different", DataClassification = DataClassification.Synthetic };
        var experiment = CopyExperiment(fixture.Experiment, e =>
        {
            e.CompoundId = differentCompound.Id;
            e.Compound = differentCompound;
        });
        var findings = _engine.Validate(fixture.Context(
            compounds: [fixture.Compound, differentCompound],
            experiment: experiment)).Findings;

        Assert.Contains(findings, f => f.RuleCode == "V05" && f.Outcome == ValidationOutcome.Blocked);
    }

    [Fact]
    public void Missing_unknown_and_nonfinite_measurements_are_not_inactive_or_silently_normalized()
    {
        var fixture = new ValidationFixture();
        var noValue = CopyExperiment(fixture.Experiment, e =>
        {
            e.OriginalValue = null;
            e.OriginalValueText = "not reported";
            e.NormalizedValue = null;
            e.NormalizedUnit = null;
            e.NormalizationMethod = null;
        });
        var missing = _engine.Validate(fixture.Context(experiment: noValue)).Findings;
        Assert.Contains(missing, f => f.RuleCode == "V08" && f.Outcome == ValidationOutcome.ReviewRequired);

        var failed = CopyExperiment(fixture.Experiment, e =>
        {
            e.OutcomeStatus = ExperimentalOutcomeStatus.Failed;
            e.OriginalValue = null;
            e.OriginalValueText = "QC failed";
            e.NormalizedValue = null;
            e.NormalizedUnit = null;
            e.NormalizationMethod = null;
        });
        var failedFindings = _engine.Validate(fixture.Context(experiment: failed)).Findings;
        Assert.Contains(failedFindings, f => f.RuleCode == "V08" && f.Message.Contains("not an inactive", StringComparison.OrdinalIgnoreCase));

        var nonfinite = CopyExperiment(fixture.Experiment, e => e.OriginalValue = double.PositiveInfinity);
        Assert.Contains(_engine.Validate(fixture.Context(experiment: nonfinite)).Findings,
            f => f.RuleCode == "V08" && f.Outcome == ValidationOutcome.Blocked);

        var unsupported = CopyExperiment(fixture.Experiment, e =>
        {
            e.OriginalUnit = "ug/mL";
            e.NormalizedValue = null;
            e.NormalizedUnit = null;
            e.NormalizationMethod = null;
        });
        Assert.Contains(_engine.Validate(fixture.Context(experiment: unsupported)).Findings,
            f => f.RuleCode == "V08" && f.Outcome == ValidationOutcome.ReviewRequired && f.Message.Contains("unsupported", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Zero_is_valid_for_percent_binding_but_invalid_for_concentration()
    {
        var fixture = new ValidationFixture();
        var zeroPercent = CopyExperiment(fixture.Experiment, e =>
        {
            e.OriginalValue = 0;
            e.OriginalValueText = "0";
            e.OriginalUnit = "%";
            e.NormalizedValue = null;
            e.NormalizedUnit = null;
            e.NormalizationMethod = null;
        });
        var percentAssay = CopyAssay(fixture.Assay, a => a.Endpoint = "PercentBinding");
        var percentFindings = _engine.Validate(fixture.Context(experiment: zeroPercent, assay: percentAssay)).Findings;
        Assert.DoesNotContain(percentFindings, f => f.RuleCode == "V08" && f.Outcome == ValidationOutcome.Blocked);

        var zeroConcentration = CopyExperiment(fixture.Experiment, e => { e.OriginalValue = 0; e.OriginalValueText = "0"; });
        Assert.Contains(_engine.Validate(fixture.Context(experiment: zeroConcentration)).Findings,
            f => f.RuleCode == "V08" && f.Outcome == ValidationOutcome.Blocked);
    }

    [Fact]
    public void Censored_value_is_warned_and_never_promoted_to_an_exact_measurement()
    {
        var fixture = new ValidationFixture();
        var censored = CopyExperiment(fixture.Experiment, e =>
        {
            e.OriginalValue = 10;
            e.OriginalValueText = ">10";
            e.Qualifier = MeasurementQualifier.GreaterThan;
            e.OriginalUnit = "µM";
            e.NormalizedValue = 1e-5;
            e.NormalizedUnit = "M";
            e.NormalizationMethod = ConcentrationNormalizer.MethodVersion;
        });
        var findings = _engine.Validate(fixture.Context(experiment: censored)).Findings;
        Assert.Contains(findings, f => f.RuleCode == "V08" && f.Outcome == ValidationOutcome.Warning
            && f.Message.Contains("not treated as an exact", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Replicates_remain_separate_and_require_a_declared_policy()
    {
        var fixture = new ValidationFixture();
        var replicate = CopyExperiment(fixture.Experiment, e =>
        {
            e.Id = Guid.NewGuid();
            e.ReplicateNumber = 2;
            e.OriginalValue = 110;
            e.OriginalValueText = "110";
        });
        var findings = _engine.Validate(fixture.Context(
            experiments: [fixture.ToExperimentEvidence(fixture.Experiment, fixture.Assay), fixture.ToExperimentEvidence(replicate, fixture.Assay)],
            plan: CopyPlan(fixture.Plan, plan => plan.ReplicatePolicy = null))).Findings;
        var replicateFinding = Assert.Single(findings, f => f.RuleCode == "V09");
        Assert.Equal(ValidationOutcome.ReviewRequired, replicateFinding.Outcome);
        Assert.Equal(2, replicateFinding.Evidence.Count);
    }

    [Fact]
    public void Missing_model_metadata_and_unknown_timestamps_require_review_but_rank_scores_are_not_absolute_predictions()
    {
        var fixture = new ValidationFixture();
        var unknown = CopyPrediction(fixture.Prediction, p => p.PredictedAt = null);
        var unknownModelEvidence = new PredictionValidationEvidence(unknown, unknown.PredictionBatch, null, null,
            fixture.Compound, fixture.Target, fixture.RawRecord, fixture.Batch);
        var unknownFindings = _engine.Validate(fixture.Context(predictions: [unknownModelEvidence], prediction: unknown)).Findings;
        Assert.Contains(unknownFindings, f => f.RuleCode == "V10" && f.Outcome == ValidationOutcome.ReviewRequired);
        Assert.Contains(unknownFindings, f => f.RuleCode == "V11" && f.Outcome == ValidationOutcome.ReviewRequired);

        var rankingModel = CopyModelVersion(fixture.ModelVersion, m =>
        {
            m.ScoreType = ScoreType.Rank;
            m.ScoreDirection = ScoreDirection.HigherIsBetter;
            m.Endpoint = "rank";
            m.ScoreUnit = "rank";
        });
        var ranking = CopyPrediction(fixture.Prediction, p =>
        {
            p.ScoreType = ScoreType.Rank;
            p.Endpoint = "rank";
            p.Unit = "rank";
        });
        var rankingFindings = _engine.Validate(fixture.Context(prediction: ranking, modelVersion: rankingModel)).Findings;
        Assert.Contains(rankingFindings, f => f.RuleCode == "V10" && f.Outcome == ValidationOutcome.NotApplicable);
    }

    [Fact]
    public void Prediction_after_outcome_availability_is_blocked_and_unknown_plan_time_is_reviewed()
    {
        var fixture = new ValidationFixture();
        var leaked = CopyPrediction(fixture.Prediction, p => p.PredictedAt = fixture.Experiment.AvailableAt!.Value.AddMinutes(1));
        var blocked = _engine.Validate(fixture.Context(prediction: leaked)).Findings;
        Assert.Contains(blocked, f => f.RuleCode == "V11" && f.Outcome == ValidationOutcome.Blocked);

        var unknownPlanTime = CopyPlan(fixture.Plan, p => { p.FrozenAt = null; p.Status = EvaluationPlanStatus.Draft; });
        var review = _engine.Validate(fixture.Context(plan: unknownPlanTime)).Findings;
        Assert.Contains(review, f => f.RuleCode == "V11" && f.Outcome == ValidationOutcome.ReviewRequired);
    }

    [Fact]
    public void Data_classification_mismatch_blocks_and_missing_nomination_outcome_stays_unknown()
    {
        var fixture = new ValidationFixture();
        var historicalResult = CopyExperiment(fixture.Experiment, e => e.DataClassification = DataClassification.PublicHistorical);
        var classified = _engine.Validate(fixture.Context(experiment: historicalResult)).Findings;
        Assert.Contains(classified, f => f.RuleCode == "V02" && f.Outcome == ValidationOutcome.Blocked);

        var missingOutcome = _engine.Validate(fixture.Context(experiments: [])).Findings;
        Assert.Contains(missingOutcome, f => f.RuleCode == "V12" && f.Outcome == ValidationOutcome.ReviewRequired
            && f.Message.Contains("not an inactive", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(missingOutcome, f => f.RuleCode == "V10" && f.Outcome == ValidationOutcome.NotApplicable);
    }

    [Fact]
    public void Repeated_source_content_is_reported_without_deduplication()
    {
        var fixture = new ValidationFixture();
        var secondRow = new RawSourceRecord
        {
            Id = Guid.NewGuid(),
            ImportBatchId = fixture.Batch.Id,
            RowNumber = 3,
            RawContentJson = fixture.RawRecord.RawContentJson,
            RawContentSha256 = fixture.RawRecord.RawContentSha256,
            ParseStatus = RawRecordParseStatus.Parsed,
        };
        var result = _engine.Validate(fixture.Context(rawRecords: [fixture.RawRecord, secondRow]));
        var repeated = Assert.Single(result.Findings, f => f.RuleCode == "V13");
        Assert.Equal(ValidationOutcome.Warning, repeated.Outcome);
        Assert.Equal(2, repeated.Evidence.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Logarithmic_endpoints_allow_finite_zero_and_negative_values_without_relogging(double value)
    {
        var fixture = new ValidationFixture();
        var result = CopyExperiment(fixture.Experiment, e =>
        {
            e.OriginalValue = value;
            e.OriginalValueText = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            e.OriginalUnit = "pKD";
            e.NormalizedValue = null;
            e.NormalizedUnit = null;
        });
        var findings = _engine.Validate(fixture.Context(experiment: result,
            assay: CopyAssay(fixture.Assay, a => a.Endpoint = "pKD"))).Findings;
        Assert.DoesNotContain(findings, f => f.RuleCode == "V08"
            && f.Outcome is ValidationOutcome.Blocked or ValidationOutcome.ReviewRequired);
        Assert.Null(NegativeLogConcentrationConverter.TryConvert("pKD", value, "nM", MeasurementQualifier.EqualTo));
    }

    [Fact]
    public void Construct_presence_in_different_fields_does_not_confirm_a_match()
    {
        var fixture = new ValidationFixture();
        var predictedTarget = CopyTarget(fixture.Target);
        predictedTarget.ConstructDescription = null;
        var measuredTarget = CopyTarget(fixture.Target);
        measuredTarget.ConstructReference = null;
        var result = _engine.Validate(fixture.Context(
            prediction: CopyPrediction(fixture.Prediction, p => p.ScientificTarget = predictedTarget),
            experiment: CopyExperiment(fixture.Experiment, e => e.ScientificTarget = measuredTarget)));
        Assert.Contains(result.Findings, f => f.RuleCode == "V04" && f.ReconciliationResultId is not null
            && f.Outcome == ValidationOutcome.ReviewRequired);
    }

    [Fact]
    public void Equal_prediction_and_availability_times_block_prospective_use()
    {
        var fixture = new ValidationFixture();
        var prediction = CopyPrediction(fixture.Prediction, p =>
        {
            p.PredictedAt = fixture.Experiment.AvailableAt;
            p.RecordedAt = fixture.Experiment.AvailableAt!.Value;
        });
        var result = _engine.Validate(fixture.Context(prediction: prediction));
        Assert.Contains(result.Findings, f => f.RuleCode == "V11" && f.Outcome == ValidationOutcome.Blocked);
    }

    [Fact]
    public void Missing_compound_reference_requires_review_even_without_a_loaded_compound()
    {
        var fixture = new ValidationFixture();
        var result = _engine.Validate(fixture.Context(compounds: [], identifiers: []));
        Assert.Contains(result.Findings, f => f.RuleCode == "V03" && f.Outcome == ValidationOutcome.ReviewRequired);
    }

    [Fact]
    public void Historical_timing_is_not_promoted_to_prospective_validation()
    {
        var fixture = new ValidationFixture();
        var context = fixture.Context() with { RequestedClassification = DataClassification.PublicHistorical };
        var result = _engine.Validate(context);
        Assert.Contains(result.Findings, f => f.RuleCode == "V11" && f.Outcome == ValidationOutcome.ReviewRequired);
        Assert.DoesNotContain(result.Findings, f => f.RuleCode == "V11" && f.Outcome == ValidationOutcome.Passed);
    }

    [Fact]
    public void Repeated_validation_of_incompatible_evidence_is_deterministic()
    {
        var fixture = new ValidationFixture();
        var context = fixture.Context(assay: CopyAssay(fixture.Assay, a => a.Endpoint = "Ki"));
        var first = _engine.Validate(context);
        var second = _engine.Validate(context);
        Assert.Contains(first.Findings, f => f.RuleCode == "V06" && f.Outcome == ValidationOutcome.Blocked);
        Assert.Equal(first.Findings.Select(f => (f.RuleCode, f.Outcome, f.Message)),
            second.Findings.Select(f => (f.RuleCode, f.Outcome, f.Message)));
    }

    [Fact]
    public void Arbitrary_assay_context_is_not_interpreted_as_a_conflicting_method()
    {
        var fixture = new ValidationFixture();
        var result = _engine.Validate(fixture.Context(prediction: CopyPrediction(fixture.Prediction,
            p => p.AssayContext = "SPR protocol A, domain construct")));
        var finding = Assert.Single(result.Findings, f => f.RuleCode == "V07");
        Assert.Equal(ValidationOutcome.ReviewRequired, finding.Outcome);
    }

    [Fact]
    public void Missing_plan_timing_does_not_hide_known_post_outcome_recording()
    {
        var fixture = new ValidationFixture();
        var result = _engine.Validate(fixture.Context(
            prediction: CopyPrediction(fixture.Prediction, p => p.RecordedAt = fixture.Experiment.AvailableAt!.Value),
            plan: CopyPlan(fixture.Plan, p => { p.FrozenAt = null; p.Status = EvaluationPlanStatus.Draft; })));
        Assert.Contains(result.Findings, f => f.RuleCode == "V11" && f.Outcome == ValidationOutcome.Blocked);
    }

    [Fact]
    public void Assay_target_conflicts_are_detected_without_creating_a_new_pair()
    {
        var fixture = new ValidationFixture();
        var other = CopyTarget(fixture.Target);
        other.Id = Guid.NewGuid();
        other.ProteinAccession = "SYN-OTHER";
        var result = _engine.Validate(fixture.Context(targets: [fixture.Target, other],
            assay: CopyAssay(fixture.Assay, a => a.ScientificTargetId = other.Id)));
        Assert.Contains(result.Findings, f => f.RuleCode == "V04" && f.ExperimentalResultId == fixture.Experiment.Id
            && f.Outcome == ValidationOutcome.Blocked);
    }

    [Fact]
    public void Finding_content_and_order_do_not_depend_on_culture_or_input_enumeration()
    {
        var fixture = new ValidationFixture();
        var censored = CopyExperiment(fixture.Experiment, e =>
        {
            e.Qualifier = MeasurementQualifier.GreaterThan;
            e.OriginalValue = 1.25;
        });
        var anotherIdentifier = new CompoundIdentifier
        {
            CompoundId = fixture.Compound.Id, Namespace = "SECOND-SOURCE", ExternalId = "SECOND-ID",
            MappingStatus = IdentifierMappingStatus.Reviewed,
        };
        var context = fixture.Context(experiment: censored, identifiers: [fixture.Identifier, anotherIdentifier]);
        var originalCulture = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
            var expected = System.Text.Json.JsonSerializer.Serialize(_engine.Validate(context));
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
            var actual = System.Text.Json.JsonSerializer.Serialize(_engine.Validate(context with
            {
                Predictions = context.Predictions.Reverse().ToArray(),
                Experiments = context.Experiments.Reverse().ToArray(),
                CompoundIdentifiers = context.CompoundIdentifiers.Reverse().ToArray(),
            }));
            Assert.Equal(expected, actual);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = originalCulture;
        }
    }

    private sealed class ValidationFixture
    {
        private readonly Guid _programId = Guid.NewGuid();
        private readonly Guid _cycleId = Guid.NewGuid();

        public ValidationFixture()
        {
            Target = new ScientificTarget
            {
                Id = Guid.NewGuid(),
                Key = "TEST-TARGET",
                Symbol = "TEST",
                ProteinAccession = "P12345",
                AccessionNamespace = "UniProt",
                Organism = "Homo sapiens",
                ConstructReference = "TEST-CONSTRUCT-1",
                ConstructDescription = "Test domain residues 1-100",
                DataClassification = DataClassification.Synthetic,
            };
            Compound = new Compound { Id = Guid.NewGuid(), DisplayLabel = "test compound", InChIKey = "AAAA-BBBB-CCCC", DataClassification = DataClassification.Synthetic };
            Identifier = new CompoundIdentifier
            {
                Id = Guid.NewGuid(),
                CompoundId = Compound.Id,
                Namespace = "TEST-SOURCE:compound",
                ExternalId = "CMP-1",
                MappingStatus = IdentifierMappingStatus.Reviewed,
            };
            Provider = new ModelProvider { Id = Guid.NewGuid(), Name = "Synthetic Test Provider", DataClassification = DataClassification.Synthetic };
            ModelVersion = new ModelVersion
            {
                Id = Guid.NewGuid(),
                ModelProviderId = Provider.Id,
                ModelName = "Synthetic Test Model",
                Version = "1.0",
                ScoreType = ScoreType.PActivity,
                ScoreDirection = ScoreDirection.HigherIsBetter,
                Endpoint = "KD",
                ScoreUnit = "pKD",
                DataClassification = DataClassification.Synthetic,
            };
            Batch = new ImportBatch
            {
                Id = Guid.NewGuid(),
                SourceDatasetId = Guid.NewGuid(),
                SourceFileName = "test.csv",
                SourceFileSha256 = new string('a', 64),
                MappingVersion = "test/1",
                Kind = ImportKind.Predictions,
                StartedAt = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
            };
            var predictionBatch = new PredictionBatch
            {
                Id = Guid.NewGuid(),
                ResearchProgramId = _programId,
                DiscoveryCycleId = _cycleId,
                ModelVersionId = ModelVersion.Id,
                ImportBatchId = Batch.Id,
                Label = "synthetic validation test",
                DataClassification = DataClassification.Synthetic,
            };
            RawRecord = new RawSourceRecord
            {
                Id = Guid.NewGuid(),
                ImportBatchId = Batch.Id,
                RowNumber = 2,
                RawContentJson = "[\"CMP-1\",\"7\"]",
                RawContentSha256 = new string('b', 64),
                ParseStatus = RawRecordParseStatus.Parsed,
            };
            Prediction = new PredictionRecord
            {
                Id = Guid.NewGuid(),
                PredictionBatchId = predictionBatch.Id,
                CompoundId = Compound.Id,
                ScientificTargetId = Target.Id,
                AssayContext = "SPR",
                Endpoint = "KD",
                ScoreType = ScoreType.PActivity,
                OriginalValueText = "7.0",
                PredictedValue = 7,
                Unit = "pKD",
                PredictedAt = DateTimeOffset.Parse("2025-01-02T00:00:00Z"),
                RecordedAt = DateTimeOffset.Parse("2025-01-02T00:00:00Z"),
                RawSourceRecordId = RawRecord.Id,
                DataClassification = DataClassification.Synthetic,
                PredictionBatch = predictionBatch,
                Compound = Compound,
                ScientificTarget = Target,
                RawSourceRecord = RawRecord,
            };
            Assay = new AssayDefinition
            {
                Id = Guid.NewGuid(),
                Key = "TEST-SPR-KD",
                Name = "Synthetic SPR KD",
                Method = "SPR",
                Endpoint = "KD",
                ProtocolVersion = "TEST-PROTOCOL-1",
                ScientificTargetId = Target.Id,
                DataClassification = DataClassification.Synthetic,
            };
            Experiment = new ExperimentalResult
            {
                Id = Guid.NewGuid(),
                ResearchProgramId = _programId,
                DiscoveryCycleId = _cycleId,
                CompoundId = Compound.Id,
                AssayDefinitionId = Assay.Id,
                ScientificTargetId = Target.Id,
                RawSourceRecordId = RawRecord.Id,
                OriginalValueText = "100",
                OriginalValue = 100,
                OriginalUnit = "nM",
                Qualifier = MeasurementQualifier.EqualTo,
                NormalizedValue = 1e-7,
                NormalizedUnit = "M",
                NormalizationMethod = ConcentrationNormalizer.MethodVersion,
                OutcomeStatus = ExperimentalOutcomeStatus.Measured,
                MeasuredAt = DateTimeOffset.Parse("2025-01-08T00:00:00Z"),
                AvailableAt = DateTimeOffset.Parse("2025-01-10T00:00:00Z"),
                RecordedAt = DateTimeOffset.Parse("2025-01-10T00:00:00Z"),
                DataClassification = DataClassification.Synthetic,
                Compound = Compound,
                AssayDefinition = Assay,
                ScientificTarget = Target,
                RawSourceRecord = RawRecord,
            };
            Nomination = new CompoundNomination
            {
                Id = Guid.NewGuid(),
                ResearchProgramId = _programId,
                DiscoveryCycleId = _cycleId,
                CompoundId = Compound.Id,
                DataClassification = DataClassification.Synthetic,
                Compound = Compound,
            };
            Plan = new EvaluationPlan
            {
                Id = Guid.NewGuid(),
                ResearchProgramId = _programId,
                PlanKey = "TEST-PLAN",
                Version = 1,
                Status = EvaluationPlanStatus.Frozen,
                Endpoint = "KD",
                ReplicatePolicy = "Keep observations separate; no aggregation.",
                CreatedAt = DateTimeOffset.Parse("2025-01-01T00:00:00Z"),
                FrozenAt = DateTimeOffset.Parse("2025-01-01T12:00:00Z"),
            };
            Reconciliation = new ReconciliationResult
            {
                Id = Guid.NewGuid(),
                EvaluationPlanId = Plan.Id,
                RuleSetVersion = "test/1",
                PredictionRecordId = Prediction.Id,
                ExperimentalResultId = Experiment.Id,
                MatchState = MatchState.Matched,
                Eligibility = EligibilityStatus.Unknown,
                CreatedAt = DateTimeOffset.Parse("2025-01-11T00:00:00Z"),
                DataClassification = DataClassification.Synthetic,
            };
            Program = new ResearchProgram
            {
                Id = _programId,
                Key = "TEST-PROGRAM",
                Name = "Synthetic validation test program",
                PrimaryTargetId = Target.Id,
                DataClassification = DataClassification.Synthetic,
            };
            Cycle = new DiscoveryCycle { Id = _cycleId, ResearchProgramId = _programId, SourceRoundKey = "TEST-1", Name = "Test cycle" };
        }

        public ScientificTarget Target { get; }
        public Compound Compound { get; }
        public CompoundIdentifier Identifier { get; }
        public ModelProvider Provider { get; }
        public ModelVersion ModelVersion { get; }
        public ImportBatch Batch { get; }
        public RawSourceRecord RawRecord { get; }
        public PredictionRecord Prediction { get; }
        public AssayDefinition Assay { get; }
        public ExperimentalResult Experiment { get; }
        public CompoundNomination Nomination { get; }
        public EvaluationPlan Plan { get; }
        public ReconciliationResult Reconciliation { get; }
        public ResearchProgram Program { get; }
        public DiscoveryCycle Cycle { get; }

        public ScientificValidationContext Context(
            IReadOnlyList<Compound>? compounds = null,
            IReadOnlyList<CompoundIdentifier>? identifiers = null,
            IReadOnlyList<ScientificTarget>? targets = null,
            IReadOnlyList<PredictionValidationEvidence>? predictions = null,
            IReadOnlyList<ExperimentalValidationEvidence>? experiments = null,
            IReadOnlyList<NominationValidationEvidence>? nominations = null,
            IReadOnlyList<RawSourceRecord>? rawRecords = null,
            PredictionRecord? prediction = null,
            ModelVersion? modelVersion = null,
            ModelProvider? modelProvider = null,
            ExperimentalResult? experiment = null,
            AssayDefinition? assay = null,
            EvaluationPlan? plan = null,
            ReconciliationResult? reconciliation = null) =>
            new(
                DataClassification.Synthetic,
                DateTimeOffset.Parse("2025-01-12T00:00:00Z"),
                [Program],
                [Cycle],
                [Batch],
                [new SourceDataset
                {
                    Id = Batch.SourceDatasetId,
                    Key = "test-dataset",
                    Name = "Synthetic test dataset",
                    DataClassification = DataClassification.Synthetic,
                }],
                compounds ?? [Compound],
                identifiers ?? [Identifier],
                targets ?? [Target],
                nominations ?? [ToNominationEvidence(Nomination)],
                predictions ?? [ToPredictionEvidence(prediction ?? Prediction, modelVersion ?? ModelVersion, modelProvider ?? Provider)],
                experiments ?? [ToExperimentEvidence(experiment ?? Experiment, assay ?? Assay)],
                [new ReconciliationValidationEvidence(
                    reconciliation ?? Reconciliation,
                    plan ?? Plan,
                    ToNominationEvidence(Nomination),
                    ToPredictionEvidence(prediction ?? Prediction, modelVersion ?? ModelVersion, modelProvider ?? Provider),
                    ToExperimentEvidence(experiment ?? Experiment, assay ?? Assay))],
                rawRecords ?? [RawRecord],
                plan ?? Plan,
                Program.Id,
                Batch.Id);

        private PredictionValidationEvidence ToPredictionEvidence(PredictionRecord record, ModelVersion? model, ModelProvider? provider) =>
            new(record, record.PredictionBatch, model, provider, record.Compound ?? Compound, record.ScientificTarget ?? Target,
                record.RawSourceRecord ?? RawRecord, Batch);

        public ExperimentalValidationEvidence ToExperimentEvidence(ExperimentalResult record, AssayDefinition assay) =>
            new(record, assay, record.Compound ?? Compound, record.ScientificTarget ?? Target, record.RawSourceRecord ?? RawRecord, Batch);

        private NominationValidationEvidence ToNominationEvidence(CompoundNomination record) =>
            new(record, record.Compound ?? Compound, Program, Cycle, RawRecord, Batch);
    }

    private static ScientificTarget CopyTarget(ScientificTarget source) => new()
    {
        Id = source.Id,
        Key = source.Key,
        Symbol = source.Symbol,
        Name = source.Name,
        ProteinAccession = source.ProteinAccession,
        AccessionNamespace = source.AccessionNamespace,
        Organism = source.Organism,
        ConstructDescription = source.ConstructDescription,
        ConstructReference = source.ConstructReference,
        DataClassification = source.DataClassification,
    };

    private static AssayDefinition CopyAssay(AssayDefinition source, Action<AssayDefinition>? change = null)
    {
        var copy = new AssayDefinition
        {
            Id = source.Id,
            Key = source.Key,
            Name = source.Name,
            Method = source.Method,
            Endpoint = source.Endpoint,
            ProtocolVersion = source.ProtocolVersion,
            ScientificTargetId = source.ScientificTargetId,
            ScientificTarget = source.ScientificTarget,
            DefaultUnit = source.DefaultUnit,
            Description = source.Description,
            DataClassification = source.DataClassification,
        };
        change?.Invoke(copy);
        return copy;
    }

    private static ExperimentalResult CopyExperiment(ExperimentalResult source, Action<ExperimentalResult>? change = null)
    {
        var copy = new ExperimentalResult
        {
            Id = source.Id,
            ResearchProgramId = source.ResearchProgramId,
            ResearchProgram = source.ResearchProgram,
            DiscoveryCycleId = source.DiscoveryCycleId,
            DiscoveryCycle = source.DiscoveryCycle,
            CompoundId = source.CompoundId,
            Compound = source.Compound,
            AssayDefinitionId = source.AssayDefinitionId,
            AssayDefinition = source.AssayDefinition,
            ScientificTargetId = source.ScientificTargetId,
            ScientificTarget = source.ScientificTarget,
            ImportBatchId = source.ImportBatchId,
            ImportBatch = source.ImportBatch,
            RawSourceRecordId = source.RawSourceRecordId,
            RawSourceRecord = source.RawSourceRecord,
            SourceColumnReference = source.SourceColumnReference,
            SampleReference = source.SampleReference,
            ReplicateReference = source.ReplicateReference,
            ReplicateNumber = source.ReplicateNumber,
            OriginalValueText = source.OriginalValueText,
            OriginalValue = source.OriginalValue,
            OriginalUnit = source.OriginalUnit,
            Qualifier = source.Qualifier,
            NormalizedValue = source.NormalizedValue,
            NormalizedUnit = source.NormalizedUnit,
            NormalizationMethod = source.NormalizationMethod,
            OutcomeStatus = source.OutcomeStatus,
            MeasuredAt = source.MeasuredAt,
            AvailableAt = source.AvailableAt,
            RecordedAt = source.RecordedAt,
            Notes = source.Notes,
            SupersedesResultId = source.SupersedesResultId,
            RevisionNumber = source.RevisionNumber,
            RevisionReason = source.RevisionReason,
            DataClassification = source.DataClassification,
        };
        change?.Invoke(copy);
        return copy;
    }

    private static PredictionRecord CopyPrediction(PredictionRecord source, Action<PredictionRecord>? change = null)
    {
        var copy = new PredictionRecord
        {
            Id = source.Id,
            PredictionBatchId = source.PredictionBatchId,
            PredictionBatch = source.PredictionBatch,
            CompoundId = source.CompoundId,
            Compound = source.Compound,
            CompoundNominationId = source.CompoundNominationId,
            CompoundNomination = source.CompoundNomination,
            ScientificTargetId = source.ScientificTargetId,
            ScientificTarget = source.ScientificTarget,
            AssayContext = source.AssayContext,
            Endpoint = source.Endpoint,
            ScoreType = source.ScoreType,
            OriginalValueText = source.OriginalValueText,
            PredictedValue = source.PredictedValue,
            Unit = source.Unit,
            Qualifier = source.Qualifier,
            PredictedAt = source.PredictedAt,
            RecordedAt = source.RecordedAt,
            RawSourceRecordId = source.RawSourceRecordId,
            RawSourceRecord = source.RawSourceRecord,
            SourceColumnReference = source.SourceColumnReference,
            SourcePredictionIdentifier = source.SourcePredictionIdentifier,
            SupersedesPredictionId = source.SupersedesPredictionId,
            RevisionNumber = source.RevisionNumber,
            RevisionReason = source.RevisionReason,
            DataClassification = source.DataClassification,
        };
        change?.Invoke(copy);
        return copy;
    }

    private static ModelVersion CopyModelVersion(ModelVersion source, Action<ModelVersion>? change = null)
    {
        var copy = new ModelVersion
        {
            Id = source.Id,
            ModelProviderId = source.ModelProviderId,
            ModelProvider = source.ModelProvider,
            ModelName = source.ModelName,
            Version = source.Version,
            ScoreType = source.ScoreType,
            ScoreDirection = source.ScoreDirection,
            Endpoint = source.Endpoint,
            ScoreUnit = source.ScoreUnit,
            ReleasedAt = source.ReleasedAt,
            DataClassification = source.DataClassification,
        };
        change?.Invoke(copy);
        return copy;
    }

    private static EvaluationPlan CopyPlan(EvaluationPlan source, Action<EvaluationPlan>? change = null)
    {
        var copy = new EvaluationPlan
        {
            Id = source.Id,
            ResearchProgramId = source.ResearchProgramId,
            ResearchProgram = source.ResearchProgram,
            PlanKey = source.PlanKey,
            Version = source.Version,
            Status = source.Status,
            Endpoint = source.Endpoint,
            AssayContext = source.AssayContext,
            CohortDefinition = source.CohortDefinition,
            OutcomeDefinition = source.OutcomeDefinition,
            Threshold = source.Threshold,
            ThresholdUnit = source.ThresholdUnit,
            ThresholdQualifier = source.ThresholdQualifier,
            ReplicatePolicy = source.ReplicatePolicy,
            BaselineRule = source.BaselineRule,
            PlanJson = source.PlanJson,
            ChangeReason = source.ChangeReason,
            CreatedAt = source.CreatedAt,
            FrozenAt = source.FrozenAt,
            SupersedesPlanId = source.SupersedesPlanId,
            SupersedesPlan = source.SupersedesPlan,
        };
        change?.Invoke(copy);
        return copy;
    }
}
