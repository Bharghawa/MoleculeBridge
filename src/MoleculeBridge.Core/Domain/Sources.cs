namespace MoleculeBridge.Core.Domain;

/// <summary>A published or synthetic dataset, together with its licensing and attribution.</summary>
public class SourceDataset : IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Stable unique key, for example "cache1-zenodo-13820554-v2".</summary>
    public required string Key { get; set; }

    public required string Name { get; set; }
    public DataClassification DataClassification { get; set; }
    public string? Publisher { get; set; }

    /// <summary>Published identifier, for example a DOI.</summary>
    public string? PublishedIdentifier { get; set; }

    public string? SourceUri { get; set; }
    public string? SourceVersion { get; set; }
    public string? License { get; set; }
    public string? LicenseUri { get; set; }
    public string? Attribution { get; set; }
    public string? KnownLimitations { get; set; }
    public DateTimeOffset? RetrievedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public List<ImportBatch> ImportBatches { get; set; } = [];
}

/// <summary>
/// One attempt to import one source file. The import identity is
/// (dataset, file SHA-256, mapping version, kind). Importing the same file again with the same
/// mapping is a duplicate. Repeated rows inside a file are never treated as duplicates.
/// </summary>
public class ImportBatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SourceDatasetId { get; set; }
    public SourceDataset? SourceDataset { get; set; }

    public Guid? ResearchProgramId { get; set; }
    public ResearchProgram? ResearchProgram { get; set; }
    public Guid? DiscoveryCycleId { get; set; }
    public DiscoveryCycle? DiscoveryCycle { get; set; }

    public ImportKind Kind { get; set; }
    public required string SourceFileName { get; set; }

    /// <summary>Lower-case hex SHA-256 of the exact source file bytes.</summary>
    public required string SourceFileSha256 { get; set; }

    public long? SourceFileSizeBytes { get; set; }

    /// <summary>Version of the column mapping and parser used for this import.</summary>
    public required string MappingVersion { get; set; }

    public ImportBatchStatus Status { get; set; } = ImportBatchStatus.Staged;
    public int? SourceRowCount { get; set; }
    public int? AcceptedRowCount { get; set; }
    public int? RejectedRowCount { get; set; }
    public int? StagedRawRecordCount { get; set; }
    public int? MappedRecordCount { get; set; }
    public int? StagedOnlyRecordCount { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? ImportedBy { get; set; }

    public List<RawSourceRecord> RawRecords { get; set; } = [];

    /// <summary>Properties that may change after creation. Everything else is part of the evidence identity.</summary>
    public static readonly IReadOnlySet<string> MutableProperties = new HashSet<string>
    {
        nameof(Status), nameof(SourceRowCount), nameof(AcceptedRowCount), nameof(RejectedRowCount),
        nameof(StagedRawRecordCount), nameof(MappedRecordCount), nameof(StagedOnlyRecordCount), nameof(CompletedAt),
    };
}

/// <summary>An original source row, kept exactly as read, with the location needed to trace it back to the file.</summary>
public class RawSourceRecord : IAppendOnlyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ImportBatchId { get; set; }
    public ImportBatch? ImportBatch { get; set; }

    /// <summary>Worksheet name for workbook sources. Null for delimited text files.</summary>
    public string? SheetName { get; set; }

    /// <summary>One-based physical row number in the source file or sheet, including header lines.</summary>
    public int RowNumber { get; set; }

    /// <summary>Column span that was captured, for example "A:BN" or "1-66".</summary>
    public string? ColumnRange { get; set; }

    /// <summary>Positional raw values, serialized as JSON. Blank cells are kept, not removed.</summary>
    public required string RawContentJson { get; set; }

    /// <summary>SHA-256 of the raw content. Identical content on different rows is allowed and preserved.</summary>
    public required string RawContentSha256 { get; set; }

    public RawRecordParseStatus ParseStatus { get; set; }
    public string? ParseMessage { get; set; }
}
