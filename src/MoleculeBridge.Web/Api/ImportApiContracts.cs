using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Web.Api;

/// <summary>One column detected in the source file, retaining its original position and header text.</summary>
public sealed record ImportColumnResponse(int Position, string OriginalHeader, string NormalizedHeader);

/// <summary>A validation or parsing diagnostic returned during an import preview or import lookup.</summary>
public sealed record ImportDiagnosticResponse(
    string RuleCode,
    FindingSeverity Severity,
    string Message,
    string? ExpectedValue,
    string? ActualValue);

/// <summary>One of the first twenty source rows displayed by the preview operation.</summary>
public sealed record ImportPreviewRecordResponse(
    int RowNumber,
    int EndRowNumber,
    string SourceLocation,
    IReadOnlyList<string?> Values,
    bool IsBlank,
    bool IsEligible,
    bool IsStagedOnly,
    IReadOnlyList<ImportDiagnosticResponse> Diagnostics);

/// <summary>Preview metadata and mapping results. Preview does not persist database records.</summary>
public sealed record ImportPreviewResponse(
    string AdapterId,
    string FileName,
    string FileType,
    long FileSizeBytes,
    string Sha256,
    string SourceDatasetKey,
    string SourceDatasetName,
    DataClassification DataClassification,
    string MappingVersion,
    ImportKind ImportKind,
    int SourceRowCount,
    IReadOnlyList<ImportColumnResponse> DetectedColumns,
    IReadOnlyList<ImportPreviewRecordResponse> PreviewRecords,
    IReadOnlyList<ImportDiagnosticResponse> Diagnostics,
    int EligibleRecordCount,
    int RejectedRecordCount,
    int UnresolvedMappingCount,
    bool DuplicateImportDetected);

/// <summary>Summary returned after a file has been transactionally committed as an import batch.</summary>
public sealed record ImportCommitResponse(
    Guid ImportBatchId,
    string AdapterId,
    string FileName,
    string Sha256,
    ImportKind ImportKind,
    DataClassification DataClassification,
    int SourceRowCount,
    int StagedRawRecordCount,
    int MappedRecordCount,
    int RejectedRecordCount,
    int StagedOnlyRecordCount,
    bool DuplicateImport);

/// <summary>Import batch metadata without local storage paths or raw source content.</summary>
public sealed record ImportBatchResponse(
    Guid Id,
    string FileName,
    string Sha256,
    string DatasetKey,
    DataClassification DataClassification,
    ImportKind Kind,
    ImportBatchStatus Status,
    string MappingVersion,
    int SourceRowCount,
    int AcceptedRowCount,
    int RejectedRowCount,
    int StagedRawRecordCount,
    int MappedRecordCount,
    int StagedOnlyRecordCount,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt);

/// <summary>A persisted validation finding linked to an import batch and, where available, a source row.</summary>
public sealed record ImportFindingResponse(
    Guid Id,
    string RuleCode,
    string RuleVersion,
    FindingSeverity Severity,
    FindingStatus Status,
    string Message,
    string? ExpectedValue,
    string? ActualValue,
    int? SourceRowNumber,
    DateTimeOffset CreatedAt);
