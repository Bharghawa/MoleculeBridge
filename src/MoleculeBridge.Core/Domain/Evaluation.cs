namespace MoleculeBridge.Core.Domain;

/// <summary>
/// A versioned evaluation plan. Once a version is frozen it cannot be modified. Any change must
/// be made through <see cref="CreateNextVersion"/>.
/// </summary>
public class EvaluationPlan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResearchProgramId { get; set; }
    public ResearchProgram? ResearchProgram { get; set; }

    /// <summary>Logical plan key that is shared by every version of the plan.</summary>
    public required string PlanKey { get; set; }

    public int Version { get; set; } = 1;
    public EvaluationPlanStatus Status { get; set; } = EvaluationPlanStatus.Draft;
    public required string Endpoint { get; set; }
    public string? AssayContext { get; set; }
    public string? CohortDefinition { get; set; }
    public string? OutcomeDefinition { get; set; }

    /// <summary>Threshold value. It is a scientific assumption that needs review, and it stays null when not approved.</summary>
    public double? Threshold { get; set; }
    public string? ThresholdUnit { get; set; }
    public MeasurementQualifier? ThresholdQualifier { get; set; }
    public string? ReplicatePolicy { get; set; }
    public string? BaselineRule { get; set; }
    public string? PlanJson { get; set; }
    public string? ChangeReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? FrozenAt { get; set; }
    public Guid? SupersedesPlanId { get; set; }
    public EvaluationPlan? SupersedesPlan { get; set; }

    public bool IsFrozen => Status == EvaluationPlanStatus.Frozen;

    public void Freeze(DateTimeOffset frozenAt)
    {
        if (IsFrozen)
        {
            throw new InvalidOperationException($"Evaluation plan '{PlanKey}' v{Version} is already frozen.");
        }

        Status = EvaluationPlanStatus.Frozen;
        FrozenAt = frozenAt;
    }

    /// <summary>Creates a new draft version that copies this version's settings. This version is left unchanged.</summary>
    public EvaluationPlan CreateNextVersion(string changeReason, DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(changeReason);
        return new EvaluationPlan
        {
            ResearchProgramId = ResearchProgramId,
            PlanKey = PlanKey,
            Version = Version + 1,
            Status = EvaluationPlanStatus.Draft,
            Endpoint = Endpoint,
            AssayContext = AssayContext,
            CohortDefinition = CohortDefinition,
            OutcomeDefinition = OutcomeDefinition,
            Threshold = Threshold,
            ThresholdUnit = ThresholdUnit,
            ThresholdQualifier = ThresholdQualifier,
            ReplicatePolicy = ReplicatePolicy,
            BaselineRule = BaselineRule,
            PlanJson = PlanJson,
            ChangeReason = changeReason,
            CreatedAt = createdAt,
            SupersedesPlanId = Id,
        };
    }
}

/// <summary>An explicit association, or a deliberate non-association, between a nomination, a prediction and an experimental result.</summary>
public class ReconciliationResult : IAppendOnlyRecord, IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ReconciliationRunId { get; set; }
    public ReconciliationRun? ReconciliationRun { get; set; }
    public Guid EvaluationPlanId { get; set; }
    public EvaluationPlan? EvaluationPlan { get; set; }
    public required string RuleSetVersion { get; set; }

    public Guid? CompoundNominationId { get; set; }
    public CompoundNomination? CompoundNomination { get; set; }
    public Guid? CompoundId { get; set; }
    public Compound? Compound { get; set; }
    public Guid? PredictionRecordId { get; set; }
    public PredictionRecord? PredictionRecord { get; set; }
    public Guid? ExperimentalResultId { get; set; }
    public ExperimentalResult? ExperimentalResult { get; set; }
    public Guid? RawSourceRecordId { get; set; }
    public RawSourceRecord? RawSourceRecord { get; set; }

    public MatchState MatchState { get; set; }
    public EligibilityStatus Eligibility { get; set; } = EligibilityStatus.Unknown;
    public ValidationOutcome? ValidationOutcome { get; set; }
    public EligibilityStatus AbsoluteErrorEligibility { get; set; } = EligibilityStatus.Unknown;
    public EligibilityStatus RankingEligibility { get; set; } = EligibilityStatus.Unknown;
    public EligibilityStatus ExperimentalOutcomeEligibility { get; set; } = EligibilityStatus.Unknown;
    public EligibilityStatus ProspectiveEligibility { get; set; } = EligibilityStatus.Unknown;
    public string? ReasonCode { get; set; }
    public string? Reason { get; set; }
    public string? EligibilityDetailsJson { get; set; }
    public string? ValidationFindingIdsJson { get; set; }
    public string? DerivedComparisonJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DataClassification DataClassification { get; set; }
}

/// <summary>An immutable, reproducible reconciliation invocation for a selected evidence cohort.</summary>
public class ReconciliationRun : IAppendOnlyRecord, IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResearchProgramId { get; set; }
    public ResearchProgram? ResearchProgram { get; set; }
    public Guid DiscoveryCycleId { get; set; }
    public DiscoveryCycle? DiscoveryCycle { get; set; }
    public Guid EvaluationPlanId { get; set; }
    public EvaluationPlan? EvaluationPlan { get; set; }
    public Guid ValidationRunId { get; set; }
    public ValidationRun? ValidationRun { get; set; }
    public Guid? PredictionBatchId { get; set; }
    public PredictionBatch? PredictionBatch { get; set; }
    public Guid? ModelVersionId { get; set; }
    public ModelVersion? ModelVersion { get; set; }
    public Guid? ExperimentalImportBatchId { get; set; }
    public ImportBatch? ExperimentalImportBatch { get; set; }

    public ReconciliationWorkflow Workflow { get; set; }
    public DataClassification DataClassification { get; set; }
    public required string EngineVersion { get; set; }
    public required string PolicyVersion { get; set; }
    public required string RuleSetVersion { get; set; }
    public required string InputHash { get; set; }
    public required string InputSnapshotJson { get; set; }
    public RevisionSelectionPolicy RevisionSelectionPolicy { get; set; }

    public int PredictionRecordCount { get; set; }
    public int NominationCount { get; set; }
    public int ExperimentalObservationCount { get; set; }
    public int RawOnlyRecordCount { get; set; }
    public int MatchedCandidatePairCount { get; set; }
    public int UnmatchedPredictionCount { get; set; }
    public int UnmatchedNominationCount { get; set; }
    public int UnmatchedExperimentalObservationCount { get; set; }
    public int AmbiguousCandidatePairCount { get; set; }
    public int IncompatibleCandidatePairCount { get; set; }
    public int ReviewRequiredCandidatePairCount { get; set; }
    public int ExcludedRecordCount { get; set; }
    public int AbsoluteErrorEligiblePairCount { get; set; }
    public int RankingEligiblePairCount { get; set; }
    public int ExperimentalOutcomeEligiblePairCount { get; set; }
    public int ProspectiveEligiblePairCount { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset CompletedAt { get; set; }

    public List<ReconciliationResult> Results { get; set; } = [];
}

public class ValidationFinding
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string RuleCode { get; set; }
    public required string RuleVersion { get; set; }
    public string? RuleName { get; set; }
    public string? RuleDescription { get; set; }
    public FindingSeverity Severity { get; set; }
    public FindingStatus Status { get; set; } = FindingStatus.Open;
    public ValidationOutcome? Outcome { get; set; }
    public required string Message { get; set; }
    public string? ExpectedValue { get; set; }
    public string? ActualValue { get; set; }
    public string? RecommendedAction { get; set; }
    public string? FindingKey { get; set; }
    public string? EvidenceReferencesJson { get; set; }

    public Guid? ValidationRunId { get; set; }
    public ValidationRun? ValidationRun { get; set; }
    public Guid? EvaluationPlanId { get; set; }
    public EvaluationPlan? EvaluationPlan { get; set; }
    public Guid? ImportBatchId { get; set; }
    public ImportBatch? ImportBatch { get; set; }
    public Guid? RawSourceRecordId { get; set; }
    public RawSourceRecord? RawSourceRecord { get; set; }
    public Guid? CompoundId { get; set; }
    public Compound? Compound { get; set; }
    public Guid? CompoundNominationId { get; set; }
    public CompoundNomination? CompoundNomination { get; set; }
    public Guid? PredictionRecordId { get; set; }
    public PredictionRecord? PredictionRecord { get; set; }
    public Guid? ExperimentalResultId { get; set; }
    public ExperimentalResult? ExperimentalResult { get; set; }
    public Guid? ScientificTargetId { get; set; }
    public ScientificTarget? ScientificTarget { get; set; }
    public Guid? ModelVersionId { get; set; }
    public ModelVersion? ModelVersion { get; set; }
    public Guid? ReconciliationResultId { get; set; }
    public ReconciliationResult? ReconciliationResult { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>One immutable invocation of the deterministic scientific validation rules.</summary>
public class ValidationRun : IAppendOnlyRecord, IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ResearchProgramId { get; set; }
    public ResearchProgram? ResearchProgram { get; set; }
    public Guid? ImportBatchId { get; set; }
    public ImportBatch? ImportBatch { get; set; }
    public Guid? EvaluationPlanId { get; set; }
    public EvaluationPlan? EvaluationPlan { get; set; }

    public required string EngineVersion { get; set; }
    public required string RuleSetVersion { get; set; }
    public required string InputHash { get; set; }
    public required string InputReferencesJson { get; set; }
    public ValidationOutcome? OverallOutcome { get; set; }
    public int PassedCount { get; set; }
    public int WarningCount { get; set; }
    public int BlockedCount { get; set; }
    public int ReviewRequiredCount { get; set; }
    public int NotApplicableCount { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset CompletedAt { get; set; }
    public DataClassification DataClassification { get; set; }

    public List<ValidationFinding> Findings { get; set; } = [];
}

/// <summary>
/// An append-only review decision. The reviewer name is a local label, not an authenticated
/// signature.
/// </summary>
public class ReviewDecision : IAppendOnlyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ValidationFindingId { get; set; }
    public ValidationFinding? ValidationFinding { get; set; }
    public Guid? ReconciliationResultId { get; set; }
    public ReconciliationResult? ReconciliationResult { get; set; }

    public required string ReviewerName { get; set; }
    public string? ReviewerRole { get; set; }
    public ReviewDecisionType Decision { get; set; }
    public required string Reason { get; set; }
    public string? EvidenceReference { get; set; }
    public DateTimeOffset DecidedAt { get; set; }
}

/// <summary>An evaluation run, tied to one exact plan version and an explicit list of input records.</summary>
public class EvaluationRun : IAppendOnlyRecord, IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EvaluationPlanId { get; set; }
    public EvaluationPlan? EvaluationPlan { get; set; }
    /// <summary>Null only on legacy placeholder runs created before an evaluation engine existed.</summary>
    public Guid? ReconciliationRunId { get; set; }
    public ReconciliationRun? ReconciliationRun { get; set; }
    public required string EngineVersion { get; set; }
    public required string RuleSetVersion { get; set; }

    /// <summary>Hash over the ordered input-record identifiers and the plan version.</summary>
    public required string InputHash { get; set; }

    public EvaluationRunStatus Status { get; set; }
    public string? MetricsJson { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DataClassification DataClassification { get; set; }

    public List<EvaluationRunInput> Inputs { get; set; } = [];
}

/// <summary>One record used by an evaluation run. Exactly one record reference is set, matching <see cref="Role"/>.</summary>
public class EvaluationRunInput : IAppendOnlyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EvaluationRunId { get; set; }
    public EvaluationRun? EvaluationRun { get; set; }
    public EvaluationInputRole Role { get; set; }

    public Guid? CompoundNominationId { get; set; }
    public CompoundNomination? CompoundNomination { get; set; }
    public Guid? PredictionRecordId { get; set; }
    public PredictionRecord? PredictionRecord { get; set; }
    public Guid? ExperimentalResultId { get; set; }
    public ExperimentalResult? ExperimentalResult { get; set; }
    public Guid? ReconciliationResultId { get; set; }
    public ReconciliationResult? ReconciliationResult { get; set; }

    public bool Included { get; set; }
    public string? ExclusionReason { get; set; }
}

/// <summary>A local application audit trail entry. It is not tamper-proof and not a regulatory audit trail.</summary>
public class AuditEvent : IAppendOnlyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset OccurredAt { get; set; }
    public required string Actor { get; set; }
    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public required string EntityId { get; set; }
    public string? Reason { get; set; }
    public string? DetailsJson { get; set; }
}
