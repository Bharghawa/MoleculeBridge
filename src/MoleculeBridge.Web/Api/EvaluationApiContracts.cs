using System.ComponentModel.DataAnnotations;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Web.Api;

public sealed record EvaluationRequestDto
{
    [Required]
    public required Guid ReconciliationRunId { get; init; }

    [Required]
    public required Guid EvaluationPlanId { get; init; }

    [Required]
    public required DataClassification DataClassification { get; init; }

    [Required, MaxLength(100)]
    public required string RuleSetVersion { get; init; }

    public EvaluationRequest ToRequest() =>
        new(ReconciliationRunId, EvaluationPlanId, DataClassification, RuleSetVersion);
}
