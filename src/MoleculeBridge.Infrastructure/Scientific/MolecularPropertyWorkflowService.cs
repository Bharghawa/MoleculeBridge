using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Ingestion;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Ingestion;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Infrastructure.Scientific;

public sealed class MolecularPropertyWorkflowService(
    IEnumerable<IScientificDataAdapter> adapters,
    ISourceFileParser parser,
    IScientificImportService importer,
    IDbContextFactory<MoleculeBridgeDbContext> contextFactory,
    IReconciliationService reconciliationService,
    IEvaluationService evaluationService,
    MolecularPropertyModelEngine modelEngine,
    IOptions<ScientificImportOptions> options) : IMolecularPropertyWorkflowService
{
    private static readonly JsonSerializerOptions MetadataJsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IReadOnlyDictionary<string, IScientificDataAdapter> _adapters =
        adapters.ToDictionary(adapter => adapter.Descriptor.Id, StringComparer.Ordinal);

    public async Task<MolecularPropertyWorkflowResult> RunAsync(
        string fileName,
        Stream source,
        Guid evaluationPlanId,
        int randomSeed = MolecularPropertyModelEngine.DefaultRandomSeed,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(source);
        if (evaluationPlanId == Guid.Empty)
        {
            throw new ArgumentException("A frozen evaluation plan identifier is required.", nameof(evaluationPlanId));
        }
        var sourceAdapter = GetAdapter(DelaneyEsolAdapter.AdapterId);
        var predictionAdapter = GetAdapter(LocalMolecularPropertyPredictionAdapter.AdapterId);
        if (!sourceAdapter.SupportsFile(fileName))
        {
            throw new InvalidDataException("The Delaney ESOL workflow accepts only CSV input.");
        }

        await using var validationContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        var plan = await validationContext.EvaluationPlans
            .Include(candidate => candidate.ResearchProgram)
            .SingleOrDefaultAsync(candidate => candidate.Id == evaluationPlanId, cancellationToken)
            ?? throw new KeyNotFoundException($"Evaluation plan '{evaluationPlanId:D}' was not found.");
        if (plan.Status != EvaluationPlanStatus.Frozen || plan.FrozenAt is null
            || !AqueousSolubilityEndpoint.IsEndpoint(plan.Endpoint)
            || plan.ResearchProgram is not
            {
                Key: DelaneyEsolAdapter.ProgramKey,
                DataClassification: DataClassification.PublicHistorical,
            })
        {
            throw new InvalidOperationException(
                "The workflow requires a frozen LogSolubility plan for the public-historical Delaney ESOL program.");
        }

        var bytes = await ReadBoundedAsync(source, options.Value.MaximumFileSizeBytes, cancellationToken);
        var checksum = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var parsed = await parser.ParseAsync(new MemoryStream(bytes, writable: false), fileName,
            sourceAdapter.GetParseOptions(fileName), cancellationToken);
        var adapted = sourceAdapter.Map(parsed);
        var modelRecords = adapted.Rows
            .Where(row => row.Record is MolecularPropertyImportRecord)
            .Select(row => ((MolecularPropertyImportRecord)row.Record!).ModelInput)
            .ToArray();

        var sourceImport = await importer.CommitAsync(
            sourceAdapter.Descriptor.Id,
            fileName,
            new MemoryStream(bytes, writable: false),
            checksum,
            cancellationToken);
        var modelRun = modelEngine.TrainAndPredict(modelRecords, checksum, randomSeed);
        var outputBytes = BuildPredictionCsv(modelRun, randomSeed);
        var outputFileName = $"{Path.GetFileNameWithoutExtension(fileName)}.local-model-predictions.csv";
        var outputChecksum = Convert.ToHexStringLower(SHA256.HashData(outputBytes));
        var predictionImport = await importer.CommitAsync(
            predictionAdapter.Descriptor.Id,
            outputFileName,
            new MemoryStream(outputBytes, writable: false),
            outputChecksum,
            cancellationToken);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var program = await context.ResearchPrograms.SingleAsync(
            candidate => candidate.Key == DelaneyEsolAdapter.ProgramKey, cancellationToken);
        var cycle = await context.DiscoveryCycles.SingleAsync(
            candidate => candidate.ResearchProgramId == program.Id
                && candidate.SourceRoundKey == DelaneyEsolAdapter.CycleKey, cancellationToken);
        var batches = await context.PredictionBatches
            .Include(batch => batch.ModelVersion)
            .Where(batch => batch.ImportBatchId == predictionImport.ImportBatchId)
            .OrderBy(batch => batch.ModelVersion!.ModelName)
            .ToArrayAsync(cancellationToken);
        if (batches.Length == 0)
        {
            throw new InvalidOperationException("The local model-output import produced no prediction batches.");
        }

        var results = new List<MolecularPropertyModelEvaluation>(batches.Length);
        foreach (var batch in batches)
        {
            if (batch.ModelVersion is null || string.IsNullOrWhiteSpace(batch.ModelVersion.Version))
            {
                throw new InvalidOperationException("A local molecular-property prediction batch has incomplete model identity.");
            }

            var reconciliation = await reconciliationService.RunAsync(new ReconciliationRequest(
                ReconciliationWorkflow.PredictionToExperiment,
                program.Id,
                cycle.Id,
                DataClassification.PublicHistorical,
                plan.Id,
                batch.Id,
                batch.ModelVersionId,
                [],
                [],
                sourceImport.ImportBatchId,
                [],
                RevisionSelectionPolicy.CurrentOnly,
                ScientificValidationEngine.RuleSetVersion,
                ReconciliationPolicy.CurrentVersion), cancellationToken);
            var evaluation = await evaluationService.RunAsync(new EvaluationRequest(
                reconciliation.Id,
                plan.Id,
                DataClassification.PublicHistorical,
                ScientificEvaluationRules.CurrentVersion), cancellationToken);
            var metrics = await evaluationService.GetMetricsAsync(evaluation.Id, cancellationToken);
            results.Add(new MolecularPropertyModelEvaluation(
                batch.ModelVersion.ModelName,
                batch.ModelVersion.Version,
                batch.Id,
                reconciliation,
                evaluation,
                metrics));
        }

        return new MolecularPropertyWorkflowResult(checksum, sourceImport, predictionImport, modelRun, results);
    }

    private IScientificDataAdapter GetAdapter(string adapterId) =>
        _adapters.TryGetValue(adapterId, out var adapter)
            ? adapter
            : throw new InvalidOperationException($"Required import adapter '{adapterId}' is not registered.");

    private static async Task<byte[]> ReadBoundedAsync(Stream source, long maximumBytes, CancellationToken cancellationToken)
    {
        if (maximumBytes < 1)
        {
            throw new InvalidOperationException("The configured import file size limit must be positive.");
        }

        using var output = new MemoryStream();
        var buffer = new byte[81920];
        long total = 0;
        while (true)
        {
            var read = await source.ReadAsync(buffer, cancellationToken);
            if (read == 0) break;
            total += read;
            if (total > maximumBytes)
            {
                throw new ImportFileTooLargeException(maximumBytes);
            }
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
        return output.ToArray();
    }

    private static byte[] BuildPredictionCsv(MolecularPropertyRun run, int randomSeed)
    {
        var builder = new StringBuilder();
        builder.AppendLine("program_key,cycle_key,compound_id,endpoint,predicted_value,unit,model_name,model_version,model_metadata_json,source_row_number,partition");
        foreach (var prediction in run.Predictions.OrderBy(item => item.ModelName, StringComparer.Ordinal)
                     .ThenBy(item => item.SourceRowNumber))
        {
            var modelFingerprint = prediction.ModelName == "TrainingMean"
                ? run.MeanModelFingerprint
                : run.KnnModelFingerprint;
            var metadata = JsonSerializer.Serialize(new
            {
                sourceDatasetSha256 = run.DatasetFingerprint,
                trainingCohortSha256 = run.TrainingCohortFingerprint,
                modelFingerprint,
                featureConfiguration = MolecularPropertyModelEngine.FeatureConfiguration,
                randomSeed,
                run.SelectedK,
                trainingFeatureMeans = run.TrainingFeatureMeans,
                trainingFeatureScales = run.TrainingFeatureScales,
                validationMaeByK = run.ValidationMaeByK,
            }, MetadataJsonOptions);
            var fields = new[]
            {
                DelaneyEsolAdapter.ProgramKey,
                DelaneyEsolAdapter.CycleKey,
                prediction.CompoundIdentifier,
                AqueousSolubilityEndpoint.Endpoint,
                prediction.PredictedLogSolubility.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                AqueousSolubilityEndpoint.Unit,
                prediction.ModelName,
                prediction.ModelVersion,
                metadata,
                prediction.SourceRowNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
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
