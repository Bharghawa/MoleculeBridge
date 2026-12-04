namespace MoleculeBridge.Core.Domain;

/// <summary>
/// A source-backed record that a compound was nominated for a program and cycle. A nomination is
/// not a numerical prediction and never carries a score. Historical CACHE submissions are stored
/// as nominations only.
/// </summary>
public class CompoundNomination : IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResearchProgramId { get; set; }
    public ResearchProgram? ResearchProgram { get; set; }
    public Guid DiscoveryCycleId { get; set; }
    public DiscoveryCycle? DiscoveryCycle { get; set; }
    public Guid CompoundId { get; set; }
    public Compound? Compound { get; set; }

    /// <summary>Participant, team or provider label exactly as the source gives it. Null when the source has none.</summary>
    public string? NominatedBy { get; set; }

    /// <summary>The source's own identifier for this nomination, when it has one.</summary>
    public string? SourceNominationId { get; set; }

    public NominationStatus Status { get; set; } = NominationStatus.Nominated;
    public DateTimeOffset? NominatedAt { get; set; }
    public DateTimeOffset RecordedAt { get; set; }

    public Guid? RawSourceRecordId { get; set; }
    public RawSourceRecord? RawSourceRecord { get; set; }

    public DataClassification DataClassification { get; set; }
}

/// <summary>A set of numerical predictions submitted together. The model version is null when the provider did not identify it.</summary>
public class PredictionBatch : IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResearchProgramId { get; set; }
    public ResearchProgram? ResearchProgram { get; set; }
    public Guid? DiscoveryCycleId { get; set; }
    public DiscoveryCycle? DiscoveryCycle { get; set; }
    public Guid? ModelVersionId { get; set; }
    public ModelVersion? ModelVersion { get; set; }
    public Guid? ImportBatchId { get; set; }
    public ImportBatch? ImportBatch { get; set; }

    public required string Label { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public DataClassification DataClassification { get; set; }

    public List<PredictionRecord> Records { get; set; } = [];
}

/// <summary>
/// An immutable numerical model output. A correction is a new record whose
/// <see cref="SupersedesPredictionId"/> points to the original. The original is never modified.
/// </summary>
public class PredictionRecord : IAppendOnlyRecord, IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PredictionBatchId { get; set; }
    public PredictionBatch? PredictionBatch { get; set; }
    public Guid CompoundId { get; set; }
    public Compound? Compound { get; set; }
    public Guid? CompoundNominationId { get; set; }
    public CompoundNomination? CompoundNomination { get; set; }
    public Guid? ScientificTargetId { get; set; }
    public ScientificTarget? ScientificTarget { get; set; }

    public string? AssayContext { get; set; }
    public string? Endpoint { get; set; }
    public ScoreType ScoreType { get; set; } = ScoreType.Unknown;
    public PredictionOrigin Origin { get; set; } = PredictionOrigin.SourceReported;

    /// <summary>Original value text exactly as submitted.</summary>
    public string? OriginalValueText { get; set; }

    /// <summary>Parsed numeric value. Null when no finite value was supplied. Never zero-filled.</summary>
    public double? PredictedValue { get; set; }

    public string? Unit { get; set; }
    public MeasurementQualifier? Qualifier { get; set; }

    /// <summary>When the model produced the prediction, if the provider states it.</summary>
    public DateTimeOffset? PredictedAt { get; set; }

    /// <summary>When this application recorded the row.</summary>
    public DateTimeOffset RecordedAt { get; set; }

    public Guid? RawSourceRecordId { get; set; }
    public RawSourceRecord? RawSourceRecord { get; set; }
    public string? SourceColumnReference { get; set; }
    public string? SourcePredictionIdentifier { get; set; }

    public Guid? SupersedesPredictionId { get; set; }
    public PredictionRecord? SupersedesPrediction { get; set; }
    public int RevisionNumber { get; set; } = 1;
    public string? RevisionReason { get; set; }

    public DataClassification DataClassification { get; set; }

    /// <summary>Creates a correction that supersedes this record. The original is left untouched.</summary>
    public PredictionRecord CreateRevision(string reason, DateTimeOffset recordedAt, Action<PredictionRecord> applyCorrection)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentNullException.ThrowIfNull(applyCorrection);

        var revision = new PredictionRecord
        {
            PredictionBatchId = PredictionBatchId,
            CompoundId = CompoundId,
            CompoundNominationId = CompoundNominationId,
            ScientificTargetId = ScientificTargetId,
            AssayContext = AssayContext,
            Endpoint = Endpoint,
            ScoreType = ScoreType,
            Origin = Origin,
            OriginalValueText = OriginalValueText,
            PredictedValue = PredictedValue,
            Unit = Unit,
            Qualifier = Qualifier,
            PredictedAt = PredictedAt,
            RawSourceRecordId = RawSourceRecordId,
            SourceColumnReference = SourceColumnReference,
            SourcePredictionIdentifier = SourcePredictionIdentifier,
            DataClassification = DataClassification,
        };
        applyCorrection(revision);
        revision.SupersedesPredictionId = Id;
        revision.RevisionNumber = RevisionNumber + 1;
        revision.RevisionReason = reason;
        revision.RecordedAt = recordedAt;
        return revision;
    }
}
