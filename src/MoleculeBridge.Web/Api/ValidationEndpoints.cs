using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Web.Api;

public static class ValidationEndpoints
{
    private const int PreviewFindingLimit = 200;

    public static WebApplication MapValidationEndpoints(this WebApplication app)
    {
        var validation = app.MapGroup("/api/validation").WithTags("Scientific validation");

        validation.MapGet("/rules", async (
                IScientificValidationService validationService,
                CancellationToken cancellationToken) =>
            {
                var rules = await validationService.GetRulesAsync(cancellationToken);
                return TypedResults.Ok<IReadOnlyList<ValidationRuleResponse>>(
                    rules.Select(r => new ValidationRuleResponse(r.Code, r.Name, r.Version, r.Description, r.Applicability, r.DefaultSeverity)).ToArray());
            })
            .WithName("GetScientificValidationRules")
            .WithSummary("List deterministic scientific validation rules")
            .WithDescription("Returns stable rule identifiers, versions, applicability and descriptions. It does not evaluate or mutate data.")
            .Produces<IReadOnlyList<ValidationRuleResponse>>(StatusCodes.Status200OK);

        validation.MapPost("/preview", async (
                ScientificValidationRequestDto request,
                IScientificValidationService validationService,
                CancellationToken cancellationToken) =>
            {
                var preview = await validationService.PreviewAsync(request.ToRequest(), cancellationToken);
                var findings = preview.Result.Findings.Take(PreviewFindingLimit).Select(ToResponse).ToArray();
                return TypedResults.Ok(new ValidationPreviewResponse(
                    preview.EvaluatedAt,
                    preview.InputHash,
                    preview.Result.OverallOutcome,
                    preview.Result.Findings.Count,
                    preview.Result.Findings.Count > findings.Length,
                    preview.Result.PassedCount,
                    preview.Result.WarningCount,
                    preview.Result.BlockedCount,
                    preview.Result.ReviewRequiredCount,
                    preview.Result.NotApplicableCount,
                    findings));
            })
            .WithName("PreviewScientificValidation")
            .WithSummary("Preview scientific validation without persistence")
            .WithDescription("Evaluates the selected, explicitly associated evidence in memory. It does not create validation runs or findings.")
            .Produces<ValidationPreviewResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        validation.MapPost("/run", async (
                ScientificValidationRequestDto request,
                IScientificValidationService validationService,
                CancellationToken cancellationToken) =>
            {
                var run = await validationService.RunAsync(request.ToRequest(), cancellationToken);
                return TypedResults.Created($"/api/validation/runs/{run.Id:D}", ToResponse(run));
            })
            .WithName("RunScientificValidation")
            .WithSummary("Persist a traceable scientific validation run")
            .WithDescription("Creates an append-only validation-run record and run-specific findings with evidence references and an exact input snapshot hash.")
            .Produces<ValidationRunResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        validation.MapGet("/runs/{runId:guid}", async Task<Results<Ok<ValidationRunResponse>, NotFound<ProblemDetails>>> (
                Guid runId,
                IScientificValidationService validationService,
                CancellationToken cancellationToken) =>
            {
                var run = await validationService.GetRunAsync(runId, cancellationToken);
                return run is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "Validation run not found" })
                    : TypedResults.Ok(ToResponse(run));
            })
            .WithName("GetScientificValidationRun")
            .WithSummary("Get a persisted validation run")
            .WithDescription("Returns run metadata and counts; findings are read through the findings endpoint.")
            .Produces<ValidationRunResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        validation.MapGet("/findings", async Task<Ok<IReadOnlyList<ValidationFindingResponse>>> (
                [FromQuery] Guid? researchProgramId,
                [FromQuery] Guid? sourceBatchId,
                [FromQuery] Guid? runId,
                [FromQuery] string? rule,
                [FromQuery] FindingSeverity? severity,
                [FromQuery] ValidationOutcome? outcome,
                [FromQuery] DataClassification? dataClassification,
                [FromQuery] int? take,
                IScientificValidationService validationService,
                CancellationToken cancellationToken) =>
            {
                var findings = await validationService.GetFindingsAsync(
                    new ValidationFindingQuery(researchProgramId, sourceBatchId, runId, rule, severity, outcome, dataClassification, take ?? 50),
                    cancellationToken);
                return TypedResults.Ok<IReadOnlyList<ValidationFindingResponse>>(findings.Select(ToResponse).ToArray());
            })
            .WithName("ListScientificValidationFindings")
            .WithSummary("List persisted validation findings")
            .WithDescription("Filters findings by program, source batch, run, rule, severity, outcome and data classification. The page size is limited to 200.")
            .Produces<IReadOnlyList<ValidationFindingResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        validation.MapGet("/findings/{findingId:guid}", async Task<Results<Ok<ValidationFindingResponse>, NotFound<ProblemDetails>>> (
                Guid findingId,
                IScientificValidationService validationService,
                CancellationToken cancellationToken) =>
            {
                var finding = await validationService.GetFindingAsync(findingId, cancellationToken);
                return finding is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "Validation finding not found" })
                    : TypedResults.Ok(ToResponse(finding));
            })
            .WithName("GetScientificValidationFinding")
            .WithSummary("Get one validation finding")
            .WithDescription("Returns the complete finding, run and plan references, and original evidence identifiers.")
            .Produces<ValidationFindingResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static ScientificValidationFindingResponse ToResponse(ScientificValidationFinding finding) =>
        new(finding.RuleCode, finding.RuleName, finding.RuleVersion, finding.RuleDescription, finding.Severity,
            finding.Outcome, finding.Message, finding.ExpectedValue, finding.ActualValue, finding.RecommendedAction,
            finding.Evidence, finding.EvaluationPlanId, finding.ImportBatchId, finding.RawSourceRecordId,
            finding.CompoundId, finding.CompoundNominationId, finding.PredictionRecordId, finding.ExperimentalResultId,
            finding.ScientificTargetId, finding.ModelVersionId, finding.ReconciliationResultId);

    private static ValidationFindingResponse ToResponse(ValidationFindingDetails finding) =>
        new(finding.Id, finding.ValidationRunId, finding.EvaluationPlanId, finding.ImportBatchId, finding.RuleCode,
            finding.RuleName, finding.RuleVersion, finding.Severity, finding.Status, finding.Outcome, finding.Message,
            finding.ExpectedValue, finding.ActualValue, finding.RecommendedAction, finding.Evidence, finding.CreatedAt,
            finding.DataClassification);

    private static ValidationRunResponse ToResponse(ScientificValidationRunSummary run) =>
        new(run.Id, run.ResearchProgramId, run.ImportBatchId, run.EvaluationPlanId, run.DataClassification,
            run.EngineVersion, run.RuleSetVersion, run.InputHash, run.OverallOutcome, run.PassedCount, run.WarningCount,
            run.BlockedCount, run.ReviewRequiredCount, run.NotApplicableCount, run.StartedAt, run.CompletedAt);
}
