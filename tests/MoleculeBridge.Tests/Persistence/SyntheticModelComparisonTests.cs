using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Ingestion;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Ingestion;
using MoleculeBridge.Infrastructure.Persistence;
using MoleculeBridge.Infrastructure.Scientific;

namespace MoleculeBridge.Tests.Persistence;

public sealed class SyntheticModelComparisonTests
{
    [Fact]
    public void Generator_is_deterministic_and_leaves_missing_measurements_unknown()
    {
        var first = SyntheticMolecularPropertyDataset.Generate();
        var second = SyntheticMolecularPropertyDataset.Generate();

        Assert.Equal(first.Sha256, second.Sha256);
        Assert.Equal(160, first.Rows.Count);
        Assert.Equal(first.Rows.Count, first.Rows.Select(row => row.CompoundIdentifier).Distinct().Count());
        Assert.All(SyntheticMolecularPropertyDataset.MissingMeasurementRows,
            row => Assert.Null(first.Rows.Single(item => item.SourceRowNumber == row).MeasuredLogSolubility));
        var measured = first.Rows.Where(row => row.MeasuredLogSolubility is not null).Select(row => row.MeasuredLogSolubility!.Value).ToArray();
        Assert.True(measured.Max() - measured.Min() > 2, "Synthetic measurements must vary enough to exercise error and ranking metrics.");
        Assert.NotEqual(first.Sha256, SyntheticMolecularPropertyDataset.Generate(seed: 7).Sha256);
    }

    [Fact]
    public void Held_out_measurements_do_not_influence_synthetic_model_predictions()
    {
        var dataset = SyntheticMolecularPropertyDataset.Generate();
        var engine = new MolecularPropertyModelEngine();
        var original = engine.TrainAndPredict(dataset.ToModelRecords(), dataset.Sha256);
        var testRows = original.SplitManifest.Where(row => row.Partition == MolecularPropertyPartition.Test)
            .Select(row => row.SourceRowNumber).ToHashSet();
        var altered = dataset.ToModelRecords()
            .Select(record => testRows.Contains(record.SourceRowNumber) ? record with { MeasuredLogSolubility = record.MeasuredLogSolubility + 5 } : record)
            .ToArray();

        var rerun = engine.TrainAndPredict(altered, dataset.Sha256);

        Assert.Equal(original.SelectedK, rerun.SelectedK);
        Assert.Equal(original.TrainingCohortFingerprint, rerun.TrainingCohortFingerprint);
        Assert.Equal(original.Predictions.Select(p => (p.ModelName, p.SourceRowNumber, p.PredictedLogSolubility)),
            rerun.Predictions.Select(p => (p.ModelName, p.SourceRowNumber, p.PredictedLogSolubility)));
    }

    [Fact]
    public async Task Synthetic_observation_adapter_rejects_rows_not_labelled_synthetic()
    {
        await using var host = await TestHost.CreateAsync();
        var csv = "data_classification,program_key,cycle_key,compound_id,release_stage,measured log solubility in mols per litre,unit,measured_at,available_at\n"
            + $"PublicHistorical,{SyntheticMolecularPropertyDemo.ProgramKey},{SyntheticMolecularPropertyDemo.CycleKey},SYN-MOL-001,{SyntheticMolecularPropertyDemo.DevelopmentStage},-1.5,log10(mol/L),,\n";
        using var scope = host.Services.CreateScope();
        var preview = await scope.ServiceProvider.GetRequiredService<IImportPreviewService>()
            .PreviewAsync(SyntheticMolecularPropertyObservationAdapter.AdapterId, "public.csv", new MemoryStream(Encoding.UTF8.GetBytes(csv)));

        Assert.Equal(DataClassification.Synthetic, preview.DataClassification);
        Assert.Equal(0, preview.EligibleRecordCount);
        Assert.Equal(1, preview.RejectedRecordCount);
    }

    [Fact]
    public async Task Synthetic_comparison_executes_both_models_on_one_population_with_traceable_independently_verified_metrics()
    {
        await using var host = await TestHost.CreateAsync();
        using var scope = host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ISyntheticModelComparisonService>();
        var evaluations = scope.ServiceProvider.GetRequiredService<IEvaluationService>();
        Assert.False((await service.GetStateAsync()).Completed);

        var result = await service.RunAsync();

        var dataset = SyntheticMolecularPropertyDataset.Generate();
        Assert.Equal(dataset.Sha256, result.DatasetSha256);
        Assert.Equal(160, result.DatasetRowCount);
        Assert.Equal(result.DatasetRowCount, result.TrainingCount + result.ValidationCount + result.TestCount + result.ExcludedCount);
        Assert.Equal(SyntheticMolecularPropertyDataset.MissingMeasurementRows.Count, result.ExcludedCount);
        Assert.True(result.TestCount >= 15);
        Assert.Equal(2 * result.TestCount, result.PredictionImport.MappedRecordCount);
        Assert.Equal(result.TestCount, result.HeldOutReleaseImport.MappedRecordCount);
        Assert.All(new[] { result.DevelopmentImport, result.PredictionImport, result.HeldOutReleaseImport },
            import => Assert.Equal(DataClassification.Synthetic, import.DataClassification));

        // Actual model execution: the baseline equals the mean of training measurements only.
        var partitions = result.ModelRun.SplitManifest.ToDictionary(row => row.SourceRowNumber, row => row.Partition);
        var trainingMean = dataset.Rows.Where(row => partitions[row.SourceRowNumber] == MolecularPropertyPartition.Training)
            .Average(row => row.MeasuredLogSolubility!.Value);
        Assert.All(result.ModelRun.Predictions.Where(p => p.ModelName == SyntheticModelComparisonService.BaselineModelName),
            p => Assert.Equal(trainingMean, p.PredictedLogSolubility, 10));
        Assert.True(result.ModelRun.Predictions.Where(p => p.ModelName == SyntheticModelComparisonService.CandidateModelName)
            .Select(p => p.PredictedLogSolubility).Distinct().Count() > 1);

        var reports = result.Evaluations.ToDictionary(e => e.ModelName, e => e.Metrics!);
        var measuredByRow = dataset.Rows.ToDictionary(row => row.SourceRowNumber, row => row.MeasuredLogSolubility);
        foreach (var (modelName, report) in reports)
        {
            Assert.Equal(DataClassification.Synthetic, report.DataClassification);
            Assert.Equal(result.TestCount, report.AbsoluteErrorEligiblePairCount);
            var pairs = result.ModelRun.Predictions.Where(p => p.ModelName == modelName)
                .Select(p => (Predicted: p.PredictedLogSolubility, Observed: measuredByRow[p.SourceRowNumber]!.Value))
                .ToArray();
            var errors = pairs.Select(p => p.Predicted - p.Observed).ToArray();
            Assert.Equal(errors.Average(Math.Abs), Metric(report, "MAE").Value!.Value, 9);
            Assert.Equal(Math.Sqrt(errors.Average(e => e * e)), Metric(report, "RMSE").Value!.Value, 9);
            Assert.Equal(errors.Average(), Metric(report, "SignedMeanError").Value!.Value, 9);
            Assert.Equal(result.TestCount, Metric(report, "MAE").Denominator);
        }

        Assert.Null(Metric(reports["TrainingMean"], "Pearson").Value);
        var knnPairs = result.ModelRun.Predictions.Where(p => p.ModelName == "KNearestNeighbors")
            .Select(p => (p.PredictedLogSolubility, measuredByRow[p.SourceRowNumber]!.Value)).ToArray();
        Assert.Equal(Pearson(knnPairs), Metric(reports["KNearestNeighbors"], "Pearson").Value!.Value, 9);

        Assert.Equal(Metric(reports["TrainingMean"], "MAE").PopulationKeys.Order(), Metric(reports["KNearestNeighbors"], "MAE").PopulationKeys.Order());
        var comparison = Assert.IsType<EvaluationBaselineComparison>(result.BaselineComparison);
        Assert.True(comparison.Comparable, comparison.UnavailableReason);
        var maeDelta = comparison.Metrics.Single(metric => metric.Name == "MAE");
        Assert.Equal(maeDelta.CandidateValue!.Value - maeDelta.BaselineValue!.Value, maeDelta.Difference!.Value, 12);
        var pearsonDelta = comparison.Metrics.Single(metric => metric.Name == "Pearson");
        Assert.Null(pearsonDelta.Difference);
        Assert.Equal("CONSTANT_OR_NONFINITE_INPUT", pearsonDelta.UnavailableReason);

        var evidence = await evaluations.GetEvidenceAsync(result.CandidateEvaluationRunId, default);
        Assert.NotNull(evidence);
        Assert.Contains(evidence.Inputs, input => input.Role == EvaluationInputRole.ExperimentalResult
            && input.ImportBatchId == result.HeldOutReleaseImport.ImportBatchId
            && input.SourceFileSha256 == result.HeldOutReleaseImport.Sha256
            && input.RowNumber is not null);
        Assert.Contains(evidence.Inputs, input =>         input.Role == EvaluationInputRole.Prediction            && input.ImportBatchId == result.PredictionImport.ImportBatchId);
        Assert.DoesNotContain(evidence.Inputs, input => input.ImportBatchId == result.DevelopmentImport.ImportBatchId);

        var state = await service.GetStateAsync();
        Assert.True(state.Completed);
        Assert.Equal(result.CandidateEvaluationRunId, state.CandidateEvaluationRunId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RunAsync());

        await using var context = await host.Services.GetRequiredService<IDbContextFactory<MoleculeBridgeDbContext>>().CreateDbContextAsync();
        Assert.Equal(0, await context.EvaluationRuns.CountAsync(run => run.DataClassification == DataClassification.PublicHistorical));
        Assert.Equal(result.IdentifiersMarkedReviewed, await context.CompoundIdentifiers.CountAsync(identifier =>
            identifier.Namespace == SyntheticMolecularPropertyDemo.CompoundIdentifierNamespace
            && identifier.MappingStatus == IdentifierMappingStatus.Reviewed));
        Assert.Equal(1, await context.AuditEvents.CountAsync(audit => audit.Action == "SyntheticIdentifiersReviewed"));
    }

    [Fact]
    public async Task Comparison_view_pairs_both_models_on_the_identical_synthetic_population()
    {
        await using var host = await TestHost.CreateAsync();
        using var scope = host.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISyntheticModelComparisonService>().RunAsync();
        var viewService = ActivatorUtilities.CreateInstance<MoleculeBridge.Web.Services.SyntheticComparisonViewService>(scope.ServiceProvider);

        var view = await viewService.GetAsync(default);

        Assert.True(view.State.Completed);
        Assert.Equal(result.BaselineEvaluationRunId, view.Baseline!.EvaluationRunId);
        Assert.Equal(result.CandidateEvaluationRunId, view.Candidate!.EvaluationRunId);
        Assert.Equal(result.TestCount, view.Baseline.PredictionCount);
        Assert.Equal(result.TestCount, view.Candidate.PredictionCount);
        Assert.Equal(new MoleculeBridge.Web.Services.SyntheticSplitCounts(result.TrainingCount, result.ValidationCount, result.TestCount, result.ExcludedCount), view.Splits);
        Assert.Equal(result.DatasetSha256, view.DatasetSha256);
        Assert.Equal(result.TestCount, view.Pairs.Count);
        Assert.All(view.Pairs, pair => Assert.True(pair.BaselinePredicted.HasValue && pair.CandidatePredicted.HasValue));
        Assert.Empty(view.Exclusions);
        Assert.True(view.Comparison!.Comparable);

        var baselineMae = view.Pairs.Average(pair => Math.Abs(pair.BaselineError!.Value));
        var candidateMae = view.Pairs.Average(pair => Math.Abs(pair.CandidateError!.Value));
        Assert.Equal(baselineMae, view.Baseline.Metric("MAE")!.Value!.Value, 9);
        Assert.Equal(candidateMae, view.Candidate.Metric("MAE")!.Value!.Value, 9);

        await using var context = await host.Services.GetRequiredService<IDbContextFactory<MoleculeBridgeDbContext>>().CreateDbContextAsync();
        var program = await context.ResearchPrograms.SingleAsync(item => item.Key == SyntheticMolecularPropertyDemo.ProgramKey);
        Assert.Equal(DataClassification.Synthetic, program.DataClassification);
        Assert.Equal(0, await context.PredictionRecords.CountAsync(record => record.DataClassification == DataClassification.PublicHistorical));
        Assert.Equal(0, await context.ExperimentalResults.CountAsync(record => record.DataClassification == DataClassification.PublicHistorical));
    }

    private static EvaluationMetric Metric(EvaluationReport report, string name) => report.Metrics.Single(metric => metric.Name == name);

    private static double Pearson(IReadOnlyList<(double X, double Y)> pairs)
    {
        var meanX = pairs.Average(p => p.X);
        var meanY = pairs.Average(p => p.Y);
        var covariance = pairs.Sum(p => (p.X - meanX) * (p.Y - meanY));
        return covariance / Math.Sqrt(pairs.Sum(p => Math.Pow(p.X - meanX, 2)) * pairs.Sum(p => Math.Pow(p.Y - meanY, 2)));
    }

    private sealed class TestHost : IAsyncDisposable
    {
        private readonly string _root;

        private TestHost(string root, ServiceProvider services)
        {
            _root = root;
            Services = services;
        }

        public ServiceProvider Services { get; }

        public static async Task<TestHost> CreateAsync()
        {
            var root = Path.Combine(Path.GetTempPath(), "moleculebridge-tests", Guid.NewGuid().ToString("N"));
            var services = new ServiceCollection()
                .AddLogging()
                .AddMoleculeBridgePersistence("Data Source=App_Data/synthetic-comparison.db;Pooling=False", root)
                .BuildServiceProvider();
            await services.GetRequiredService<MoleculeBridgeDatabaseInitializer>().InitializeAsync(seedSyntheticDemo: false);
            return new TestHost(root, services);
        }

        public async ValueTask DisposeAsync()
        {
            await Services.DisposeAsync();
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
    }
}
