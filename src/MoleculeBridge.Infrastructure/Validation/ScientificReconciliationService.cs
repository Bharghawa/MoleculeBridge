using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Infrastructure.Validation;

public sealed class ScientificReconciliationService(
    IDbContextFactory<MoleculeBridgeDbContext> contextFactory,
    IReconciliationEngine engine) : IReconciliationService
{
    private const int MaximumInputRecords = 10_000;
    private const int MaximumPageSize = 200;
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ReconciliationPreview> PreviewAsync(
        ReconciliationRequest request,
        int offset,
        int pageSize,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request);
        ValidatePage(offset, pageSize);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var input = await LoadInputAsync(context, request, cancellationToken);
        var output = engine.Reconcile(input);
        var snapshot = BuildInputSnapshot(input);
        var page = output.Results.Skip(offset).Take(pageSize).ToArray();

        return new ReconciliationPreview(
            input.Program.Id,
            input.Cycle.Id,
            input.Plan.Id,
            input.Plan.Version,
            request.DataClassification,
            request.Workflow,
            engine.EngineVersion,
            request.PolicyVersion,
            request.RuleSetVersion,
            EvidenceHash.Sha256Hex(snapshot),
            output.Summary,
            output.Results.Count,
            offset,
            pageSize,
            offset + page.Length < output.Results.Count,
            page);
    }

    public async Task<ReconciliationRunSummary> RunAsync(
        ReconciliationRequest request,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var startedAt = DateTimeOffset.UtcNow;
        var input = await LoadInputAsync(context, request, cancellationToken);
        var output = engine.Reconcile(input);
        var snapshot = BuildInputSnapshot(input);
        var inputHash = EvidenceHash.Sha256Hex(snapshot);
        var completedAt = DateTimeOffset.UtcNow;
        var validationRunId = Guid.NewGuid();
        var reconciliationRunId = Guid.NewGuid();
        var duplicateOf = await context.ReconciliationRuns.AsNoTracking()
            .Where(r => r.InputHash == inputHash)
            .OrderBy(r => r.CompletedAt)
            .Select(r => (Guid?)r.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var resultIds = output.Results.ToDictionary(candidate => candidate.CandidateId, _ => Guid.NewGuid());
        var findings = new List<ValidationFinding>();
        var persistedResults = output.Results.Select(candidate =>
        {
            var resultId = resultIds[candidate.CandidateId];
            var findingIds = candidate.ValidationFindings.Select(_ => Guid.NewGuid()).ToArray();
            var result = new ReconciliationResult
            {
                Id = resultId,
                ReconciliationRunId = reconciliationRunId,
                EvaluationPlanId = input.Plan.Id,
                RuleSetVersion = request.RuleSetVersion,
                CompoundNominationId = candidate.CompoundNominationId,
                CompoundId = candidate.CompoundId,
                PredictionRecordId = candidate.PredictionRecordId,
                ExperimentalResultId = candidate.ExperimentalResultId,
                RawSourceRecordId = candidate.RawSourceRecordId,
                MatchState = candidate.MatchState,
                Eligibility = OverallEligibility(candidate),
                ValidationOutcome = candidate.ValidationOutcome,
                AbsoluteErrorEligibility = candidate.AbsoluteErrorEligibility.Status,
                RankingEligibility = candidate.RankingEligibility.Status,
                ExperimentalOutcomeEligibility = candidate.ExperimentalOutcomeEligibility.Status,
                ProspectiveEligibility = candidate.ProspectiveEligibility.Status,
                ReasonCode = candidate.ReasonCode,
                Reason = candidate.Explanation,
                EligibilityDetailsJson = JsonSerializer.Serialize(new
                {
                    absoluteError = candidate.AbsoluteErrorEligibility,
                    ranking = candidate.RankingEligibility,
                    experimentalOutcome = candidate.ExperimentalOutcomeEligibility,
                    prospective = candidate.ProspectiveEligibility,
                }, SnapshotJsonOptions),
                ValidationFindingIdsJson = JsonSerializer.Serialize(findingIds, SnapshotJsonOptions),
                DerivedComparisonJson = candidate.DerivedComparison is null
                    ? null
                    : JsonSerializer.Serialize(candidate.DerivedComparison, SnapshotJsonOptions),
                DataClassification = request.DataClassification,
                CreatedAt = completedAt,
            };

            for (var index = 0; index < candidate.ValidationFindings.Count; index++)
            {
                var finding = candidate.ValidationFindings[index];
                var evidence = finding.Evidence.Select(reference =>
                    reference.RecordType == nameof(ReconciliationResult)
                        ? reference with { RecordId = resultId }
                        : reference).ToArray();
                findings.Add(new ValidationFinding
                {
                    Id = findingIds[index],
                    ValidationRunId = validationRunId,
                    EvaluationPlanId = input.Plan.Id,
                    CompoundId = finding.CompoundId,
                    CompoundNominationId = finding.CompoundNominationId,
                    PredictionRecordId = finding.PredictionRecordId,
                    ExperimentalResultId = finding.ExperimentalResultId,
                    RawSourceRecordId = finding.RawSourceRecordId,
                    ScientificTargetId = finding.ScientificTargetId,
                    ModelVersionId = finding.ModelVersionId,
                    ReconciliationResultId = resultId,
                    RuleCode = finding.RuleCode,
                    RuleVersion = finding.RuleVersion,
                    RuleName = finding.RuleName,
                    RuleDescription = finding.RuleDescription,
                    Severity = finding.Severity,
                    Status = FindingStatus.Open,
                    Outcome = finding.Outcome,
                    Message = finding.Message,
                    ExpectedValue = finding.ExpectedValue,
                    ActualValue = finding.ActualValue,
                    RecommendedAction = finding.RecommendedAction,
                    EvidenceReferencesJson = JsonSerializer.Serialize(evidence, SnapshotJsonOptions),
                    FindingKey = FindingKey(resultId, finding, index),
                    CreatedAt = completedAt,
                });
            }

            return result;
        }).ToArray();

        var validationRun = CreateValidationRun(
            validationRunId, request, input, snapshot, output.ValidationFindings,
            findings, startedAt, completedAt);
        var run = new ReconciliationRun
        {
            Id = reconciliationRunId,
            ResearchProgramId = input.Program.Id,
            DiscoveryCycleId = input.Cycle.Id,
            EvaluationPlanId = input.Plan.Id,
            ValidationRunId = validationRunId,
            PredictionBatchId = request.PredictionBatchId ?? input.Predictions
                .Select(p => p.Batch?.Id).Distinct().SingleOrDefault(),
            ModelVersionId = request.ModelVersionId ?? input.Predictions
                .Select(p => p.ModelVersion?.Id).Distinct().SingleOrDefault(),
            ExperimentalImportBatchId = request.ExperimentalImportBatchId,
            Workflow = request.Workflow,
            DataClassification = request.DataClassification,
            EngineVersion = engine.EngineVersion,
            PolicyVersion = request.PolicyVersion,
            RuleSetVersion = request.RuleSetVersion,
            InputHash = inputHash,
            InputSnapshotJson = snapshot,
            RevisionSelectionPolicy = request.RevisionSelectionPolicy,
            PredictionRecordCount = output.Summary.PredictionRecordsConsidered,
            NominationCount = output.Summary.NominationsConsidered,
            ExperimentalObservationCount = output.Summary.ExperimentalObservationsConsidered,
            RawOnlyRecordCount = output.Summary.RawOnlyRecordsConsidered,
            MatchedCandidatePairCount = output.Summary.MatchedCandidatePairCount,
            UnmatchedPredictionCount = output.Summary.UnmatchedPredictionRecordCount,
            UnmatchedNominationCount = output.Summary.UnmatchedNominationCount,
            UnmatchedExperimentalObservationCount = output.Summary.UnmatchedExperimentalObservationCount,
            AmbiguousCandidatePairCount = output.Summary.AmbiguousCandidatePairCount,
            IncompatibleCandidatePairCount = output.Summary.IncompatibleCandidatePairCount,
            ReviewRequiredCandidatePairCount = output.Summary.ReviewRequiredCandidatePairCount,
            ExcludedRecordCount = output.Summary.ExcludedRecordCount,
            AbsoluteErrorEligiblePairCount = output.Summary.AbsoluteErrorEligiblePairCount,
            RankingEligiblePairCount = output.Summary.RankingEligiblePairCount,
            ExperimentalOutcomeEligiblePairCount = output.Summary.ExperimentalOutcomeEligiblePairCount,
            ProspectiveEligiblePairCount = output.Summary.ProspectiveEligiblePairCount,
            StartedAt = startedAt,
            CompletedAt = completedAt,
        };

        validationRun.Findings = findings;
        run.Results = persistedResults.ToList();
        context.ValidationRuns.Add(validationRun);
        context.ReconciliationRuns.Add(run);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToSummary(run, input.Plan.Version, duplicateOf);
    }

    public async Task<ReconciliationRunPage> GetRunsAsync(
        ReconciliationRunQuery query,
        CancellationToken cancellationToken)
    {
        ValidatePage(query.Offset, query.Take);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var runs = context.ReconciliationRuns.AsNoTracking().Include(r => r.EvaluationPlan).AsQueryable();
        if (query.ResearchProgramId is { } programId) runs = runs.Where(r => r.ResearchProgramId == programId);
        if (query.DiscoveryCycleId is { } cycleId) runs = runs.Where(r => r.DiscoveryCycleId == cycleId);
        if (query.DataClassification is { } classification) runs = runs.Where(r => r.DataClassification == classification);
        if (query.ModelVersionId is { } modelId) runs = runs.Where(r => r.ModelVersionId == modelId);
        if (query.MatchState is { } matchState) runs = runs.Where(r => r.Results.Any(result => result.MatchState == matchState));
        if (query.Eligibility is { } eligibility) runs = runs.Where(r => r.Results.Any(result =>
            result.AbsoluteErrorEligibility == eligibility || result.RankingEligibility == eligibility
            || result.ExperimentalOutcomeEligibility == eligibility || result.ProspectiveEligibility == eligibility));
        if (query.ValidationOutcome is { } outcome) runs = runs.Where(r => r.Results.Any(result => result.ValidationOutcome == outcome));

        var totalResults = await runs.CountAsync(cancellationToken);
        var values = await runs.OrderByDescending(r => r.CompletedAt).ThenBy(r => r.Id)
            .Select(run => new
            {
                Run = run,
                DuplicateOf = context.ReconciliationRuns.AsNoTracking()
                    .Where(other => other.InputHash == run.InputHash && other.CompletedAt < run.CompletedAt)
                    .OrderBy(other => other.CompletedAt).ThenBy(other => other.Id)
                    .Select(other => (Guid?)other.Id).FirstOrDefault(),
            })
            .Skip(query.Offset).Take(query.Take).ToListAsync(cancellationToken);
        return new ReconciliationRunPage(totalResults, query.Offset, query.Take,
            query.Offset + values.Count < totalResults,
            values.Select(item => ToSummary(item.Run, item.Run.EvaluationPlan!.Version, item.DuplicateOf)).ToArray());
    }

    public async Task<ReconciliationRunSummary?> GetRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var run = await context.ReconciliationRuns.AsNoTracking().Include(r => r.EvaluationPlan)
            .SingleOrDefaultAsync(r => r.Id == runId, cancellationToken);
        if (run is null) return null;
        var duplicate = await context.ReconciliationRuns.AsNoTracking()
            .Where(other => other.InputHash == run.InputHash && other.CompletedAt < run.CompletedAt)
            .OrderBy(other => other.CompletedAt).ThenBy(other => other.Id)
            .Select(other => (Guid?)other.Id).FirstOrDefaultAsync(cancellationToken);
        return ToSummary(run, run.EvaluationPlan!.Version, duplicate);
    }

    public async Task<ReconciliationResultPage?> GetResultsAsync(
        ReconciliationResultQuery query,
        CancellationToken cancellationToken)
    {
        ValidatePage(query.Offset, query.Take);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        if (!await context.ReconciliationRuns.AnyAsync(r => r.Id == query.RunId, cancellationToken)) return null;
        var results = context.ReconciliationResults.AsNoTracking()
            .Where(r => r.ReconciliationRunId == query.RunId);
        if (query.MatchState is { } matchState) results = results.Where(r => r.MatchState == matchState);
        if (query.Eligibility is { } eligibility) results = results.Where(r =>
            r.AbsoluteErrorEligibility == eligibility || r.RankingEligibility == eligibility
            || r.ExperimentalOutcomeEligibility == eligibility || r.ProspectiveEligibility == eligibility);
        if (query.ValidationOutcome is { } outcome) results = results.Where(r => r.ValidationOutcome == outcome);
        var totalResults = await results.CountAsync(cancellationToken);
        var page = await results.OrderBy(r => r.Id).Skip(query.Offset).Take(query.Take).ToArrayAsync(cancellationToken);
        return new ReconciliationResultPage(totalResults, query.Offset, query.Take,
            query.Offset + page.Length < totalResults, page.Select(ToDetails).ToArray());
    }

    public async Task<ReconciliationResultDetails?> GetResultAsync(Guid resultId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var result = await context.ReconciliationResults.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == resultId && r.ReconciliationRunId != null, cancellationToken);
        return result is null ? null : ToDetails(result);
    }

    private static async Task<ReconciliationInput> LoadInputAsync(
        MoleculeBridgeDbContext context,
        ReconciliationRequest request,
        CancellationToken cancellationToken)
    {
        var program = await context.ResearchPrograms.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == request.ResearchProgramId, cancellationToken)
            ?? throw new ArgumentException("The selected research program does not exist.");
        if (program.DataClassification != request.DataClassification)
            throw new ArgumentException("The requested data classification does not match the selected research program.");

        var cycle = await context.DiscoveryCycles.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.DiscoveryCycleId, cancellationToken)
            ?? throw new ArgumentException("The selected discovery cycle does not exist.");
        if (cycle.ResearchProgramId != program.Id)
            throw new ArgumentException("The selected discovery cycle belongs to a different research program.");

        var plan = await context.EvaluationPlans.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == request.EvaluationPlanId, cancellationToken)
            ?? throw new ArgumentException("The selected evaluation plan does not exist.");
        if (plan.ResearchProgramId != program.Id)
            throw new ArgumentException("The selected evaluation plan belongs to a different research program.");
        if (plan.Status != EvaluationPlanStatus.Frozen || plan.FrozenAt is null)
            throw new ArgumentException("Reconciliation requires an explicitly selected frozen evaluation plan version.");

        PredictionBatch? predictionBatch = null;
        if (request.PredictionBatchId is { } batchId)
        {
            predictionBatch = await context.PredictionBatches.AsNoTracking()
                .Include(b => b.ModelVersion).ThenInclude(m => m!.ModelProvider)
                .Include(b => b.ImportBatch).ThenInclude(b => b!.SourceDataset)
                .SingleOrDefaultAsync(b => b.Id == batchId, cancellationToken)
                ?? throw new ArgumentException("The selected prediction batch does not exist.");
            if (predictionBatch.ResearchProgramId != program.Id || predictionBatch.DiscoveryCycleId != cycle.Id)
                throw new ArgumentException("The selected prediction batch does not belong to the requested program and cycle.");
            if (predictionBatch.DataClassification != request.DataClassification)
                throw new ArgumentException("The selected prediction batch has a conflicting data classification.");
            if (request.ModelVersionId is { } modelId && predictionBatch.ModelVersionId != modelId)
                throw new ArgumentException("The requested model version does not match the selected prediction batch; no version was selected implicitly.");
        }

        if (request.ModelVersionId is { } requestedModel)
        {
            var model = await context.ModelVersions.AsNoTracking().Include(m => m.ModelProvider)
                .SingleOrDefaultAsync(m => m.Id == requestedModel, cancellationToken)
                ?? throw new ArgumentException("The requested model version does not exist.");
            if (model.DataClassification != request.DataClassification
                || model.ModelProvider?.DataClassification != request.DataClassification)
                throw new ArgumentException("The requested model version belongs to a different data classification.");
        }

        var allPredictions = new List<PredictionRecord>();
        if (predictionBatch is not null)
        {
            allPredictions = await PredictionQuery(context).Where(p => p.PredictionBatchId == predictionBatch.Id)
                .OrderBy(p => p.Id).ToListAsync(cancellationToken);
        }
        else if (request.PredictionRecordIds.Count > 0)
        {
            allPredictions = await PredictionQuery(context).Where(p => request.PredictionRecordIds.Contains(p.Id))
                .OrderBy(p => p.Id).ToListAsync(cancellationToken);
            EnsureSelectedCount(allPredictions.Count, request.PredictionRecordIds.Count, "prediction");
            var predictionBatchIds = allPredictions.Select(p => p.PredictionBatchId).Distinct().ToArray();
            if (predictionBatchIds.Length != 1)
                throw new ArgumentException("Explicit prediction records must come from one prediction batch.");
            predictionBatch = await context.PredictionBatches.AsNoTracking().Include(b => b.ModelVersion)
                .Include(b => b.ImportBatch).ThenInclude(b => b!.SourceDataset)
                .SingleAsync(b => b.Id == predictionBatchIds[0], cancellationToken);
            if (predictionBatch.ResearchProgramId != program.Id || predictionBatch.DiscoveryCycleId != cycle.Id
                || predictionBatch.DataClassification != request.DataClassification)
                throw new ArgumentException("Explicit prediction records must belong to the requested program, cycle and data classification.");
            if (request.ModelVersionId is { } modelId && predictionBatch.ModelVersionId != modelId)
                throw new ArgumentException("The requested model version does not match the explicitly selected prediction records.");
        }

        if (request.ModelVersionId is { } selectedModel
            && allPredictions.Any(p => p.PredictionBatch?.ModelVersionId != selectedModel))
            throw new ArgumentException("The selected prediction cohort contains records from a different or unknown model version.");

        var allNominations = request.NominationIds.Count == 0
            ? []
            : await NominationQuery(context).Where(n => request.NominationIds.Contains(n.Id))
                .OrderBy(n => n.Id).ToListAsync(cancellationToken);
        if (allNominations.Count != request.NominationIds.Count)
            throw new ArgumentException("One or more selected nomination identifiers do not exist.");
        if (allNominations.Any(n => n.ResearchProgramId != program.Id || n.DiscoveryCycleId != cycle.Id
                                    || n.DataClassification != request.DataClassification))
            throw new ArgumentException("Every selected nomination must belong to the requested program, cycle and data classification.");

        var experimentalBatch = request.ExperimentalImportBatchId is { } experimentalBatchId
            ? await context.ImportBatches.AsNoTracking().Include(b => b.SourceDataset)
                .SingleOrDefaultAsync(b => b.Id == experimentalBatchId, cancellationToken)
                ?? throw new ArgumentException("The selected experimental import batch does not exist.")
            : null;
        if (experimentalBatch is not null)
        {
            if (experimentalBatch.Kind is not (ImportKind.ExperimentalResults or ImportKind.RawSourceRecords))
                throw new ArgumentException("The selected import batch contains no supported experimental or raw-only source evidence.");
            if (experimentalBatch.SourceDataset?.DataClassification != request.DataClassification
                || experimentalBatch.ResearchProgramId is { } batchProgram && batchProgram != program.Id
                || experimentalBatch.DiscoveryCycleId is { } batchCycle && batchCycle != cycle.Id)
                throw new ArgumentException("The selected experimental import batch conflicts with the requested program, cycle or data classification.");
        }

        var allExperiments = new List<ExperimentalResult>();
        if (experimentalBatch is not null)
        {
            allExperiments = await ExperimentalQuery(context)
                .Where(e => e.ImportBatchId == experimentalBatch.Id
                    || e.RawSourceRecord != null && e.RawSourceRecord.ImportBatchId == experimentalBatch.Id)
                .OrderBy(e => e.Id).ToListAsync(cancellationToken);
        }
        else if (request.ExperimentalResultIds.Count > 0)
        {
            allExperiments = await ExperimentalQuery(context).Where(e => request.ExperimentalResultIds.Contains(e.Id))
                .OrderBy(e => e.Id).ToListAsync(cancellationToken);
            EnsureSelectedCount(allExperiments.Count, request.ExperimentalResultIds.Count, "experimental result");
            if (allExperiments.Any(e => e.ResearchProgramId != program.Id || e.DiscoveryCycleId != cycle.Id
                                        || e.DataClassification != request.DataClassification))
                throw new ArgumentException("Every selected experimental result must belong to the requested program, cycle and data classification.");
            var importBatchIds = allExperiments.Where(e => e.ImportBatchId is not null)
                .Select(e => e.ImportBatchId!.Value).Distinct().ToArray();
            if (importBatchIds.Length > 1)
                throw new ArgumentException("Explicit experimental results must come from one import batch.");
            if (importBatchIds.Length == 1)
                experimentalBatch = await context.ImportBatches.AsNoTracking().Include(b => b.SourceDataset)
                    .SingleAsync(b => b.Id == importBatchIds[0], cancellationToken);
        }

        if (allExperiments.Any(e => e.ResearchProgramId != program.Id || e.DiscoveryCycleId != cycle.Id
                                    || e.DataClassification != request.DataClassification))
            throw new ArgumentException("Every experimental observation must belong to the requested program, cycle and data classification.");

        var predictionSuccessors = allPredictions.Select(p => p.Id).ToArray();
        var supersededPredictionIds = predictionSuccessors.Length == 0
            ? []
            : await context.PredictionRecords.AsNoTracking()
                .Where(p => p.SupersedesPredictionId != null && predictionSuccessors.Contains(p.SupersedesPredictionId.Value))
                .Select(p => p.SupersedesPredictionId!.Value).Distinct().ToArrayAsync(cancellationToken);
        var experimentIds = allExperiments.Select(e => e.Id).ToArray();
        var supersededExperimentIds = experimentIds.Length == 0
            ? []
            : await context.ExperimentalResults.AsNoTracking()
                .Where(e => e.SupersedesResultId != null && experimentIds.Contains(e.SupersedesResultId.Value))
                .Select(e => e.SupersedesResultId!.Value).Distinct().ToArrayAsync(cancellationToken);

        var excluded = new List<ReconciliationExcludedEvidence>();
        var predictions = allPredictions;
        var experiments = allExperiments;
        if (request.RevisionSelectionPolicy == RevisionSelectionPolicy.CurrentOnly)
        {
            predictions = allPredictions.Where(p => !supersededPredictionIds.Contains(p.Id)).ToList();
            experiments = allExperiments.Where(e => !supersededExperimentIds.Contains(e.Id)).ToList();
            excluded.AddRange(allPredictions.Where(p => supersededPredictionIds.Contains(p.Id)).Select(p =>
                new ReconciliationExcludedEvidence(nameof(PredictionRecord), p.Id, p.CompoundId, p.RawSourceRecordId,
                    "SUPERSEDED_REVISION", $"Prediction revision {p.RevisionNumber} has a later selected correction and was excluded by CurrentOnly.",
                    PredictionRecordId: p.Id)));
            excluded.AddRange(allExperiments.Where(e => supersededExperimentIds.Contains(e.Id)).Select(e =>
                new ReconciliationExcludedEvidence(nameof(ExperimentalResult), e.Id, e.CompoundId, e.RawSourceRecordId,
                    "SUPERSEDED_REVISION", $"Experimental-result revision {e.RevisionNumber} has a later selected correction and was excluded by CurrentOnly.",
                    ExperimentalResultId: e.Id)));
        }

        if (predictions.Any(p => p.PredictionBatch?.ResearchProgramId != program.Id
                                 || p.PredictionBatch?.DiscoveryCycleId != cycle.Id
                                 || p.DataClassification != request.DataClassification))
            throw new ArgumentException("Every selected prediction must belong to the requested program, cycle and data classification.");

        var relatedRawIds = predictions.Select(p => p.RawSourceRecordId)
            .Concat(allNominations.Select(n => n.RawSourceRecordId))
            .Concat(experiments.Select(e => e.RawSourceRecordId))
            .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var rawQuery = context.RawSourceRecords.AsNoTracking().Include(r => r.ImportBatch).ThenInclude(b => b!.SourceDataset);
        var rawRecords = experimentalBatch is null
            ? relatedRawIds.Length == 0 ? [] : await rawQuery.Where(r => relatedRawIds.Contains(r.Id)).ToListAsync(cancellationToken)
            : await rawQuery.Where(r => r.ImportBatchId == experimentalBatch.Id
                    || relatedRawIds.Contains(r.Id)).OrderBy(r => r.Id).ToListAsync(cancellationToken);

        var alreadyMappedRawIds = predictions.Select(p => p.RawSourceRecordId)
            .Concat(allPredictions.Select(p => p.RawSourceRecordId))
            .Concat(allNominations.Select(n => n.RawSourceRecordId))
            .Concat(allExperiments.Select(e => e.RawSourceRecordId))
            .Where(id => id.HasValue).Select(id => id!.Value).ToHashSet();
        if (rawRecords.Count > 0)
        {
            var rawIds = rawRecords.Select(r => r.Id).ToArray();
            excluded.AddRange(rawRecords.Where(r => !alreadyMappedRawIds.Contains(r.Id)).Select(r =>
                new ReconciliationExcludedEvidence(nameof(RawSourceRecord), r.Id, null, r.Id,
                    "RAW_ONLY_UNMAPPED", "The source row has no supported canonical prediction, nomination or experimental mapping. It remains raw evidence and cannot be reconciled.")));
        }

        if (predictions.Count + allNominations.Count + experiments.Count + excluded.Count > MaximumInputRecords)
            throw new ArgumentException($"Reconciliation input is bounded to {MaximumInputRecords} selected records.");

        var compoundIds = predictions.Select(p => p.CompoundId)
            .Concat(allNominations.Select(n => n.CompoundId))
            .Concat(experiments.Select(e => e.CompoundId))
            .Distinct().ToArray();
        var compounds = compoundIds.Length == 0 ? [] : await context.Compounds.AsNoTracking()
            .Where(c => compoundIds.Contains(c.Id)).OrderBy(c => c.Id).ToListAsync(cancellationToken);
        var identifiers = compoundIds.Length == 0 ? [] : await context.CompoundIdentifiers.AsNoTracking()
            .Where(i => compoundIds.Contains(i.CompoundId)).OrderBy(i => i.Namespace).ThenBy(i => i.ExternalId).ThenBy(i => i.Id)
            .ToListAsync(cancellationToken);
        var targetIds = predictions.Select(p => p.ScientificTargetId)
            .Concat(experiments.Select(e => e.ScientificTargetId))
            .Concat(experiments.Select(e => e.AssayDefinition?.ScientificTargetId))
            .Append(program.PrimaryTargetId)
            .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var targets = targetIds.Length == 0 ? [] : await context.ScientificTargets.AsNoTracking()
            .Where(t => targetIds.Contains(t.Id)).OrderBy(t => t.Id).ToListAsync(cancellationToken);

        var batchIds = predictions.SelectMany(p => new[] { p.PredictionBatch?.ImportBatchId, p.RawSourceRecord?.ImportBatchId })
            .Concat(allNominations.SelectMany(n => new[] { n.RawSourceRecord?.ImportBatchId }))
            .Concat(experiments.SelectMany(e => new[] { e.ImportBatchId, e.RawSourceRecord?.ImportBatchId }))
            .Concat(rawRecords.Select(r => (Guid?)r.ImportBatchId))
            .Append(request.ExperimentalImportBatchId)
            .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var batches = batchIds.Length == 0 ? [] : await context.ImportBatches.AsNoTracking().Include(b => b.SourceDataset)
            .Where(b => batchIds.Contains(b.Id)).OrderBy(b => b.Id).ToListAsync(cancellationToken);
        var datasets = batches.Where(b => b.SourceDataset is not null).Select(b => b.SourceDataset!)
            .DistinctBy(d => d.Id).OrderBy(d => d.Id).ToArray();
        var programRecords = new[] { program }.Concat(predictions.Select(p => p.PredictionBatch?.ResearchProgram)
            .Where(p => p is not null).Cast<ResearchProgram>())
            .Concat(allNominations.Select(n => n.ResearchProgram).Where(p => p is not null).Cast<ResearchProgram>())
            .Concat(experiments.Select(e => e.ResearchProgram).Where(p => p is not null).Cast<ResearchProgram>())
            .DistinctBy(p => p.Id).OrderBy(p => p.Id).ToArray();
        var cycles = new[] { cycle }.Concat(predictions.Select(p => p.PredictionBatch?.DiscoveryCycle)
            .Where(c => c is not null).Cast<DiscoveryCycle>())
            .Concat(allNominations.Select(n => n.DiscoveryCycle).Where(c => c is not null).Cast<DiscoveryCycle>())
            .Concat(experiments.Select(e => e.DiscoveryCycle).Where(c => c is not null).Cast<DiscoveryCycle>())
            .DistinctBy(c => c.Id).OrderBy(c => c.Id).ToArray();

        var classified = compounds.Cast<IClassifiedRecord>()
            .Concat(targets)
            .Concat(predictions.Select(p => p.PredictionBatch!).Where(b => b is not null))
            .Concat(predictions.Select(p => p.PredictionBatch?.ModelVersion).Where(m => m is not null).Cast<ModelVersion>())
            .Concat(predictions.Select(p => p.PredictionBatch?.ModelVersion?.ModelProvider).Where(p => p is not null).Cast<ModelProvider>())
            .Concat(predictions)
            .Concat(allNominations)
            .Concat(experiments.Select(e => e.AssayDefinition).Where(a => a is not null).Cast<AssayDefinition>())
            .Concat(experiments)
            .Concat(datasets);
        if (classified.Any(record => record.DataClassification != request.DataClassification))
            throw new ArgumentException("The selected evidence cohort contains records from conflicting data classifications.");

        var predictionEvidence = predictions.Select(p => new PredictionValidationEvidence(
            p, p.PredictionBatch, p.PredictionBatch?.ModelVersion, p.PredictionBatch?.ModelVersion?.ModelProvider,
            p.Compound, p.ScientificTarget, p.RawSourceRecord, p.PredictionBatch?.ImportBatch ?? p.RawSourceRecord?.ImportBatch)).ToArray();
        var nominationEvidence = allNominations.Select(n => new NominationValidationEvidence(
            n, n.Compound, n.ResearchProgram, n.DiscoveryCycle, n.RawSourceRecord, n.RawSourceRecord?.ImportBatch)).ToArray();
        var experimentEvidence = experiments.Select(e => new ExperimentalValidationEvidence(
            e, e.AssayDefinition, e.Compound, e.ScientificTarget, e.RawSourceRecord,
            e.ImportBatch ?? e.RawSourceRecord?.ImportBatch)).ToArray();

        return new ReconciliationInput(
            request,
            ReconciliationPolicy.Current,
            program,
            cycle,
            plan,
            predictionEvidence,
            nominationEvidence,
            experimentEvidence,
            excluded,
            programRecords,
            cycles,
            batches,
            datasets,
            compounds,
            identifiers,
            targets,
            rawRecords);
    }

    private static IQueryable<PredictionRecord> PredictionQuery(MoleculeBridgeDbContext context) =>
        context.PredictionRecords.AsNoTracking()
            .Include(p => p.PredictionBatch).ThenInclude(b => b!.ModelVersion).ThenInclude(m => m!.ModelProvider)
            .Include(p => p.PredictionBatch).ThenInclude(b => b!.ResearchProgram)
            .Include(p => p.PredictionBatch).ThenInclude(b => b!.DiscoveryCycle)
            .Include(p => p.PredictionBatch).ThenInclude(b => b!.ImportBatch).ThenInclude(b => b!.SourceDataset)
            .Include(p => p.Compound)
            .Include(p => p.ScientificTarget)
            .Include(p => p.RawSourceRecord).ThenInclude(r => r!.ImportBatch).ThenInclude(b => b!.SourceDataset);

    private static IQueryable<CompoundNomination> NominationQuery(MoleculeBridgeDbContext context) =>
        context.CompoundNominations.AsNoTracking()
            .Include(n => n.Compound).Include(n => n.ResearchProgram).Include(n => n.DiscoveryCycle)
            .Include(n => n.RawSourceRecord).ThenInclude(r => r!.ImportBatch).ThenInclude(b => b!.SourceDataset);

    private static IQueryable<ExperimentalResult> ExperimentalQuery(MoleculeBridgeDbContext context) =>
        context.ExperimentalResults.AsNoTracking()
            .Include(e => e.AssayDefinition).Include(e => e.Compound).Include(e => e.ScientificTarget)
            .Include(e => e.ResearchProgram).Include(e => e.DiscoveryCycle)
            .Include(e => e.ImportBatch).ThenInclude(b => b!.SourceDataset)
            .Include(e => e.RawSourceRecord).ThenInclude(r => r!.ImportBatch).ThenInclude(b => b!.SourceDataset);

    private string BuildInputSnapshot(ReconciliationInput input)
    {
        var request = input.Request;
        var snapshot = new
        {
            Schema = "reconciliation-input/1",
            request.Workflow,
            request.ResearchProgramId,
            request.DiscoveryCycleId,
            request.DataClassification,
            request.PredictionBatchId,
            request.ModelVersionId,
            PredictionRecordIds = request.PredictionRecordIds.Order().ToArray(),
            NominationIds = request.NominationIds.Order().ToArray(),
            request.ExperimentalImportBatchId,
            ExperimentalResultIds = request.ExperimentalResultIds.Order().ToArray(),
            request.EvaluationPlanId,
            request.RevisionSelectionPolicy,
            request.RuleSetVersion,
            request.PolicyVersion,
            EngineVersion = engine.EngineVersion,
            Program = new { input.Program.Id, input.Program.Key, input.Program.DataClassification, input.Program.PrimaryTargetId },
            Cycle = new { input.Cycle.Id, input.Cycle.ResearchProgramId, input.Cycle.SourceRoundKey, input.Cycle.SequenceNumber },
            Plan = new
            {
                input.Plan.Id, input.Plan.PlanKey, input.Plan.Version, input.Plan.Status, input.Plan.FrozenAt,
                input.Plan.Endpoint, input.Plan.AssayContext, input.Plan.CohortDefinition, input.Plan.OutcomeDefinition,
                input.Plan.Threshold, input.Plan.ThresholdUnit, input.Plan.ThresholdQualifier, input.Plan.ReplicatePolicy,
                input.Plan.BaselineRule, input.Plan.PlanJson, input.Plan.ChangeReason,
            },
            Predictions = input.Predictions.OrderBy(p => p.Record.Id).Select(p => new
            {
                p.Record.Id, p.Record.PredictionBatchId, p.Record.CompoundId, p.Record.CompoundNominationId,
                p.Record.ScientificTargetId, p.Record.AssayContext, p.Record.Endpoint, p.Record.ScoreType,
                p.Record.OriginalValueText, p.Record.PredictedValue, p.Record.Unit, p.Record.Qualifier,
                p.Record.PredictedAt, p.Record.RecordedAt, p.Record.RawSourceRecordId, p.Record.SourceColumnReference,
                p.Record.SourcePredictionIdentifier, p.Record.SupersedesPredictionId, p.Record.RevisionNumber,
                p.Record.RevisionReason, p.Record.DataClassification,
                BatchLabel = p.Batch!.Label, BatchSubmittedAt = p.Batch.SubmittedAt,
                BatchRecordedAt = p.Batch.RecordedAt, p.Batch.ModelVersionId,
                Model = p.ModelVersion is null ? null : new
                {
                    p.ModelVersion.Id, p.ModelVersion.ModelProviderId, p.ModelVersion.ModelName, p.ModelVersion.Version,
                    p.ModelVersion.ScoreType, p.ModelVersion.ScoreDirection, p.ModelVersion.Endpoint, p.ModelVersion.ScoreUnit,
                    p.ModelVersion.ReleasedAt, p.ModelVersion.DataClassification,
                },
                Provider = p.ModelProvider is null ? null : new
                {
                    p.ModelProvider.Id, p.ModelProvider.Name, p.ModelProvider.Description, p.ModelProvider.DataClassification,
                },
            }).ToArray(),
            Nominations = input.Nominations.OrderBy(n => n.Record.Id).Select(n => new
            {
                n.Record.Id, n.Record.ResearchProgramId, n.Record.DiscoveryCycleId, n.Record.CompoundId,
                n.Record.NominatedBy, n.Record.SourceNominationId, n.Record.Status, n.Record.NominatedAt,
                n.Record.RecordedAt, n.Record.RawSourceRecordId, n.Record.DataClassification,
            }).ToArray(),
            Experiments = input.Experiments.OrderBy(e => e.Record.Id).Select(e => new
            {
                e.Record.Id, e.Record.ResearchProgramId, e.Record.DiscoveryCycleId, e.Record.CompoundId,
                e.Record.AssayDefinitionId, e.Record.ScientificTargetId, e.Record.ImportBatchId, e.Record.RawSourceRecordId,
                e.Record.SampleReference, e.Record.ReplicateReference, e.Record.ReplicateNumber, e.Record.OriginalValueText,
                e.Record.OriginalValue, e.Record.OriginalUnit, e.Record.Qualifier, e.Record.NormalizedValue,
                e.Record.NormalizedUnit, e.Record.NormalizationMethod, e.Record.OutcomeStatus, e.Record.MeasuredAt,
                e.Record.AvailableAt, e.Record.RecordedAt, e.Record.SupersedesResultId, e.Record.RevisionNumber,
                e.Record.RevisionReason, e.Record.DataClassification,
                Assay = e.Assay is null ? null : new
                {
                    e.Assay.Id, e.Assay.Key, e.Assay.Name, e.Assay.Method, e.Assay.Endpoint,
                    e.Assay.ProtocolVersion, e.Assay.ScientificTargetId, e.Assay.DefaultUnit,
                    e.Assay.Description, e.Assay.DataClassification,
                },
            }).ToArray(),
            Identities = input.CompoundIdentifiers.OrderBy(i => i.Namespace).ThenBy(i => i.ExternalId).ThenBy(i => i.Id)
                .Select(i => new { i.Id, i.CompoundId, i.Namespace, i.ExternalId, i.MappingStatus, i.SourceDatasetId, i.RawSourceRecordId }).ToArray(),
            Compounds = input.Compounds.OrderBy(c => c.Id)
                .Select(c => new { c.Id, c.DisplayLabel, c.OriginalStructure, c.StructureFormat, c.InChIKey, c.DataClassification }).ToArray(),
            Targets = input.Targets.OrderBy(t => t.Id)
                .Select(t => new { t.Id, t.Key, t.ProteinAccession, t.AccessionNamespace, t.Organism, t.ConstructDescription, t.ConstructReference, t.DataClassification }).ToArray(),
            Batches = input.ImportBatches.OrderBy(b => b.Id).Select(b => new
            {
                b.Id, b.SourceDatasetId, b.ResearchProgramId, b.DiscoveryCycleId, b.Kind, b.SourceFileSha256,
                b.SourceFileName, b.SourceFileSizeBytes, b.MappingVersion, b.Status,
            }).ToArray(),
            Datasets = input.SourceDatasets.OrderBy(d => d.Id).Select(d => new
            {
                d.Id, d.Key, d.PublishedIdentifier, d.SourceVersion, d.License, d.Attribution, d.DataClassification,
            }).ToArray(),
            RawRecords = input.RawRecords.OrderBy(r => r.Id)
                .Select(r => new { r.Id, r.ImportBatchId, r.SheetName, r.RowNumber, r.ColumnRange, r.RawContentSha256, r.ParseStatus }).ToArray(),
            ExcludedEvidence = input.ExcludedEvidence.OrderBy(e => e.RecordType, StringComparer.Ordinal).ThenBy(e => e.RecordId)
                .Select(e => new { e.RecordType, e.RecordId, e.CompoundId, e.RawSourceRecordId, e.ReasonCode, e.Explanation }).ToArray(),
        };
        return JsonSerializer.Serialize(snapshot, SnapshotJsonOptions);
    }

    private static ValidationRun CreateValidationRun(
        Guid id,
        ReconciliationRequest request,
        ReconciliationInput input,
        string snapshot,
        IReadOnlyList<ScientificValidationFinding> allFindings,
        IReadOnlyList<ValidationFinding> persistedFindings,
        DateTimeOffset startedAt,
        DateTimeOffset completedAt)
    {
        var findings = persistedFindings;
        return new ValidationRun
        {
            Id = id,
            ResearchProgramId = input.Program.Id,
            EvaluationPlanId = input.Plan.Id,
            EngineVersion = ScientificValidationEngine.EngineVersion,
            RuleSetVersion = request.RuleSetVersion,
            InputHash = EvidenceHash.Sha256Hex(snapshot),
            InputReferencesJson = snapshot,
            OverallOutcome = OverallOutcome(findings),
            PassedCount = findings.Count(f => f.Outcome == ValidationOutcome.Passed),
            WarningCount = findings.Count(f => f.Outcome == ValidationOutcome.Warning),
            BlockedCount = findings.Count(f => f.Outcome == ValidationOutcome.Blocked),
            ReviewRequiredCount = findings.Count(f => f.Outcome == ValidationOutcome.ReviewRequired),
            NotApplicableCount = findings.Count(f => f.Outcome == ValidationOutcome.NotApplicable),
            StartedAt = startedAt,
            CompletedAt = completedAt,
            DataClassification = request.DataClassification,
        };
    }

    private static string FindingKey(Guid resultId, ScientificValidationFinding finding, int index) =>
        EvidenceHash.Sha256Hex(string.Join('|', resultId.ToString("D"), finding.RuleCode, finding.RuleVersion,
            finding.Outcome.ToString(), finding.Message, index.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    private static ValidationOutcome? OverallOutcome(IReadOnlyList<ValidationFinding> findings)
    {
        if (findings.Any(f => f.Outcome == ValidationOutcome.Blocked)) return ValidationOutcome.Blocked;
        if (findings.Any(f => f.Outcome == ValidationOutcome.ReviewRequired)) return ValidationOutcome.ReviewRequired;
        if (findings.Any(f => f.Outcome == ValidationOutcome.Warning)) return ValidationOutcome.Warning;
        return findings.Count > 0 ? ValidationOutcome.Passed : null;
    }

    private static EligibilityStatus OverallEligibility(ReconciliationCandidate candidate) =>
        new[] { candidate.AbsoluteErrorEligibility.Status, candidate.RankingEligibility.Status,
            candidate.ExperimentalOutcomeEligibility.Status, candidate.ProspectiveEligibility.Status }
            .All(status => status == EligibilityStatus.Ineligible) ? EligibilityStatus.Ineligible
            : new[] { candidate.AbsoluteErrorEligibility.Status, candidate.RankingEligibility.Status,
                candidate.ExperimentalOutcomeEligibility.Status, candidate.ProspectiveEligibility.Status }
                .Any(status => status == EligibilityStatus.Eligible) ? EligibilityStatus.Eligible
            : EligibilityStatus.Unknown;

    private static ReconciliationSummary SummaryFromRun(ReconciliationRun run) => new(
        run.PredictionRecordCount, run.NominationCount, run.ExperimentalObservationCount, run.RawOnlyRecordCount,
        run.MatchedCandidatePairCount + run.AmbiguousCandidatePairCount + run.IncompatibleCandidatePairCount
            + run.ReviewRequiredCandidatePairCount,
        run.MatchedCandidatePairCount, run.UnmatchedPredictionCount, run.UnmatchedNominationCount,
        run.UnmatchedExperimentalObservationCount, run.AmbiguousCandidatePairCount, run.IncompatibleCandidatePairCount,
        run.ReviewRequiredCandidatePairCount, run.ExcludedRecordCount, run.AbsoluteErrorEligiblePairCount,
        run.RankingEligiblePairCount, run.ExperimentalOutcomeEligiblePairCount, run.ProspectiveEligiblePairCount);

    private static ReconciliationRunSummary ToSummary(ReconciliationRun run, int planVersion, Guid? duplicateOf) =>
        new(run.Id, run.ResearchProgramId, run.DiscoveryCycleId, run.EvaluationPlanId, planVersion,
            run.ValidationRunId, run.PredictionBatchId, run.ModelVersionId, run.ExperimentalImportBatchId,
            run.Workflow, run.DataClassification, run.EngineVersion, run.PolicyVersion, run.RuleSetVersion,
            run.InputHash, duplicateOf.HasValue, duplicateOf, SummaryFromRun(run), run.StartedAt, run.CompletedAt);

    private static ReconciliationResultDetails ToDetails(ReconciliationResult result) =>
        new(result.Id, result.ReconciliationRunId!.Value, result.EvaluationPlanId, result.RuleSetVersion,
            result.MatchState, result.ValidationOutcome, result.CompoundId, result.PredictionRecordId,
            result.CompoundNominationId, result.ExperimentalResultId, result.RawSourceRecordId,
            result.ReasonCode, result.Reason, result.AbsoluteErrorEligibility, result.RankingEligibility,
            result.ExperimentalOutcomeEligibility, result.ProspectiveEligibility, result.EligibilityDetailsJson,
            result.ValidationFindingIdsJson, result.DerivedComparisonJson, result.DataClassification, result.CreatedAt);

    private static async Task<Dictionary<Guid, Guid?>> FindPriorDuplicatesAsync(
        MoleculeBridgeDbContext context,
        IReadOnlyList<ReconciliationRun> runs,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Guid?>();
        foreach (var run in runs)
        {
            result[run.Id] = await context.ReconciliationRuns.AsNoTracking()
                .Where(other => other.InputHash == run.InputHash && other.CompletedAt < run.CompletedAt)
                .OrderBy(other => other.CompletedAt).Select(other => (Guid?)other.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return result;
    }

    private static void ValidateRequest(ReconciliationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.IsDefined(request.Workflow) || !Enum.IsDefined(request.DataClassification)
            || !Enum.IsDefined(request.RevisionSelectionPolicy))
            throw new ArgumentException("The request contains an unsupported workflow, classification or revision policy.");
        if (request.RuleSetVersion != ScientificValidationEngine.RuleSetVersion)
            throw new ArgumentException($"Unsupported scientific rule-set version. Expected '{ScientificValidationEngine.RuleSetVersion}'.");
        if (request.PolicyVersion != ReconciliationPolicy.CurrentVersion)
            throw new ArgumentException($"Unsupported reconciliation policy version. Expected '{ReconciliationPolicy.CurrentVersion}'.");
        if (request.ResearchProgramId == Guid.Empty || request.DiscoveryCycleId == Guid.Empty || request.EvaluationPlanId == Guid.Empty)
            throw new ArgumentException("Research program, discovery cycle and exact evaluation plan identifiers are required.");
        ValidateDistinctIds(request.PredictionRecordIds, "prediction");
        ValidateDistinctIds(request.NominationIds, "nomination");
        ValidateDistinctIds(request.ExperimentalResultIds, "experimental result");
        var hasExperimentalBatch = request.ExperimentalImportBatchId.HasValue;
        var hasExperimentalRecords = request.ExperimentalResultIds.Count > 0;
        if (hasExperimentalBatch == hasExperimentalRecords)
            throw new ArgumentException("Select exactly one experimental import batch or an explicit experimental-result cohort.");

        if (request.Workflow == ReconciliationWorkflow.PredictionToExperiment)
        {
            if (request.NominationIds.Count > 0 || request.PredictionBatchId.HasValue == (request.PredictionRecordIds.Count > 0))
                throw new ArgumentException("Select exactly one prediction batch or explicit prediction-record cohort; nomination inputs are not allowed in this workflow.");
            if (request.RevisionSelectionPolicy == RevisionSelectionPolicy.ExplicitRecords && request.PredictionRecordIds.Count == 0)
                throw new ArgumentException("ExplicitRecords requires explicitly selected prediction revisions.");
        }
        else
        {
            if (request.NominationIds.Count == 0 || request.PredictionBatchId.HasValue
                || request.PredictionRecordIds.Count > 0 || request.ModelVersionId.HasValue)
                throw new ArgumentException("Nomination reconciliation requires nomination identifiers and cannot include prediction or model inputs.");
        }

        if (request.RevisionSelectionPolicy == RevisionSelectionPolicy.ExplicitRecords
            && request.ExperimentalResultIds.Count == 0)
            throw new ArgumentException("ExplicitRecords requires explicitly selected experimental-result revisions.");
    }

    private static void ValidateDistinctIds(IReadOnlyList<Guid> ids, string recordName)
    {
        if (ids.Any(id => id == Guid.Empty) || ids.Distinct().Count() != ids.Count)
            throw new ArgumentException($"Selected {recordName} identifiers must be non-empty and unique.");
    }

    private static void ValidatePage(int offset, int pageSize)
    {
        if (offset < 0 || pageSize is < 1 or > MaximumPageSize)
            throw new ArgumentOutOfRangeException(nameof(pageSize), $"Offset must be nonnegative and page size must be from 1 to {MaximumPageSize}.");
    }

    private static void EnsureSelectedCount(int found, int requested, string entityName)
    {
        if (found != requested)
            throw new ArgumentException($"One or more selected {entityName} identifiers do not exist.");
    }
}
