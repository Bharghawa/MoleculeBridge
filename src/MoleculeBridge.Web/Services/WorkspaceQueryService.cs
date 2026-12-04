using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Web.Services;

public sealed record ProgramOption(Guid Id, string Key, string Name, DataClassification DataClassification);

public sealed record CycleOption(Guid Id, string SourceRoundKey, string Name, int? SequenceNumber);

public sealed record PlanOption(Guid Id, string PlanKey, int Version, string Endpoint, EvaluationPlanStatus Status);

public sealed record PredictionBatchOption(
    Guid Id,
    string Label,
    string? ModelName,
    string? ModelVersion,
    int RecordCount,
    DateTimeOffset RecordedAt);

public sealed record NominationOption(
    Guid Id,
    string Compound,
    string Cycle,
    string? NominatedBy,
    NominationStatus Status,
    DataClassification DataClassification);

public sealed record ExperimentalResultOption(
    Guid Id,
    string Compound,
    string Endpoint,
    string? OriginalValueText,
    double? OriginalValue,
    string? OriginalUnit,
    MeasurementQualifier? Qualifier,
    ExperimentalOutcomeStatus OutcomeStatus,
    int? ReplicateNumber);

public sealed record ImportBatchOption(
    Guid Id,
    string FileName,
    string DatasetName,
    ImportKind Kind,
    ImportBatchStatus Status,
    DataClassification DataClassification,
    int RecordCount,
    DateTimeOffset StartedAt);

public sealed record DatasetOption(
    string Key,
    string Name,
    DataClassification DataClassification,
    string? PublishedIdentifier,
    string? SourceVersion,
    string? License,
    string? Attribution,
    int ImportCount);

public sealed record ModelRegistryItem(
    Guid Id,
    string Provider,
    string Name,
    string? Version,
    ScoreType ScoreType,
    ScoreDirection ScoreDirection,
    string? Endpoint,
    string? Unit,
    bool HasCompleteMetadata,
    DataClassification DataClassification);

public sealed record EvidenceGridRow(
    Guid RecordId,
    Guid? ImportBatchId,
    string RecordType,
    string Compound,
    string Context,
    string Value,
    string? Unit,
    string Status,
    string? Model,
    string Provenance,
    DataClassification DataClassification,
    DateTimeOffset RecordedAt);

public sealed record EvidencePage(int TotalResults, int Offset, int PageSize, IReadOnlyList<EvidenceGridRow> Results)
{
    public bool HasMore => Offset + Results.Count < TotalResults;
}

public sealed record RawRecordOption(
    int RowNumber,
    string? SheetName,
    string? ColumnRange,
    RawRecordParseStatus ParseStatus,
    string RawContentJson,
    string RawContentSha256);

public sealed record ValidationRunOption(
    Guid Id,
    Guid? ProgramId,
    Guid? ImportBatchId,
    string EngineVersion,
    ValidationOutcome? Outcome,
    int FindingCount,
    DateTimeOffset CompletedAt,
    DataClassification DataClassification);

public sealed record DashboardSnapshot(
    int ProgramCount,
    int CompoundCount,
    int NominationCount,
    int PredictionCount,
    int ExperimentalResultCount,
    int ModelVersionCount,
    int OpenFindingCount,
    int OpenScientificExceptionCount,
    int ReconciliationRunCount,
    int EvaluationRunCount,
    int CompletedEvaluationRunCount,
    Guid? LatestEvaluationRunId,
    string? LatestEvaluationModel,
    string? LatestEvaluationPlanJson,
    IReadOnlyList<ImportBatchOption> RecentImports);

public interface IWorkspaceQueryService
{
    Task<DashboardSnapshot> GetDashboardAsync(DataClassification? classification, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProgramOption>> GetProgramsAsync(DataClassification? classification, CancellationToken cancellationToken);
    Task<IReadOnlyList<CycleOption>> GetCyclesAsync(Guid programId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlanOption>> GetPlansAsync(Guid programId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PredictionBatchOption>> GetPredictionBatchesAsync(Guid programId, Guid cycleId, DataClassification classification, CancellationToken cancellationToken);
    Task<IReadOnlyList<NominationOption>> GetNominationsAsync(Guid programId, Guid cycleId, DataClassification classification, CancellationToken cancellationToken);
    Task<IReadOnlyList<ExperimentalResultOption>> GetExperimentalResultsAsync(Guid programId, Guid cycleId, Guid importBatchId, DataClassification classification, CancellationToken cancellationToken);
    Task<IReadOnlyList<ImportBatchOption>> GetImportBatchesAsync(Guid programId, Guid? cycleId, ImportKind kind, DataClassification classification, CancellationToken cancellationToken);
    Task<IReadOnlyList<ImportBatchOption>> GetRecentImportBatchesAsync(DataClassification? classification, CancellationToken cancellationToken);
    Task<IReadOnlyList<DatasetOption>> GetDatasetsAsync(DataClassification? classification, CancellationToken cancellationToken);
    Task<IReadOnlyList<ModelRegistryItem>> GetModelsAsync(DataClassification? classification, CancellationToken cancellationToken);
    Task<IReadOnlyList<EvidenceGridRow>> GetEvidenceRowsAsync(DataClassification? classification, string? search, int take, CancellationToken cancellationToken);
    Task<EvidencePage> GetEvidencePageAsync(DataClassification? classification, string? search, string? recordType, int offset, int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<RawRecordOption>> GetRawRecordsAsync(Guid importBatchId, int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<ValidationRunOption>> GetValidationRunsAsync(DataClassification? classification, int take, CancellationToken cancellationToken);
}

public sealed class WorkspaceQueryService(IDbContextFactory<MoleculeBridgeDbContext> contextFactory) : IWorkspaceQueryService
{
    public async Task<DashboardSnapshot> GetDashboardAsync(DataClassification? classification, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var programs = context.ResearchPrograms.AsNoTracking();
        var compounds = context.Compounds.AsNoTracking();
        var nominations = context.CompoundNominations.AsNoTracking();
        var predictions = context.PredictionRecords.AsNoTracking();
        var experiments = context.ExperimentalResults.AsNoTracking();
        var models = context.ModelVersions.AsNoTracking();
        var findings = context.ValidationFindings.AsNoTracking();
        var reconciliationRuns = context.ReconciliationRuns.AsNoTracking();
        var evaluationRuns = context.EvaluationRuns.AsNoTracking();
        IQueryable<ImportBatch> recentImportsQuery = context.ImportBatches.AsNoTracking().Include(batch => batch.SourceDataset);

        if (classification is { } selected)
        {
            programs = programs.Where(item => item.DataClassification == selected);
            compounds = compounds.Where(item => item.DataClassification == selected);
            nominations = nominations.Where(item => item.DataClassification == selected);
            predictions = predictions.Where(item => item.DataClassification == selected);
            experiments = experiments.Where(item => item.DataClassification == selected);
            models = models.Where(item => item.DataClassification == selected);
            findings = findings.Where(item =>
                item.ValidationRun != null && item.ValidationRun.DataClassification == selected
                || item.ValidationRun == null && item.ImportBatch != null
                    && item.ImportBatch.SourceDataset != null
                    && item.ImportBatch.SourceDataset.DataClassification == selected
                || item.ReconciliationResult != null && item.ReconciliationResult.DataClassification == selected
                || item.PredictionRecord != null && item.PredictionRecord.DataClassification == selected
                || item.ExperimentalResult != null && item.ExperimentalResult.DataClassification == selected
                || item.CompoundNomination != null && item.CompoundNomination.DataClassification == selected);
            reconciliationRuns = reconciliationRuns.Where(item => item.DataClassification == selected);
            evaluationRuns = evaluationRuns.Where(item => item.DataClassification == selected);
            recentImportsQuery = recentImportsQuery.Where(batch => batch.SourceDataset!.DataClassification == selected);
        }

        var recentImports = await recentImportsQuery
            .OrderByDescending(batch => batch.StartedAt)
            .ThenBy(batch => batch.Id)
            .Take(5)
            .Select(batch => new ImportBatchOption(
                batch.Id,
                batch.SourceFileName,
                batch.SourceDataset!.Name,
                batch.Kind,
                batch.Status,
                batch.SourceDataset.DataClassification,
                batch.MappedRecordCount ?? batch.AcceptedRowCount ?? batch.StagedRawRecordCount ?? 0,
                batch.StartedAt))
            .ToArrayAsync(cancellationToken);

        var completedEvaluations = evaluationRuns.Where(run => run.Status == EvaluationRunStatus.Completed
            && run.ReconciliationRunId != null && run.MetricsJson != null);
        var latest = await completedEvaluations.OrderByDescending(run => run.CreatedAt).ThenBy(run => run.Id)
            .Select(run => new
            {
                run.Id,
                Model = run.ReconciliationRun!.PredictionBatch == null
                    || run.ReconciliationRun.PredictionBatch.ModelVersion == null
                    ? null : run.ReconciliationRun.PredictionBatch.ModelVersion.ModelName,
                PlanJson = run.EvaluationPlan!.PlanJson,
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new DashboardSnapshot(
            await programs.CountAsync(cancellationToken),
            await compounds.CountAsync(cancellationToken),
            await nominations.CountAsync(cancellationToken),
            await predictions.CountAsync(cancellationToken),
            await experiments.CountAsync(cancellationToken),
            await models.CountAsync(cancellationToken),
            await findings.CountAsync(item => item.Status == FindingStatus.Open, cancellationToken),
            await findings.CountAsync(item => item.Status == FindingStatus.Open
                && item.Outcome != ValidationOutcome.Passed && item.Outcome != ValidationOutcome.NotApplicable
                && item.Severity != FindingSeverity.Information, cancellationToken),
            await reconciliationRuns.CountAsync(cancellationToken),
            await evaluationRuns.CountAsync(cancellationToken),
            await completedEvaluations.CountAsync(cancellationToken),
            latest?.Id,
            latest?.Model,
            latest?.PlanJson,
            recentImports);
    }

    public async Task<IReadOnlyList<ProgramOption>> GetProgramsAsync(
        DataClassification? classification,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.ResearchPrograms.AsNoTracking();
        if (classification is { } selected)
        {
            query = query.Where(program => program.DataClassification == selected);
        }

        return await query.OrderBy(program => program.Name)
            .Select(program => new ProgramOption(program.Id, program.Key, program.Name, program.DataClassification))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CycleOption>> GetCyclesAsync(Guid programId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.DiscoveryCycles.AsNoTracking()
            .Where(cycle => cycle.ResearchProgramId == programId)
            .OrderBy(cycle => cycle.SequenceNumber)
            .ThenBy(cycle => cycle.SourceRoundKey)
            .Select(cycle => new CycleOption(cycle.Id, cycle.SourceRoundKey, cycle.Name, cycle.SequenceNumber))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PlanOption>> GetPlansAsync(Guid programId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.EvaluationPlans.AsNoTracking()
            .Where(plan => plan.ResearchProgramId == programId)
            .OrderBy(plan => plan.PlanKey)
            .ThenBy(plan => plan.Version)
            .Select(plan => new PlanOption(plan.Id, plan.PlanKey, plan.Version, plan.Endpoint, plan.Status))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PredictionBatchOption>> GetPredictionBatchesAsync(
        Guid programId,
        Guid cycleId,
        DataClassification classification,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.PredictionBatches.AsNoTracking()
            .Where(batch => batch.ResearchProgramId == programId
                && batch.DiscoveryCycleId == cycleId
                && batch.DataClassification == classification)
            .Include(batch => batch.ModelVersion)
            .OrderByDescending(batch => batch.RecordedAt)
            .Select(batch => new PredictionBatchOption(
                batch.Id,
                batch.Label,
                batch.ModelVersion == null ? null : batch.ModelVersion.ModelName,
                batch.ModelVersion == null ? null : batch.ModelVersion.Version,
                batch.Records.Count,
                batch.RecordedAt))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NominationOption>> GetNominationsAsync(
        Guid programId,
        Guid cycleId,
        DataClassification classification,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.CompoundNominations.AsNoTracking()
            .Where(item => item.ResearchProgramId == programId
                && item.DiscoveryCycleId == cycleId
                && item.DataClassification == classification)
            .Include(item => item.Compound)
            .Include(item => item.DiscoveryCycle)
            .OrderBy(item => item.Compound!.DisplayLabel)
            .Select(item => new NominationOption(
                item.Id,
                item.Compound!.DisplayLabel,
                item.DiscoveryCycle!.Name,
                item.NominatedBy,
                item.Status,
                item.DataClassification))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ExperimentalResultOption>> GetExperimentalResultsAsync(
        Guid programId,
        Guid cycleId,
        Guid importBatchId,
        DataClassification classification,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.ExperimentalResults.AsNoTracking()
            .Where(item => item.ResearchProgramId == programId
                && item.DiscoveryCycleId == cycleId
                && item.ImportBatchId == importBatchId
                && item.DataClassification == classification)
            .Include(item => item.Compound)
            .Include(item => item.AssayDefinition)
            .OrderBy(item => item.Compound!.DisplayLabel)
            .ThenBy(item => item.ReplicateNumber)
            .ThenBy(item => item.Id)
            .Select(item => new ExperimentalResultOption(
                item.Id,
                item.Compound!.DisplayLabel,
                item.AssayDefinition!.Endpoint,
                item.OriginalValueText,
                item.OriginalValue,
                item.OriginalUnit,
                item.Qualifier,
                item.OutcomeStatus,
                item.ReplicateNumber))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ImportBatchOption>> GetImportBatchesAsync(
        Guid programId,
        Guid? cycleId,
        ImportKind kind,
        DataClassification classification,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.ImportBatches.AsNoTracking()
            .Where(batch => (batch.ResearchProgramId == programId
                    && (cycleId == null || batch.DiscoveryCycleId == cycleId)
                || context.ExperimentalResults.Any(result => result.ImportBatchId == batch.Id
                    && result.ResearchProgramId == programId && (cycleId == null || result.DiscoveryCycleId == cycleId)
                    && result.DataClassification == classification)
                || context.PredictionBatches.Any(prediction => prediction.ImportBatchId == batch.Id
                    && prediction.ResearchProgramId == programId && (cycleId == null || prediction.DiscoveryCycleId == cycleId)
                    && prediction.DataClassification == classification)
                || context.CompoundNominations.Any(nomination => nomination.RawSourceRecord != null
                    && nomination.RawSourceRecord.ImportBatchId == batch.Id
                    && nomination.ResearchProgramId == programId && (cycleId == null || nomination.DiscoveryCycleId == cycleId)
                    && nomination.DataClassification == classification))
                && batch.Kind == kind
                && batch.SourceDataset!.DataClassification == classification)
            .Include(batch => batch.SourceDataset)
            .OrderByDescending(batch => batch.StartedAt)
            .Select(batch => new ImportBatchOption(
                batch.Id,
                batch.SourceFileName,
                batch.SourceDataset!.Name,
                batch.Kind,
                batch.Status,
                batch.SourceDataset.DataClassification,
                batch.MappedRecordCount ?? batch.AcceptedRowCount ?? batch.StagedRawRecordCount ?? 0,
                batch.StartedAt))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ImportBatchOption>> GetRecentImportBatchesAsync(
        DataClassification? classification,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        IQueryable<ImportBatch> query = context.ImportBatches.AsNoTracking().Include(batch => batch.SourceDataset);
        if (classification is { } selected)
        {
            query = query.Where(batch => batch.SourceDataset!.DataClassification == selected);
        }

        return await query.OrderByDescending(batch => batch.StartedAt)
            .ThenBy(batch => batch.Id)
            .Take(100)
            .Select(batch => new ImportBatchOption(
                batch.Id,
                batch.SourceFileName,
                batch.SourceDataset!.Name,
                batch.Kind,
                batch.Status,
                batch.SourceDataset.DataClassification,
                batch.MappedRecordCount ?? batch.StagedRawRecordCount ?? 0,
                batch.StartedAt))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DatasetOption>> GetDatasetsAsync(
        DataClassification? classification,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.SourceDatasets.AsNoTracking();
        if (classification is { } selected)
        {
            query = query.Where(dataset => dataset.DataClassification == selected);
        }

        return await query.OrderBy(dataset => dataset.Name)
            .Select(dataset => new DatasetOption(
                dataset.Key,
                dataset.Name,
                dataset.DataClassification,
                dataset.PublishedIdentifier,
                dataset.SourceVersion,
                dataset.License,
                dataset.Attribution,
                dataset.ImportBatches.Count))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ModelRegistryItem>> GetModelsAsync(
        DataClassification? classification,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        IQueryable<ModelVersion> query = context.ModelVersions.AsNoTracking().Include(model => model.ModelProvider);
        if (classification is { } selected)
        {
            query = query.Where(model => model.DataClassification == selected);
        }

        return await query.OrderBy(model => model.ModelProvider!.Name)
            .ThenBy(model => model.ModelName)
            .ThenBy(model => model.Version)
            .Select(model => new ModelRegistryItem(
                model.Id,
                model.ModelProvider!.Name,
                model.ModelName,
                model.Version,
                model.ScoreType,
                model.ScoreDirection,
                model.Endpoint,
                model.ScoreUnit,
                model.HasCompleteMetadata,
                model.DataClassification))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<EvidenceGridRow>> GetEvidenceRowsAsync(
        DataClassification? classification,
        string? search,
        int take,
        CancellationToken cancellationToken)
    {
        var page = await GetEvidencePageAsync(classification, search, null, 0, Math.Clamp(take, 1, 200), cancellationToken);
        return page.Results;
    }

    public async Task<EvidencePage> GetEvidencePageAsync(
        DataClassification? classification,
        string? search,
        string? recordType,
        int offset,
        int take,
        CancellationToken cancellationToken)
    {
        if (offset < 0 || take is < 1 or > 200)
        {
            throw new ArgumentException("Evidence offset must be non-negative and page size must be between 1 and 200.");
        }
        if (recordType is not (null or "predictions" or "experiments" or "nominations"))
        {
            throw new ArgumentException("Unknown evidence record type.", nameof(recordType));
        }
        var boundedTake = Math.Clamp(take, 1, 200);
        var fetchCount = checked(offset + boundedTake);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var predictions = context.PredictionRecords.AsNoTracking()
            .Include(record => record.Compound)
            .Include(record => record.PredictionBatch).ThenInclude(batch => batch!.ModelVersion)
            .Include(record => record.RawSourceRecord).ThenInclude(raw => raw!.ImportBatch)
            .AsQueryable();
        if (classification is { } predictionClass)
        {
            predictions = predictions.Where(record => record.DataClassification == predictionClass);
        }
        if (recordType is not (null or "predictions"))
        {
            predictions = predictions.Where(record => false);
        }
        if (normalizedSearch is not null)
        {
            predictions = predictions.Where(record =>
                record.Compound!.DisplayLabel.Contains(normalizedSearch)
                || (record.Endpoint != null && record.Endpoint.Contains(normalizedSearch))
                || (record.SourcePredictionIdentifier != null && record.SourcePredictionIdentifier.Contains(normalizedSearch)));
        }

        var predictionRows = await predictions
            .OrderByDescending(record => record.RecordedAt)
            .ThenBy(record => record.Id)
            .Take(fetchCount)
            .Select(record => new EvidenceGridRow(
                record.Id,
                record.RawSourceRecord == null ? null : record.RawSourceRecord.ImportBatchId,
                record.Origin == PredictionOrigin.SyntheticFixture ? "Synthetic prediction" : "Prediction",
                record.Compound!.DisplayLabel,
                record.Endpoint ?? record.ScoreType.ToString(),
                record.OriginalValueText ?? (record.PredictedValue == null ? "N/A" : record.PredictedValue.Value.ToString("G", CultureInfo.InvariantCulture)),
                record.Unit,
                record.SupersedesPredictionId == null ? $"Revision {record.RevisionNumber}" : $"Revision {record.RevisionNumber}; supersedes prior evidence",
                record.PredictionBatch!.ModelVersion == null
                    ? "Model metadata unavailable"
                    : $"{record.PredictionBatch.ModelVersion.ModelName} {record.PredictionBatch.ModelVersion.Version}",
                record.RawSourceRecord != null
                    ? $"{record.RawSourceRecord.ImportBatch!.SourceFileName}, row {record.RawSourceRecord.RowNumber}"
                    : record.SourcePredictionIdentifier ?? "No source row recorded",
                record.DataClassification,
                record.RecordedAt))
            .ToArrayAsync(cancellationToken);

        var experiments = context.ExperimentalResults.AsNoTracking()
            .Include(record => record.Compound)
            .Include(record => record.AssayDefinition)
            .Include(record => record.RawSourceRecord).ThenInclude(raw => raw!.ImportBatch)
            .AsQueryable();
        if (classification is { } experimentClass)
        {
            experiments = experiments.Where(record => record.DataClassification == experimentClass);
        }
        if (recordType is not (null or "experiments"))
        {
            experiments = experiments.Where(record => false);
        }
        if (normalizedSearch is not null)
        {
            experiments = experiments.Where(record =>
                record.Compound!.DisplayLabel.Contains(normalizedSearch)
                || record.AssayDefinition!.Endpoint.Contains(normalizedSearch)
                || (record.SampleReference != null && record.SampleReference.Contains(normalizedSearch)));
        }

        var experimentRows = await experiments
            .OrderByDescending(record => record.RecordedAt)
            .ThenBy(record => record.Id)
            .Take(fetchCount)
            .Select(record => new EvidenceGridRow(
                record.Id,
                record.RawSourceRecord == null ? record.ImportBatchId : record.RawSourceRecord.ImportBatchId,
                "Experimental result",
                record.Compound!.DisplayLabel,
                record.AssayDefinition!.Endpoint,
                record.OriginalValueText ?? (record.OriginalValue == null ? "N/A" : record.OriginalValue.Value.ToString("G", CultureInfo.InvariantCulture)),
                record.OriginalUnit,
                record.OutcomeStatus.ToString(),
                null,
                record.RawSourceRecord != null
                    ? $"{record.RawSourceRecord.ImportBatch!.SourceFileName}, row {record.RawSourceRecord.RowNumber}"
                    : record.SampleReference ?? "No source row recorded",
                record.DataClassification,
                record.RecordedAt))
            .ToArrayAsync(cancellationToken);

        var nominations = context.CompoundNominations.AsNoTracking()
            .Include(record => record.Compound)
            .Include(record => record.RawSourceRecord).ThenInclude(raw => raw!.ImportBatch)
            .AsQueryable();
        if (classification is { } nominationClass)
        {
            nominations = nominations.Where(record => record.DataClassification == nominationClass);
        }
        if (recordType is not (null or "nominations"))
        {
            nominations = nominations.Where(record => false);
        }
        if (normalizedSearch is not null)
        {
            nominations = nominations.Where(record =>
                record.Compound!.DisplayLabel.Contains(normalizedSearch)
                || (record.NominatedBy != null && record.NominatedBy.Contains(normalizedSearch)));
        }

        var nominationRows = await nominations
            .OrderByDescending(record => record.RecordedAt)
            .ThenBy(record => record.Id)
            .Take(fetchCount)
            .Select(record => new EvidenceGridRow(
                record.Id,
                record.RawSourceRecord == null ? null : record.RawSourceRecord.ImportBatchId,
                "Computational nomination",
                record.Compound!.DisplayLabel,
                record.DiscoveryCycle!.Name,
                "No numerical prediction",
                null,
                record.Status.ToString(),
                record.NominatedBy,
                record.RawSourceRecord != null
                    ? $"{record.RawSourceRecord.ImportBatch!.SourceFileName}, row {record.RawSourceRecord.RowNumber}"
                    : record.SourceNominationId ?? "No source row recorded",
                record.DataClassification,
                record.RecordedAt))
            .ToArrayAsync(cancellationToken);

        var total = await predictions.CountAsync(cancellationToken)
            + await experiments.CountAsync(cancellationToken)
            + await nominations.CountAsync(cancellationToken);
        var rows = predictionRows.Concat(experimentRows).Concat(nominationRows)
            .OrderByDescending(row => row.RecordedAt)
            .ThenBy(row => row.RecordId)
            .Skip(offset)
            .Take(boundedTake)
            .ToArray();
        return new EvidencePage(total, offset, boundedTake, rows);
    }

    public async Task<IReadOnlyList<RawRecordOption>> GetRawRecordsAsync(
        Guid importBatchId,
        int take,
        CancellationToken cancellationToken)
    {
        var boundedTake = Math.Clamp(take, 1, 200);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.RawSourceRecords.AsNoTracking()
            .Where(record => record.ImportBatchId == importBatchId)
            .OrderBy(record => record.RowNumber)
            .Take(boundedTake)
            .Select(record => new RawRecordOption(
                record.RowNumber,
                record.SheetName,
                record.ColumnRange,
                record.ParseStatus,
                record.RawContentJson,
                record.RawContentSha256))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ValidationRunOption>> GetValidationRunsAsync(
        DataClassification? classification,
        int take,
        CancellationToken cancellationToken)
    {
        var boundedTake = Math.Clamp(take, 1, 100);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.ValidationRuns.AsNoTracking();
        if (classification is { } selected)
        {
            query = query.Where(run => run.DataClassification == selected);
        }

        return await query.OrderByDescending(run => run.CompletedAt)
            .ThenBy(run => run.Id)
            .Take(boundedTake)
            .Select(run => new ValidationRunOption(
                run.Id,
                run.ResearchProgramId,
                run.ImportBatchId,
                run.EngineVersion,
                run.OverallOutcome,
                run.Findings.Count,
                run.CompletedAt,
                run.DataClassification))
            .ToArrayAsync(cancellationToken);
    }
}
