using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Core.Scientific;

public sealed class ScientificValidationEngine : IScientificValidationEngine
{
    public const string EngineVersion = "scientific-validation/1";
    public const string RuleSetVersion = "scientific-validation-rules/1";

    private readonly IReadOnlyList<IScientificValidationRule> _rules =
    [
        new RawEvidenceMappingRule(),
        new DataClassificationRule(),
        new CompoundIdentityRule(),
        new TargetIdentityRule(),
        new ExplicitPairIdentityRule(),
        new EndpointCompatibilityRule(),
        new AssayContextRule(),
        new MeasurementIntegrityRule(),
        new ReplicatePolicyRule(),
        new PredictionMetadataRule(),
        new PredictionTimelineRule(),
        new MissingOutcomeRule(),
        new RepeatedSourceContentRule(),
    ];

    public IReadOnlyList<ValidationRuleDescriptor> GetRules() => _rules.Select(r => r.Descriptor).ToArray();

    public ScientificValidationResult Validate(ScientificValidationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var evaluated = _rules
            .SelectMany(rule => rule.Evaluate(context))
            .Select(finding => finding with
            {
                Evidence = finding.Evidence.Distinct().OrderBy(e => e.RecordType, StringComparer.Ordinal)
                    .ThenBy(e => e.RecordId).ToArray(),
            })
            .GroupBy(Fingerprint, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(f => f.RuleCode, StringComparer.Ordinal)
            .ThenBy(f => f.CompoundId ?? f.RawSourceRecordId ?? f.PredictionRecordId ?? f.ExperimentalResultId ?? Guid.Empty)
            .ThenBy(f => f.Message, StringComparer.Ordinal)
            .ThenBy(Fingerprint, StringComparer.Ordinal)
            .ToArray();

        var passed = evaluated.Count(f => f.Outcome == ValidationOutcome.Passed);
        var warnings = evaluated.Count(f => f.Outcome == ValidationOutcome.Warning);
        var blocked = evaluated.Count(f => f.Outcome == ValidationOutcome.Blocked);
        var review = evaluated.Count(f => f.Outcome == ValidationOutcome.ReviewRequired);
        var notApplicable = evaluated.Count(f => f.Outcome == ValidationOutcome.NotApplicable);
        var overall = blocked > 0
            ? ValidationOutcome.Blocked
            : review > 0
                ? ValidationOutcome.ReviewRequired
                : warnings > 0
                    ? ValidationOutcome.Warning
                    : passed > 0
                        ? ValidationOutcome.Passed
                        : ValidationOutcome.NotApplicable;

        return new ScientificValidationResult(evaluated, overall, passed, warnings, blocked, review, notApplicable);
    }

    private static string Fingerprint(ScientificValidationFinding finding)
    {
        var evidence = string.Join('|', finding.Evidence
            .OrderBy(e => e.RecordType, StringComparer.Ordinal)
            .ThenBy(e => e.RecordId)
            .Select(e => $"{e.RecordType}:{e.RecordId:D}"));
        return EvidenceHash.Sha256Hex(string.Join("\n",
        [
            finding.RuleCode, finding.RuleVersion, finding.Outcome.ToString(), finding.Message,
            finding.ExpectedValue ?? string.Empty, finding.ActualValue ?? string.Empty, evidence,
        ]));
    }
}

internal abstract class ValidationRule(string code, string name, string description, string applicability)
    : IScientificValidationRule
{
    public ValidationRuleDescriptor Descriptor { get; } =
        new(code, name, "1.0", description, applicability, FindingSeverity.Warning);

    public abstract IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context);

    protected ScientificValidationFinding Finding(
        ScientificValidationContext context,
        ValidationOutcome outcome,
        string message,
        IReadOnlyList<ValidationEvidenceReference> evidence,
        string? expected = null,
        string? actual = null,
        Guid? planId = null,
        Guid? batchId = null,
        Guid? rawId = null,
        Guid? compoundId = null,
        Guid? nominationId = null,
        Guid? predictionId = null,
        Guid? experimentId = null,
        Guid? targetId = null,
        Guid? modelVersionId = null,
        Guid? reconciliationId = null,
        string? recommendedAction = null) =>
        new(
            Descriptor.Code,
            Descriptor.Name,
            Descriptor.Version,
            Descriptor.Description,
            outcome switch
            {
                ValidationOutcome.Blocked => FindingSeverity.Blocking,
                ValidationOutcome.Warning or ValidationOutcome.ReviewRequired => FindingSeverity.Warning,
                _ => FindingSeverity.Information,
            },
            outcome,
            message,
            expected,
            actual,
            recommendedAction ?? "Review the cited evidence and correct source data or the versioned evaluation policy; do not override a blocking incompatibility.",
            evidence,
            planId ?? context.EvaluationPlan?.Id,
            batchId ?? context.ImportBatchId,
            rawId,
            compoundId,
            nominationId,
            predictionId,
            experimentId,
            targetId,
            modelVersionId,
            reconciliationId);

    protected static ValidationEvidenceReference Ref(string recordType, Guid id) => new(recordType, id);

    protected static ValidationOutcome RequiredMetadataOutcome(bool complete) =>
        complete ? ValidationOutcome.Passed : ValidationOutcome.ReviewRequired;
}

internal sealed class RawEvidenceMappingRule()
    : ValidationRule("V01", "Raw evidence mapping", "Identifies source rows that remain raw-only and therefore require a reviewed mapping before canonical use.",
        "Each in-scope raw source row without a linked canonical record.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        var mappedRows = context.CompoundIdentifiers.Where(i => i.RawSourceRecordId.HasValue).Select(i => i.RawSourceRecordId!.Value)
            .Concat(context.Nominations.Where(n => n.Record.RawSourceRecordId.HasValue).Select(n => n.Record.RawSourceRecordId!.Value))
            .Concat(context.Predictions.Where(p => p.Record.RawSourceRecordId.HasValue).Select(p => p.Record.RawSourceRecordId!.Value))
            .Concat(context.Experiments.Where(e => e.Record.RawSourceRecordId.HasValue).Select(e => e.Record.RawSourceRecordId!.Value))
            .ToHashSet();

        foreach (var raw in context.RawRecords.Where(r => !mappedRows.Contains(r.Id)))
        {
            yield return Finding(context, ValidationOutcome.ReviewRequired,
                "The source row is preserved as raw evidence but has no reviewed canonical mapping. It must not be interpreted as a prediction or outcome.",
                [Ref(nameof(RawSourceRecord), raw.Id)],
                actual: $"row {raw.RowNumber}; {raw.SheetName ?? "file"}",
                rawId: raw.Id,
                recommendedAction: "Keep the row unchanged. Review source grain, field meaning, identifiers and assay context before creating canonical records.");
        }
    }
}

internal sealed class DataClassificationRule()
    : ValidationRule("V02", "Data classification isolation", "Blocks any record or explicit association whose classification differs from the requested validation mode.",
        "All programs, datasets, compounds, targets, models, plans and scientific evidence in the selected scope.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var record in context.Programs.Cast<IClassifiedRecord>()
                     .Concat(context.SourceDatasets)
                     .Concat(context.Compounds)
                     .Concat(context.Targets)
                     .Concat(context.Nominations.Select(n => n.Record))
                     .Concat(context.Predictions.Select(p => p.Record))
                     .Concat(context.Predictions.Where(p => p.Batch is not null).Select(p => p.Batch!))
                     .Concat(context.Predictions.Where(p => p.ModelVersion is not null).Select(p => p.ModelVersion!))
                     .Concat(context.Predictions.Where(p => p.ModelProvider is not null).Select(p => p.ModelProvider!))
                     .Concat(context.Experiments.Select(e => e.Record))
                     .Concat(context.Experiments.Where(e => e.Assay is not null).Select(e => e.Assay!))
                     .Concat(context.Reconciliations.Select(r => r.Record)))
        {
            var classified = (IClassifiedRecord)record;
            if (classified.DataClassification == context.RequestedClassification)
            {
                continue;
            }

            var reference = record switch
            {
                ResearchProgram program => Ref(nameof(ResearchProgram), program.Id),
                SourceDataset dataset => Ref(nameof(SourceDataset), dataset.Id),
                Compound compound => Ref(nameof(Compound), compound.Id),
                ScientificTarget target => Ref(nameof(ScientificTarget), target.Id),
                CompoundNomination nomination => Ref(nameof(CompoundNomination), nomination.Id),
                PredictionRecord prediction => Ref(nameof(PredictionRecord), prediction.Id),
                PredictionBatch batch => Ref(nameof(PredictionBatch), batch.Id),
                ModelVersion version => Ref(nameof(ModelVersion), version.Id),
                ModelProvider provider => Ref(nameof(ModelProvider), provider.Id),
                ExperimentalResult experiment => Ref(nameof(ExperimentalResult), experiment.Id),
                AssayDefinition assay => Ref(nameof(AssayDefinition), assay.Id),
                ReconciliationResult reconciliation => Ref(nameof(ReconciliationResult), reconciliation.Id),
                _ => throw new InvalidOperationException($"Unexpected classified entity type {record.GetType().Name}."),
            };

            yield return Finding(context, ValidationOutcome.Blocked,
                $"Record classification '{classified.DataClassification}' conflicts with requested '{context.RequestedClassification}'.",
                [reference],
                expected: context.RequestedClassification.ToString(),
                actual: classified.DataClassification.ToString(),
                recommendedAction: "Separate the data modes. Do not mix historical and synthetic evidence in one validation run.");
        }
    }
}

internal sealed class CompoundIdentityRule()
    : ValidationRule("V03", "Compound identity", "Checks source-scoped identifiers and reports ambiguity without merging compounds by label or structure.",
        "Each compound and its existing source identifiers.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        var knownCompounds = context.Compounds.Select(c => c.Id).ToHashSet();
        foreach (var missing in context.Predictions.Select(p => (p.Record.CompoundId, Evidence: Ref(nameof(PredictionRecord), p.Record.Id)))
                     .Concat(context.Experiments.Select(e => (e.Record.CompoundId, Evidence: Ref(nameof(ExperimentalResult), e.Record.Id))))
                     .Concat(context.Nominations.Select(n => (n.Record.CompoundId, Evidence: Ref(nameof(CompoundNomination), n.Record.Id))))
                     .Where(item => !knownCompounds.Contains(item.CompoundId)))
        {
            yield return Finding(context, ValidationOutcome.ReviewRequired,
                "The scientific record has no resolvable compound reference; identity cannot be confirmed.",
                [missing.Evidence], actual: missing.CompoundId.ToString("D"));
        }

        var identifierConflicts = context.CompoundIdentifiers
            .GroupBy(i => (Namespace: i.Namespace.Trim(), ExternalId: i.ExternalId.Trim()), StringTupleComparer.Instance)
            .Where(g => g.Select(i => i.CompoundId).Distinct().Count() > 1)
            .SelectMany(g => g)
            .Select(i => i.Id)
            .ToHashSet();

        var duplicateStructures = context.Compounds
            .Where(c => !string.IsNullOrWhiteSpace(c.InChIKey))
            .GroupBy(c => c.InChIKey!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Select(c => c.Id).Distinct().Count() > 1)
            .SelectMany(g => g)
            .Select(c => c.Id)
            .ToHashSet();

        foreach (var compound in context.Compounds)
        {
            var identifiers = context.CompoundIdentifiers.Where(i => i.CompoundId == compound.Id).OrderBy(i => i.Id).ToArray();
            if (identifiers.Length == 0)
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    "No source-specific compound identifier is attached; identity is not confirmed.",
                    [Ref(nameof(Compound), compound.Id)],
                    compoundId: compound.Id,
                    recommendedAction: "Review source evidence and add a namespaced identifier. Do not infer identity from a label or molecular similarity.");
                continue;
            }

            var conflict = identifiers.Any(i => i.MappingStatus == IdentifierMappingStatus.Conflict || identifierConflicts.Contains(i.Id));
            var asserted = identifiers.Any(i => i.MappingStatus == IdentifierMappingStatus.SourceAsserted);
            var evidence = identifiers.Select(i => Ref(nameof(CompoundIdentifier), i.Id))
                .Prepend(Ref(nameof(Compound), compound.Id)).ToArray();
            var outcome = conflict ? ValidationOutcome.Blocked
                : asserted ? ValidationOutcome.ReviewRequired
                : ValidationOutcome.Passed;
            var message = conflict
                ? "A source-scoped identifier is conflicting or assigned to multiple compound records."
                : asserted
                    ? "The identifier is source-asserted but has not been independently reviewed."
                    : "Source-specific compound identifiers are marked reviewed; no structure-based merge was performed.";

            yield return Finding(context, outcome, message, evidence,
                expected: "unique namespace + external identifier with reviewed mapping",
                actual: string.Join("; ", identifiers.Select(i => $"{i.Namespace}:{i.ExternalId} ({i.MappingStatus})")),
                compoundId: compound.Id,
                recommendedAction: conflict
                    ? "Resolve the source identity conflict by correcting the evidence mapping. Do not override this finding by name or structure similarity."
                    : "If the mapping is ambiguous, keep separate compound records until reviewed.");

            if (duplicateStructures.Contains(compound.Id))
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    "The exact InChIKey is present on multiple compound records. This is a review signal only; records are not merged.",
                    [Ref(nameof(Compound), compound.Id)],
                    actual: compound.InChIKey,
                    compoundId: compound.Id,
                    recommendedAction: "Review stereochemistry, salts, source identity and molecular form before any identity adjudication.");
            }
        }
    }

    private sealed class StringTupleComparer : IEqualityComparer<(string Namespace, string ExternalId)>
    {
        public static StringTupleComparer Instance { get; } = new();
        public bool Equals((string Namespace, string ExternalId) x, (string Namespace, string ExternalId) y) =>
            string.Equals(x.Namespace, y.Namespace, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.ExternalId, y.ExternalId, StringComparison.Ordinal);
        public int GetHashCode((string Namespace, string ExternalId) value) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(value.Namespace), StringComparer.Ordinal.GetHashCode(value.ExternalId));
    }
}

internal sealed class TargetIdentityRule()
    : ValidationRule("V04", "Protein target identity", "Distinguishes confirmed target identity, mismatch and missing accession/organism/construct metadata.",
        "Targets used by predictions, measured results, assays and explicit reconciliation records.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var missing in context.Predictions.Where(p =>
                         p.Target is null && p.Record.ScoreType != ScoreType.MolecularProperty)
                     .Select(p => Ref(nameof(PredictionRecord), p.Record.Id))
                     .Concat(context.Experiments.Where(e =>
                             e.Target is null && e.Assay?.ContextKind != ScientificContextKind.MolecularProperty)
                         .Select(e => Ref(nameof(ExperimentalResult), e.Record.Id))))
        {
            yield return Finding(context, ValidationOutcome.ReviewRequired,
                "The scientific record lacks a source-backed protein target reference.", [missing],
                recommendedAction: "Obtain target accession, namespace, organism and construct information; do not infer them from labels.");
        }

        foreach (var target in context.Targets.DistinctBy(t => t.Id))
        {
            var complete = !string.IsNullOrWhiteSpace(target.ProteinAccession)
                && !string.IsNullOrWhiteSpace(target.AccessionNamespace)
                && !string.IsNullOrWhiteSpace(target.Organism)
                && (!string.IsNullOrWhiteSpace(target.ConstructDescription) || !string.IsNullOrWhiteSpace(target.ConstructReference));
            yield return Finding(context,
                complete ? ValidationOutcome.Passed : ValidationOutcome.ReviewRequired,
                complete
                    ? "Protein accession, namespace, organism and construct information are present."
                    : "Target metadata is incomplete; a target symbol or internal target key alone does not confirm protein or construct identity.",
                [Ref(nameof(ScientificTarget), target.Id)],
                expected: "accession + namespace + organism + construct description or reference",
                actual: $"accession={target.ProteinAccession ?? "unknown"}; namespace={target.AccessionNamespace ?? "unknown"}; organism={target.Organism ?? "unknown"}; construct={target.ConstructReference ?? target.ConstructDescription ?? "unknown"}",
                targetId: target.Id,
                recommendedAction: "Obtain accession, organism and tested construct details from the source. Never infer them from a protein symbol.");
        }

        foreach (var experiment in context.Experiments.Where(e =>
                     e.Assay?.ScientificTargetId is not null && e.Target is not null
                     && e.Assay.ScientificTargetId != e.Target.Id))
        {
            var assayTarget = context.Targets.SingleOrDefault(t => t.Id == experiment.Assay!.ScientificTargetId);
            var comparison = assayTarget is null
                ? (Outcome: ValidationOutcome.ReviewRequired, Message: "The assay target reference cannot be resolved.")
                : CompareTargets(assayTarget, experiment.Target!);
            yield return Finding(context, comparison.Outcome,
                $"Assay versus result target: {comparison.Message}",
                [Ref(nameof(ExperimentalResult), experiment.Record.Id), Ref(nameof(AssayDefinition), experiment.Assay!.Id)],
                experimentId: experiment.Record.Id, targetId: experiment.Target!.Id);
        }

        foreach (var pair in context.Reconciliations)
        {
            if (pair.Prediction?.Record.ScoreType == ScoreType.MolecularProperty
                && pair.Experiment?.Assay?.ContextKind == ScientificContextKind.MolecularProperty)
            {
                continue;
            }

            if (pair.Prediction?.Target is null || pair.Experiment?.Target is null)
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    "An explicit prediction/result association lacks one or both scientific target references.",
                    PairEvidence(pair),
                    expected: "both prediction and measured target explicitly identified",
                    actual: $"prediction target={pair.Prediction?.Target?.Key ?? "unknown"}; experimental target={pair.Experiment?.Target?.Key ?? "unknown"}",
                    reconciliationId: pair.Record.Id,
                    recommendedAction: "Supply source-backed target references before comparing prediction and experimental evidence.");
                continue;
            }

            var targetEvidence = PairEvidence(pair)
                .Append(Ref(nameof(ScientificTarget), pair.Prediction.Target.Id))
                .Append(Ref(nameof(ScientificTarget), pair.Experiment.Target.Id))
                .ToArray();
            var comparison = CompareTargets(pair.Prediction.Target, pair.Experiment.Target);
            yield return Finding(context, comparison.Outcome,
                comparison.Message,
                targetEvidence,
                expected: DescribeTarget(pair.Prediction.Target),
                actual: DescribeTarget(pair.Experiment.Target),
                reconciliationId: pair.Record.Id,
                targetId: pair.Experiment.Target.Id,
                recommendedAction: comparison.Outcome == ValidationOutcome.Blocked
                    ? "Do not compare this pair. Correct the target mapping or use evidence for the same protein construct."
                    : "Confirm accession, organism and construct compatibility from source documentation; missing metadata is not a match.");
        }
    }

    internal static (ValidationOutcome Outcome, string Message) CompareTargets(ScientificTarget predicted, ScientificTarget measured)
    {
        var knownDifferences = Difference(predicted.ProteinAccession, measured.ProteinAccession)
            || Difference(predicted.AccessionNamespace, measured.AccessionNamespace)
            || Difference(predicted.Organism, measured.Organism)
            || Difference(predicted.ConstructReference, measured.ConstructReference)
            || Difference(predicted.ConstructDescription, measured.ConstructDescription);
        if (knownDifferences)
        {
            return (ValidationOutcome.Blocked, "Prediction and experimental evidence have conflicting target or construct metadata.");
        }

        var comparableConstruct = !string.IsNullOrWhiteSpace(predicted.ConstructReference)
                && !string.IsNullOrWhiteSpace(measured.ConstructReference)
            || !string.IsNullOrWhiteSpace(predicted.ConstructDescription)
                && !string.IsNullOrWhiteSpace(measured.ConstructDescription);
        var complete = comparableConstruct && !string.IsNullOrWhiteSpace(predicted.ProteinAccession)
            && !string.IsNullOrWhiteSpace(predicted.AccessionNamespace)
            && !string.IsNullOrWhiteSpace(predicted.Organism)
            && (!string.IsNullOrWhiteSpace(predicted.ConstructDescription) || !string.IsNullOrWhiteSpace(predicted.ConstructReference))
            && !string.IsNullOrWhiteSpace(measured.ProteinAccession)
            && !string.IsNullOrWhiteSpace(measured.AccessionNamespace)
            && !string.IsNullOrWhiteSpace(measured.Organism)
            && (!string.IsNullOrWhiteSpace(measured.ConstructDescription) || !string.IsNullOrWhiteSpace(measured.ConstructReference));
        return complete
            ? (ValidationOutcome.Passed, "Prediction and experimental target accession, organism and construct metadata match.")
            : (ValidationOutcome.ReviewRequired, "Known target metadata does not conflict, but missing accession, organism or construct information prevents a confirmed match.");
    }

    private static bool Difference(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right)
        && !string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string DescribeTarget(ScientificTarget target) =>
        $"{target.AccessionNamespace ?? "unknown"}:{target.ProteinAccession ?? "unknown"}; {target.Organism ?? "organism unknown"}; {target.ConstructReference ?? target.ConstructDescription ?? "construct unknown"}";

    private static ValidationEvidenceReference[] PairEvidence(ReconciliationValidationEvidence pair)
    {
        var evidence = new List<ValidationEvidenceReference> { Ref(nameof(ReconciliationResult), pair.Record.Id) };
        if (pair.Prediction is not null)
        {
            evidence.Add(Ref(nameof(PredictionRecord), pair.Prediction.Record.Id));
        }

        if (pair.Experiment is not null)
        {
            evidence.Add(Ref(nameof(ExperimentalResult), pair.Experiment.Record.Id));
        }

        return evidence.ToArray();
    }
}

internal sealed class ExplicitPairIdentityRule()
    : ValidationRule("V05", "Explicit pair identity", "Checks compound identity only for existing explicit prediction-to-experiment associations.",
        "Reconciliation records with both a prediction and experimental result. No pair is inferred.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var pair in context.Reconciliations.Where(r => r.Prediction is not null && r.Experiment is not null))
        {
            var prediction = pair.Prediction!;
            var experiment = pair.Experiment!;
            var sameCompound = prediction.Record.CompoundId == experiment.Record.CompoundId;
            var outcome = sameCompound ? ValidationOutcome.Passed : ValidationOutcome.Blocked;
            yield return Finding(context, outcome,
                sameCompound
                    ? "The explicit prediction/result association references the same compound record."
                    : "The explicit prediction/result association references different compound records.",
                [
                    Ref(nameof(ReconciliationResult), pair.Record.Id),
                    Ref(nameof(PredictionRecord), prediction.Record.Id),
                    Ref(nameof(ExperimentalResult), experiment.Record.Id),
                    Ref(nameof(Compound), prediction.Record.CompoundId),
                    Ref(nameof(Compound), experiment.Record.CompoundId),
                ],
                expected: prediction.Record.CompoundId.ToString("D"),
                actual: experiment.Record.CompoundId.ToString("D"),
                reconciliationId: pair.Record.Id,
                predictionId: prediction.Record.Id,
                experimentId: experiment.Record.Id,
                compoundId: prediction.Record.CompoundId,
                recommendedAction: sameCompound
                    ? "No automatic identity merge was performed."
                    : "Do not compare this pair. Correct the explicit association after source-backed identity review.");
        }
    }
}

internal sealed class EndpointCompatibilityRule()
    : ValidationRule("V06", "Endpoint and scale compatibility", "Allows direct comparison only for the same supported endpoint family and a compatible configured plan endpoint.",
        "Explicit prediction/result pairs with a selected evaluation plan.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var pair in context.Reconciliations)
        {
            if (pair.Prediction is null || pair.Experiment is null)
            {
                continue;
            }

            var plan = pair.Plan ?? context.EvaluationPlan;
            if (plan is null)
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    "No evaluation plan version is attached to this explicit association.",
                    PairEvidence(pair),
                    actual: "plan missing",
                    reconciliationId: pair.Record.Id,
                    recommendedAction: "Select an exact versioned evaluation plan; do not choose an endpoint rule implicitly.");
                continue;
            }

            var predictionEndpoint = EndpointScale.Parse(pair.Prediction.Record.Endpoint);
            var experimentEndpoint = EndpointScale.Parse(pair.Experiment.Assay?.Endpoint);
            var planEndpoint = EndpointScale.Parse(plan.Endpoint);
            var propertyContext = pair.Prediction.Record.ScoreType == ScoreType.MolecularProperty
                || pair.Experiment.Assay?.ContextKind == ScientificContextKind.MolecularProperty
                || planEndpoint.Family == "LOGSOLUBILITY";
            if (propertyContext)
            {
                var compatibleProperty = pair.Prediction.Record.ScoreType == ScoreType.MolecularProperty
                    && pair.Experiment.Assay?.ContextKind == ScientificContextKind.MolecularProperty
                    && predictionEndpoint.Family == "LOGSOLUBILITY"
                    && experimentEndpoint.Family == "LOGSOLUBILITY"
                    && planEndpoint.Family == "LOGSOLUBILITY"
                    && string.Equals(pair.Prediction.Record.Unit, AqueousSolubilityEndpoint.Unit, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(pair.Experiment.Record.OriginalUnit, AqueousSolubilityEndpoint.Unit, StringComparison.OrdinalIgnoreCase);
                yield return Finding(context,
                    compatibleProperty ? ValidationOutcome.Passed : ValidationOutcome.Blocked,
                    compatibleProperty
                        ? "Target-independent molecular-property prediction, observation and plan use the same explicit log-solubility endpoint and unit."
                        : "Molecular-property context, endpoint, score semantics or unit is inconsistent; it cannot be compared as potency.",
                    PairEvidence(pair).Append(Ref(nameof(EvaluationPlan), plan.Id)).ToArray(),
                    expected: $"{AqueousSolubilityEndpoint.Endpoint} / {AqueousSolubilityEndpoint.Unit}",
                    actual: $"prediction={pair.Prediction.Record.Endpoint}/{pair.Prediction.Record.Unit}; experiment={pair.Experiment.Assay?.Endpoint}/{pair.Experiment.Record.OriginalUnit}; plan={plan.Endpoint}",
                    planId: plan.Id,
                    reconciliationId: pair.Record.Id,
                    predictionId: pair.Prediction.Record.Id,
                    experimentId: pair.Experiment.Record.Id);
                continue;
            }

            var sameFamily = predictionEndpoint.Family is not null
                && predictionEndpoint.Family == experimentEndpoint.Family
                && predictionEndpoint.Family == planEndpoint.Family;

            ValidationOutcome outcome;
            string message;
            if (predictionEndpoint.Family is null || experimentEndpoint.Family is null || planEndpoint.Family is null)
            {
                outcome = ValidationOutcome.ReviewRequired;
                message = "One or more endpoint labels are unknown or unsupported; scientific compatibility cannot be established.";
            }
            else if (!sameFamily)
            {
                outcome = ValidationOutcome.Blocked;
                message = "Prediction, measured and plan endpoints are not the same endpoint. Kd, Ki, IC50 and EC50 are not interchangeable.";
            }
            else if (predictionEndpoint.Family is "KD" or "KI" or "IC50" or "EC50")
            {
                var predictionScaleKnown = ScaleIsCompatible(predictionEndpoint, pair.Prediction.Record.Unit);
                var measurementScaleKnown = pair.Experiment.Record.OutcomeStatus != ExperimentalOutcomeStatus.Measured
                    || ScaleIsCompatible(experimentEndpoint, pair.Experiment.Record.OriginalUnit);
                if (!predictionScaleKnown || !measurementScaleKnown)
                {
                    outcome = ValidationOutcome.ReviewRequired;
                    message = "Endpoint labels are compatible, but the prediction or experimental unit does not establish a supported molar or negative-log concentration scale.";
                }
                else
                {
                    outcome = ValidationOutcome.Passed;
                    message = "Prediction, experimental and plan endpoint families match; any supported concentration/log-scale conversion is explicit and reversible in direction.";
                }
            }
            else
            {
                outcome = ValidationOutcome.NotApplicable;
                message = "The endpoint is not a supported potency concentration endpoint for this comparison.";
            }

            yield return Finding(context, outcome, message,
                PairEvidence(pair).Append(Ref(nameof(EvaluationPlan), plan.Id)).ToArray(),
                expected: $"{plan.Endpoint} endpoint family",
                actual: $"prediction={pair.Prediction.Record.Endpoint ?? "unknown"}; experiment={pair.Experiment.Assay?.Endpoint ?? "unknown"}",
                planId: plan.Id,
                reconciliationId: pair.Record.Id,
                predictionId: pair.Prediction.Record.Id,
                experimentId: pair.Experiment.Record.Id,
                recommendedAction: outcome == ValidationOutcome.Blocked
                    ? "Do not numerically compare these endpoints. Correct source mapping or create a reviewed plan for a scientifically compatible endpoint."
                    : "Review unit and scale conversions under the frozen plan before any downstream evaluation.");
        }
    }

    private static bool ScaleIsCompatible(EndpointScale endpoint, string? unit)
    {
        if (endpoint.IsNegativeLogScale)
        {
            return string.Equals(unit?.Trim(), endpoint.NegativeLogUnit, StringComparison.OrdinalIgnoreCase);
        }

        return ConcentrationNormalizer.IsSupportedUnit(unit)
            || string.Equals(unit?.Trim(), endpoint.Family switch
            {
                "KD" => "pKD",
                "KI" => "pKi",
                "IC50" => "pIC50",
                "EC50" => "pEC50",
                _ => null,
            }, StringComparison.OrdinalIgnoreCase);
    }

    internal static ValidationEvidenceReference[] PairEvidence(ReconciliationValidationEvidence pair)
    {
        var evidence = new List<ValidationEvidenceReference> { Ref(nameof(ReconciliationResult), pair.Record.Id) };
        if (pair.Prediction is not null)
        {
            evidence.Add(Ref(nameof(PredictionRecord), pair.Prediction.Record.Id));
        }

        if (pair.Experiment is not null)
        {
            evidence.Add(Ref(nameof(ExperimentalResult), pair.Experiment.Record.Id));
        }

        return evidence.ToArray();
    }
}

internal sealed record EndpointScale(string? Family, bool IsNegativeLogScale, string? NegativeLogUnit)
{
    public static EndpointScale Parse(string? endpoint) => endpoint?.Trim().ToUpperInvariant() switch
    {
        "LOGSOLUBILITY" => new("LOGSOLUBILITY", true, AqueousSolubilityEndpoint.Unit),
        "KD" => new("KD", false, null),
        "PKD" => new("KD", true, "pKD"),
        "KI" => new("KI", false, null),
        "PKI" => new("KI", true, "pKi"),
        "IC50" => new("IC50", false, null),
        "PIC50" => new("IC50", true, "pIC50"),
        "EC50" => new("EC50", false, null),
        "PEC50" => new("EC50", true, "pEC50"),
        _ => new(null, false, null),
    };
}

internal sealed class AssayContextRule()
    : ValidationRule("V07", "Assay and protocol context", "Requires matching assay methods and explicit protocol and target context; free-text context is not treated as machine-readable policy.",
        "Explicit prediction/result pairs.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var pair in context.Reconciliations.Where(r => r.Prediction is not null && r.Experiment is not null))
        {
            var prediction = pair.Prediction!;
            var experiment = pair.Experiment!;
            var plan = pair.Plan ?? context.EvaluationPlan;
            if (prediction.Record.ScoreType == ScoreType.MolecularProperty
                && experiment.Assay?.ContextKind == ScientificContextKind.MolecularProperty
                && EndpointScale.Parse(plan?.Endpoint).Family == "LOGSOLUBILITY")
            {
                yield return Finding(context, ValidationOutcome.NotApplicable,
                    "Molecular-property comparisons do not have an assay method or protocol.",
                    EndpointCompatibilityRule.PairEvidence(pair),
                    planId: plan?.Id,
                    reconciliationId: pair.Record.Id,
                    predictionId: prediction.Record.Id,
                    experimentId: experiment.Record.Id);
                continue;
            }

            var method = experiment.Assay?.Method;
            var predictedContext = prediction.Record.AssayContext;
            var known = !string.IsNullOrWhiteSpace(method) && !string.IsNullOrWhiteSpace(predictedContext);
            var sameMethod = known && string.Equals(method!.Trim(), predictedContext!.Trim(), StringComparison.OrdinalIgnoreCase);
            var explicitMethodConflict = known && !sameMethod
                && IsMethodLabel(method!) && IsMethodLabel(predictedContext!);
            var protocolKnown = !string.IsNullOrWhiteSpace(experiment.Assay?.ProtocolVersion);
            var outcome = explicitMethodConflict ? ValidationOutcome.Blocked : ValidationOutcome.ReviewRequired;

            var message = !known
                ? "Prediction assay context or experimental method is missing."
                : explicitMethodConflict
                    ? "Prediction assay context conflicts with the experimental method."
                    : !sameMethod
                        ? "Free-text prediction assay context cannot establish an experimental method match or mismatch."
                    : !protocolKnown
                        ? "Assay method matches, but the experimental protocol version is missing."
                        : "The assay method and protocol version are present, but free-text EvaluationPlan.AssayContext is not structured enough to verify protocol and construct compatibility.";

            yield return Finding(context, outcome, message,
                EndpointCompatibilityRule.PairEvidence(pair),
                expected: method ?? "assay method unknown",
                actual: predictedContext ?? "prediction context unknown",
                planId: (pair.Plan ?? context.EvaluationPlan)?.Id,
                reconciliationId: pair.Record.Id,
                predictionId: prediction.Record.Id,
                experimentId: experiment.Record.Id,
                recommendedAction: "Provide source-backed assay method, protocol version and structured evaluation-plan context. SPR and DLS are never potency-equivalent.");
        }
    }

    private static bool IsMethodLabel(string value) =>
        value.Trim().ToUpperInvariant() is "SPR" or "DLS" or "ITC" or "DSF" or "NMR" or "BIOCHEMICAL";
}

internal sealed class MeasurementIntegrityRule()
    : ValidationRule("V08", "Measurement integrity", "Validates result status, numeric value, units, normalization and censoring without equating missing or failed data with inactivity.",
        "Every experimental result in scope.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var evidence in context.Experiments)
        {
            var record = evidence.Record;
            var references = new List<ValidationEvidenceReference> { Ref(nameof(ExperimentalResult), record.Id) };
            if (record.RawSourceRecordId is { } rawId)
            {
                references.Add(Ref(nameof(RawSourceRecord), rawId));
            }

            if (record.OutcomeStatus != ExperimentalOutcomeStatus.Measured)
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    $"Experimental status is '{record.OutcomeStatus}'. It is not an inactive outcome and cannot be treated as a measured value.",
                    references,
                    expected: "Measured with a source-backed value",
                    actual: record.OutcomeStatus.ToString(),
                    compoundId: record.CompoundId,
                    experimentId: record.Id,
                    recommendedAction: "Retain the status and missing value. Do not classify the compound as inactive.");
                continue;
            }

            if (record.OriginalValue is null)
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    "The result is marked Measured but has no parsed numeric value; the observation is unavailable for numeric comparison.",
                    references,
                    actual: record.OriginalValueText ?? "value missing",
                    compoundId: record.CompoundId,
                    experimentId: record.Id,
                    recommendedAction: "Verify the original source text and retain NULL if no numeric observation is stated.");
                continue;
            }

            if (!double.IsFinite(record.OriginalValue.Value))
            {
                yield return Finding(context, ValidationOutcome.Blocked,
                    "The measured numeric value is NaN or infinite.",
                    references,
                    actual: record.OriginalValue.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    compoundId: record.CompoundId,
                    experimentId: record.Id);
                continue;
            }

            var endpoint = EndpointScale.Parse(evidence.Assay?.Endpoint);
            if (endpoint.IsNegativeLogScale)
            {
                var requiredUnit = endpoint.NegativeLogUnit;
                if (!string.Equals(record.OriginalUnit?.Trim(), endpoint.NegativeLogUnit, StringComparison.OrdinalIgnoreCase))
                {
                    yield return Finding(context, ValidationOutcome.ReviewRequired,
                        endpoint.Family == "LOGSOLUBILITY"
                            ? "A log-solubility value requires its declared log10(mol/L) unit."
                            : "A logarithmic endpoint requires an explicit matching negative-log scale; concentration units cannot be relabelled as pX.",
                        references, expected: requiredUnit, actual: record.OriginalUnit,
                        compoundId: record.CompoundId, experimentId: record.Id);
                }
            }
            else if (endpoint.Family is "KD" or "KI" or "IC50" or "EC50")
            {
                if (!ConcentrationNormalizer.IsSupportedUnit(record.OriginalUnit))
                {
                    yield return Finding(context, ValidationOutcome.ReviewRequired,
                        "A concentration endpoint has a missing or unsupported original unit; no molar conversion was applied.",
                        references,
                        expected: "M, mM, µM, μM, uM, nM or pM",
                        actual: record.OriginalUnit ?? "unit missing",
                        compoundId: record.CompoundId,
                        experimentId: record.Id);
                }
                else if (record.OriginalValue <= 0)
                {
                    yield return Finding(context, ValidationOutcome.Blocked,
                        "A concentration endpoint requires a finite positive concentration; zero and negative concentrations cannot be normalized.",
                        references,
                        expected: "finite value > 0",
                        actual: record.OriginalValue.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        compoundId: record.CompoundId,
                        experimentId: record.Id);
                }
                else
                {
                    var expectedMolar = ConcentrationNormalizer.TryToMolar(record.OriginalValue, record.OriginalUnit);
                    if (expectedMolar is null)
                    {
                        yield return Finding(context, ValidationOutcome.Blocked,
                            "Concentration normalization overflows or underflows the finite positive molar range.",
                            references, compoundId: record.CompoundId, experimentId: record.Id);
                    }
                    else if (record.NormalizedValue is { } normalized
                        && (!double.IsFinite(normalized)
                            || !string.Equals(record.NormalizedUnit, ConcentrationNormalizer.MolarUnit, StringComparison.Ordinal)
                            || Math.Abs(normalized - expectedMolar.Value) > Math.Max(Math.Abs(expectedMolar.Value) * 1e-12, 1e-300)))
                    {
                        yield return Finding(context, ValidationOutcome.Blocked,
                            "Stored normalized concentration conflicts with the original value and unit.",
                            references,
                            expected: FormattableString.Invariant($"{expectedMolar.Value:R} M"),
                            actual: FormattableString.Invariant($"{normalized:R} {record.NormalizedUnit ?? "unit missing"}"),
                            compoundId: record.CompoundId,
                            experimentId: record.Id,
                            recommendedAction: "Preserve the original evidence and create a corrected derived record with the documented normalization method.");
                    }
                }
            }

            if (endpoint.Family is null && record.NormalizedValue is not null
                && string.Equals(record.NormalizedUnit, "M", StringComparison.Ordinal))
            {
                yield return Finding(context, ValidationOutcome.Blocked,
                    "A non-concentration endpoint has a stored molar value without a supported scientific conversion.",
                    references, compoundId: record.CompoundId, experimentId: record.Id);
            }

            if (!string.IsNullOrWhiteSpace(record.OriginalUnit)
                && endpoint.Family is null
                && string.Equals(record.OriginalUnit.Trim(), "%", StringComparison.Ordinal))
            {
                yield return Finding(context, ValidationOutcome.NotApplicable,
                    "A percentage result is not a molar concentration and is not converted.",
                    references,
                    actual: FormattableString.Invariant($"{record.OriginalValue:R} %"),
                    compoundId: record.CompoundId,
                    experimentId: record.Id);
            }

            if (record.Qualifier is not null and not MeasurementQualifier.EqualTo)
            {
                yield return Finding(context, ValidationOutcome.Warning,
                    "The result is censored or approximate. Its qualifier is preserved and the bound is not treated as an exact measurement.",
                    references,
                    actual: FormattableString.Invariant($"{record.Qualifier} {record.OriginalValue:R} {record.OriginalUnit ?? "unit unknown"}"),
                    compoundId: record.CompoundId,
                    experimentId: record.Id,
                    recommendedAction: "Keep the qualifier in all derived representations. Do not substitute the bound as an exact value.");
            }

            if (record.RawSourceRecordId is null || string.IsNullOrWhiteSpace(record.OriginalValueText))
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    "The measurement does not retain both a source-row reference and original value text.",
                    references,
                    compoundId: record.CompoundId,
                    experimentId: record.Id,
                    recommendedAction: "Restore the original evidence reference and raw measurement text before using this observation.");
            }
        }
    }
}

internal sealed class ReplicatePolicyRule()
    : ValidationRule("V09", "Replicate and repeated-measurement handling", "Preserves repeated scientific observations and requires a declared policy before any replicate aggregation.",
        "Compound/assay groups with multiple experimental result records.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var group in context.Experiments.GroupBy(e => (e.Record.CompoundId, e.Record.AssayDefinitionId))
                     .Where(g => g.Count() > 1))
        {
            var evidence = group.Select(e => Ref(nameof(ExperimentalResult), e.Record.Id)).ToArray();
            var policy = context.EvaluationPlan?.ReplicatePolicy;
            var hasPolicy = !string.IsNullOrWhiteSpace(policy);
            yield return Finding(context,
                hasPolicy ? ValidationOutcome.Passed : ValidationOutcome.ReviewRequired,
                hasPolicy
                    ? "Repeated measurements are preserved as separate records; no aggregation was performed."
                    : "Multiple measurements exist for the same compound and assay, but no replicate policy is declared. No rows were merged or averaged.",
                evidence,
                expected: "explicit replicate policy before aggregation",
                actual: $"{group.Count()} separate measurement records; policy={policy ?? "unknown"}",
                compoundId: group.Key.CompoundId,
                recommendedAction: "Keep each observation separate. Obtain scientific approval for any replicate interpretation or aggregation policy.");
        }
    }
}

internal sealed class PredictionMetadataRule()
    : ValidationRule("V10", "Prediction metadata", "Separates absolute numerical predictions, relative scores, computational nominations and unknown model semantics.",
        "Every numerical prediction and any explicitly linked nomination.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var item in context.Predictions)
        {
            var record = item.Record;
            var version = item.ModelVersion;
            var reference = new List<ValidationEvidenceReference> { Ref(nameof(PredictionRecord), record.Id) };
            if (record.RawSourceRecordId is { } rawId)
            {
                reference.Add(Ref(nameof(RawSourceRecord), rawId));
            }

            if (record.CompoundNominationId is { } nominationId)
            {
                reference.Add(Ref(nameof(CompoundNomination), nominationId));
            }

            if (version is not null)
            {
                reference.Add(Ref(nameof(ModelVersion), version.Id));
            }

            var isRelative = version?.ScoreType is ScoreType.Rank or ScoreType.Probability or ScoreType.Binary
                || record.ScoreType is ScoreType.Rank or ScoreType.Probability or ScoreType.Binary;
            var predictionUnit = record.Unit ?? version?.ScoreUnit;
            var isMolecularProperty = record.ScoreType == ScoreType.MolecularProperty
                || EndpointScale.Parse(record.Endpoint).Family == "LOGSOLUBILITY";
            var metadataKnown = item.ModelProvider is not null
                && !string.IsNullOrWhiteSpace(item.ModelProvider.Name)
                && version is not null
                && !string.IsNullOrWhiteSpace(version.ModelName)
                && !string.IsNullOrWhiteSpace(version.Version)
                && version.ScoreType != ScoreType.Unknown
                && (isMolecularProperty || version.ScoreDirection != ScoreDirection.Unknown)
                && record.ScoreType != ScoreType.Unknown
                && !string.IsNullOrWhiteSpace(record.Endpoint)
                && !string.IsNullOrWhiteSpace(predictionUnit)
                && (!isMolecularProperty || string.Equals(predictionUnit.Trim(), AqueousSolubilityEndpoint.Unit, StringComparison.OrdinalIgnoreCase))
                && (record.Origin != PredictionOrigin.LocalModelOutput
                    || !string.IsNullOrWhiteSpace(version.ModelMetadataJson));
            var endpointConflict = version is not null
                && !string.IsNullOrWhiteSpace(version.Endpoint)
                && !string.IsNullOrWhiteSpace(record.Endpoint)
                && EndpointScale.Parse(version.Endpoint).Family is { } modelFamily
                && EndpointScale.Parse(record.Endpoint).Family is { } predictionFamily
                && modelFamily != predictionFamily;
            var unitConflict = version is not null
                && !string.IsNullOrWhiteSpace(version.ScoreUnit)
                && !string.IsNullOrWhiteSpace(record.Unit)
                && !string.Equals(version.ScoreUnit.Trim(), record.Unit.Trim(), StringComparison.Ordinal);
            var scoreConflict = version is not null && version.ScoreType != ScoreType.Unknown
                && record.ScoreType != ScoreType.Unknown && version.ScoreType != record.ScoreType;

            var outcome = endpointConflict || unitConflict || scoreConflict ? ValidationOutcome.Blocked
                : isRelative ? ValidationOutcome.NotApplicable
                : metadataKnown ? ValidationOutcome.Passed
                : ValidationOutcome.ReviewRequired;
            var message = endpointConflict
                ? "The model-version endpoint conflicts with the prediction-record endpoint."
                : unitConflict
                    ? "The model-version score unit conflicts with the prediction-record unit."
                    : scoreConflict
                        ? "The model-version score type conflicts with the prediction-record score type."
                    : isRelative
                ? "The model output is a relative/ranking or categorical score, not an absolute potency prediction. It is not converted to a measured endpoint."
                : metadataKnown
                    ? "Provider, model, version, score semantics, endpoint and unit are present."
                    : "Model provider/name/version or score semantics, endpoint or unit is missing; interpretation remains unknown.";
            yield return Finding(context, outcome, message, reference,
                expected: "provider + model + version + score type/direction + endpoint + unit",
                actual: $"{item.ModelProvider?.Name ?? "provider unknown"}; {version?.ModelName ?? "model unknown"} v{version?.Version ?? "version unknown"}; model score={version?.ScoreType.ToString() ?? "unknown"}/{version?.ScoreDirection.ToString() ?? "unknown"}; record score={record.ScoreType}; endpoint={record.Endpoint ?? "unknown"}; unit={predictionUnit ?? "unknown"}",
                compoundId: record.CompoundId,
                nominationId: record.CompoundNominationId,
                predictionId: record.Id,
                modelVersionId: version?.Id,
                recommendedAction: isRelative
                    ? "Use a separately approved ranking analysis; do not compare this score as an absolute concentration or potency."
                    : "Obtain missing model metadata from the source. Do not infer provider, version, score direction, timestamps or output meaning.");

            if (record.PredictedValue is not { } numericValue || !double.IsFinite(numericValue))
            {
                yield return Finding(context, record.PredictedValue is null ? ValidationOutcome.ReviewRequired : ValidationOutcome.Blocked,
                    "The numerical prediction value is missing or non-finite.", reference,
                    compoundId: record.CompoundId, predictionId: record.Id);
            }
            else if (ConcentrationNormalizer.IsSupportedUnit(record.Unit) && numericValue <= 0
                     && EndpointScale.Parse(record.Endpoint).Family is not null)
            {
                yield return Finding(context, ValidationOutcome.Blocked,
                    "An absolute concentration prediction must be positive; it cannot be converted to pX otherwise.",
                    reference, compoundId: record.CompoundId, predictionId: record.Id);
            }

            if (record.RawSourceRecordId is null || item.RawSourceRecord is null)
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    "The prediction has no resolvable original source-row reference.",
                    reference,
                    compoundId: record.CompoundId,
                    predictionId: record.Id,
                    recommendedAction: "Attach the prediction to preserved original evidence before downstream use.");
            }

            if (record.RevisionNumber > 1 && (record.SupersedesPredictionId is null || string.IsNullOrWhiteSpace(record.RevisionReason)))
            {
                yield return Finding(context, ValidationOutcome.Blocked,
                    "Prediction revision metadata is incomplete.",
                    reference,
                    expected: "superseded prediction and documented revision reason",
                    actual: $"revision {record.RevisionNumber}; supersedes={record.SupersedesPredictionId?.ToString("D") ?? "missing"}",
                    compoundId: record.CompoundId,
                    predictionId: record.Id);
            }

            if (record.PredictedAt is null)
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    "The original prediction timestamp is unknown. RecordedAt is storage time and is not a substitute.",
                    reference,
                    actual: $"predicted={record.PredictedAt?.ToString("O") ?? "unknown"}; recorded={record.RecordedAt:O}",
                    compoundId: record.CompoundId,
                    predictionId: record.Id,
                    recommendedAction: "Use only a source-backed PredictedAt value. Do not infer the timestamp from import or record time.");
            }
        }

        foreach (var item in context.Nominations)
        {
            yield return Finding(context, ValidationOutcome.NotApplicable,
                "A computational nomination is not a numerical prediction; numerical model metadata is not required.",
                [Ref(nameof(CompoundNomination), item.Record.Id), Ref(nameof(Compound), item.Record.CompoundId)],
                compoundId: item.Record.CompoundId,
                nominationId: item.Record.Id,
                recommendedAction: "Keep nomination evidence separate from numerical prediction records.");
        }
    }
}

internal sealed class PredictionTimelineRule()
    : ValidationRule("V11", "Prediction timeline", "Uses original prediction, result availability and plan-freeze timestamps; system recording time is not event time.",
        "Explicit prediction/result associations and their evaluation plan.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var pair in context.Reconciliations.Where(r => r.Prediction is not null && r.Experiment is not null))
        {
            var prediction = pair.Prediction!;
            var result = pair.Experiment!.Record;
            var plan = pair.Plan ?? context.EvaluationPlan;
            var evidence = EndpointCompatibilityRule.PairEvidence(pair).ToList();
            if (plan is not null)
            {
                evidence.Add(Ref(nameof(EvaluationPlan), plan.Id));
            }

            if (context.RequestedClassification == DataClassification.PublicHistorical)
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    "Historical replay is retrospective evidence, not a newly conducted prospective experiment.",
                    evidence, planId: plan?.Id, reconciliationId: pair.Record.Id,
                    predictionId: prediction.Record.Id, experimentId: result.Id);
                continue;
            }

            var afterOutcome = prediction.Record.PredictedAt >= result.AvailableAt
                || prediction.Record.RecordedAt >= result.AvailableAt;
            var inconsistentEventTimes = result.MeasuredAt > result.AvailableAt
                || prediction.Record.PredictedAt > prediction.Record.RecordedAt;
            if (!afterOutcome && !inconsistentEventTimes
                && (prediction.Record.PredictedAt is null || result.AvailableAt is null || plan?.FrozenAt is null))
            {
                yield return Finding(context, ValidationOutcome.ReviewRequired,
                    "Prospective timing cannot be verified because the original prediction time, result availability time or plan freeze time is unknown.",
                    evidence,
                    expected: "PredictedAt, AvailableAt and frozen EvaluationPlan.FrozenAt",
                    actual: $"predicted={prediction.Record.PredictedAt?.ToString("O") ?? "unknown"}; available={result.AvailableAt?.ToString("O") ?? "unknown"}; frozen={plan?.FrozenAt?.ToString("O") ?? "unknown"}; recorded={prediction.Record.RecordedAt:O}",
                    planId: plan?.Id,
                    reconciliationId: pair.Record.Id,
                    predictionId: prediction.Record.Id,
                    experimentId: result.Id,
                    recommendedAction: "Supply original event and availability timestamps from source evidence. RecordedAt is storage time and cannot substitute.");
                continue;
            }

            var beforePlanFreeze = prediction.Record.PredictedAt < plan?.FrozenAt
                || prediction.Record.RecordedAt < plan?.FrozenAt;
            var outcome = afterOutcome || inconsistentEventTimes ? ValidationOutcome.Blocked
                : beforePlanFreeze ? ValidationOutcome.ReviewRequired
                : ValidationOutcome.Passed;
            var message = afterOutcome
                ? "Prediction generation or recording occurred at or after the experimental outcome became available; prospective use is blocked."
                : inconsistentEventTimes
                    ? "Scientific event timestamps conflict: measurement follows availability or prediction generation follows its recording."
                : beforePlanFreeze
                    ? "Prediction generation or recording predates the evaluation plan freeze; post-hoc policy selection cannot be excluded."
                    : "Available timestamps are consistent with the configured plan/outcome chronology. This does not establish absence of data leakage.";

            yield return Finding(context, outcome, message, evidence,
                expected: $"prediction and recording before {result.AvailableAt:O}; frozen plan before prediction",
                actual: $"predicted={prediction.Record.PredictedAt:O}; recorded={prediction.Record.RecordedAt:O}; plan frozen={plan?.FrozenAt:O}; outcome available={result.AvailableAt:O}",
                planId: plan?.Id,
                reconciliationId: pair.Record.Id,
                predictionId: prediction.Record.Id,
                experimentId: result.Id,
                recommendedAction: "Review provenance and plan governance. Timestamp checks alone do not prove prospective validity or absence of data leakage.");
        }
    }
}

internal sealed class MissingOutcomeRule()
    : ValidationRule("V12", "Missing experimental outcome", "Makes absence of an observation explicit without classifying the compound as inactive.",
        "Nominations in scope without any result for the same program and cycle.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var nomination in context.Nominations)
        {
            var hasResult = context.Experiments.Any(e =>
                e.Record.CompoundId == nomination.Record.CompoundId
                && e.Record.ResearchProgramId == nomination.Record.ResearchProgramId
                && e.Record.DiscoveryCycleId == nomination.Record.DiscoveryCycleId);
            if (hasResult)
            {
                continue;
            }

            yield return Finding(context, ValidationOutcome.ReviewRequired,
                "No experimental result is recorded for this nomination in the selected program and cycle. This absence is not an inactive outcome.",
                [
                    Ref(nameof(CompoundNomination), nomination.Record.Id),
                    Ref(nameof(Compound), nomination.Record.CompoundId),
                ],
                expected: "source-backed experimental result",
                actual: "no result record",
                compoundId: nomination.Record.CompoundId,
                nominationId: nomination.Record.Id,
                recommendedAction: "Keep the outcome unknown. Verify whether results exist in another source or remain unavailable.");
        }
    }
}

internal sealed class RepeatedSourceContentRule()
    : ValidationRule("V13", "Repeated source content", "Reports identical raw content at different source rows without deleting, merging or deduplicating row occurrences.",
        "Repeated RawContentSha256 within a single import batch.")
{
    public override IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context)
    {
        foreach (var group in context.RawRecords.GroupBy(r => (r.ImportBatchId, r.RawContentSha256))
                     .Where(g => g.Select(r => r.Id).Distinct().Count() > 1))
        {
            var rows = group.OrderBy(r => r.RowNumber).ToArray();
            yield return Finding(context, ValidationOutcome.Warning,
                "Identical raw content occurs on multiple source rows. Each row remains preserved; identical content is not proof of duplicate scientific evidence.",
                rows.Select(r => Ref(nameof(RawSourceRecord), r.Id)).ToArray(),
                expected: "preserve each distinct physical source row",
                actual: string.Join(", ", rows.Select(r => r.RowNumber)),
                batchId: group.Key.ImportBatchId,
                rawId: rows[0].Id,
                recommendedAction: "Review source row grain. Do not remove rows or treat repeated compound identifiers as duplicate experiments.");
        }
    }
}
