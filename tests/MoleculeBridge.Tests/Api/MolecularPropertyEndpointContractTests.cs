using System.Text.Json;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Ingestion;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Web.Api;

namespace MoleculeBridge.Tests.Api;

public sealed class MolecularPropertyEndpointContractTests
{
    [Fact]
    public void Workflow_response_contains_partition_counts_model_identity_and_metric_denominators()
    {
        var reconciliationId = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var metric = new EvaluationMetric(
            "MAE", 0.25, "log10(mol/L)", 1, 4, "mean absolute error", null, [], [], []);
        var unavailableMetric = new EvaluationMetric(
            "Pearson", null, "correlation", 0, 2, "Pearson correlation", "InsufficientPairs", [], [], []);
        var report = new EvaluationReport(
            Guid.NewGuid(),
            1,
            reconciliationId,
            DataClassification.PublicHistorical,
            ReconciliationWorkflow.PredictionToExperiment,
            "engine-v1",
            "rules-v1",
            new string('a', 64),
            4,
            1,
            0,
            [metric, unavailableMetric],
            EmptyOutcomeCoverage(),
            [],
            DateTimeOffset.UnixEpoch);
        var result = new MolecularPropertyWorkflowResult(
            new string('b', 64),
            Import(Guid.NewGuid(), "observations.csv"),
            Import(Guid.NewGuid(), "predictions.csv"),
            new MolecularPropertyRun(
                new string('b', 64),
                new string('c', 64),
                new string('d', 64),
                new string('e', 64),
                42,
                3,
                [],
                [],
                [
                    new MolecularPropertySplitRow(2, "train", MolecularPropertyPartition.Training, null),
                    new MolecularPropertySplitRow(3, "validation", MolecularPropertyPartition.Validation, null),
                    new MolecularPropertySplitRow(4, "test", MolecularPropertyPartition.Test, null),
                    new MolecularPropertySplitRow(5, "excluded", null, "MISSING_TARGET"),
                ],
                [],
                new Dictionary<int, double>()),
            [
                new MolecularPropertyModelEvaluation(
                    "KNearestNeighbors",
                    "knn-v1-k3",
                    Guid.NewGuid(),
                    Reconciliation(reconciliationId),
                    Evaluation(evaluationId, reconciliationId),
                    report),
            ]);

        var response = MolecularPropertyWorkflowResponse.From(result);
        var json = JsonSerializer.SerializeToElement(response, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(3, json.GetProperty("eligibleRecordCount").GetInt32());
        Assert.Equal(1, json.GetProperty("trainingRecordCount").GetInt32());
        Assert.Equal(1, json.GetProperty("validationRecordCount").GetInt32());
        Assert.Equal(1, json.GetProperty("testRecordCount").GetInt32());
        Assert.Equal(1, json.GetProperty("excludedRecordCount").GetInt32());
        var model = Assert.Single(json.GetProperty("models").EnumerateArray());
        Assert.Equal("KNearestNeighbors", model.GetProperty("modelName").GetString());
        var metrics = model.GetProperty("metrics").EnumerateArray().ToArray();
        Assert.Equal(0.25, metrics[0].GetProperty("value").GetDouble());
        Assert.Equal(1, metrics[0].GetProperty("numerator").GetInt32());
        Assert.Equal(4, metrics[0].GetProperty("denominator").GetInt32());
        Assert.True(metrics[1].GetProperty("value").ValueKind == JsonValueKind.Null);
        Assert.Equal("InsufficientPairs", metrics[1].GetProperty("unavailableReason").GetString());
    }

    private static ImportSummary Import(Guid id, string fileName) =>
        new(id, "adapter", fileName, new string('f', 64), ImportKind.ExperimentalResults,
            DataClassification.PublicHistorical, 1, 1, 1, 0, 0, false);

    private static ReconciliationRunSummary Reconciliation(Guid id) =>
        new(id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), ReconciliationWorkflow.PredictionToExperiment,
            DataClassification.PublicHistorical, "engine-v1", "policy-v1", "rules-v1", new string('a', 64),
            false, null, new ReconciliationSummary(2, 0, 2, 0, 2, 1, 1, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0),
            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    private static EvaluationRunSummary Evaluation(Guid id, Guid reconciliationId) =>
        new(id, Guid.NewGuid(), 1, reconciliationId, DataClassification.PublicHistorical,
            ReconciliationWorkflow.PredictionToExperiment, "engine-v1", "rules-v1", new string('a', 64),
            EvaluationRunStatus.Completed, DateTimeOffset.UnixEpoch);

    private static OutcomeCoverage EmptyOutcomeCoverage()
    {
        var unavailable = new EvaluationMetric("N/A", null, "count", 0, 0, "unavailable", "NotApplicable", [], [], []);
        return new OutcomeCoverage(
            null, 0, 0, null, 0, 0, 0,
            unavailable, unavailable, unavailable, unavailable,
            0, 0, 0, 0, [], [], [], null);
    }
}
