using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Core.Scientific;

public sealed record ScientificValidationRequest(
    DataClassification DataClassification,
    Guid? ResearchProgramId,
    Guid? ImportBatchId,
    Guid? EvaluationPlanId);

public sealed record ScientificValidationPreview(
    DateTimeOffset EvaluatedAt,
    string InputHash,
    ScientificValidationResult Result);

public sealed record ScientificValidationRunSummary(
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

public sealed record ValidationFindingQuery(
    Guid? ResearchProgramId,
    Guid? ImportBatchId,
    Guid? ValidationRunId,
    string? RuleCode,
    FindingSeverity? Severity,
    ValidationOutcome? Outcome,
    DataClassification? DataClassification,
    int Take = 50);

public sealed record ValidationFindingDetails(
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

public interface IScientificValidationService
{
    Task<IReadOnlyList<ValidationRuleDescriptor>> GetRulesAsync(CancellationToken cancellationToken);
    Task<ScientificValidationPreview> PreviewAsync(ScientificValidationRequest request, CancellationToken cancellationToken);
    Task<ScientificValidationRunSummary> RunAsync(ScientificValidationRequest request, CancellationToken cancellationToken);
    Task<ScientificValidationRunSummary?> GetRunAsync(Guid runId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ValidationFindingDetails>> GetFindingsAsync(ValidationFindingQuery query, CancellationToken cancellationToken);
    Task<ValidationFindingDetails?> GetFindingAsync(Guid findingId, CancellationToken cancellationToken);
}
