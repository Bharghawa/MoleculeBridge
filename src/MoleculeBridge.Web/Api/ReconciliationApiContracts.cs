using System.ComponentModel.DataAnnotations;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Web.Api;

/// <summary>Explicit cohorts and exact frozen plan for a reconciliation preview or run.</summary>
public sealed record ReconciliationRequestDto
{
    [Required]
    public required ReconciliationWorkflow Workflow { get; init; }

    [Required]
    public required Guid ResearchProgramId { get; init; }

    [Required]
    public required Guid DiscoveryCycleId { get; init; }

    [Required]
    public required DataClassification DataClassification { get; init; }

    [Required]
    public required Guid EvaluationPlanId { get; init; }

    public Guid? PredictionBatchId { get; init; }
    public Guid? ModelVersionId { get; init; }
    public IReadOnlyList<Guid> PredictionRecordIds { get; init; } = [];
    public IReadOnlyList<Guid> NominationIds { get; init; } = [];
    public Guid? ExperimentalImportBatchId { get; init; }
    public IReadOnlyList<Guid> ExperimentalResultIds { get; init; } = [];

    [Required]
    public required RevisionSelectionPolicy RevisionSelectionPolicy { get; init; }

    [Required, MaxLength(100)]
    public required string RuleSetVersion { get; init; }

    [Required, MaxLength(100)]
    public required string PolicyVersion { get; init; }

    [Range(0, int.MaxValue)]
    public int Offset { get; init; }

    [Range(1, 200)]
    public int PageSize { get; init; } = 50;

    public ReconciliationRequest ToRequest() => new(
        Workflow, ResearchProgramId, DiscoveryCycleId, DataClassification, EvaluationPlanId,
        PredictionBatchId, ModelVersionId, PredictionRecordIds, NominationIds, ExperimentalImportBatchId,
        ExperimentalResultIds, RevisionSelectionPolicy, RuleSetVersion, PolicyVersion);
}

/// <summary>Counts at explicitly named record and candidate-pair grains.</summary>
public sealed record ReconciliationSummaryResponse(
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

/// <summary>Eligibility for one evaluation type, with a stable reason code.</summary>
public sealed record ReconciliationEligibilityResponse(
    EligibilityStatus Status,
    string ReasonCode,
    string Explanation);

/// <summary>A derived comparison on a common scale; original evidence remains in the referenced source records.</summary>
public sealed record ReconciliationDerivedComparisonResponse(
    double? PredictedNegativeLogMolar,
    double? ExperimentalNegativeLogMolar,
    string? MethodVersion,
    MeasurementQualifier? PredictionQualifier,
    MeasurementQualifier? ExperimentalQualifier);

/// <summary>One candidate pair or explicit unmatched/excluded record from reconciliation.</summary>
public sealed record ReconciliationCandidateResponse(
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
    ReconciliationEligibilityResponse AbsoluteErrorEligibility,
    ReconciliationEligibilityResponse RankingEligibility,
    ReconciliationEligibilityResponse ExperimentalOutcomeEligibility,
    ReconciliationEligibilityResponse ProspectiveEligibility,
    ReconciliationDerivedComparisonResponse? DerivedComparison,
    IReadOnlyList<ScientificValidationFindingResponse> ValidationFindings);

/// <summary>Read-only, paginated preview; no run or evidence rows are written.</summary>
public sealed record ReconciliationPreviewResponse(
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
    ReconciliationSummaryResponse Summary,
    int TotalResults,
    int Offset,
    int PageSize,
    bool HasMore,
    IReadOnlyList<ReconciliationCandidateResponse> Results);

/// <summary>Persisted immutable reconciliation invocation and exact input snapshot identity.</summary>
public sealed record ReconciliationRunResponse(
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
    ReconciliationSummaryResponse Summary,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt);

/// <summary>Persisted candidate association, eligibility details and linked validation findings.</summary>
public sealed record ReconciliationResultResponse(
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

/// <summary>A bounded page of reconciliation runs.</summary>
public sealed record ReconciliationRunsPageResponse(
    int TotalResults,
    int Offset,
    int PageSize,
    bool HasMore,
    IReadOnlyList<ReconciliationRunResponse> Results);

/// <summary>A bounded page of persisted candidate results.</summary>
public sealed record ReconciliationResultsPageResponse(
    Guid RunId,
    int TotalResults,
    int Offset,
    int PageSize,
    bool HasMore,
    IReadOnlyList<ReconciliationResultResponse> Results);
