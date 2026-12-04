using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Infrastructure.Validation;

public sealed class ScientificValidationService(
    IDbContextFactory<MoleculeBridgeDbContext> contextFactory,
    IScientificValidationEngine engine) : IScientificValidationService
{
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyList<ValidationRuleDescriptor>> GetRulesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(engine.GetRules());
    }

    public async Task<ScientificValidationPreview> PreviewAsync(
        ScientificValidationRequest request,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var loaded = await LoadContextAsync(context, request, cancellationToken);
        var result = engine.Validate(loaded.ValidationContext);
        var snapshot = BuildInputSnapshot(loaded.ValidationContext);
        return new ScientificValidationPreview(DateTimeOffset.UtcNow, EvidenceHash.Sha256Hex(snapshot), result);
    }

    public async Task<ScientificValidationRunSummary> RunAsync(
        ScientificValidationRequest request,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var loaded = await LoadContextAsync(context, request, cancellationToken);
        var result = engine.Validate(loaded.ValidationContext);
        var completedAt = DateTimeOffset.UtcNow;
        var snapshot = BuildInputSnapshot(loaded.ValidationContext);
        var run = new ValidationRun
        {
            Id = Guid.NewGuid(),
            ResearchProgramId = request.ResearchProgramId,
            ImportBatchId = request.ImportBatchId,
            EvaluationPlanId = loaded.ValidationContext.EvaluationPlan?.Id,
            EngineVersion = ScientificValidationEngine.EngineVersion,
            RuleSetVersion = ScientificValidationEngine.RuleSetVersion,
            InputHash = EvidenceHash.Sha256Hex(snapshot),
            InputReferencesJson = snapshot,
            OverallOutcome = result.OverallOutcome,
            PassedCount = result.PassedCount,
            WarningCount = result.WarningCount,
            BlockedCount = result.BlockedCount,
            ReviewRequiredCount = result.ReviewRequiredCount,
            NotApplicableCount = result.NotApplicableCount,
            StartedAt = loaded.ValidationContext.StartedAt,
            CompletedAt = completedAt,
            DataClassification = request.DataClassification,
        };

        var persistedFindings = result.Findings.Select((finding, index) => new ValidationFinding
        {
            Id = Guid.NewGuid(),
            ValidationRunId = run.Id,
            EvaluationPlanId = finding.EvaluationPlanId ?? run.EvaluationPlanId,
            ImportBatchId = finding.ImportBatchId ?? run.ImportBatchId,
            RawSourceRecordId = finding.RawSourceRecordId,
            CompoundId = finding.CompoundId,
            CompoundNominationId = finding.CompoundNominationId,
            PredictionRecordId = finding.PredictionRecordId,
            ExperimentalResultId = finding.ExperimentalResultId,
            ScientificTargetId = finding.ScientificTargetId,
            ModelVersionId = finding.ModelVersionId,
            ReconciliationResultId = finding.ReconciliationResultId,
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
            EvidenceReferencesJson = JsonSerializer.Serialize(finding.Evidence, SnapshotJsonOptions),
            FindingKey = EvidenceHash.Sha256Hex(string.Join('|', run.Id, index, finding.RuleCode, finding.RuleVersion,
                finding.Outcome, finding.Message, string.Join(',', finding.Evidence.Select(e => $"{e.RecordType}:{e.RecordId:D}")))),
            CreatedAt = completedAt,
        }).ToArray();

        context.ValidationRuns.Add(run);
        context.ValidationFindings.AddRange(persistedFindings);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToSummary(run);
    }

    public async Task<ScientificValidationRunSummary?> GetRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var run = await context.ValidationRuns.AsNoTracking().SingleOrDefaultAsync(r => r.Id == runId, cancellationToken);
        return run is null ? null : ToSummary(run);
    }

    public async Task<IReadOnlyList<ValidationFindingDetails>> GetFindingsAsync(
        ValidationFindingQuery query,
        CancellationToken cancellationToken)
    {
        if (query.Take is < 1 or > 200)
        {
            throw new ArgumentOutOfRangeException(nameof(query.Take), "The findings page size must be from 1 to 200.");
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var findings = FilterFindings(context.ValidationFindings.AsNoTracking(), query)
            .OrderByDescending(f => f.CreatedAt)
            .ThenBy(f => f.Id)
            .Take(query.Take)
            .ToArrayAsync(cancellationToken);
        var results = await findings;
        return results.Select(f => ToDetails(f,
            f.ValidationRun?.DataClassification
            ?? f.ImportBatch?.SourceDataset?.DataClassification)).ToArray();
    }

    public async Task<ValidationFindingDetails?> GetFindingAsync(Guid findingId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var finding = await context.ValidationFindings.AsNoTracking()
            .Include(f => f.ValidationRun)
            .Include(f => f.ImportBatch).ThenInclude(b => b!.SourceDataset)
            .SingleOrDefaultAsync(f => f.Id == findingId, cancellationToken);
        return finding is null
            ? null
            : ToDetails(finding, finding.ValidationRun?.DataClassification ?? finding.ImportBatch?.SourceDataset?.DataClassification);
    }

    private static IQueryable<ValidationFinding> FilterFindings(IQueryable<ValidationFinding> findings, ValidationFindingQuery query)
    {
        if (query.ResearchProgramId is { } programId)
        {
            findings = findings.Where(f =>
                f.ValidationRun != null && f.ValidationRun.ResearchProgramId == programId
                || f.EvaluationPlan != null && f.EvaluationPlan.ResearchProgramId == programId
                || f.ImportBatch != null && f.ImportBatch.ResearchProgramId == programId);
        }

        if (query.ImportBatchId is { } batchId)
        {
            findings = findings.Where(f =>
                f.ImportBatchId == batchId
                || f.ValidationRun != null && f.ValidationRun.ImportBatchId == batchId);
        }

        if (query.ValidationRunId is { } runId)
        {
            findings = findings.Where(f => f.ValidationRunId == runId);
        }

        if (!string.IsNullOrWhiteSpace(query.RuleCode))
        {
            findings = findings.Where(f => f.RuleCode == query.RuleCode);
        }

        if (query.Severity is { } severity)
        {
            findings = findings.Where(f => f.Severity == severity);
        }

        if (query.Outcome is { } outcome)
        {
            findings = findings.Where(f => f.Outcome == outcome);
        }

        if (query.DataClassification is { } classification)
        {
            findings = findings.Where(f =>
                f.ValidationRun != null && f.ValidationRun.DataClassification == classification
                || f.ValidationRun == null && f.ImportBatch != null
                    && f.ImportBatch.SourceDataset != null
                    && f.ImportBatch.SourceDataset.DataClassification == classification);
        }

        return findings
            .Include(f => f.ValidationRun)
            .Include(f => f.ImportBatch).ThenInclude(b => b!.SourceDataset);
    }

    private static async Task<LoadedValidationContext> LoadContextAsync(
        MoleculeBridgeDbContext context,
        ScientificValidationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ResearchProgramId is null && request.ImportBatchId is null)
        {
            throw new ArgumentException("Select a research program, source import batch, or both.");
        }
        if (!Enum.IsDefined(request.DataClassification))
        {
            throw new ArgumentOutOfRangeException(nameof(request.DataClassification));
        }

        var startedAt = DateTimeOffset.UtcNow;
        var program = request.ResearchProgramId is { } programId
            ? await context.ResearchPrograms.AsNoTracking().SingleOrDefaultAsync(p => p.Id == programId, cancellationToken)
            : null;
        if (request.ResearchProgramId is not null && program is null)
        {
            throw new ArgumentException("The selected research program does not exist.", nameof(request.ResearchProgramId));
        }

        var importBatch = request.ImportBatchId is { } importBatchId
            ? await context.ImportBatches.AsNoTracking().Include(b => b.SourceDataset)
                .SingleOrDefaultAsync(b => b.Id == importBatchId, cancellationToken)
            : null;
        if (request.ImportBatchId is not null && importBatch is null)
        {
            throw new ArgumentException("The selected source import batch does not exist.", nameof(request.ImportBatchId));
        }

        var plan = request.EvaluationPlanId is { } planId
            ? await context.EvaluationPlans.AsNoTracking().SingleOrDefaultAsync(p => p.Id == planId, cancellationToken)
            : null;
        if (request.EvaluationPlanId is not null && plan is null)
        {
            throw new ArgumentException("The selected evaluation plan does not exist.", nameof(request.EvaluationPlanId));
        }

        if (plan is not null && program is not null && plan.ResearchProgramId != program.Id)
        {
            throw new ArgumentException("The evaluation plan belongs to a different research program.", nameof(request.EvaluationPlanId));
        }

        if (plan is not null && importBatch?.ResearchProgramId is { } batchProgramId && plan.ResearchProgramId != batchProgramId)
        {
            throw new ArgumentException("The evaluation plan belongs to a different program than the import batch.", nameof(request.EvaluationPlanId));
        }

        IQueryable<PredictionRecord> predictionsQuery = context.PredictionRecords.AsNoTracking()
            .Include(p => p.PredictionBatch).ThenInclude(b => b!.ModelVersion).ThenInclude(m => m!.ModelProvider)
            .Include(p => p.PredictionBatch).ThenInclude(b => b!.ImportBatch).ThenInclude(b => b!.SourceDataset)
            .Include(p => p.Compound)
            .Include(p => p.ScientificTarget)
            .Include(p => p.RawSourceRecord).ThenInclude(r => r!.ImportBatch).ThenInclude(b => b!.SourceDataset);
        var allPredictionsQuery = predictionsQuery;
        if (request.ResearchProgramId is { } selectedProgramId)
        {
            predictionsQuery = predictionsQuery.Where(p => p.PredictionBatch!.ResearchProgramId == selectedProgramId);
        }

        if (request.ImportBatchId is { } selectedBatchId)
        {
            predictionsQuery = predictionsQuery.Where(p =>
                p.PredictionBatch!.ImportBatchId == selectedBatchId || p.RawSourceRecord!.ImportBatchId == selectedBatchId);
        }

        var predictions = await predictionsQuery.ToListAsync(cancellationToken);

        IQueryable<CompoundNomination> nominationsQuery = context.CompoundNominations.AsNoTracking()
            .Include(n => n.Compound)
            .Include(n => n.ResearchProgram)
            .Include(n => n.DiscoveryCycle)
            .Include(n => n.RawSourceRecord).ThenInclude(r => r!.ImportBatch).ThenInclude(b => b!.SourceDataset);
        var allNominationsQuery = nominationsQuery;
        if (request.ResearchProgramId is { } nominationProgramId)
        {
            nominationsQuery = nominationsQuery.Where(n => n.ResearchProgramId == nominationProgramId);
        }

        if (request.ImportBatchId is { } nominationBatchId)
        {
            nominationsQuery = nominationsQuery.Where(n => n.RawSourceRecord!.ImportBatchId == nominationBatchId);
        }

        var nominations = await nominationsQuery.ToListAsync(cancellationToken);

        IQueryable<ExperimentalResult> experimentsQuery = context.ExperimentalResults.AsNoTracking()
            .Include(e => e.AssayDefinition)
            .Include(e => e.Compound)
            .Include(e => e.ScientificTarget)
            .Include(e => e.ResearchProgram)
            .Include(e => e.DiscoveryCycle)
            .Include(e => e.ImportBatch).ThenInclude(b => b!.SourceDataset)
            .Include(e => e.RawSourceRecord).ThenInclude(r => r!.ImportBatch).ThenInclude(b => b!.SourceDataset);
        var allExperimentsQuery = experimentsQuery;
        if (request.ResearchProgramId is { } experimentProgramId)
        {
            experimentsQuery = experimentsQuery.Where(e => e.ResearchProgramId == experimentProgramId);
        }

        if (request.ImportBatchId is { } experimentBatchId)
        {
            experimentsQuery = experimentsQuery.Where(e =>
                e.ImportBatchId == experimentBatchId || e.RawSourceRecord!.ImportBatchId == experimentBatchId);
        }

        var experiments = await experimentsQuery.ToListAsync(cancellationToken);

        var predictionMap = predictions.ToDictionary(p => p.Id);
        var nominationMap = nominations.ToDictionary(n => n.Id);
        var experimentMap = experiments.ToDictionary(e => e.Id);
        IQueryable<ReconciliationResult> reconciliationsQuery = context.ReconciliationResults.AsNoTracking()
            .Include(r => r.EvaluationPlan);
        if (request.EvaluationPlanId is { } selectedPlanId)
        {
            reconciliationsQuery = reconciliationsQuery.Where(r => r.EvaluationPlanId == selectedPlanId);
        }
        else if (request.ResearchProgramId is { } reconciliationProgramId)
        {
            reconciliationsQuery = reconciliationsQuery.Where(r => r.EvaluationPlan!.ResearchProgramId == reconciliationProgramId);
        }
        else
        {
            var predictionIds = predictionMap.Keys.ToArray();
            var experimentIds = experimentMap.Keys.ToArray();
            var nominationIds = nominationMap.Keys.ToArray();
            reconciliationsQuery = reconciliationsQuery.Where(r =>
                r.PredictionRecordId.HasValue && predictionIds.Contains(r.PredictionRecordId.Value)
                || r.ExperimentalResultId.HasValue && experimentIds.Contains(r.ExperimentalResultId.Value)
                || r.CompoundNominationId.HasValue && nominationIds.Contains(r.CompoundNominationId.Value));
        }

        var scopedReconciliations = (await reconciliationsQuery.ToListAsync(cancellationToken))
            .Where(r => request.ImportBatchId is null
                || r.PredictionRecordId is { } predictionId && predictionMap.ContainsKey(predictionId)
                || r.ExperimentalResultId is { } resultId && experimentMap.ContainsKey(resultId)
                || r.CompoundNominationId is { } nominationId && nominationMap.ContainsKey(nominationId))
            .ToArray();

        // Follow existing associations, including out-of-scope partners, so filtering cannot hide mixed evidence.
        var linkedPredictionIds = scopedReconciliations.Where(r => r.PredictionRecordId.HasValue)
            .Select(r => r.PredictionRecordId!.Value).Where(id => !predictionMap.ContainsKey(id)).ToArray();
        var linkedExperimentIds = scopedReconciliations.Where(r => r.ExperimentalResultId.HasValue)
            .Select(r => r.ExperimentalResultId!.Value).Where(id => !experimentMap.ContainsKey(id)).ToArray();
        var linkedNominationIds = scopedReconciliations.Where(r => r.CompoundNominationId.HasValue)
            .Select(r => r.CompoundNominationId!.Value).Where(id => !nominationMap.ContainsKey(id)).ToArray();
        predictions.AddRange(await allPredictionsQuery.Where(p => linkedPredictionIds.Contains(p.Id)).ToListAsync(cancellationToken));
        experiments.AddRange(await allExperimentsQuery.Where(e => linkedExperimentIds.Contains(e.Id)).ToListAsync(cancellationToken));
        nominations.AddRange(await allNominationsQuery.Where(n => linkedNominationIds.Contains(n.Id)).ToListAsync(cancellationToken));
        predictionMap = predictions.ToDictionary(p => p.Id);
        experimentMap = experiments.ToDictionary(e => e.Id);
        nominationMap = nominations.ToDictionary(n => n.Id);

        var reconciliations = scopedReconciliations.Select(r => new ReconciliationValidationEvidence(
                r,
                r.EvaluationPlan,
                r.CompoundNominationId is { } nominationId && nominationMap.TryGetValue(nominationId, out var nomination)
                    ? ToNominationEvidence(nomination)
                    : null,
                r.PredictionRecordId is { } predictionId && predictionMap.TryGetValue(predictionId, out var prediction)
                    ? ToPredictionEvidence(prediction)
                    : null,
                r.ExperimentalResultId is { } experimentId && experimentMap.TryGetValue(experimentId, out var experiment)
                    ? ToExperimentEvidence(experiment)
                    : null))
            .ToArray();

        var predictionEvidence = predictions.Select(ToPredictionEvidence).ToArray();
        var nominationEvidence = nominations.Select(ToNominationEvidence).ToArray();
        var experimentEvidence = experiments.Select(ToExperimentEvidence).ToArray();
        var compoundIds = predictionEvidence.Select(p => p.Record.CompoundId)
            .Concat(nominationEvidence.Select(n => n.Record.CompoundId))
            .Concat(experimentEvidence.Select(e => e.Record.CompoundId))
            .Distinct().ToArray();
        var compoundIdentifiers = await context.CompoundIdentifiers.AsNoTracking()
            .Where(i => compoundIds.Contains(i.CompoundId))
            .ToListAsync(cancellationToken);

        var relatedBatchIds = predictionEvidence.SelectMany(p => new[] { p.Batch?.ImportBatchId, p.RawSourceRecord?.ImportBatchId })
            .Concat(nominationEvidence.SelectMany(n => new[] { n.RawSourceRecord?.ImportBatchId }))
            .Concat(experimentEvidence.SelectMany(e => new[] { e.Record.ImportBatchId, e.RawSourceRecord?.ImportBatchId }))
            .Append(request.ImportBatchId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct().ToArray();
        List<ImportBatch> batches = relatedBatchIds.Length == 0
            ? []
            : await context.ImportBatches.AsNoTracking().Include(b => b.SourceDataset)
                .Where(b => relatedBatchIds.Contains(b.Id)).ToListAsync(cancellationToken);
        List<RawSourceRecord> rawRecords = relatedBatchIds.Length == 0
            ? []
            : await context.RawSourceRecords.AsNoTracking()
                .Where(r => relatedBatchIds.Contains(r.ImportBatchId)).ToListAsync(cancellationToken);
        var sourceDatasets = batches.Where(b => b.SourceDataset is not null).Select(b => b.SourceDataset!).DistinctBy(d => d.Id).ToArray();

        var cycleIds = predictionEvidence.Select(p => p.Batch?.DiscoveryCycleId)
            .Concat(nominationEvidence.Select(n => (Guid?)n.Record.DiscoveryCycleId))
            .Concat(experimentEvidence.Select(e => (Guid?)e.Record.DiscoveryCycleId))
            .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var cycles = await context.DiscoveryCycles.AsNoTracking()
            .Where(c => cycleIds.Contains(c.Id)).ToListAsync(cancellationToken);

        var targetIds = predictionEvidence.Where(p => p.Target is not null).Select(p => p.Target!.Id)
            .Concat(experimentEvidence.Where(e => e.Target is not null).Select(e => e.Target!.Id))
            .Concat(experimentEvidence.Where(e => e.Assay?.ScientificTargetId is not null).Select(e => e.Assay!.ScientificTargetId!.Value))
            .Concat(program is null ? [] : program.PrimaryTargetId is { } primaryTargetId ? [primaryTargetId] : [])
            .Distinct().ToArray();
        var programIds = predictionEvidence.Select(p => p.Record.PredictionBatch?.ResearchProgramId)
            .Concat(nominationEvidence.Select(n => (Guid?)n.Record.ResearchProgramId))
            .Concat(experimentEvidence.Select(e => (Guid?)e.Record.ResearchProgramId))
            .Concat(reconciliations.Where(r => r.Plan is not null).Select(r => (Guid?)r.Plan!.ResearchProgramId))
            .Concat(cycles.Select(c => (Guid?)c.ResearchProgramId))
            .Concat(batches.Select(b => b.ResearchProgramId))
            .Append(request.ResearchProgramId)
            .Append(importBatch?.ResearchProgramId)
            .Append(plan?.ResearchProgramId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct().ToArray();
        List<ResearchProgram> programs = programIds.Length == 0
            ? []
            : await context.ResearchPrograms.AsNoTracking().Where(p => programIds.Contains(p.Id)).ToListAsync(cancellationToken);
        List<ScientificTarget> targets = targetIds.Length == 0
            ? []
            : await context.ScientificTargets.AsNoTracking().Where(t => targetIds.Contains(t.Id)).ToListAsync(cancellationToken);
        List<Compound> compounds = compoundIds.Length == 0
            ? []
            : await context.Compounds.AsNoTracking().Where(c => compoundIds.Contains(c.Id)).ToListAsync(cancellationToken);
        var validationContext = new ScientificValidationContext(
            request.DataClassification,
            startedAt,
            programs,
            cycles,
            batches,
            sourceDatasets,
            compounds,
            compoundIdentifiers,
            targets,
            nominationEvidence,
            predictionEvidence,
            experimentEvidence,
            reconciliations,
            rawRecords,
            plan,
            request.ResearchProgramId,
            request.ImportBatchId);

        return new LoadedValidationContext(validationContext);
    }

    private static PredictionValidationEvidence ToPredictionEvidence(PredictionRecord record) =>
        new(record, record.PredictionBatch, record.PredictionBatch?.ModelVersion,
            record.PredictionBatch?.ModelVersion?.ModelProvider, record.Compound, record.ScientificTarget,
            record.RawSourceRecord, record.PredictionBatch?.ImportBatch ?? record.RawSourceRecord?.ImportBatch);

    private static NominationValidationEvidence ToNominationEvidence(CompoundNomination record) =>
        new(record, record.Compound, record.ResearchProgram, record.DiscoveryCycle,
            record.RawSourceRecord, record.RawSourceRecord?.ImportBatch);

    private static ExperimentalValidationEvidence ToExperimentEvidence(ExperimentalResult record) =>
        new(record, record.AssayDefinition, record.Compound, record.ScientificTarget,
            record.RawSourceRecord, record.ImportBatch ?? record.RawSourceRecord?.ImportBatch);

    private static string BuildInputSnapshot(ScientificValidationContext context)
    {
        var snapshot = new
        {
            context.RequestedClassification,
            context.ResearchProgramId,
            context.ImportBatchId,
            EvaluationPlan = context.EvaluationPlan is null ? null : new
            {
                context.EvaluationPlan.Id,
                context.EvaluationPlan.PlanKey,
                context.EvaluationPlan.Version,
                context.EvaluationPlan.Status,
                context.EvaluationPlan.Endpoint,
                context.EvaluationPlan.AssayContext,
                context.EvaluationPlan.ReplicatePolicy,
                context.EvaluationPlan.FrozenAt,
            },
            AssociatedPlans = context.Reconciliations.Where(r => r.Plan is not null).Select(r => r.Plan!)
                .DistinctBy(p => p.Id).OrderBy(p => p.Id)
                .Select(p => new { p.Id, p.ResearchProgramId, p.Version, p.Endpoint, p.AssayContext, p.ReplicatePolicy, p.Status, p.FrozenAt }),
            Programs = context.Programs.OrderBy(p => p.Id).Select(p => new { p.Id, p.DataClassification, p.PrimaryTargetId }),
            Cycles = context.Cycles.OrderBy(c => c.Id).Select(c => new { c.Id, c.ResearchProgramId, c.SourceRoundKey }),
            Batches = context.ImportBatches.OrderBy(b => b.Id).Select(b => new { b.Id, b.SourceDatasetId, b.SourceFileSha256, b.MappingVersion, b.Kind }),
            Datasets = context.SourceDatasets.OrderBy(d => d.Id).Select(d => new { d.Id, d.DataClassification, d.PublishedIdentifier, d.SourceVersion }),
            Compounds = context.Compounds.OrderBy(c => c.Id).Select(c => new { c.Id, c.DataClassification, c.OriginalStructure, c.StructureFormat, c.InChIKey }),
            Identifiers = context.CompoundIdentifiers.OrderBy(i => i.Id).Select(i => new { i.Id, i.CompoundId, i.Namespace, i.ExternalId, i.MappingStatus }),
            Targets = context.Targets.OrderBy(t => t.Id).Select(t => new { t.Id, t.DataClassification, t.ProteinAccession, t.AccessionNamespace, t.Organism, t.ConstructDescription, t.ConstructReference }),
            Nominations = context.Nominations.OrderBy(n => n.Record.Id).Select(n => new { n.Record.Id, n.Record.DataClassification, n.Record.ResearchProgramId, n.Record.DiscoveryCycleId, n.Record.CompoundId }),
            Predictions = context.Predictions.OrderBy(p => p.Record.Id).Select(p => new
            {
                p.Record.Id,
                p.Record.DataClassification,
                p.Record.CompoundId,
                p.Record.ScientificTargetId,
                p.Record.Endpoint,
                p.Record.AssayContext,
                p.Record.ScoreType,
                p.Record.PredictedValue,
                p.Record.Unit,
                p.Record.Qualifier,
                p.Record.PredictedAt,
                p.Record.RecordedAt,
                p.Record.RevisionNumber,
                p.Record.RevisionReason,
                p.Record.SupersedesPredictionId,
                ModelVersionId = p.ModelVersion?.Id,
                ModelName = p.ModelVersion?.ModelName,
                ModelVersion = p.ModelVersion?.Version,
                ModelScoreType = p.ModelVersion?.ScoreType,
                ModelScoreDirection = p.ModelVersion?.ScoreDirection,
                ModelClassification = p.ModelVersion?.DataClassification,
                ModelEndpoint = p.ModelVersion?.Endpoint,
                ModelUnit = p.ModelVersion?.ScoreUnit,
                ProviderId = p.ModelProvider?.Id,
                ProviderName = p.ModelProvider?.Name,
                ProviderClassification = p.ModelProvider?.DataClassification,
                BatchId = p.Batch?.Id,
                BatchProgramId = p.Batch?.ResearchProgramId,
                BatchCycleId = p.Batch?.DiscoveryCycleId,
                BatchClassification = p.Batch?.DataClassification,
                RawRowId = p.RawSourceRecord?.Id,
                RawRow = p.RawSourceRecord?.RowNumber,
                RawHash = p.RawSourceRecord?.RawContentSha256,
            }),
            Experiments = context.Experiments.OrderBy(e => e.Record.Id).Select(e => new
            {
                e.Record.Id,
                e.Record.DataClassification,
                e.Record.ResearchProgramId,
                e.Record.DiscoveryCycleId,
                e.Record.CompoundId,
                e.Record.ScientificTargetId,
                e.Record.OriginalValueText,
                e.Record.OriginalValue,
                e.Record.OriginalUnit,
                e.Record.Qualifier,
                e.Record.NormalizedValue,
                e.Record.NormalizedUnit,
                e.Record.NormalizationMethod,
                e.Record.OutcomeStatus,
                e.Record.MeasuredAt,
                e.Record.AvailableAt,
                e.Record.RecordedAt,
                e.Record.RevisionNumber,
                e.Record.ReplicateNumber,
                e.Record.ReplicateReference,
                e.Record.SupersedesResultId,
                AssayId = e.Assay?.Id,
                AssayMethod = e.Assay?.Method,
                AssayEndpoint = e.Assay?.Endpoint,
                AssayProtocol = e.Assay?.ProtocolVersion,
                AssayTarget = e.Assay?.ScientificTargetId,
                AssayClassification = e.Assay?.DataClassification,
                RawRowId = e.RawSourceRecord?.Id,
                RawRow = e.RawSourceRecord?.RowNumber,
                RawHash = e.RawSourceRecord?.RawContentSha256,
            }),
            Reconciliations = context.Reconciliations.OrderBy(r => r.Record.Id).Select(r => new { r.Record.Id, r.Record.DataClassification, r.Record.EvaluationPlanId, r.Record.CompoundNominationId, r.Record.PredictionRecordId, r.Record.ExperimentalResultId }),
            RawRecords = context.RawRecords.OrderBy(r => r.Id).Select(r => new { r.Id, r.ImportBatchId, r.SheetName, r.RowNumber, r.RawContentSha256, r.ParseStatus }),
        };

        return JsonSerializer.Serialize(snapshot, SnapshotJsonOptions);
    }

    private static ScientificValidationRunSummary ToSummary(ValidationRun run) =>
        new(run.Id, run.ResearchProgramId, run.ImportBatchId, run.EvaluationPlanId, run.DataClassification,
            run.EngineVersion, run.RuleSetVersion, run.InputHash, run.OverallOutcome,
            run.PassedCount, run.WarningCount, run.BlockedCount, run.ReviewRequiredCount, run.NotApplicableCount,
            run.StartedAt, run.CompletedAt);

    private static ValidationFindingDetails ToDetails(ValidationFinding finding, DataClassification? classification)
    {
        IReadOnlyList<ValidationEvidenceReference> evidence = [];
        if (!string.IsNullOrWhiteSpace(finding.EvidenceReferencesJson))
        {
            evidence = JsonSerializer.Deserialize<ValidationEvidenceReference[]>(finding.EvidenceReferencesJson, SnapshotJsonOptions) ?? [];
        }

        return new ValidationFindingDetails(finding.Id, finding.ValidationRunId, finding.EvaluationPlanId, finding.ImportBatchId,
            finding.RuleCode, finding.RuleName, finding.RuleVersion, finding.Severity, finding.Status, finding.Outcome,
            finding.Message, finding.ExpectedValue, finding.ActualValue, finding.RecommendedAction, evidence, finding.CreatedAt, classification);
    }

    private sealed record LoadedValidationContext(ScientificValidationContext ValidationContext);
}
