using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Core.Scientific;

public sealed record EvaluationRequest(
    Guid ReconciliationRunId,
    Guid EvaluationPlanId,
    DataClassification DataClassification,
    string RuleSetVersion);

public sealed record EvaluationObservation(
    Guid ReconciliationResultId,
    Guid? CompoundId,
    Guid? CompoundNominationId,
    Guid? PredictionRecordId,
    Guid? ExperimentalResultId,
    MatchState MatchState,
    EligibilityStatus AbsoluteErrorEligibility,
    EligibilityStatus RankingEligibility,
    EligibilityStatus ExperimentalOutcomeEligibility,
    string? ReasonCode,
    string? AbsoluteErrorReasonCode,
    string? RankingReasonCode,
    ReconciliationDerivedComparison? Comparison,
    double? PredictedScore,
    ScoreType ScoreType,
    ScoreDirection ScoreDirection,
    MeasurementQualifier? PredictionQualifier,
    double? ExperimentalValue,
    string? ExperimentalUnit,
    MeasurementQualifier? ExperimentalQualifier,
    ExperimentalOutcomeStatus? ExperimentalOutcomeStatus);

public sealed record EvaluationInput(
    EvaluationPlan Plan,
    Guid ReconciliationRunId,
    string ReconciliationInputHash,
    ReconciliationWorkflow Workflow,
    DataClassification DataClassification,
    IReadOnlyList<EvaluationObservation> Observations);

public sealed record EvaluationMetric(
    string Name,
    double? Value,
    string Unit,
    int Numerator,
    int Denominator,
    string Method,
    string? UnavailableReason,
    IReadOnlyList<Guid> IncludedReconciliationResultIds,
    IReadOnlyList<Guid> ExcludedReconciliationResultIds,
    IReadOnlyList<string> PopulationKeys);

public sealed record EvaluationReasonCount(string Code, int Count);

public sealed record OutcomeCoverage(
    bool? NominationCohortComplete,
    int NominationRecordCount,
    int ObservedDistinctNominationCompoundCount,
    int? DistinctNominationCompoundCount,
    int MeasuredDistinctCompoundCount,
    int EvaluableDistinctCompoundCount,
    int HitDistinctCompoundCount,
    EvaluationMetric TestedPerNomination,
    EvaluationMetric EvaluablePerNomination,
    EvaluationMetric HitsPerEvaluableCompound,
    EvaluationMetric HitsPerNomination,
    int TruePositive,
    int FalsePositive,
    int TrueNegative,
    int FalseNegative,
    IReadOnlyList<EvaluationMetric> ClassificationMetrics,
    IReadOnlyList<Guid> IncludedReconciliationResultIds,
    IReadOnlyList<EvaluationReasonCount> ExclusionReasons,
    string? UnavailableReason);

public sealed record EvaluationReport(
    Guid EvaluationPlanId,
    int EvaluationPlanVersion,
    Guid ReconciliationRunId,
    DataClassification DataClassification,
    ReconciliationWorkflow Workflow,
    string EngineVersion,
    string RuleSetVersion,
    string InputHash,
    int ReconciliationResultCount,
    int AbsoluteErrorEligiblePairCount,
    int RankingEligiblePairCount,
    IReadOnlyList<EvaluationMetric> Metrics,
    OutcomeCoverage OutcomeCoverage,
    IReadOnlyList<EvaluationReasonCount> EvidenceCompletenessReasons,
    DateTimeOffset CreatedAt);

public sealed record EvaluationRunSummary(
    Guid Id,
    Guid EvaluationPlanId,
    int EvaluationPlanVersion,
    Guid? ReconciliationRunId,
    DataClassification DataClassification,
    ReconciliationWorkflow? Workflow,
    string EngineVersion,
    string RuleSetVersion,
    string InputHash,
    EvaluationRunStatus Status,
    DateTimeOffset CreatedAt);

public sealed record EvaluationRunQuery(
    Guid? ResearchProgramId,
    Guid? DiscoveryCycleId,
    Guid? EvaluationPlanId,
    DataClassification? DataClassification,
    int Offset = 0,
    int Take = 50);

public sealed record EvaluationRunPage(
    int TotalResults,
    int Offset,
    int PageSize,
    bool HasMore,
    IReadOnlyList<EvaluationRunSummary> Results);

public sealed record EvaluationEvidenceReference(
    EvaluationInputRole Role,
    Guid RecordId,
    bool Included,
    string? ExclusionReason,
    IReadOnlyList<Guid> ReconciliationResultIds,
    Guid? CompoundId,
    Guid? RawSourceRecordId,
    Guid? ImportBatchId,
    long? SourceFileSizeBytes,
    string? SourceFileSha256,
    string? SourceFileName,
    string? SheetName,
    int? RowNumber,
    string? SourceColumnReference);

public sealed record EvaluationEvidenceManifest(
    Guid EvaluationRunId,
    Guid EvaluationPlanId,
    int EvaluationPlanVersion,
    Guid ReconciliationRunId,
    string EvaluationInputHash,
    string ReconciliationInputHash,
    DataClassification DataClassification,
    string EngineVersion,
    string RuleSetVersion,
    IReadOnlyList<EvaluationEvidenceReference> Inputs);

public sealed record BaselineMetricComparison(
    string Name,
    double? CandidateValue,
    double? BaselineValue,
    double? Difference,
    int CandidateDenominator,
    int BaselineDenominator,
    string? UnavailableReason);

public sealed record EvaluationBaselineComparison(
    Guid CandidateEvaluationRunId,
    Guid BaselineEvaluationRunId,
    bool Comparable,
    string? UnavailableReason,
    IReadOnlyList<BaselineMetricComparison> Metrics);

public interface IEvaluationEngine
{
    string EngineVersion { get; }
    EvaluationReport Evaluate(EvaluationInput input, string inputHash, DateTimeOffset createdAt);
}

public interface IEvaluationService
{
    Task<EvaluationReport> PreviewAsync(EvaluationRequest request, CancellationToken cancellationToken);
    Task<EvaluationRunSummary> RunAsync(EvaluationRequest request, CancellationToken cancellationToken);
    Task<EvaluationRunPage> GetRunsAsync(EvaluationRunQuery query, CancellationToken cancellationToken);
    Task<EvaluationRunSummary?> GetRunAsync(Guid runId, CancellationToken cancellationToken);
    Task<EvaluationReport?> GetMetricsAsync(Guid runId, CancellationToken cancellationToken);
    Task<EvaluationEvidenceManifest?> GetEvidenceAsync(Guid runId, CancellationToken cancellationToken);
    Task<EvaluationBaselineComparison?> CompareBaselineAsync(
        Guid candidateRunId,
        Guid baselineRunId,
        CancellationToken cancellationToken);
}
