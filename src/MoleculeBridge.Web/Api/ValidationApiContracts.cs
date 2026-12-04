using System.ComponentModel.DataAnnotations;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Web.Api;

/// <summary>Scope and data classification for a read-only preview or persisted validation run.</summary>
public sealed record ScientificValidationRequestDto
{
    [Required]
    public required DataClassification DataClassification { get; init; }

    public Guid? ResearchProgramId { get; init; }
    public Guid? ImportBatchId { get; init; }
    public Guid? EvaluationPlanId { get; init; }

    public ScientificValidationRequest ToRequest() =>
        new(DataClassification, ResearchProgramId, ImportBatchId, EvaluationPlanId);
}

/// <summary>Stable rule metadata exposed to local validation clients.</summary>
public sealed record ValidationRuleResponse(
    string Code,
    string Name,
    string Version,
    string Description,
    string Applicability,
    FindingSeverity DefaultSeverity);

/// <summary>One validation finding and its traceable record references.</summary>
public sealed record ValidationFindingResponse(
    Guid Id,
    Guid? ValidationRunId,
    Guid? EvaluationPlanId,
    Guid? ImportBatchId,
    string RuleCode,
    string? RuleName,
    string RuleVersion,
    FindingSeverity Severity,
    FindingStatus Status,
    ValidationOutcome? Outcome,
    string Message,
    string? ExpectedValue,
    string? ActualValue,
    string? RecommendedAction,
    IReadOnlyList<ValidationEvidenceReference> Evidence,
    DateTimeOffset CreatedAt,
    DataClassification? DataClassification);

/// <summary>Read-only validation preview. Findings are capped while all outcome counts remain exact.</summary>
public sealed record ValidationPreviewResponse(
    DateTimeOffset EvaluatedAt,
    string InputHash,
    ValidationOutcome OverallOutcome,
    int TotalFindingCount,
    bool FindingsTruncated,
    int PassedCount,
    int WarningCount,
    int BlockedCount,
    int ReviewRequiredCount,
    int NotApplicableCount,
    IReadOnlyList<ScientificValidationFindingResponse> Findings);

/// <summary>Persisted validation run identity, exact input hash and outcome counts.</summary>
public sealed record ValidationRunResponse(
    Guid Id,
    Guid? ResearchProgramId,
    Guid? ImportBatchId,
    Guid? EvaluationPlanId,
    DataClassification DataClassification,
    string EngineVersion,
    string RuleSetVersion,
    string InputHash,
    ValidationOutcome? OverallOutcome,
    int PassedCount,
    int WarningCount,
    int BlockedCount,
    int ReviewRequiredCount,
    int NotApplicableCount,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt);

/// <summary>One engine-produced finding in a validation preview.</summary>
public sealed record ScientificValidationFindingResponse(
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
    Guid? EvaluationPlanId,
    Guid? ImportBatchId,
    Guid? RawSourceRecordId,
    Guid? CompoundId,
    Guid? CompoundNominationId,
    Guid? PredictionRecordId,
    Guid? ExperimentalResultId,
    Guid? ScientificTargetId,
    Guid? ModelVersionId,
    Guid? ReconciliationResultId);
