using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Core.Scientific;

public sealed record ReconciliationRequest(
    ReconciliationWorkflow Workflow,
    Guid ResearchProgramId,
    Guid DiscoveryCycleId,
    DataClassification DataClassification,
    Guid EvaluationPlanId,
    Guid? PredictionBatchId,
    Guid? ModelVersionId,
    IReadOnlyList<Guid> PredictionRecordIds,
    IReadOnlyList<Guid> NominationIds,
    Guid? ExperimentalImportBatchId,
    IReadOnlyList<Guid> ExperimentalResultIds,
    RevisionSelectionPolicy RevisionSelectionPolicy,
    string RuleSetVersion,
    string PolicyVersion);

public sealed record ReconciliationPolicy(string Version)
{
    public const string CurrentVersion = "reconciliation-policy/1";
    public static ReconciliationPolicy Current { get; } = new(CurrentVersion);
}

public sealed record ReconciliationEligibility(
    EligibilityStatus Status,
    string ReasonCode,
    string Explanation);

public sealed record ReconciliationDerivedComparison(
    double? PredictedNegativeLogMolar,
    double? ExperimentalNegativeLogMolar,
    string? MethodVersion,
    MeasurementQualifier? PredictionQualifier,
    MeasurementQualifier? ExperimentalQualifier,
    double? PredictedValue = null,
    double? ExperimentalValue = null,
    string? ValueUnit = null);

public sealed record ReconciliationCandidate(
    Guid CandidateId,
    string CandidateKey,
    ReconciliationWorkflow Workflow,
    MatchState MatchState,
    ValidationOutcome? ValidationOutcome,
    Guid? CompoundId,
    Guid? PredictionRecordId,
    Guid? CompoundNominationId,
    Guid? ExperimentalResultId,
    Guid? RawSourceRecordId,
    string ReasonCode,
    string Explanation,
    ReconciliationEligibility AbsoluteErrorEligibility,
    ReconciliationEligibility RankingEligibility,
    ReconciliationEligibility ExperimentalOutcomeEligibility,
    ReconciliationEligibility ProspectiveEligibility,
    ReconciliationDerivedComparison? DerivedComparison,
    IReadOnlyList<ScientificValidationFinding> ValidationFindings);

public sealed record ReconciliationSummary(
    int PredictionRecordsConsidered,
    int NominationsConsidered,
    int ExperimentalObservationsConsidered,
    int RawOnlyRecordsConsidered,
    int CandidatePairCount,
    int MatchedCandidatePairCount,
    int UnmatchedPredictionRecordCount,
    int UnmatchedNominationCount,
    int UnmatchedExperimentalObservationCount,
    int AmbiguousCandidatePairCount,
    int IncompatibleCandidatePairCount,
    int ReviewRequiredCandidatePairCount,
    int ExcludedRecordCount,
    int AbsoluteErrorEligiblePairCount,
    int RankingEligiblePairCount,
    int ExperimentalOutcomeEligiblePairCount,
    int ProspectiveEligiblePairCount);

public sealed record ReconciliationPreview(
    Guid ResearchProgramId,
    Guid DiscoveryCycleId,
    Guid EvaluationPlanId,
    int EvaluationPlanVersion,
    DataClassification DataClassification,
    ReconciliationWorkflow Workflow,
    string EngineVersion,
    string PolicyVersion,
    string RuleSetVersion,
    string InputHash,
    ReconciliationSummary Summary,
    int TotalResults,
    int Offset,
    int PageSize,
    bool HasMore,
    IReadOnlyList<ReconciliationCandidate> Results);

public sealed record ReconciliationRunSummary(
    Guid Id,
    Guid ResearchProgramId,
    Guid DiscoveryCycleId,
    Guid EvaluationPlanId,
    int EvaluationPlanVersion,
    Guid ValidationRunId,
    Guid? PredictionBatchId,
    Guid? ModelVersionId,
    Guid? ExperimentalImportBatchId,
    ReconciliationWorkflow Workflow,
    DataClassification DataClassification,
    string EngineVersion,
    string PolicyVersion,
    string RuleSetVersion,
    string InputHash,
    bool RepeatedInput,
    Guid? DuplicateOfRunId,
    ReconciliationSummary Summary,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt);

public sealed record ReconciliationResultDetails(
    Guid Id,
    Guid ReconciliationRunId,
    Guid EvaluationPlanId,
    string RuleSetVersion,
    MatchState MatchState,
    ValidationOutcome? ValidationOutcome,
    Guid? CompoundId,
    Guid? PredictionRecordId,
    Guid? CompoundNominationId,
    Guid? ExperimentalResultId,
    Guid? RawSourceRecordId,
    string? ReasonCode,
    string? Reason,
    EligibilityStatus AbsoluteErrorEligibility,
    EligibilityStatus RankingEligibility,
    EligibilityStatus ExperimentalOutcomeEligibility,
    EligibilityStatus ProspectiveEligibility,
    string? EligibilityDetailsJson,
    string? ValidationFindingIdsJson,
    string? DerivedComparisonJson,
    DataClassification DataClassification,
    DateTimeOffset CreatedAt);

public sealed record ReconciliationRunQuery(
    Guid? ResearchProgramId,
    Guid? DiscoveryCycleId,
    DataClassification? DataClassification,
    Guid? ModelVersionId,
    MatchState? MatchState,
    EligibilityStatus? Eligibility,
    ValidationOutcome? ValidationOutcome,
    int Offset = 0,
    int Take = 50);

public sealed record ReconciliationRunPage(
    int TotalResults,
    int Offset,
    int PageSize,
    bool HasMore,
    IReadOnlyList<ReconciliationRunSummary> Results);

public sealed record ReconciliationResultQuery(
    Guid RunId,
    MatchState? MatchState,
    EligibilityStatus? Eligibility,
    ValidationOutcome? ValidationOutcome,
    int Offset = 0,
    int Take = 50);

public sealed record ReconciliationResultPage(
    int TotalResults,
    int Offset,
    int PageSize,
    bool HasMore,
    IReadOnlyList<ReconciliationResultDetails> Results);

public sealed record ReconciliationExcludedEvidence(
    string RecordType,
    Guid RecordId,
    Guid? CompoundId,
    Guid? RawSourceRecordId,
    string ReasonCode,
    string Explanation,
    Guid? PredictionRecordId = null,
    Guid? CompoundNominationId = null,
    Guid? ExperimentalResultId = null);

public sealed record ReconciliationInput(
    ReconciliationRequest Request,
    ReconciliationPolicy Policy,
    ResearchProgram Program,
    DiscoveryCycle Cycle,
    EvaluationPlan Plan,
    IReadOnlyList<PredictionValidationEvidence> Predictions,
    IReadOnlyList<NominationValidationEvidence> Nominations,
    IReadOnlyList<ExperimentalValidationEvidence> Experiments,
    IReadOnlyList<ReconciliationExcludedEvidence> ExcludedEvidence,
    IReadOnlyList<ResearchProgram> Programs,
    IReadOnlyList<DiscoveryCycle> Cycles,
    IReadOnlyList<ImportBatch> ImportBatches,
    IReadOnlyList<SourceDataset> SourceDatasets,
    IReadOnlyList<Compound> Compounds,
    IReadOnlyList<CompoundIdentifier> CompoundIdentifiers,
    IReadOnlyList<ScientificTarget> Targets,
    IReadOnlyList<RawSourceRecord> RawRecords);

public sealed record ReconciliationEngineResult(
    ReconciliationSummary Summary,
    IReadOnlyList<ReconciliationCandidate> Results,
    IReadOnlyList<ScientificValidationFinding> ValidationFindings);

public interface IReconciliationEngine
{
    string EngineVersion { get; }
    ReconciliationEngineResult Reconcile(ReconciliationInput input);
}

public interface IReconciliationService
{
    Task<ReconciliationPreview> PreviewAsync(
        ReconciliationRequest request,
        int offset,
        int pageSize,
        CancellationToken cancellationToken);

    Task<ReconciliationRunSummary> RunAsync(ReconciliationRequest request, CancellationToken cancellationToken);
    Task<ReconciliationRunPage> GetRunsAsync(ReconciliationRunQuery query, CancellationToken cancellationToken);
    Task<ReconciliationRunSummary?> GetRunAsync(Guid runId, CancellationToken cancellationToken);
    Task<ReconciliationResultPage?> GetResultsAsync(ReconciliationResultQuery query, CancellationToken cancellationToken);
    Task<ReconciliationResultDetails?> GetResultAsync(Guid resultId, CancellationToken cancellationToken);
}
