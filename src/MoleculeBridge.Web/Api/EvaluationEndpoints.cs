using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Web.Api;

public static class EvaluationEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static WebApplication MapEvaluationEndpoints(this WebApplication app)
    {
        var evaluations = app.MapGroup("/api/evaluations").WithTags("Scientific evaluation");

        evaluations.MapPost("/preview", async (
                EvaluationRequestDto request,
                IEvaluationService service,
                CancellationToken cancellationToken) =>
            {
                var report = await service.PreviewAsync(request.ToRequest(), cancellationToken);
                return TypedResults.Ok(report);
            })
            .WithName("PreviewScientificEvaluation")
            .WithSummary("Preview deterministic metrics without persisting an evaluation run")
            .WithDescription("Consumes only one persisted reconciliation run and its exact frozen plan. It does not rematch or mutate scientific evidence.")
            .Produces<EvaluationReport>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        evaluations.MapPost("/run", async (
                EvaluationRequestDto request,
                IEvaluationService service,
                CancellationToken cancellationToken) =>
            {
                var run = await service.RunAsync(request.ToRequest(), cancellationToken);
                return TypedResults.Created($"/api/evaluations/runs/{run.Id:D}", run);
            })
            .WithName("RunScientificEvaluation")
            .WithSummary("Persist an immutable evaluation run")
            .WithDescription("Stores deterministic metrics and exact included/excluded evidence references against the selected reconciliation run and frozen plan version.")
            .Produces<EvaluationRunSummary>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        evaluations.MapGet("/runs", async (
                [FromQuery] Guid? researchProgramId,
                [FromQuery] Guid? discoveryCycleId,
                [FromQuery] Guid? evaluationPlanId,
                [FromQuery] DataClassification? dataClassification,
                [FromQuery] int? offset,
                [FromQuery] int? take,
                IEvaluationService service,
                CancellationToken cancellationToken) =>
            {
                var page = await service.GetRunsAsync(new EvaluationRunQuery(
                    researchProgramId, discoveryCycleId, evaluationPlanId, dataClassification, offset ?? 0, take ?? 50),
                    cancellationToken);
                return TypedResults.Ok(page);
            })
            .WithName("ListScientificEvaluations")
            .WithSummary("List and filter persisted evaluation runs")
            .WithDescription("Returns a bounded page filtered by program, cycle, exact plan version and data classification.")
            .Produces<EvaluationRunPage>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        evaluations.MapGet("/runs/{runId:guid}", async Task<Results<Ok<EvaluationRunSummary>, NotFound<ProblemDetails>>> (
                Guid runId,
                IEvaluationService service,
                CancellationToken cancellationToken) =>
            {
                var run = await service.GetRunAsync(runId, cancellationToken);
                return run is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = 404, Title = "Evaluation run not found" })
                    : TypedResults.Ok(run);
            })
            .WithName("GetScientificEvaluation")
            .WithSummary("Get one persisted evaluation run")
            .Produces<EvaluationRunSummary>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        evaluations.MapGet("/runs/{runId:guid}/metrics", async Task<Results<Ok<EvaluationReport>, NotFound<ProblemDetails>>> (
                Guid runId,
                IEvaluationService service,
                CancellationToken cancellationToken) =>
            {
                var metrics = await service.GetMetricsAsync(runId, cancellationToken);
                return metrics is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = 404, Title = "Evaluation metrics not found" })
                    : TypedResults.Ok(metrics);
            })
            .WithName("GetScientificEvaluationMetrics")
            .WithSummary("Get metrics, denominators, methods and unavailable reasons")
            .Produces<EvaluationReport>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        evaluations.MapGet("/runs/{runId:guid}/evidence", async Task<Results<FileContentHttpResult, NotFound<ProblemDetails>>> (
                Guid runId,
                IEvaluationService service,
                CancellationToken cancellationToken) =>
            {
                var manifest = await service.GetEvidenceAsync(runId, cancellationToken);
                return manifest is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = 404, Title = "Evaluation evidence not found" })
                    : TypedResults.File(
                        JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions),
                        "application/json",
                        $"evaluation-{runId:N}-evidence.json");
            })
            .WithName("ExportScientificEvaluationEvidence")
            .WithSummary("Download the evidence manifest for an evaluation run")
            .WithDescription("Exports input record identifiers, inclusion/exclusion decisions and available original source file/row references and checksums.")
            .Produces(StatusCodes.Status200OK, contentType: "application/json")
            .ProducesProblem(StatusCodes.Status404NotFound);

        evaluations.MapGet("/runs/{runId:guid}/baseline", async Task<Results<Ok<EvaluationBaselineComparison>, NotFound<ProblemDetails>>> (
                Guid runId,
                [FromQuery] Guid baselineRunId,
                IEvaluationService service,
                CancellationToken cancellationToken) =>
            {
                var comparison = await service.CompareBaselineAsync(runId, baselineRunId, cancellationToken);
                return comparison is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = 404, Title = "Candidate or baseline evaluation run not found" })
                    : TypedResults.Ok(comparison);
            })
            .WithName("CompareScientificEvaluationBaseline")
            .WithSummary("Compare runs only on identical frozen plans and eligible populations")
            .WithDescription("Reports candidate-minus-baseline metric differences only when data mode, plan, program, cycle and exact eligible compound/measurement populations match. It makes no causal claim.")
            .Produces<EvaluationBaselineComparison>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }
}
