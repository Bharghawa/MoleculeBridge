using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Web.Services;

public sealed record SyntheticModelColumn(
    string Role,
    string ModelName,
    string? ModelVersion,
    Guid EvaluationRunId,
    Guid ReconciliationRunId,
    Guid? PredictionBatchId,
    int PredictionCount,
    EvaluationReport? Report)
{
    public EvaluationMetric? Metric(string name) => Report?.Metrics.FirstOrDefault(metric => metric.Name == name);
}

public sealed record SyntheticComparisonPair(
    Guid CompoundId,
    string Label,
    double Measured,
    double? BaselinePredicted,
    double? CandidatePredicted)
{
    public double? BaselineError => BaselinePredicted - Measured;
    public double? CandidateError => CandidatePredicted - Measured;
}

public sealed record SyntheticComparisonExclusion(string Label, string ModelName, string? ReasonCode, string? Reason);

public sealed record SyntheticSplitCounts(int Training, int Validation, int Test, int Excluded)
{
    public int Total => Training + Validation + Test + Excluded;
}

public sealed record SyntheticComparisonView(
    SyntheticModelComparisonState State,
    string? ProgramName,
    string? CycleName,
    string? PlanKey,
    int? PlanVersion,
    EvaluationPlanStatus? PlanStatus,
    string? GeneratorVersion,
    string? DatasetSha256,
    SyntheticSplitCounts? Splits,
    SyntheticModelColumn? Baseline,
    SyntheticModelColumn? Candidate,
    EvaluationBaselineComparison? Comparison,
    IReadOnlyList<SyntheticComparisonPair> Pairs,
    IReadOnlyList<SyntheticComparisonExclusion> Exclusions,
    string? Unit);

public interface ISyntheticComparisonViewService
{
    Task<SyntheticComparisonView> GetAsync(CancellationToken cancellationToken);
}

/// <summary>Read-only projection of the persisted synthetic model comparison for the dashboard and evaluation page.</summary>
public sealed class SyntheticComparisonViewService(
    IDbContextFactory<MoleculeBridgeDbContext> contextFactory,
    ISyntheticModelComparisonService comparisonService,
    IEvaluationService evaluationService) : ISyntheticComparisonViewService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<SyntheticComparisonView> GetAsync(CancellationToken cancellationToken)
    {
        var state = await comparisonService.GetStateAsync(cancellationToken);
        if (state.ResearchProgramId is not { } programId)
        {
            return Empty(state);
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var program = await context.ResearchPrograms.AsNoTracking().SingleAsync(item => item.Id == programId, cancellationToken);
        var cycle = state.DiscoveryCycleId is { } cycleId
            ? await context.DiscoveryCycles.AsNoTracking().SingleOrDefaultAsync(item => item.Id == cycleId, cancellationToken)
            : null;
        var plan = state.EvaluationPlanId is { } planId
            ? await context.EvaluationPlans.AsNoTracking().SingleOrDefaultAsync(item => item.Id == planId, cancellationToken)
            : null;
        var (generatorVersion, datasetSha) = ReadPlanJson(plan?.PlanJson);

        var baseline = await LoadColumnAsync(context, "Baseline", state.BaselineEvaluationRunId, cancellationToken);
        var candidate = await LoadColumnAsync(context, "Candidate", state.CandidateEvaluationRunId, cancellationToken);
        var splits = await ReadSplitsAsync(context, baseline ?? candidate, cancellationToken);

        EvaluationBaselineComparison? comparison = null;
        if (baseline is not null && candidate is not null)
        {
            comparison = await evaluationService.CompareBaselineAsync(candidate.EvaluationRunId, baseline.EvaluationRunId, cancellationToken);
        }

        var (pairs, exclusions, unit) = await LoadPairsAsync(context, baseline, candidate, cancellationToken);

        return new SyntheticComparisonView(
            state,
            DisplayText.StripSyntheticPrefix(program.Name),
            cycle is null ? null : DisplayText.StripSyntheticPrefix(cycle.Name),
            plan?.PlanKey,
            plan?.Version,
            plan?.Status,
            generatorVersion,
            datasetSha,
            splits,
            baseline,
            candidate,
            comparison,
            pairs,
            exclusions,
            unit);
    }

    private static SyntheticComparisonView Empty(SyntheticModelComparisonState state) =>
        new(state, null, null, null, null, null, null, null, null, null, null, null, [], [], null);

    private async Task<SyntheticModelColumn?> LoadColumnAsync(
        MoleculeBridgeDbContext context,
        string role,
        Guid? evaluationRunId,
        CancellationToken cancellationToken)
    {
        if (evaluationRunId is not { } runId)
        {
            return null;
        }

        var row = await context.EvaluationRuns.AsNoTracking()
            .Where(run => run.Id == runId && run.ReconciliationRunId != null)
            .Select(run => new
            {
                ReconciliationRunId = run.ReconciliationRunId!.Value,
                run.ReconciliationRun!.PredictionBatchId,
                ModelName = run.ReconciliationRun.ModelVersion == null ? null : run.ReconciliationRun.ModelVersion.ModelName,
                ModelVersion = run.ReconciliationRun.ModelVersion == null ? null : run.ReconciliationRun.ModelVersion.Version,
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var predictionCount = row.PredictionBatchId is { } batchId
            ? await context.PredictionRecords.AsNoTracking().CountAsync(record => record.PredictionBatchId == batchId, cancellationToken)
            : 0;
        var report = await evaluationService.GetMetricsAsync(runId, cancellationToken);
        return new SyntheticModelColumn(
            role,
            row.ModelName ?? "Model name not recorded",
            row.ModelVersion,
            runId,
            row.ReconciliationRunId,
            row.PredictionBatchId,
            predictionCount,
            report);
    }

    private static async Task<SyntheticSplitCounts?> ReadSplitsAsync(
        MoleculeBridgeDbContext context,
        SyntheticModelColumn? column,
        CancellationToken cancellationToken)
    {
        if (column?.PredictionBatchId is not { } batchId)
        {
            return null;
        }

        var metadata = await context.PredictionBatches.AsNoTracking()
            .Where(batch => batch.Id == batchId)
            .Select(batch => batch.ModelVersion == null ? null : batch.ModelVersion.ModelMetadataJson)
            .SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(metadata))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(metadata);
            if (!document.RootElement.TryGetProperty("splitCounts", out var split))
            {
                return null;
            }

            return new SyntheticSplitCounts(
                split.GetProperty("training").GetInt32(),
                split.GetProperty("validation").GetInt32(),
                split.GetProperty("test").GetInt32(),
                split.GetProperty("excluded").GetInt32());
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static (string? GeneratorVersion, string? DatasetSha) ReadPlanJson(string? planJson)
    {
        if (string.IsNullOrWhiteSpace(planJson))
        {
            return (null, null);
        }

        try
        {
            using var document = JsonDocument.Parse(planJson);
            var root = document.RootElement;
            return (
                root.TryGetProperty("generatorVersion", out var generator) ? generator.GetString() : null,
                root.TryGetProperty("datasetSha256", out var sha) ? sha.GetString() : null);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static async Task<(IReadOnlyList<SyntheticComparisonPair>, IReadOnlyList<SyntheticComparisonExclusion>, string?)> LoadPairsAsync(
        MoleculeBridgeDbContext context,
        SyntheticModelColumn? baseline,
        SyntheticModelColumn? candidate,
        CancellationToken cancellationToken)
    {
        var columns = new[] { baseline, candidate }.Where(column => column is not null).Select(column => column!).ToArray();
        if (columns.Length == 0)
        {
            return ([], [], null);
        }

        var runIds = columns.Select(column => column.ReconciliationRunId).ToArray();
        var results = await context.ReconciliationResults.AsNoTracking()
            .Where(result => result.ReconciliationRunId != null && runIds.Contains(result.ReconciliationRunId.Value))
            .Select(result => new
            {
                RunId = result.ReconciliationRunId!.Value,
                result.CompoundId,
                Label = result.Compound == null ? null : result.Compound.DisplayLabel,
                result.AbsoluteErrorEligibility,
                result.ReasonCode,
                result.Reason,
                result.DerivedComparisonJson,
            })
            .ToListAsync(cancellationToken);

        var pairs = new Dictionary<Guid, (string Label, double Measured, double? Baseline, double? Candidate)>();
        var exclusions = new List<SyntheticComparisonExclusion>();
        string? unit = null;
        foreach (var result in results)
        {
            var column = columns.Single(item => item.ReconciliationRunId == result.RunId);
            var label = DisplayText.StripSyntheticPrefix(result.Label ?? "Compound not linked");
            var comparison = result.AbsoluteErrorEligibility == EligibilityStatus.Eligible
                && !string.IsNullOrWhiteSpace(result.DerivedComparisonJson)
                    ? JsonSerializer.Deserialize<ReconciliationDerivedComparison>(result.DerivedComparisonJson, JsonOptions)
                    : null;
            if (result.CompoundId is not { } compoundId
                || comparison?.PredictedValue is not { } predicted
                || comparison.ExperimentalValue is not { } measured
                || !double.IsFinite(predicted) || !double.IsFinite(measured))
            {
                exclusions.Add(new SyntheticComparisonExclusion(label, column.ModelName, result.ReasonCode, result.Reason));
                continue;
            }

            unit ??= comparison.ValueUnit;
            var existing = pairs.TryGetValue(compoundId, out var current) ? current : (label, measured, null, null);
            pairs[compoundId] = column.Role == "Baseline"
                ? existing with { Baseline = predicted }
                : existing with { Candidate = predicted };
        }

        var ordered = pairs
            .Select(item => new SyntheticComparisonPair(item.Key, item.Value.Label, item.Value.Measured, item.Value.Baseline, item.Value.Candidate))
            .OrderBy(pair => pair.Label, StringComparer.Ordinal)
            .ToArray();
        return (ordered, exclusions.OrderBy(item => item.Label, StringComparer.Ordinal).ThenBy(item => item.ModelName).ToArray(), unit);
    }
}
