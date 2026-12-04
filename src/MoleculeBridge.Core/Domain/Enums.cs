namespace MoleculeBridge.Core.Domain;

// Enum values are persisted as their names (strings), so renaming a member is a breaking schema change.

/// <summary>Evidence origin. Public historical and synthetic records must never be aggregated together.</summary>
public enum DataClassification
{
    PublicHistorical,
    Synthetic,
}

public enum ProgramStatus
{
    Draft,
    Active,
    Archived,
}

/// <summary>Relation between the reported value and the true value. Null on a record means the source did not state one.</summary>
public enum MeasurementQualifier
{
    EqualTo,
    LessThan,
    LessThanOrEqualTo,
    GreaterThan,
    GreaterThanOrEqualTo,
    Approximately,
}

/// <summary>
/// Availability state of an experimental result. Only <see cref="Measured"/> carries an observation;
/// none of the other states means "inactive".
/// </summary>
public enum ExperimentalOutcomeStatus
{
    Measured,
    Pending,
    Failed,
    Inconclusive,
    Unavailable,
}

public enum ScoreType
{
    Unknown,
    PActivity,
    Kd,
    Ki,
    IC50,
    PercentBinding,
    MolecularProperty,
    Probability,
    Rank,
    Binary,
    Other,
}

public enum PredictionOrigin
{
    SourceReported,
    LocalModelOutput,
    SyntheticFixture,
}

public enum ScientificContextKind
{
    Assay,
    MolecularProperty,
}

public enum ScoreDirection
{
    Unknown,
    HigherIsBetter,
    LowerIsBetter,
}

public enum ImportKind
{
    ExperimentalResults,
    Predictions,
    Nominations,
    ReferenceRanking,
    RawSourceRecords,
}

public enum ImportBatchStatus
{
    Staged,
    Committed,
    Failed,
    RolledBack,
}

public enum RawRecordParseStatus
{
    Parsed,
    ParsedWithWarnings,
    Failed,
    Blank,
}

public enum IdentifierMappingStatus
{
    SourceAsserted,
    Reviewed,
    Conflict,
}

public enum NominationStatus
{
    Nominated,
    Withdrawn,
}

public enum EvaluationPlanStatus
{
    Draft,
    Frozen,
}

public enum MatchState
{
    Matched,
    Unmatched,
    Ambiguous,
    Incompatible,
    UnmatchedPrediction,
    UnmatchedNomination,
    UnmatchedExperimentalObservation,
    MultipleCandidateMatches,
    ReviewRequired,
    Excluded,
}

public enum EligibilityStatus
{
    Eligible,
    Ineligible,
    Unknown,
}

public enum ReconciliationWorkflow
{
    PredictionToExperiment,
    NominationToExperiment,
}

public enum RevisionSelectionPolicy
{
    CurrentOnly,
    ExplicitRecords,
}

public enum FindingSeverity
{
    Information,
    Warning,
    Error,
    Blocking,
}

public enum FindingStatus
{
    Open,
    Resolved,
    AcceptedWithLimitation,
    Dismissed,
}

public enum ValidationOutcome
{
    Passed,
    Warning,
    Blocked,
    ReviewRequired,
    NotApplicable,
}

public enum ReviewDecisionType
{
    Accept,
    Reject,
    AcceptWithLimitation,
    RequestMoreInformation,
}

public enum EvaluationRunStatus
{
    Created,
    Completed,
    Failed,
}

public enum EvaluationInputRole
{
    Nomination,
    Prediction,
    ExperimentalResult,
    ReconciliationResult,
}
