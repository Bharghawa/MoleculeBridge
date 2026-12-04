using MoleculeBridge.Core.Domain;
using MoleculeBridge.Web.Services;

namespace MoleculeBridge.Tests.Web;

public sealed class WorkspaceSelectionStateTests
{
    private static readonly Guid ProgramA = Guid.NewGuid();
    private static readonly Guid ProgramB = Guid.NewGuid();
    private static readonly Guid Cycle = Guid.NewGuid();

    private static ProgramOption Option(Guid id) => new(id, id.ToString("N"), "Program", DataClassification.Synthetic);

    [Fact]
    public void Selected_cohort_survives_navigation_until_the_data_mode_changes()
    {
        var state = new WorkspaceSelectionState();
        state.SelectCohort(DataClassification.Synthetic, ProgramA, Cycle);
        ProgramOption[] programs = [Option(ProgramA), Option(ProgramB)];

        // A page loaded later resolves the remembered program instead of its own default.
        Assert.Equal(ProgramA, state.ResolveProgram(programs, fallback: ProgramB));
        Assert.Equal(Cycle, state.ResolveCycle([new CycleOption(Cycle, "R1", "Cycle", 1)], fallback: null));
        state.SetClassification(DataClassification.Synthetic);
        Assert.Equal(Cycle, state.CycleId);

        // Identifiers from one classification must not leak into the other.
        state.SetClassification(DataClassification.PublicHistorical);
        Assert.Null(state.ProgramId);
        Assert.Null(state.CycleId);
        Assert.Equal(ProgramB, state.ResolveProgram(programs, fallback: ProgramB));
    }

    [Fact]
    public void Remembered_program_not_in_persisted_options_falls_back_and_program_change_clears_cycle()
    {
        var state = new WorkspaceSelectionState();
        state.SelectCohort(DataClassification.Synthetic, ProgramA, Cycle);

        Assert.Equal(ProgramB, state.ResolveProgram([Option(ProgramB)], fallback: ProgramB));
        state.SetProgram(ProgramB);
        Assert.Null(state.CycleId);
        Assert.Throws<ArgumentOutOfRangeException>(() => state.SetClassification((DataClassification)99));
    }

    [Theory]
    [InlineData("[SYNTHETIC] [SYNTHETIC] Demo program", "Demo program")]
    [InlineData("[SYNTHETIC] - Cycle 1", "Cycle 1")]
    [InlineData("Public program", "Public program")]
    [InlineData("[SYNTHETIC]", "[SYNTHETIC]")]
    public void Synthetic_prefix_is_removed_for_display_only(string original, string expected) =>
        Assert.Equal(expected, DisplayText.StripSyntheticPrefix(original));
}
