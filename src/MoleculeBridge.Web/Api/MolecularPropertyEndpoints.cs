using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Web.Api;

public sealed record MolecularPropertyMetricResponse(
    string Name,
    double? Value,
    string Unit,
    int Numerator,
    int Denominator,
    string? UnavailableReason);

public sealed record MolecularPropertyModelResponse(
    string ModelName,
    string ModelVersion,
    Guid PredictionBatchId,
    Guid ReconciliationRunId,
    Guid EvaluationRunId,
    int AbsoluteErrorEligiblePairCount,
    IReadOnlyList<MolecularPropertyMetricResponse> Metrics);

public sealed record MolecularPropertyWorkflowResponse(
    string DatasetSha256,
    Guid SourceImportBatchId,
    Guid PredictionImportBatchId,
    int EligibleRecordCount,
    int TrainingRecordCount,
    int ValidationRecordCount,
    int TestRecordCount,
    int ExcludedRecordCount,
    int RandomSeed,
    int SelectedK,
    string TrainingCohortFingerprint,
    string MeanModelFingerprint,
    string KnnModelFingerprint,
    IReadOnlyList<MolecularPropertyModelResponse> Models)
{
    public static MolecularPropertyWorkflowResponse From(MolecularPropertyWorkflowResult result)
    {
        var partitionRows = result.ModelRun.SplitManifest;
        var models = result.Evaluations.Select(model => new MolecularPropertyModelResponse(
            model.ModelName,
            model.ModelVersion,
            model.PredictionBatchId,
            model.Reconciliation.Id,
            model.Evaluation.Id,
            model.Reconciliation.Summary.AbsoluteErrorEligiblePairCount,
            model.Metrics?.Metrics.Select(metric => new MolecularPropertyMetricResponse(
                metric.Name,
                metric.Value,
                metric.Unit,
                metric.Numerator,
                metric.Denominator,
                metric.UnavailableReason)).ToArray()
                ?? []))
            .ToArray();

        return new MolecularPropertyWorkflowResponse(
            result.DatasetSha256,
            result.SourceImport.ImportBatchId,
            result.PredictionImport.ImportBatchId,
            partitionRows.Count(row => row.Partition is not null),
            partitionRows.Count(row => row.Partition == MolecularPropertyPartition.Training),
            partitionRows.Count(row => row.Partition == MolecularPropertyPartition.Validation),
            partitionRows.Count(row => row.Partition == MolecularPropertyPartition.Test),
            partitionRows.Count(row => row.ExclusionReason is not null),
            result.ModelRun.RandomSeed,
            result.ModelRun.SelectedK,
            result.ModelRun.TrainingCohortFingerprint,
            result.ModelRun.MeanModelFingerprint,
            result.ModelRun.KnnModelFingerprint,
            models);
    }
}

public static class MolecularPropertyEndpoints
{
    public static WebApplication MapMolecularPropertyEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/molecular-properties").WithTags("Molecular properties");

        group.MapPost("/run", async (
                HttpContext context,
                IMolecularPropertyWorkflowService workflow,
                CancellationToken cancellationToken) =>
            {
                var form = await context.Request.ReadFormAsync(cancellationToken);
                var file = form.Files.GetFile("file");
                if (file is null
                    || !Guid.TryParse(form["evaluationPlanId"], out var evaluationPlanId)
                    || evaluationPlanId == Guid.Empty)
                {
                    throw new ArgumentException("Multipart fields 'file' and a valid 'evaluationPlanId' are required.");
                }

                var seed = MolecularPropertyModelEngine.DefaultRandomSeed;
                if (!string.IsNullOrWhiteSpace(form["randomSeed"])
                    && !int.TryParse(form["randomSeed"], NumberStyles.Integer, CultureInfo.InvariantCulture, out seed))
                {
                    throw new ArgumentException("Optional 'randomSeed' must be a 32-bit invariant-culture integer.");
                }

                await using var stream = file.OpenReadStream();
                var result = await workflow.RunAsync(file.FileName, stream, evaluationPlanId, seed, cancellationToken);
                return TypedResults.Ok(MolecularPropertyWorkflowResponse.From(result));
            })
            .WithName("RunLocalMolecularPropertyEvaluation")
            .WithSummary("Run local Delaney ESOL models through the existing evaluation pipeline")
            .WithDescription("Accepts a user-supplied local CSV, preserves the file and row evidence, fits only training records, imports test-partition outputs, and evaluates each local C# model under a frozen log-solubility plan. Historical replay is not prospective validation.")
            .Produces<MolecularPropertyWorkflowResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType);

        return app;
    }
}
