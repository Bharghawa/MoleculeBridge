using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Core.Ingestion;

public sealed record FileParseOptions(
    char Delimiter = ',',
    int HeaderRecordNumber = 1,
    string EncodingName = "utf-8");

public sealed record SourceColumn(int Position, string OriginalHeader, string NormalizedHeader);

public sealed record ParsedSourceRow(
    int RowNumber,
    int EndRowNumber,
    string SourceLocation,
    IReadOnlyList<string?> Values,
    string RawContentJson,
    bool IsBlank);

public sealed record ImportDiagnostic(
    string RuleCode,
    FindingSeverity Severity,
    string Message,
    string? ExpectedValue = null,
    string? ActualValue = null);

public sealed record ParsedSourceFile(
    string FileName,
    string FileType,
    long FileSizeBytes,
    IReadOnlyList<SourceColumn> Columns,
    IReadOnlyList<ParsedSourceRow> Rows,
    IReadOnlyList<ImportDiagnostic> Diagnostics);

public sealed record SourceDatasetDescriptor(
    string Key,
    string Name,
    DataClassification Classification,
    string? Publisher = null,
    string? PublishedIdentifier = null,
    string? SourceUri = null,
    string? SourceVersion = null,
    string? License = null,
    string? LicenseUri = null,
    string? Attribution = null,
    string? KnownLimitations = null);

public sealed record ImportAdapterDescriptor(
    string Id,
    string Name,
    string Description,
    DataClassification Classification,
    ImportKind Kind,
    string MappingVersion,
    SourceDatasetDescriptor Dataset,
    IReadOnlyList<string> SupportedExtensions,
    FileParseOptions ParseOptions);

public interface IImportRecord
{
}

public sealed record PredictionImportRecord(
    string ProgramKey,
    string CycleKey,
    string CompoundIdentifier,
    string? TargetIdentifier,
    string? ModelProvider,
    string? ModelName,
    string? ModelVersion,
    string? Endpoint,
    string? OriginalValueText,
    double? PredictedValue,
    string? Unit,
    ScoreType ScoreType,
    ScoreDirection ScoreDirection,
    MeasurementQualifier? Qualifier,
    DateTimeOffset? PredictedAt,
    string? SourcePredictionIdentifier,
    string? SourceReference,
    string? SupersedesSourcePredictionId,
    string? RevisionReason,
    PredictionOrigin Origin = PredictionOrigin.SourceReported,
    string? CompoundIdentifierNamespace = null,
    string? ModelMetadataJson = null) : IImportRecord;

public sealed record ExperimentalImportRecord(
    string ProgramKey,
    string CycleKey,
    string CompoundIdentifier,
    string? TargetIdentifier,
    string? SampleIdentifier,
    string? AssayMethod,
    string Endpoint,
    string? ProtocolVersion,
    string? OriginalValueText,
    double? OriginalValue,
    string? OriginalUnit,
    MeasurementQualifier? Qualifier,
    string? ReplicateIdentifier,
    ExperimentalOutcomeStatus Status,
    DateTimeOffset? MeasuredAt,
    DateTimeOffset? AvailableAt,
    string? SourceReference,
    string? Notes,
    ScientificContextKind ContextKind = ScientificContextKind.Assay,
    string? CompoundIdentifierNamespace = null) : IImportRecord;

public sealed record HistoricalNominationImportRecord(
    string ProgramKey,
    string ResearchRound,
    string ParticipantIdentifier,
    string CompoundIdentifier,
    NominationStatus Status,
    string? SourceReference) : IImportRecord;

public sealed record RawOnlyImportRecord(
    string? ParticipantIdentifier,
    string? CompoundIdentifier,
    string? ResearchRound,
    string MappingLimitation) : IImportRecord;

public sealed record MolecularPropertyImportRecord(
    ExperimentalImportRecord Observation,
    MolecularPropertyRecord ModelInput) : IImportRecord;

public sealed record AdaptedSourceRow(
    ParsedSourceRow SourceRow,
    IImportRecord? Record,
    bool IsRejected,
    IReadOnlyList<ImportDiagnostic> Diagnostics);

public sealed record AdapterPreview(
    ImportAdapterDescriptor Adapter,
    IReadOnlyList<AdaptedSourceRow> Rows,
    IReadOnlyList<ImportDiagnostic> Diagnostics);

public interface IScientificDataAdapter
{
    ImportAdapterDescriptor Descriptor { get; }
    bool SupportsFile(string fileName);
    FileParseOptions GetParseOptions(string fileName) => Descriptor.ParseOptions;
    AdapterPreview Map(ParsedSourceFile file);
}

public sealed record ImportPreviewResult(
    string AdapterId,
    string FileName,
    string FileType,
    long FileSizeBytes,
    string Sha256,
    SourceDatasetDescriptor SourceDataset,
    DataClassification DataClassification,
    string MappingVersion,
    ImportKind ImportKind,
    int SourceRowCount,
    IReadOnlyList<SourceColumn> DetectedColumns,
    IReadOnlyList<PreviewSourceRecord> PreviewRecords,
    IReadOnlyList<ImportDiagnostic> Diagnostics,
    int EligibleRecordCount,
    int RejectedRecordCount,
    int UnresolvedMappingCount,
    bool DuplicateImportDetected);

public sealed record PreviewSourceRecord(
    int RowNumber,
    int EndRowNumber,
    string SourceLocation,
    IReadOnlyList<string?> Values,
    bool IsBlank,
    bool IsEligible,
    bool IsStagedOnly,
    IReadOnlyList<ImportDiagnostic> Diagnostics);

public sealed record ImportSummary(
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

public sealed record ImportBatchListItem(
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

public sealed record ImportFindingItem(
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

public interface IImportQueryService
{
    Task<IReadOnlyList<ImportBatchListItem>> ListAsync(int take = 50, CancellationToken cancellationToken = default);
    Task<ImportBatchListItem?> GetAsync(Guid importBatchId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ImportFindingItem>?> GetFindingsAsync(Guid importBatchId, CancellationToken cancellationToken = default);
}

public interface ISourceFileParser
{
    Task<ParsedSourceFile> ParseAsync(
        Stream source,
        string fileName,
        FileParseOptions options,
        CancellationToken cancellationToken = default);
}

public interface ISourceFileHasher
{
    Task<string> ComputeSha256Async(Stream source, CancellationToken cancellationToken = default);
}

public interface IImportPreviewService
{
    Task<ImportPreviewResult> PreviewAsync(
        string adapterId,
        string fileName,
        Stream source,
        CancellationToken cancellationToken = default);
}

public interface IScientificImportService
{
    Task<ImportSummary> CommitAsync(
        string adapterId,
        string fileName,
        Stream source,
        string expectedSha256,
        CancellationToken cancellationToken = default);
}
