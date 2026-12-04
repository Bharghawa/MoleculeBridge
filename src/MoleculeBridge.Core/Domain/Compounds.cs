namespace MoleculeBridge.Core.Domain;

/// <summary>
/// An application-level compound record. Compounds are never merged automatically by structure or
/// fuzzy matching. Source-scoped identifiers are kept in <see cref="CompoundIdentifier"/>.
/// </summary>
public class Compound : IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Display label. It is not a source identifier.</summary>
    public required string DisplayLabel { get; set; }

    /// <summary>Structure text (for example SMILES) exactly as the source provided it. It is never canonicalized at import.</summary>
    public string? OriginalStructure { get; set; }

    public string? StructureFormat { get; set; }
    public string? InChIKey { get; set; }
    public DataClassification DataClassification { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public List<CompoundIdentifier> Identifiers { get; set; } = [];
}

/// <summary>
/// A source-specific identifier. Identifiers are unique only within their namespace. For example,
/// a CACHE ID is unique only per participant, so its namespace must include the participant scope.
/// </summary>
public class CompoundIdentifier
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompoundId { get; set; }
    public Compound? Compound { get; set; }

    /// <summary>Identifier namespace, for example "CACHE1:participant:7:cache-id".</summary>
    public required string Namespace { get; set; }

    public required string ExternalId { get; set; }
    public IdentifierMappingStatus MappingStatus { get; set; } = IdentifierMappingStatus.SourceAsserted;

    public Guid? SourceDatasetId { get; set; }
    public SourceDataset? SourceDataset { get; set; }

    /// <summary>The raw record where this identifier was first observed, if it was imported.</summary>
    public Guid? RawSourceRecordId { get; set; }
    public RawSourceRecord? RawSourceRecord { get; set; }
}
