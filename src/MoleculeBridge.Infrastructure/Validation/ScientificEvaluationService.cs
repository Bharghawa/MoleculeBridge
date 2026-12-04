using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Infrastructure.Validation;

public sealed class ScientificEvaluationService(
    IDbContextFactory<MoleculeBridgeDbContext> contextFactory,
    IEvaluationEngine engine) : IEvaluationService
{
    private const int MaximumPageSize = 200;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<EvaluationReport> PreviewAsync(EvaluationRequest request, CancellationToken cancellationToken)
    {
        ValidateRequest(request);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var input = await LoadInputAsync(context, request, cancellationToken);
        var inputHash = BuildInputHash(input, request.RuleSetVersion);
        return engine.Evaluate(input, inputHash, DateTimeOffset.UtcNow);
    }

    public async Task<EvaluationRunSummary> RunAsync(EvaluationRequest request, CancellationToken cancellationToken)
    {
        ValidateRequest(request);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var input = await LoadInputAsync(context, request, cancellationToken);
        var inputHash = BuildInputHash(input, request.RuleSetVersion);
        var createdAt = DateTimeOffset.UtcNow;
        var report = engine.Evaluate(input, inputHash, createdAt);
        var run = new EvaluationRun
        {
            Id = Guid.NewGuid(),
            EvaluationPlanId = input.Plan.Id,
            ReconciliationRunId = input.ReconciliationRunId,
            EngineVersion = engine.EngineVersion,
            RuleSetVersion = request.RuleSetVersion,
            InputHash = inputHash,
            Status = EvaluationRunStatus.Completed,
            MetricsJson = JsonSerializer.Serialize(report, JsonOptions),
            CreatedAt = createdAt,
            DataClassification = input.DataClassification,
        };
        run.Inputs = BuildRunInputs(input, report, run.Id);
        context.EvaluationRuns.Add(run);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToSummary(run, input.Plan.Version, input.Workflow);
    }

    public async Task<EvaluationRunPage> GetRunsAsync(EvaluationRunQuery query, CancellationToken cancellationToken)
    {
        ValidatePage(query.Offset, query.Take);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var runs = context.EvaluationRuns.AsNoTracking()
            .Include(run => run.EvaluationPlan)
            .Include(run => run.ReconciliationRun)
            .AsQueryable();
        if (query.ResearchProgramId is { } programId)
            runs = runs.Where(run => run.ReconciliationRun!.ResearchProgramId == programId);
        if (query.DiscoveryCycleId is { } cycleId)
            runs = runs.Where(run => run.ReconciliationRun!.DiscoveryCycleId == cycleId);
        if (query.EvaluationPlanId is { } planId)
            runs = runs.Where(run => run.EvaluationPlanId == planId);
        if (query.DataClassification is { } classification)
            runs = runs.Where(run => run.DataClassification == classification);

        var total = await runs.CountAsync(cancellationToken);
        var page = await runs.OrderByDescending(run => run.CreatedAt).ThenBy(run => run.Id)
            .Skip(query.Offset).Take(query.Take).ToListAsync(cancellationToken);
        return new EvaluationRunPage(
            total,
            query.Offset,
            query.Take,
            query.Offset + page.Count < total,
            page.Select(run => ToSummary(run, run.EvaluationPlan!.Version, run.ReconciliationRun?.Workflow)).ToArray());
    }

    public async Task<EvaluationRunSummary?> GetRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var run = await context.EvaluationRuns.AsNoTracking()
            .Include(value => value.EvaluationPlan)
            .Include(value => value.ReconciliationRun)
            .SingleOrDefaultAsync(value => value.Id == runId, cancellationToken);
        return run is null
            ? null
            : ToSummary(run, run.EvaluationPlan!.Version, run.ReconciliationRun?.Workflow);
    }

    public async Task<EvaluationReport?> GetMetricsAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var json = await context.EvaluationRuns.AsNoTracking()
            .Where(run => run.Id == runId)
            .Select(run => run.MetricsJson)
            .SingleOrDefaultAsync(cancellationToken);
        return json is null ? null : JsonSerializer.Deserialize<EvaluationReport>(json, JsonOptions);
    }

    public async Task<EvaluationEvidenceManifest?> GetEvidenceAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var run = await context.EvaluationRuns.AsNoTracking()
            .Include(value => value.EvaluationPlan)
            .Include(value => value.ReconciliationRun)
            .SingleOrDefaultAsync(value => value.Id == runId, cancellationToken);
        if (run is null)
        {
            return null;
        }
        if (run.ReconciliationRun is null)
        {
            return null;
        }

        var inputs = await context.EvaluationRunInputs.AsNoTracking()
            .Where(input => input.EvaluationRunId == runId)
            .OrderBy(input => input.Role)
            .ThenBy(input => input.Id)
            .ToListAsync(cancellationToken);
        var resultIds = inputs.Where(input => input.ReconciliationResultId != null)
            .Select(input => input.ReconciliationResultId!.Value).Distinct().ToArray();
        var reconciliationResults = resultIds.Length == 0
            ? []
            : await context.ReconciliationResults.AsNoTracking()
                .Where(result => resultIds.Contains(result.Id))
                .ToDictionaryAsync(result => result.Id, cancellationToken);
        var predictions = inputs.Where(input => input.PredictionRecordId != null)
            .Select(input => input.PredictionRecordId!.Value).Distinct().ToArray();
        var predictionRecords = predictions.Length == 0
            ? []
            : await context.PredictionRecords.AsNoTracking()
                .Include(record => record.RawSourceRecord).ThenInclude(raw => raw!.ImportBatch)
                .Where(record => predictions.Contains(record.Id))
                .ToDictionaryAsync(record => record.Id, cancellationToken);
        var nominations = inputs.Where(input => input.CompoundNominationId != null)
            .Select(input => input.CompoundNominationId!.Value).Distinct().ToArray();
        var nominationRecords = nominations.Length == 0
            ? []
            : await context.CompoundNominations.AsNoTracking()
                .Include(record => record.RawSourceRecord).ThenInclude(raw => raw!.ImportBatch)
                .Where(record => nominations.Contains(record.Id))
                .ToDictionaryAsync(record => record.Id, cancellationToken);
        var experiments = inputs.Where(input => input.ExperimentalResultId != null)
            .Select(input => input.ExperimentalResultId!.Value).Distinct().ToArray();
        var experimentalRecords = experiments.Length == 0
            ? []
            : await context.ExperimentalResults.AsNoTracking()
                .Include(record => record.RawSourceRecord).ThenInclude(raw => raw!.ImportBatch)
                .Include(record => record.ImportBatch)
                .Where(record => experiments.Contains(record.Id))
                .ToDictionaryAsync(record => record.Id, cancellationToken);
        var evidenceReferences = inputs.Select(input =>
        {
            var result = input.ReconciliationResultId is { } resultId
                ? reconciliationResults.GetValueOrDefault(resultId)
                : null;
            var source = GetSource(input, predictionRecords, nominationRecords, experimentalRecords);
            var relatedResultIds = input.ReconciliationResultId is { } directResultId
                ? new[] { directResultId }
                : reconciliationResults.Values
                    .Where(result => input.PredictionRecordId is { } predictionId && result.PredictionRecordId == predictionId
                        || input.CompoundNominationId is { } nominationId && result.CompoundNominationId == nominationId
                        || input.ExperimentalResultId is { } experimentalResultId && result.ExperimentalResultId == experimentalResultId)
                    .Select(result => result.Id)
                    .Order()
                    .ToArray();
            return new EvaluationEvidenceReference(
                input.Role,
                source.RecordId,
                input.Included,
                input.ExclusionReason,
                relatedResultIds,
                result?.CompoundId ?? source.CompoundId,
                source.RawSourceRecordId,
                source.ImportBatch?.Id,
                source.ImportBatch?.SourceFileSizeBytes,
                source.ImportBatch?.SourceFileSha256,
                source.ImportBatch?.SourceFileName,
                source.RawSourceRecord?.SheetName,
                source.RawSourceRecord?.RowNumber,
                source.ColumnReference);
        }).ToArray();

        return new EvaluationEvidenceManifest(
            run.Id,
            run.EvaluationPlanId,
            run.EvaluationPlan!.Version,
            run.ReconciliationRunId ?? throw new InvalidDataException($"Evaluation run {run.Id} has no reconciliation-run reference."),
            run.InputHash,
            run.ReconciliationRun!.InputHash,
            run.DataClassification,
            run.EngineVersion,
            run.RuleSetVersion,
            evidenceReferences);
    }

    public async Task<EvaluationBaselineComparison?> CompareBaselineAsync(
        Guid candidateRunId,
        Guid baselineRunId,
        CancellationToken cancellationToken)
    {
        if (candidateRunId == baselineRunId)
        {
            throw new ArgumentException("Candidate and baseline evaluation runs must be different.");
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var runs = await context.EvaluationRuns.AsNoTracking()
            .Include(run => run.EvaluationPlan)
            .Include(run => run.ReconciliationRun)
            .Where(run => run.Id == candidateRunId || run.Id == baselineRunId)
            .ToListAsync(cancellationToken);
        if (runs.Count != 2)
        {
            return null;
        }

        var candidate = runs.Single(run => run.Id == candidateRunId);
        var baseline = runs.Single(run => run.Id == baselineRunId);
        if (candidate.Status != EvaluationRunStatus.Completed || baseline.Status != EvaluationRunStatus.Completed
            || string.IsNullOrWhiteSpace(candidate.MetricsJson) || string.IsNullOrWhiteSpace(baseline.MetricsJson))
        {
            throw new InvalidOperationException("Baseline comparison requires two completed evaluation runs with computed metric reports; legacy input-only snapshots are not comparable.");
        }
        var candidateReport = JsonSerializer.Deserialize<EvaluationReport>(candidate.MetricsJson!, JsonOptions)
            ?? throw new InvalidDataException($"Evaluation run {candidate.Id} has no readable metric report.");
        var baselineReport = JsonSerializer.Deserialize<EvaluationReport>(baseline.MetricsJson!, JsonOptions)
            ?? throw new InvalidDataException($"Evaluation run {baseline.Id} has no readable metric report.");
        var unavailable = CompareRunContext(candidate, baseline);
        var metricNames = candidateReport.Metrics.Select(metric => metric.Name)
            .Intersect(baselineReport.Metrics.Select(metric => metric.Name), StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var comparisons = metricNames.Select(name =>
        {
            var candidateMetric = candidateReport.Metrics.Single(metric => metric.Name == name);
            var baselineMetric = baselineReport.Metrics.Single(metric => metric.Name == name);
            // An undefined metric reports its own reason; populations are compared only when both values exist.
            var reason = unavailable
                ?? (candidateMetric.Value is null || baselineMetric.Value is null
                    ? candidateMetric.UnavailableReason ?? baselineMetric.UnavailableReason ?? "METRIC_UNAVAILABLE"
                    : !candidateMetric.PopulationKeys.SequenceEqual(baselineMetric.PopulationKeys, StringComparer.Ordinal)
                        ? "ELIGIBLE_POPULATIONS_DIFFER"
                        : null);
            return new BaselineMetricComparison(
                name,
                reason is null ? candidateMetric.Value : null,
                reason is null ? baselineMetric.Value : null,
                reason is null ? candidateMetric.Value - baselineMetric.Value : null,
                candidateMetric.Denominator,
                baselineMetric.Denominator,
                reason);
        }).ToArray();

        return new EvaluationBaselineComparison(
            candidateRunId,
            baselineRunId,
            unavailable is null && comparisons.Any(metric => metric.UnavailableReason is null),
            unavailable,
            comparisons);
    }

    private static async Task<EvaluationInput> LoadInputAsync(
        MoleculeBridgeDbContext context,
        EvaluationRequest request,
        CancellationToken cancellationToken)
    {
        var run = await context.ReconciliationRuns.AsNoTracking()
            .Include(value => value.EvaluationPlan)
            .SingleOrDefaultAsync(value => value.Id == request.ReconciliationRunId, cancellationToken)
            ?? throw new ArgumentException("The selected reconciliation run does not exist.");
        if (run.EvaluationPlanId != request.EvaluationPlanId || run.EvaluationPlan?.Id != request.EvaluationPlanId)
        {
            throw new ArgumentException("The selected evaluation plan must be the exact frozen plan version used by reconciliation.");
        }

        if (run.DataClassification != request.DataClassification)
        {
            throw new ArgumentException("The requested data classification does not match the persisted reconciliation run.");
        }

        if (run.EvaluationPlan.Status != EvaluationPlanStatus.Frozen || run.EvaluationPlan.FrozenAt is null)
        {
            throw new ArgumentException("Evaluation requires the frozen plan version used by the reconciliation run.");
        }

        var results = await context.ReconciliationResults.AsNoTracking()
            .Where(result => result.ReconciliationRunId == run.Id)
            .Include(result => result.PredictionRecord)
                .ThenInclude(prediction => prediction!.PredictionBatch)
                    .ThenInclude(batch => batch!.ModelVersion)
            .Include(result => result.ExperimentalResult)
            .OrderBy(result => result.Id)
            .ToListAsync(cancellationToken);
        var observations = results.Select(result =>
        {
            var comparison = result.DerivedComparisonJson is null
                ? null
                : JsonSerializer.Deserialize<ReconciliationDerivedComparison>(result.DerivedComparisonJson, JsonOptions);
            return new EvaluationObservation(
                result.Id,
                result.CompoundId,
                result.CompoundNominationId,
                result.PredictionRecordId,
                result.ExperimentalResultId,
                result.MatchState,
                result.AbsoluteErrorEligibility,
                result.RankingEligibility,
                result.ExperimentalOutcomeEligibility,
                result.ReasonCode,
                GetEligibilityReason(result.EligibilityDetailsJson, "absoluteError"),
                GetEligibilityReason(result.EligibilityDetailsJson, "ranking"),
                comparison,
                result.PredictionRecord?.PredictedValue,
                result.PredictionRecord?.ScoreType ?? ScoreType.Unknown,
                result.PredictionRecord?.PredictionBatch?.ModelVersion?.ScoreDirection ?? ScoreDirection.Unknown,
                result.PredictionRecord?.Qualifier,
                result.ExperimentalResult?.OriginalValue,
                result.ExperimentalResult?.OriginalUnit,
                result.ExperimentalResult?.Qualifier,
                result.ExperimentalResult?.OutcomeStatus);
        }).ToArray();

        return new EvaluationInput(
            run.EvaluationPlan,
            run.Id,
            run.InputHash,
            run.Workflow,
            run.DataClassification,
            observations);
    }

    private static List<EvaluationRunInput> BuildRunInputs(EvaluationInput input, EvaluationReport report, Guid evaluationRunId)
    {
        var usedResultIds = report.Metrics.SelectMany(metric => metric.IncludedReconciliationResultIds)
            .Concat(report.OutcomeCoverage.IncludedReconciliationResultIds)
            .ToHashSet();
        var outcomeDenominatorApplies = input.Workflow == ReconciliationWorkflow.NominationToExperiment
            && report.OutcomeCoverage.DistinctNominationCompoundCount is not null;
        var includedSourceIds = input.Observations
            .Where(observation => usedResultIds.Contains(observation.ReconciliationResultId)
                || outcomeDenominatorApplies && observation.CompoundNominationId is not null)
            .SelectMany(observation => new[]
            {
                (EvaluationInputRole.ReconciliationResult, observation.ReconciliationResultId),
                (EvaluationInputRole.Prediction, observation.PredictionRecordId),
                (EvaluationInputRole.Nomination, observation.CompoundNominationId),
                (EvaluationInputRole.ExperimentalResult, observation.ExperimentalResultId),
            })
            .Where(item => item.Item2.HasValue)
            .Select(item => (item.Item1, item.Item2!.Value))
            .ToHashSet();
        var allReferences = input.Observations.SelectMany(observation => new[]
        {
            (EvaluationInputRole.ReconciliationResult, (Guid?)observation.ReconciliationResultId, observation),
            (EvaluationInputRole.Prediction, observation.PredictionRecordId, observation),
            (EvaluationInputRole.Nomination, observation.CompoundNominationId, observation),
            (EvaluationInputRole.ExperimentalResult, observation.ExperimentalResultId, observation),
        }).Where(item => item.Item2.HasValue)
            .GroupBy(item => (item.Item1, item.Item2!.Value))
            .Select(group => group.First())
            .OrderBy(item => item.Item1)
            .ThenBy(item => item.Item2)
            .Select(item =>
            {
                var reference = (item.Item1, item.Item2!.Value);
                var included = includedSourceIds.Contains(reference);
                var reason = included ? null : GetInputExclusionReason(item.Item3, outcomeDenominatorApplies);
                return new EvaluationRunInput
                {
                    Id = Guid.NewGuid(),
                    EvaluationRunId = evaluationRunId,
                    Role = item.Item1,
                    ReconciliationResultId = item.Item1 == EvaluationInputRole.ReconciliationResult ? item.Item2 : null,
                    PredictionRecordId = item.Item1 == EvaluationInputRole.Prediction ? item.Item2 : null,
                    CompoundNominationId = item.Item1 == EvaluationInputRole.Nomination ? item.Item2 : null,
                    ExperimentalResultId = item.Item1 == EvaluationInputRole.ExperimentalResult ? item.Item2 : null,
                    Included = included,
                    ExclusionReason = included ? null : reason,
                };
            }).ToList();
        return allReferences;
    }

    private static string GetInputExclusionReason(EvaluationObservation observation, bool outcomeDenominatorApplies)
    {
        if (observation.CompoundNominationId is not null && !outcomeDenominatorApplies)
        {
            return "NOMINATION_COHORT_DENOMINATOR_UNAVAILABLE";
        }

        return observation.AbsoluteErrorReasonCode
            ?? observation.RankingReasonCode
            ?? observation.ReasonCode
            ?? $"NOT_METRIC_ELIGIBLE_{observation.MatchState.ToString().ToUpperInvariant()}";
    }

    private static string? GetEligibilityReason(string? json, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty(propertyName, out var eligibility)
            && eligibility.TryGetProperty("reasonCode", out var reason)
            ? reason.GetString()
            : null;
    }

    private static string BuildInputHash(EvaluationInput input, string ruleSetVersion)
    {
        var resultIds = input.Observations.Select(observation => observation.ReconciliationResultId)
            .Order().Select(id => id.ToString("D"));
        var snapshot = string.Join('\n',
            $"plan:{input.Plan.Id:D}|{input.Plan.PlanKey}|v{input.Plan.Version}",
            $"reconciliation:{input.ReconciliationRunId:D}|{input.ReconciliationInputHash}",
            $"classification:{input.DataClassification}",
            $"workflow:{input.Workflow}",
            $"engine:{EvaluationEngine.CurrentEngineVersion}",
            $"rules:{ruleSetVersion}",
            string.Join('\n', resultIds));
        return EvidenceHash.Sha256Hex(snapshot);
    }

    private static string? CompareRunContext(EvaluationRun candidate, EvaluationRun baseline)
    {
        if (candidate.EvaluationPlanId != baseline.EvaluationPlanId)
            return "EVALUATION_PLAN_VERSION_DIFFERS";
        if (candidate.DataClassification != baseline.DataClassification)
            return "DATA_CLASSIFICATION_DIFFERS";
        if (candidate.ReconciliationRun is null || baseline.ReconciliationRun is null)
            return "LEGACY_EVALUATION_RUN_WITHOUT_RECONCILIATION";
        if (candidate.ReconciliationRun.Workflow != baseline.ReconciliationRun.Workflow)
            return "RECONCILIATION_WORKFLOW_DIFFERS";
        if (candidate.ReconciliationRun.ResearchProgramId != baseline.ReconciliationRun.ResearchProgramId
            || candidate.ReconciliationRun.DiscoveryCycleId != baseline.ReconciliationRun.DiscoveryCycleId)
            return "PROGRAM_OR_CYCLE_DIFFERS";
        if (string.IsNullOrWhiteSpace(ReadBaselineBudgetKey(candidate.EvaluationPlan!.PlanJson)))
            return "BASELINE_BUDGET_NOT_RECORDED";
        return null;
    }

    private static string? ReadBaselineBudgetKey(string? planJson)
    {
        if (string.IsNullOrWhiteSpace(planJson))
        {
            return null;
        }

        using var document = JsonDocument.Parse(planJson);
        return document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("baselineBudgetKey", out var key)
            && key.ValueKind == JsonValueKind.String
            ? key.GetString()
            : null;
    }

    private static EvaluationRunSummary ToSummary(EvaluationRun run, int planVersion, ReconciliationWorkflow? workflow) =>
        new(run.Id, run.EvaluationPlanId, planVersion, run.ReconciliationRunId, run.DataClassification, workflow,
            run.EngineVersion, run.RuleSetVersion, run.InputHash, run.Status, run.CreatedAt);

    private static SourceEvidence GetSource(
        EvaluationRunInput input,
        IReadOnlyDictionary<Guid, PredictionRecord> predictions,
        IReadOnlyDictionary<Guid, CompoundNomination> nominations,
        IReadOnlyDictionary<Guid, ExperimentalResult> experiments)
    {
        if (input.PredictionRecordId is { } predictionId && predictions.TryGetValue(predictionId, out var prediction))
        {
            return SourceEvidence.From(prediction.Id, prediction.CompoundId, prediction.RawSourceRecord, prediction.RawSourceRecord?.ImportBatch, prediction.SourceColumnReference);
        }

        if (input.CompoundNominationId is { } nominationId && nominations.TryGetValue(nominationId, out var nomination))
        {
            return SourceEvidence.From(nomination.Id, nomination.CompoundId, nomination.RawSourceRecord, nomination.RawSourceRecord?.ImportBatch, null);
        }

        if (input.ExperimentalResultId is { } experimentId && experiments.TryGetValue(experimentId, out var experiment))
        {
            return SourceEvidence.From(experiment.Id, experiment.CompoundId, experiment.RawSourceRecord, experiment.ImportBatch ?? experiment.RawSourceRecord?.ImportBatch, experiment.SourceColumnReference);
        }

        if (input.ReconciliationResultId is { } resultId)
        {
            return SourceEvidence.From(resultId, null, null, null, null);
        }

        throw new InvalidDataException($"Evaluation input {input.Id} has no referenced evidence.");
    }

    private static void ValidateRequest(EvaluationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ReconciliationRunId == Guid.Empty || request.EvaluationPlanId == Guid.Empty)
            throw new ArgumentException("Reconciliation run and evaluation plan identifiers are required.");
        if (!Enum.IsDefined(request.DataClassification))
            throw new ArgumentException("A valid data classification is required.");
        ArgumentException.ThrowIfNullOrWhiteSpace(request.RuleSetVersion);
        if (!string.Equals(request.RuleSetVersion, ScientificEvaluationRules.CurrentVersion, StringComparison.Ordinal))
            throw new ArgumentException($"Unsupported evaluation rule-set version '{request.RuleSetVersion}'. Expected '{ScientificEvaluationRules.CurrentVersion}'.");
    }

    private static void ValidatePage(int offset, int take)
    {
        if (offset < 0 || take is < 1 or > MaximumPageSize)
            throw new ArgumentException($"Page offset must be non-negative and page size must be between 1 and {MaximumPageSize}.");
    }

    private sealed record SourceEvidence(
        Guid RecordId,
        Guid? CompoundId,
        RawSourceRecord? RawSourceRecord,
        ImportBatch? ImportBatch,
        string? ColumnReference)
    {
        public Guid? RawSourceRecordId => RawSourceRecord?.Id;

        public static SourceEvidence From(
            Guid recordId,
            Guid? compoundId,
            RawSourceRecord? raw,
            ImportBatch? batch,
            string? columnReference) =>
            new(recordId, compoundId, raw, batch, columnReference);
    }
}
