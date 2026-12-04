namespace MoleculeBridge.Core.Domain;

public class ResearchProgram : IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Stable human-readable key, unique across programs.</summary>
    public required string Key { get; set; }

    public required string Name { get; set; }
    public string? Description { get; set; }
    public DataClassification DataClassification { get; set; }
    public ProgramStatus Status { get; set; } = ProgramStatus.Draft;

    /// <summary>Primary target for the program, if one has been declared.</summary>
    public Guid? PrimaryTargetId { get; set; }
    public ScientificTarget? PrimaryTarget { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public List<DiscoveryCycle> Cycles { get; set; } = [];
    public List<EvaluationPlan> EvaluationPlans { get; set; } = [];
}

/// <summary>A source round or discovery cycle within one program. Keeps the source's round label as-is.</summary>
public class DiscoveryCycle
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResearchProgramId { get; set; }
    public ResearchProgram? ResearchProgram { get; set; }

    /// <summary>Round label exactly as the source uses it (for example "Round 1"). Unique within the program.</summary>
    public required string SourceRoundKey { get; set; }

    public required string Name { get; set; }

    /// <summary>Ordering within the program, only when the source defines one.</summary>
    public int? SequenceNumber { get; set; }

    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
}

/// <summary>Biological target together with the specific protein construct. Construct differences are scientifically significant.</summary>
public class ScientificTarget : IClassifiedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Unique key that combines the target and construct identity, for example "LRRK2-WDR".</summary>
    public required string Key { get; set; }

    /// <summary>Gene or target symbol as the source reports it.</summary>
    public required string Symbol { get; set; }

    public string? Name { get; set; }

    /// <summary>Protein accession, for example from UniProt. Null when the source does not state it.</summary>
    public string? ProteinAccession { get; set; }

    public string? AccessionNamespace { get; set; }
    public string? Organism { get; set; }

    /// <summary>Construct description (domain, residue range, tags), recorded only as stated by the source.</summary>
    public string? ConstructDescription { get; set; }

    public string? ConstructReference { get; set; }
    public DataClassification DataClassification { get; set; }
}
