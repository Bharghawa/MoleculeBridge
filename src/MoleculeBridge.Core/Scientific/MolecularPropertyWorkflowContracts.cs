using MoleculeBridge.Core.Ingestion;

namespace MoleculeBridge.Core.Scientific;

public sealed record MolecularPropertyModelEvaluation(
    string ModelName,
    string ModelVersion,
    Guid PredictionBatchId,
    ReconciliationRunSummary Reconciliation,
    EvaluationRunSummary Evaluation,
    EvaluationReport? Metrics);

public sealed record MolecularPropertyWorkflowResult(
    string DatasetSha256,
    ImportSummary SourceImport,
    ImportSummary PredictionImport,
    MolecularPropertyRun ModelRun,
    IReadOnlyList<MolecularPropertyModelEvaluation> Evaluations);

public sealed record SyntheticModelComparisonState(
    bool Completed,
    bool PartialStateDetected,
    Guid? ResearchProgramId,
    Guid? DiscoveryCycleId,
    Guid? EvaluationPlanId,
    Guid? BaselineEvaluationRunId,
    Guid? CandidateEvaluationRunId,
    string Message);

public sealed record SyntheticModelComparisonResult(
    Guid ResearchProgramId,
    Guid DiscoveryCycleId,
    Guid EvaluationPlanId,
    string GeneratorVersion,
    string DatasetSha256,
    int DatasetRowCount,
    int TrainingCount,
    int ValidationCount,
    int TestCount,
    int ExcludedCount,
    ImportSummary DevelopmentImport,
    ImportSummary PredictionImport,
    ImportSummary HeldOutReleaseImport,
    MolecularPropertyRun ModelRun,
    int IdentifiersMarkedReviewed,
    IReadOnlyList<MolecularPropertyModelEvaluation> Evaluations,
    Guid BaselineEvaluationRunId,
    Guid CandidateEvaluationRunId,
    EvaluationBaselineComparison? BaselineComparison);

/// <summary>
/// Executes the native models on the generated synthetic dataset and passes their outputs through the
/// standard import, validation, reconciliation and evaluation services. Real-data execution is unaffected.
/// </summary>
public interface ISyntheticModelComparisonService
{
    Task<SyntheticModelComparisonState> GetStateAsync(CancellationToken cancellationToken = default);
    Task<SyntheticModelComparisonResult> RunAsync(CancellationToken cancellationToken = default);
}

public interface IMolecularPropertyWorkflowService
{
    Task<MolecularPropertyWorkflowResult> RunAsync(
        string fileName,
        Stream source,
        Guid evaluationPlanId,
        int randomSeed = MolecularPropertyModelEngine.DefaultRandomSeed,
        CancellationToken cancellationToken = default);
}
