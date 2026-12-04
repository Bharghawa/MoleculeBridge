namespace MoleculeBridge.Core.Domain;

/// <summary>Assay method, endpoint and protocol version. Different endpoints are never interchangeable.</summary>
public class AssayDefinition : IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Key { get; set; }
    public required string Name { get; set; }

    public ScientificContextKind ContextKind { get; set; } = ScientificContextKind.Assay;

    /// <summary>Technique for assay contexts; null for a target-independent molecular property.</summary>
    public string? Method { get; set; }

    /// <summary>Measured endpoint, for example "KD", "IC50" or "PercentBinding".</summary>
    public required string Endpoint { get; set; }

    public string? ProtocolVersion { get; set; }
    public Guid? ScientificTargetId { get; set; }
    public ScientificTarget? ScientificTarget { get; set; }
    public string? DefaultUnit { get; set; }
    public string? Description { get; set; }
    public DataClassification DataClassification { get; set; }
}

/// <summary>
/// One experimental observation, or the documented absence of one. The original value, unit and
/// qualifier are kept. The normalized value is separate and optional. Replicates are separate rows.
/// </summary>
public class ExperimentalResult : IAppendOnlyRecord, IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResearchProgramId { get; set; }
    public ResearchProgram? ResearchProgram { get; set; }
    public Guid? DiscoveryCycleId { get; set; }
    public DiscoveryCycle? DiscoveryCycle { get; set; }
    public Guid CompoundId { get; set; }
    public Compound? Compound { get; set; }
    public Guid AssayDefinitionId { get; set; }
    public AssayDefinition? AssayDefinition { get; set; }

    /// <summary>Target and construct actually tested. Null when the source does not state it. It is not inferred from the assay.</summary>
    public Guid? ScientificTargetId { get; set; }
    public ScientificTarget? ScientificTarget { get; set; }

    public Guid? ImportBatchId { get; set; }
    public ImportBatch? ImportBatch { get; set; }
    public Guid? RawSourceRecordId { get; set; }
    public RawSourceRecord? RawSourceRecord { get; set; }

    /// <summary>Source column the value came from, for example "KD (M) [position 23]".</summary>
    public string? SourceColumnReference { get; set; }

    public string? SampleReference { get; set; }

    /// <summary>Replicate label from the source. Repeated compound/assay rows are legitimate replicates, not duplicates.</summary>
    public string? ReplicateReference { get; set; }
    public int? ReplicateNumber { get; set; }

    public string? OriginalValueText { get; set; }
    public double? OriginalValue { get; set; }
    public string? OriginalUnit { get; set; }
    public MeasurementQualifier? Qualifier { get; set; }

    /// <summary>Value converted to <see cref="NormalizedUnit"/>. Null when it cannot be normalized. Never zero-filled.</summary>
    public double? NormalizedValue { get; set; }
    public string? NormalizedUnit { get; set; }
    public string? NormalizationMethod { get; set; }

    public ExperimentalOutcomeStatus OutcomeStatus { get; set; }

    /// <summary>Experiment date as reported by the source.</summary>
    public DateTimeOffset? MeasuredAt { get; set; }

    /// <summary>When the result became available to the evaluating party. This is required for prospective-eligibility checks.</summary>
    public DateTimeOffset? AvailableAt { get; set; }

    public DateTimeOffset RecordedAt { get; set; }
    public string? Notes { get; set; }

    public Guid? SupersedesResultId { get; set; }
    public ExperimentalResult? SupersedesResult { get; set; }
    public int RevisionNumber { get; set; } = 1;
    public string? RevisionReason { get; set; }

    public DataClassification DataClassification { get; set; }
}
