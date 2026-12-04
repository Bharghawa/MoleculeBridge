using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http.HttpResults;
using MoleculeBridge.Core.Ingestion;

namespace MoleculeBridge.Web.Api;

public static class ImportEndpoints
{
    public static WebApplication MapImportEndpoints(this WebApplication app)
    {
        var imports = app.MapGroup("/api/imports").WithTags("Imports");

        imports.MapPost("/preview", async (
                HttpContext context,
                IImportPreviewService previewService,
                CancellationToken cancellationToken) =>
            {
                var form = await context.Request.ReadFormAsync(cancellationToken);
                var adapterId = form["adapterId"].ToString();
                var file = form.Files.GetFile("file");
                if (string.IsNullOrWhiteSpace(adapterId) || file is null)
                {
                    throw new ArgumentException("Multipart form fields 'adapterId' and 'file' are required.");
                }

                await using var stream = file.OpenReadStream();
                var preview = await previewService.PreviewAsync(adapterId, file.FileName, stream, cancellationToken);
                return TypedResults.Ok(ToResponse(preview));
            })
            .WithName("PreviewScientificImport")
            .WithSummary("Preview a scientific source file")
            .WithDescription("Parses and validates a bounded CSV or JSON file without writing to the database.")
            .Produces<ImportPreviewResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType);

        imports.MapPost("/commit", async (
                HttpContext context,
                IScientificImportService importService,
                CancellationToken cancellationToken) =>
            {
                var form = await context.Request.ReadFormAsync(cancellationToken);
                var adapterId = form["adapterId"].ToString();
                var expectedSha256 = form["expectedSha256"].ToString();
                var file = form.Files.GetFile("file");
                if (string.IsNullOrWhiteSpace(adapterId) || string.IsNullOrWhiteSpace(expectedSha256) || file is null)
                {
                    throw new ArgumentException("Multipart form fields 'adapterId', 'expectedSha256', and 'file' are required.");
                }

                await using var stream = file.OpenReadStream();
                var summary = await importService.CommitAsync(adapterId, file.FileName, stream, expectedSha256, cancellationToken);
                var response = new ImportCommitResponse(
                    summary.ImportBatchId, summary.AdapterId, summary.FileName, summary.Sha256, summary.ImportKind,
                    summary.DataClassification, summary.SourceRowCount, summary.StagedRawRecordCount, summary.MappedRecordCount,
                    summary.RejectedRecordCount, summary.StagedOnlyRecordCount, summary.DuplicateImport);
                return TypedResults.Created($"/api/imports/{summary.ImportBatchId:D}", response);
            })
            .WithName("CommitScientificImport")
            .WithSummary("Commit a scientific source file")
            .WithDescription("Rechecks the preview checksum, stores the original file locally, and atomically persists raw evidence and mapped records.")
            .Produces<ImportCommitResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType);

        imports.MapGet("/", async (
                [FromQuery] int? take,
                IImportQueryService queryService,
                CancellationToken cancellationToken) =>
            {
                var batches = await queryService.ListAsync(take ?? 50, cancellationToken);
                return TypedResults.Ok(batches.Select(ToResponse).ToArray());
            })
            .WithName("ListImports")
            .WithSummary("List recent imports")
            .WithDescription("Returns recent import metadata without exposing local filesystem paths or source rows.")
            .Produces<IReadOnlyList<ImportBatchResponse>>(StatusCodes.Status200OK);

        imports.MapGet("/{importBatchId:guid}", async Task<Results<Ok<ImportBatchResponse>, NotFound<ProblemDetails>>> (
                Guid importBatchId,
                IImportQueryService queryService,
                CancellationToken cancellationToken) =>
            {
                var batch = await queryService.GetAsync(importBatchId, cancellationToken);
                return batch is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "Import not found", Detail = "No import batch has that identifier." })
                    : TypedResults.Ok(ToResponse(batch));
            })
            .WithName("GetImportById")
            .WithSummary("Get import details")
            .WithDescription("Returns persisted import metadata and counts.")
            .Produces<ImportBatchResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        imports.MapGet("/{importBatchId:guid}/findings", async Task<Results<Ok<IReadOnlyList<ImportFindingResponse>>, NotFound<ProblemDetails>>> (
                Guid importBatchId,
                IImportQueryService queryService,
                CancellationToken cancellationToken) =>
            {
                var findings = await queryService.GetFindingsAsync(importBatchId, cancellationToken);
                return findings is null
                    ? TypedResults.NotFound(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "Import not found", Detail = "No import batch has that identifier." })
                    : TypedResults.Ok<IReadOnlyList<ImportFindingResponse>>(findings.Select(ToResponse).ToArray());
            })
            .WithName("GetImportFindings")
            .WithSummary("List findings for an import")
            .WithDescription("Returns parsing and source-mapping findings, optionally linked to original source row numbers.")
            .Produces<IReadOnlyList<ImportFindingResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static ImportPreviewResponse ToResponse(ImportPreviewResult preview) => new(
        preview.AdapterId,
        preview.FileName,
        preview.FileType,
        preview.FileSizeBytes,
        preview.Sha256,
        preview.SourceDataset.Key,
        preview.SourceDataset.Name,
        preview.DataClassification,
        preview.MappingVersion,
        preview.ImportKind,
        preview.SourceRowCount,
        preview.DetectedColumns.Select(c => new ImportColumnResponse(c.Position, c.OriginalHeader, c.NormalizedHeader)).ToArray(),
        preview.PreviewRecords.Select(r => new ImportPreviewRecordResponse(r.RowNumber, r.EndRowNumber, r.SourceLocation, r.Values,
            r.IsBlank, r.IsEligible, r.IsStagedOnly, r.Diagnostics.Select(ToResponse).ToArray())).ToArray(),
        preview.Diagnostics.Select(ToResponse).ToArray(),
        preview.EligibleRecordCount,
        preview.RejectedRecordCount,
        preview.UnresolvedMappingCount,
        preview.DuplicateImportDetected);

    private static ImportDiagnosticResponse ToResponse(ImportDiagnostic diagnostic) => new(
        diagnostic.RuleCode, diagnostic.Severity, diagnostic.Message, diagnostic.ExpectedValue, diagnostic.ActualValue);

    private static ImportBatchResponse ToResponse(ImportBatchListItem batch) => new(
        batch.Id, batch.FileName, batch.Sha256, batch.DatasetKey, batch.DataClassification, batch.Kind, batch.Status,
        batch.MappingVersion, batch.SourceRowCount, batch.AcceptedRowCount, batch.RejectedRowCount, batch.StagedRawRecordCount,
        batch.MappedRecordCount, batch.StagedOnlyRecordCount, batch.StartedAt, batch.CompletedAt);

    private static ImportFindingResponse ToResponse(ImportFindingItem finding) => new(
        finding.Id, finding.RuleCode, finding.RuleVersion, finding.Severity, finding.Status, finding.Message, finding.ExpectedValue,
        finding.ActualValue, finding.SourceRowNumber, finding.CreatedAt);
}
