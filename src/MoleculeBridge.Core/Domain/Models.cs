namespace MoleculeBridge.Core.Domain;

public class ModelProvider : IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string? Description { get; set; }
    public DataClassification DataClassification { get; set; }

    public List<ModelVersion> Versions { get; set; } = [];
}

/// <summary>
/// A registered model and version, together with its score semantics. Fields stay null or
/// <see cref="ScoreType.Unknown"/> when the provider did not declare them. They are never inferred.
/// </summary>
public class ModelVersion : IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ModelProviderId { get; set; }
    public ModelProvider? ModelProvider { get; set; }

    public required string ModelName { get; set; }

    /// <summary>Version label. Null when the provider did not report a version.</summary>
    public string? Version { get; set; }

    public ScoreType ScoreType { get; set; } = ScoreType.Unknown;
    public ScoreDirection ScoreDirection { get; set; } = ScoreDirection.Unknown;
    public string? Endpoint { get; set; }
    public string? ScoreUnit { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
    public string? ModelMetadataJson { get; set; }
    public DataClassification DataClassification { get; set; }

    public bool HasCompleteMetadata =>
        Version is not null && ScoreType != ScoreType.Unknown && ScoreDirection != ScoreDirection.Unknown;
}
