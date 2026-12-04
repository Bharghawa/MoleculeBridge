using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Ingestion;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Ingestion;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Infrastructure.Scientific;

/// <summary>
/// Synthetic fallback for the native-model demonstration. It generates the documented synthetic dataset, executes the
/// TrainingMean and KNN models, and routes their outputs through the standard import, validation, reconciliation and
/// evaluation services. It never touches public-historical programs or the ESOL workflow.
/// </summary>
public sealed class SyntheticModelComparisonService(
    IScientificImportService importer,
    IDbContextFactory<MoleculeBridgeDbContext> contextFactory,
    IReconciliationService reconciliationService,
    IEvaluationService evaluationService,
    MolecularPropertyModelEngine modelEngine,
    TimeProvider timeProvider) : ISyntheticModelComparisonService
{
    public const string Actor = "MoleculeBridge synthetic demonstration workflow";
    public const string BaselineModelName = "TrainingMean";
    public const string CandidateModelName = "KNearestNeighbors";
    private static readonly SemaphoreSlim RunLock = new(1, 1);
    private static readonly JsonSerializerOptions MetadataJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<SyntheticModelComparisonState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var program = await context.ResearchPrograms.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Key == SyntheticMolecularPropertyDemo.ProgramKey, cancellationToken);
        if (program is null)
        {
            return new SyntheticModelComparisonState(false, false, null, null, null, null, null,
                "The synthetic model comparison has not been executed in this database.");
        }
        if (program.DataClassification != DataClassification.Synthetic)
        {
            throw new InvalidOperationException("The reserved synthetic demonstration program key is used by a non-synthetic program.");
        }

        var cycle = await context.DiscoveryCycles.AsNoTracking()
            .SingleOrDefaultAsync(c => c.ResearchProgramId == program.Id && c.SourceRoundKey == SyntheticMolecularPropertyDemo.CycleKey, cancellationToken);
        var plan = await context.EvaluationPlans.AsNoTracking()
            .Where(p => p.ResearchProgramId == program.Id && p.PlanKey == SyntheticMolecularPropertyDemo.PlanKey)
            .OrderByDescending(p => p.Version)
            .FirstOrDefaultAsync(cancellationToken);
        if (cycle is null || plan is null)
        {
            return new SyntheticModelComparisonState(false, true, program.Id, cycle?.Id, plan?.Id, null, null,
                "A partial synthetic demonstration exists without its cycle or frozen plan.");
        }

        var runs = await context.EvaluationRuns.AsNoTracking()
            .Where(r => r.EvaluationPlanId == plan.Id && r.Status == EvaluationRunStatus.Completed
                && r.ReconciliationRun != null && r.ReconciliationRun.DiscoveryCycleId == cycle.Id)
            .Select(r => new { r.Id, r.CreatedAt, ModelName = r.ReconciliationRun!.ModelVersion!.ModelName })
            .ToListAsync(cancellationToken);
        var baseline = runs.Where(r => r.ModelName == BaselineModelName).OrderByDescending(r => r.CreatedAt).FirstOrDefault();
        var candidate = runs.Where(r => r.ModelName == CandidateModelName).OrderByDescending(r => r.CreatedAt).FirstOrDefault();
        if (baseline is not null && candidate is not null)
        {
            return new SyntheticModelComparisonState(true, false, program.Id, cycle.Id, plan.Id, baseline.Id, candidate.Id,
                "The synthetic model comparison is complete.");
        }

        return new SyntheticModelComparisonState(false, true, program.Id, cycle.Id, plan.Id, baseline?.Id, candidate?.Id,
            "A partial synthetic demonstration exists. Use a fresh isolated demonstration database to execute it again.");
    }

    public async Task<SyntheticModelComparisonResult> RunAsync(CancellationToken cancellationToken = default)
    {
        await RunLock.WaitAsync(cancellationToken);
        try
        {
            var state = await GetStateAsync(cancellationToken);
            if (state.Completed || state.PartialStateDetected)
            {
                throw new InvalidOperationException(state.Completed
                    ? "The synthetic model comparison has already been executed in this database; its persisted evidence is shown instead of being overwritten."
                    : state.Message);
            }

            return await ExecuteAsync(cancellationToken);
        }
        finally
        {
            RunLock.Release();
        }
    }

    private async Task<SyntheticModelComparisonResult> ExecuteAsync(CancellationToken cancellationToken)
    {
        var dataset = SyntheticMolecularPropertyDataset.Generate();
        var (programId, cycleId, planId) = await EnsureProgramCyclePlanAsync(dataset, cancellationToken);

        var modelRun = modelEngine.TrainAndPredict(dataset.ToModelRecords(), dataset.Sha256, MolecularPropertyModelEngine.DefaultRandomSeed);
        var predictedAt = timeProvider.GetUtcNow();
        var partitions = modelRun.SplitManifest.ToDictionary(row => row.SourceRowNumber, row => row.Partition);
        var testRows = dataset.Rows.Where(row => partitions[row.SourceRowNumber] == MolecularPropertyPartition.Test).ToArray();
        var developmentRows = dataset.Rows.Where(row => partitions[row.SourceRowNumber] != MolecularPropertyPartition.Test).ToArray();

        var developmentBytes = BuildObservationCsv(developmentRows, partitions, SyntheticMolecularPropertyDemo.DevelopmentStage, null);
        var developmentImport = await CommitAsync(SyntheticMolecularPropertyObservationAdapter.AdapterId,
            "synthetic-molecular-property-development.csv", developmentBytes, cancellationToken);

        var predictionBytes = BuildPredictionCsv(dataset, modelRun, predictedAt);
        var predictionImport = await CommitAsync(SyntheticMolecularPropertyPredictionAdapter.AdapterId,
            "synthetic-molecular-property-model-predictions.csv", predictionBytes, cancellationToken);

        var recordedAt = await LatestPredictionRecordedAtAsync(predictionImport.ImportBatchId, cancellationToken);
        var releasedAt = timeProvider.GetUtcNow();
        while (releasedAt <= recordedAt)
        {
            await Task.Delay(5, cancellationToken);
            releasedAt = timeProvider.GetUtcNow();
        }

        var releaseBytes = BuildObservationCsv(testRows, partitions, SyntheticMolecularPropertyDemo.HeldOutReleaseStage, releasedAt);
        var releaseImport = await CommitAsync(SyntheticMolecularPropertyObservationAdapter.AdapterId,
            "synthetic-molecular-property-held-out-release.csv", releaseBytes, cancellationToken);

        var reviewed = await MarkGeneratorIdentifiersReviewedAsync(dataset, cancellationToken);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var batches = await context.PredictionBatches.AsNoTracking()
            .Include(batch => batch.ModelVersion)
            .Where(batch => batch.ImportBatchId == predictionImport.ImportBatchId)
            .ToArrayAsync(cancellationToken);
        var evaluations = new List<MolecularPropertyModelEvaluation>(2);
        foreach (var modelName in new[] { BaselineModelName, CandidateModelName })
        {
            var batch = batches.SingleOrDefault(b => b.ModelVersion?.ModelName == modelName)
                ?? throw new InvalidOperationException($"The synthetic prediction import produced no {modelName} batch.");
            var reconciliation = await reconciliationService.RunAsync(new ReconciliationRequest(
                ReconciliationWorkflow.PredictionToExperiment,
                programId,
                cycleId,
                DataClassification.Synthetic,
                planId,
                batch.Id,
                batch.ModelVersionId,
                [],
                [],
                releaseImport.ImportBatchId,
                [],
                RevisionSelectionPolicy.CurrentOnly,
                ScientificValidationEngine.RuleSetVersion,
                ReconciliationPolicy.CurrentVersion), cancellationToken);
            var evaluation = await evaluationService.RunAsync(new EvaluationRequest(
                reconciliation.Id,
                planId,
                DataClassification.Synthetic,
                ScientificEvaluationRules.CurrentVersion), cancellationToken);
            var metrics = await evaluationService.GetMetricsAsync(evaluation.Id, cancellationToken);
            evaluations.Add(new MolecularPropertyModelEvaluation(
                modelName, batch.ModelVersion!.Version ?? throw new InvalidOperationException($"The {modelName} batch has no model version."),
                batch.Id, reconciliation, evaluation, metrics));
        }

        var baselineRun = evaluations.Single(e => e.ModelName == BaselineModelName).Evaluation.Id;
        var candidateRun = evaluations.Single(e => e.ModelName == CandidateModelName).Evaluation.Id;
        var comparison = await evaluationService.CompareBaselineAsync(candidateRun, baselineRun, cancellationToken);

        return new SyntheticModelComparisonResult(
            programId,
            cycleId,
            planId,
            dataset.GeneratorVersion,
            dataset.Sha256,
            dataset.Rows.Count,
            modelRun.SplitManifest.Count(row => row.Partition == MolecularPropertyPartition.Training),
            modelRun.SplitManifest.Count(row => row.Partition == MolecularPropertyPartition.Validation),
            modelRun.SplitManifest.Count(row => row.Partition == MolecularPropertyPartition.Test),
            modelRun.SplitManifest.Count(row => row.Partition is null),
            developmentImport,
            predictionImport,
            releaseImport,
            modelRun,
            reviewed,
            evaluations,
            baselineRun,
            candidateRun,
            comparison);
    }

    private async Task<(Guid ProgramId, Guid CycleId, Guid PlanId)> EnsureProgramCyclePlanAsync(
        SyntheticMolecularPropertyDataset dataset,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var program = new ResearchProgram
        {
            Key = SyntheticMolecularPropertyDemo.ProgramKey,
            Name = "[SYNTHETIC] Molecular-property model comparison demonstration",
            Description = "Generated synthetic data used to demonstrate TrainingMean versus KNN evaluation. Not real scientific evidence.",
            DataClassification = DataClassification.Synthetic,
            Status = ProgramStatus.Active,
            CreatedAt = now,
        };
        var cycle = new DiscoveryCycle
        {
            ResearchProgramId = program.Id,
            SourceRoundKey = SyntheticMolecularPropertyDemo.CycleKey,
            Name = "[SYNTHETIC] Held-out test release 1",
            SequenceNumber = 1,
        };
        var plan = new EvaluationPlan
        {
            ResearchProgramId = program.Id,
            PlanKey = SyntheticMolecularPropertyDemo.PlanKey,
            Version = 1,
            Endpoint = AqueousSolubilityEndpoint.Endpoint,
            AssayContext = "Target-independent synthetic log-solubility property; no assay method applies.",
            CohortDefinition = "Held-out test partition of the generated synthetic dataset, assigned by the identity-grouped split before training.",
            OutcomeDefinition = "No activity or hit outcome is defined; error and value-agreement metrics only.",
            ReplicatePolicy = "One generated observation per compound; no aggregation.",
            BaselineRule = "TrainingMean is the baseline; KNN is compared only on the identical eligible held-out population.",
            PlanJson = JsonSerializer.Serialize(new
            {
                baselineBudgetKey = SyntheticMolecularPropertyDemo.BaselineBudgetKey,
                baselineModel = BaselineModelName,
                candidateModel = CandidateModelName,
                dataClassification = "Synthetic",
                generatorVersion = dataset.GeneratorVersion,
                datasetSha256 = dataset.Sha256,
            }, MetadataJsonOptions),
            ChangeReason = "Initial frozen plan for the synthetic model comparison, frozen before model execution.",
            CreatedAt = now,
        };
        plan.Freeze(now);
        context.ResearchPrograms.Add(program);
        context.DiscoveryCycles.Add(cycle);
        context.EvaluationPlans.Add(plan);
        context.AuditEvents.Add(new AuditEvent
        {
            OccurredAt = now,
            Actor = Actor,
            Action = "SyntheticComparisonPlanFrozen",
            EntityType = nameof(EvaluationPlan),
            EntityId = plan.Id.ToString("D"),
            Reason = "The evaluation plan was frozen before any synthetic model was executed.",
            DetailsJson = plan.PlanJson,
        });
        await context.SaveChangesAsync(cancellationToken);
        return (program.Id, cycle.Id, plan.Id);
    }

    private async Task<ImportSummary> CommitAsync(string adapterId, string fileName, byte[] bytes, CancellationToken cancellationToken)
    {
        var checksum = Convert.ToHexStringLower(SHA256.HashData(bytes));
        return await importer.CommitAsync(adapterId, fileName, new MemoryStream(bytes, writable: false), checksum, cancellationToken);
    }

    private async Task<DateTimeOffset> LatestPredictionRecordedAtAsync(Guid importBatchId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var recorded = await context.PredictionRecords.AsNoTracking()
            .Where(p => p.PredictionBatch!.ImportBatchId == importBatchId)
            .Select(p => p.RecordedAt)
            .ToListAsync(cancellationToken);
        if (recorded.Count == 0)
        {
            throw new InvalidOperationException("The synthetic prediction import persisted no prediction records.");
        }
        return recorded.Max();
    }

    private async Task<int> MarkGeneratorIdentifiersReviewedAsync(
        SyntheticMolecularPropertyDataset dataset,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var identifiers = await context.CompoundIdentifiers
            .Include(i => i.Compound)
            .Where(i => i.Namespace == SyntheticMolecularPropertyDemo.CompoundIdentifierNamespace
                && i.MappingStatus == IdentifierMappingStatus.SourceAsserted)
            .ToListAsync(cancellationToken);
        if (identifiers.Any(i => i.Compound?.DataClassification != DataClassification.Synthetic))
        {
            throw new InvalidOperationException("The synthetic generator namespace contains a non-synthetic compound; identity review is refused.");
        }

        foreach (var identifier in identifiers)
        {
            identifier.MappingStatus = IdentifierMappingStatus.Reviewed;
        }
        context.AuditEvents.Add(new AuditEvent
        {
            OccurredAt = timeProvider.GetUtcNow(),
            Actor = Actor,
            Action = "SyntheticIdentifiersReviewed",
            EntityType = nameof(CompoundIdentifier),
            EntityId = SyntheticMolecularPropertyDemo.CompoundIdentifierNamespace,
            Reason = "Identifiers were issued by the deterministic synthetic generator, so each generated identifier is its own reviewed identity. "
                + "No structure or name inference was performed; this does not apply to imported real-world identifiers.",
            DetailsJson = JsonSerializer.Serialize(new
            {
                generatorVersion = dataset.GeneratorVersion,
                datasetSha256 = dataset.Sha256,
                identifierCount = identifiers.Count,
                identifierIds = identifiers.Select(i => i.Id).Order().ToArray(),
            }, MetadataJsonOptions),
        });
        await context.SaveChangesAsync(cancellationToken);
        return identifiers.Count;
    }

    private static byte[] BuildObservationCsv(
        IEnumerable<SyntheticMolecularPropertyRow> rows,
        IReadOnlyDictionary<int, MolecularPropertyPartition?> partitions,
        string stage,
        DateTimeOffset? releasedAt)
    {
        var timestamp = releasedAt?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty;
        var builder = new StringBuilder();
        builder.AppendLine("data_classification,program_key,cycle_key,compound_id,structure_token,release_stage,generator_partition,"
            + "minimum_degree,molecular_weight,h_bond_donors,rings,rotatable_bonds,polar_surface_area,"
            + "measured log solubility in mols per litre,unit,measured_at,available_at");
        foreach (var row in rows.OrderBy(r => r.SourceRowNumber))
        {
            var partition = partitions[row.SourceRowNumber]?.ToString() ?? "Excluded";
            var fields = new List<string>
            {
                SyntheticMolecularPropertyDemo.ClassificationText,
                SyntheticMolecularPropertyDemo.ProgramKey,
                SyntheticMolecularPropertyDemo.CycleKey,
                row.CompoundIdentifier,
                row.StructureToken,
                stage,
                partition,
            };
            fields.AddRange(row.Descriptors.Select(SyntheticMolecularPropertyDataset.Format));
            fields.Add(row.MeasuredLogSolubility is { } value ? SyntheticMolecularPropertyDataset.Format(value) : string.Empty);
            fields.Add(AqueousSolubilityEndpoint.Unit);
            fields.Add(row.MeasuredLogSolubility is null ? string.Empty : timestamp);
            fields.Add(row.MeasuredLogSolubility is null ? string.Empty : timestamp);
            builder.AppendLine(string.Join(',', fields.Select(Csv)));
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private static byte[] BuildPredictionCsv(SyntheticMolecularPropertyDataset dataset, MolecularPropertyRun run, DateTimeOffset predictedAt)
    {
        var splitCounts = new
        {
            training = run.SplitManifest.Count(row => row.Partition == MolecularPropertyPartition.Training),
            validation = run.SplitManifest.Count(row => row.Partition == MolecularPropertyPartition.Validation),
            test = run.SplitManifest.Count(row => row.Partition == MolecularPropertyPartition.Test),
            excluded = run.SplitManifest.Count(row => row.Partition is null),
        };
        var splitManifestSha256 = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n',
            run.SplitManifest.OrderBy(row => row.SourceRowNumber).Select(row =>
                $"{row.SourceRowNumber}|{row.IdentityGroupKey}|{row.Partition?.ToString() ?? "Excluded"}|{row.ExclusionReason}")))));
        var builder = new StringBuilder();
        builder.AppendLine("data_classification,program_key,cycle_key,compound_id,endpoint,predicted_value,unit,model_name,model_version,model_metadata_json,predicted_at,source_row_number,partition");
        foreach (var prediction in run.Predictions.OrderBy(item => item.ModelName, StringComparer.Ordinal)
                     .ThenBy(item => item.SourceRowNumber))
        {
            var isMean = prediction.ModelName == BaselineModelName;
            var metadata = JsonSerializer.Serialize(new
            {
                dataClassification = "Synthetic",
                generatorVersion = dataset.GeneratorVersion,
                generatorSeed = dataset.Seed,
                sourceDatasetSha256 = run.DatasetFingerprint,
                trainingCohortSha256 = run.TrainingCohortFingerprint,
                splitManifestSha256,
                splitCounts,
                modelFingerprint = isMean ? run.MeanModelFingerprint : run.KnnModelFingerprint,
                featureConfiguration = MolecularPropertyModelEngine.FeatureConfiguration,
                randomSeed = run.RandomSeed,
                selectedK = isMean ? (int?)null : run.SelectedK,
                trainingFeatureMeans = isMean ? null : run.TrainingFeatureMeans,
                trainingFeatureScales = isMean ? null : run.TrainingFeatureScales,
                validationMaeByK = isMean ? null : run.ValidationMaeByK,
            }, MetadataJsonOptions);
            var fields = new[]
            {
                SyntheticMolecularPropertyDemo.ClassificationText,
                SyntheticMolecularPropertyDemo.ProgramKey,
                SyntheticMolecularPropertyDemo.CycleKey,
                prediction.CompoundIdentifier,
                AqueousSolubilityEndpoint.Endpoint,
                prediction.PredictedLogSolubility.ToString("R", CultureInfo.InvariantCulture),
                AqueousSolubilityEndpoint.Unit,
                prediction.ModelName,
                prediction.ModelVersion,
                metadata,
                predictedAt.ToString("O", CultureInfo.InvariantCulture),
                prediction.SourceRowNumber.ToString(CultureInfo.InvariantCulture),
                prediction.Partition.ToString(),
            };
            builder.AppendLine(string.Join(',', fields.Select(Csv)));
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private static string Csv(string value) =>
        value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : value;
}
