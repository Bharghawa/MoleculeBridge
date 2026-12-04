using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Web.Api;

public static class ReconciliationEndpoints
{
    public static WebApplication MapReconciliationEndpoints(this WebApplication app)
    {
        var reconciliation = app.MapGroup("/api/reconciliation").WithTags("Scientific reconciliation");

        reconciliation.MapPost("/preview", async (
                ReconciliationRequestDto request,
                IReconciliationService service,
                CancellationToken cancellationToken) =>
            {
                var preview = await service.PreviewAsync(request.ToRequest(), request.Offset, request.PageSize, cancellationToken);
                return TypedResults.Ok(ToResponse(preview));
            })
            .WithName("PreviewScientificReconciliation")
            .WithSummary("Preview deterministic prediction/nomination-to-experiment associations")
            .WithDescription("Read-only preview using exact reviewed compound identity, the existing scientific validation rules and an explicitly selected frozen plan. Counts distinguish records from candidate pairs.")
            .Produces<ReconciliationPreviewResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        reconciliation.MapPost("/run", async (
                ReconciliationRequestDto request,
                IReconciliationService service,
                CancellationToken cancellationToken) =>
            {
                var run = await service.RunAsync(request.ToRequest(), cancellationToken);
                return TypedResults.Created($"/api/reconciliation/runs/{run.Id:D}", ToResponse(run));
            })
            .WithName("RunScientificReconciliation")
            .WithSummary("Persist an immutable reconciliation run")
            .WithDescription("Atomically stores the exact input snapshot, a linked validation run/findings, candidate associations and eligibility decisions. Repeated inputs create distinct runs.")
            .Produces<ReconciliationRunResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        reconciliation.MapGet("/runs", async (
                [FromQuery] Guid? researchProgramId,
                [FromQuery] Guid? discoveryCycleId,
                [FromQuery] DataClassification? dataClassification,
                [FromQuery] Guid? modelVersionId,
                [FromQuery] MatchState? matchState,
                [FromQuery] EligibilityStatus? eligibility,
                [FromQuery] ValidationOutcome? validationOutcome,
                [FromQuery] int? offset,
                [FromQuery] int? take,
                IReconciliationService service,
                CancellationToken cancellationToken) =>
            {
                var runs = await service.GetRunsAsync(new ReconciliationRunQuery(
                    researchProgramId, discoveryCycleId, dataClassification, modelVersionId, matchState,
                    eligibility, validationOutcome, offset ?? 0, take ?? 50), cancellationToken);
                return TypedResults.Ok(new ReconciliationRunsPageResponse(
                    runs.TotalResults, runs.Offset, runs.PageSize, runs.HasMore,
                    runs.Results.Select(ToResponse).ToArray()));
            })
            .WithName("ListReconciliationRuns")
            .WithSummary("List and filter reconciliation runs")
            .WithDescription("Returns a bounded page, filtered by program, cycle, data classification, model version, match state, eligibility or validation outcome.")
            .Produces<ReconciliationRunsPageResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        reconciliation.MapGet("/runs/{runId:guid}", async Task<Results<Ok<ReconciliationRunResponse>, NotFound<ProblemDetails>>> (
                Guid runId,
                IReconciliationService service,
                CancellationToken cancellationToken) =>
            {
                var run = await service.GetRunAsync(runId, cancellationToken);
                return run is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = 404, Title = "Reconciliation run not found" })
                    : TypedResults.Ok(ToResponse(run));
            })
            .WithName("GetReconciliationRun")
            .WithSummary("Get a persisted reconciliation run")
            .WithDescription("Returns run identity, selected plan version, input hash, duplicate-input indicator and explicit-grain counts.")
            .Produces<ReconciliationRunResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        reconciliation.MapGet("/runs/{runId:guid}/results", async Task<Results<Ok<ReconciliationResultsPageResponse>, NotFound<ProblemDetails>>> (
                Guid runId,
                [FromQuery] MatchState? matchState,
                [FromQuery] EligibilityStatus? eligibility,
                [FromQuery] ValidationOutcome? validationOutcome,
                [FromQuery] int? offset,
                [FromQuery] int? take,
                IReconciliationService service,
                CancellationToken cancellationToken) =>
            {
                var results = await service.GetResultsAsync(new ReconciliationResultQuery(
                    runId, matchState, eligibility, validationOutcome, offset ?? 0, take ?? 50), cancellationToken);
                return results is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = 404, Title = "Reconciliation run not found" })
                    : TypedResults.Ok(new ReconciliationResultsPageResponse(
                        runId, results.TotalResults, results.Offset, results.PageSize, results.HasMore,
                        results.Results.Select(ToResponse).ToArray()));
            })
            .WithName("ListReconciliationRunResults")
            .WithSummary("List persisted candidate results")
            .WithDescription("Returns a bounded page with optional match-state, eligibility and validation-outcome filters. Unmatched and excluded records remain visible.")
            .Produces<ReconciliationResultsPageResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        reconciliation.MapGet("/results/{resultId:guid}", async Task<Results<Ok<ReconciliationResultResponse>, NotFound<ProblemDetails>>> (
                Guid resultId,
                IReconciliationService service,
                CancellationToken cancellationToken) =>
            {
                var result = await service.GetResultAsync(resultId, cancellationToken);
                return result is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = 404, Title = "Reconciliation result not found" })
                    : TypedResults.Ok(ToResponse(result));
            })
            .WithName("GetReconciliationResult")
            .WithSummary("Get one persisted candidate result")
            .WithDescription("Returns linked scientific records, the exact rule-set, eligibility reasons, derived comparison and associated finding IDs.")
            .Produces<ReconciliationResultResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static ReconciliationPreviewResponse ToResponse(ReconciliationPreview preview) =>
        new(preview.ResearchProgramId, preview.DiscoveryCycleId, preview.EvaluationPlanId, preview.EvaluationPlanVersion,
            preview.DataClassification, preview.Workflow, preview.EngineVersion, preview.PolicyVersion, preview.RuleSetVersion,
            preview.InputHash, ToResponse(preview.Summary), preview.TotalResults, preview.Offset, preview.PageSize,
            preview.HasMore, preview.Results.Select(ToResponse).ToArray());

    private static ReconciliationRunResponse ToResponse(ReconciliationRunSummary run) =>
        new(run.Id, run.ResearchProgramId, run.DiscoveryCycleId, run.EvaluationPlanId, run.EvaluationPlanVersion,
            run.ValidationRunId, run.PredictionBatchId, run.ModelVersionId, run.ExperimentalImportBatchId,
            run.Workflow, run.DataClassification, run.EngineVersion, run.PolicyVersion, run.RuleSetVersion,
            run.InputHash, run.RepeatedInput, run.DuplicateOfRunId, ToResponse(run.Summary), run.StartedAt, run.CompletedAt);

    private static ReconciliationSummaryResponse ToResponse(ReconciliationSummary summary) =>
        new(summary.PredictionRecordsConsidered, summary.NominationsConsidered, summary.ExperimentalObservationsConsidered,
            summary.RawOnlyRecordsConsidered, summary.CandidatePairCount, summary.MatchedCandidatePairCount,
            summary.UnmatchedPredictionRecordCount, summary.UnmatchedNominationCount, summary.UnmatchedExperimentalObservationCount,
            summary.AmbiguousCandidatePairCount, summary.IncompatibleCandidatePairCount, summary.ReviewRequiredCandidatePairCount,
            summary.ExcludedRecordCount, summary.AbsoluteErrorEligiblePairCount, summary.RankingEligiblePairCount,
            summary.ExperimentalOutcomeEligiblePairCount, summary.ProspectiveEligiblePairCount);

    private static ReconciliationCandidateResponse ToResponse(ReconciliationCandidate candidate) =>
        new(candidate.CandidateId, candidate.CandidateKey, candidate.Workflow, candidate.MatchState, candidate.ValidationOutcome,
            candidate.CompoundId, candidate.PredictionRecordId, candidate.CompoundNominationId, candidate.ExperimentalResultId,
            candidate.RawSourceRecordId, candidate.ReasonCode, candidate.Explanation,
            ToResponse(candidate.AbsoluteErrorEligibility), ToResponse(candidate.RankingEligibility),
            ToResponse(candidate.ExperimentalOutcomeEligibility), ToResponse(candidate.ProspectiveEligibility),
            candidate.DerivedComparison is null ? null : new ReconciliationDerivedComparisonResponse(
                candidate.DerivedComparison.PredictedNegativeLogMolar, candidate.DerivedComparison.ExperimentalNegativeLogMolar,
                candidate.DerivedComparison.MethodVersion, candidate.DerivedComparison.PredictionQualifier,
                candidate.DerivedComparison.ExperimentalQualifier),
            candidate.ValidationFindings.Select(ToResponse).ToArray());

    private static ReconciliationEligibilityResponse ToResponse(ReconciliationEligibility eligibility) =>
        new(eligibility.Status, eligibility.ReasonCode, eligibility.Explanation);

    private static ScientificValidationFindingResponse ToResponse(ScientificValidationFinding finding) =>
        new(finding.RuleCode, finding.RuleName, finding.RuleVersion, finding.RuleDescription, finding.Severity,
            finding.Outcome, finding.Message, finding.ExpectedValue, finding.ActualValue, finding.RecommendedAction,
            finding.Evidence, finding.EvaluationPlanId, finding.ImportBatchId, finding.RawSourceRecordId,
            finding.CompoundId, finding.CompoundNominationId, finding.PredictionRecordId, finding.ExperimentalResultId,
            finding.ScientificTargetId, finding.ModelVersionId, finding.ReconciliationResultId);

    private static ReconciliationResultResponse ToResponse(ReconciliationResultDetails result) =>
        new(result.Id, result.ReconciliationRunId, result.EvaluationPlanId, result.RuleSetVersion, result.MatchState,
            result.ValidationOutcome, result.CompoundId, result.PredictionRecordId, result.CompoundNominationId,
            result.ExperimentalResultId, result.RawSourceRecordId, result.ReasonCode, result.Reason,
            result.AbsoluteErrorEligibility, result.RankingEligibility, result.ExperimentalOutcomeEligibility,
            result.ProspectiveEligibility, result.EligibilityDetailsJson, result.ValidationFindingIdsJson,
            result.DerivedComparisonJson, result.DataClassification, result.CreatedAt);
}
