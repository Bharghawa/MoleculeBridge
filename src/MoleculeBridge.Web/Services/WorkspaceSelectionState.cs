using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Web.Services;

/// <summary>
/// Per-circuit selection shared by the six pages so the data mode, program and discovery cycle survive navigation.
/// It holds identifiers only; every page still reloads persisted records and validates scope against them.
/// </summary>
public sealed class WorkspaceSelectionState
{
    public DataClassification Classification { get; private set; } = DataClassification.Synthetic;
    public Guid? ProgramId { get; private set; }
    public Guid? CycleId { get; private set; }

    public void SetClassification(DataClassification classification)
    {
        if (!Enum.IsDefined(classification))
        {
            throw new ArgumentOutOfRangeException(nameof(classification));
        }
        if (classification == Classification)
        {
            return;
        }

        // Program and cycle identifiers belong to one classification and must not leak into the other mode.
        Classification = classification;
        ProgramId = null;
        CycleId = null;
    }

    public void SetProgram(Guid? programId)
    {
        if (programId == ProgramId)
        {
            return;
        }

        ProgramId = programId;
        CycleId = null;
    }

    public void SetCycle(Guid? cycleId) => CycleId = ProgramId is null ? null : cycleId;

    public void SelectCohort(DataClassification classification, Guid programId, Guid? cycleId)
    {
        SetClassification(classification);
        ProgramId = programId;
        CycleId = cycleId;
    }

    /// <summary>Returns the remembered program when it is still among the persisted options, otherwise the fallback.</summary>
    public Guid? ResolveProgram(IEnumerable<ProgramOption> options, Guid? fallback) =>
        ProgramId is { } remembered && options.Any(option => option.Id == remembered) ? remembered : fallback;

    public Guid? ResolveCycle(IEnumerable<CycleOption> options, Guid? fallback) =>
        CycleId is { } remembered && options.Any(option => option.Id == remembered) ? remembered : fallback;
}
