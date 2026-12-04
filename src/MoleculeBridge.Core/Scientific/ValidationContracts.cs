using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Core.Scientific;

public sealed record ValidationRuleDescriptor(
    string Code,
    string Name,
    string Version,
    string Description,
    string Applicability,
    FindingSeverity DefaultSeverity);

public sealed record ValidationEvidenceReference(string RecordType, Guid RecordId);

public sealed record ScientificValidationFinding(
    string RuleCode,
    string RuleName,
    string RuleVersion,
    string RuleDescription,
    FindingSeverity Severity,
    ValidationOutcome Outcome,
    string Message,
    string? ExpectedValue,
    string? ActualValue,
    string RecommendedAction,
    IReadOnlyList<ValidationEvidenceReference> Evidence,
    Guid? EvaluationPlanId = null,
    Guid? ImportBatchId = null,
    Guid? RawSourceRecordId = null,
    Guid? CompoundId = null,
    Guid? CompoundNominationId = null,
    Guid? PredictionRecordId = null,
    Guid? ExperimentalResultId = null,
    Guid? ScientificTargetId = null,
    Guid? ModelVersionId = null,
    Guid? ReconciliationResultId = null);

public sealed record ScientificValidationResult(
    IReadOnlyList<ScientificValidationFinding> Findings,
    ValidationOutcome OverallOutcome,
    int PassedCount,
    int WarningCount,
    int BlockedCount,
    int ReviewRequiredCount,
    int NotApplicableCount);

public sealed record PredictionValidationEvidence(
    PredictionRecord Record,
    PredictionBatch? Batch,
    ModelVersion? ModelVersion,
    ModelProvider? ModelProvider,
    Compound? Compound,
    ScientificTarget? Target,
    RawSourceRecord? RawSourceRecord,
    ImportBatch? ImportBatch);

public sealed record NominationValidationEvidence(
    CompoundNomination Record,
    Compound? Compound,
    ResearchProgram? Program,
    DiscoveryCycle? Cycle,
    RawSourceRecord? RawSourceRecord,
    ImportBatch? ImportBatch);

public sealed record ExperimentalValidationEvidence(
    ExperimentalResult Record,
    AssayDefinition? Assay,
    Compound? Compound,
    ScientificTarget? Target,
    RawSourceRecord? RawSourceRecord,
    ImportBatch? ImportBatch);

public sealed record ReconciliationValidationEvidence(
    ReconciliationResult Record,
    EvaluationPlan? Plan,
    NominationValidationEvidence? Nomination,
    PredictionValidationEvidence? Prediction,
    ExperimentalValidationEvidence? Experiment);

public sealed record ScientificValidationContext(
    DataClassification RequestedClassification,
    DateTimeOffset StartedAt,
    IReadOnlyList<ResearchProgram> Programs,
    IReadOnlyList<DiscoveryCycle> Cycles,
    IReadOnlyList<ImportBatch> ImportBatches,
    IReadOnlyList<SourceDataset> SourceDatasets,
    IReadOnlyList<Compound> Compounds,
    IReadOnlyList<CompoundIdentifier> CompoundIdentifiers,
    IReadOnlyList<ScientificTarget> Targets,
    IReadOnlyList<NominationValidationEvidence> Nominations,
    IReadOnlyList<PredictionValidationEvidence> Predictions,
    IReadOnlyList<ExperimentalValidationEvidence> Experiments,
    IReadOnlyList<ReconciliationValidationEvidence> Reconciliations,
    IReadOnlyList<RawSourceRecord> RawRecords,
    EvaluationPlan? EvaluationPlan,
    Guid? ResearchProgramId,
    Guid? ImportBatchId);

public interface IScientificValidationRule
{
    ValidationRuleDescriptor Descriptor { get; }
    IEnumerable<ScientificValidationFinding> Evaluate(ScientificValidationContext context);
}

public interface IScientificValidationEngine
{
    IReadOnlyList<ValidationRuleDescriptor> GetRules();
    ScientificValidationResult Validate(ScientificValidationContext context);
}
