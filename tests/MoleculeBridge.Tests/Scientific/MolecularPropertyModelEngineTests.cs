using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Tests.Scientific;

public sealed class MolecularPropertyModelEngineTests
{
    [Fact]
    public void Training_is_deterministic_and_keeps_shared_identities_in_one_partition()
    {
        var records = CreateRecords();
        records.Add(new MolecularPropertyRecord(25, "C-0", "SMILES-0",
            [0, 1, 2, 3, 4, 5], -1.5, 99));
        records.Add(new MolecularPropertyRecord(26, "CONFLICT", "CONFLICT-A",
            [1, 2, 3, 4, 5, 6], -1, null));
        records.Add(new MolecularPropertyRecord(27, "CONFLICT", "CONFLICT-B",
            [2, 3, 4, 5, 6, 7], -2, null));
        records.Add(new MolecularPropertyRecord(28, "NO-TARGET", "SMILES-NO-TARGET",
            [1, 2, 3, 4, 5, 6], null, null));

        var engine = new MolecularPropertyModelEngine();
        var run = engine.TrainAndPredict(records, new string('A', 64));
        var repeated = engine.TrainAndPredict(records, new string('A', 64));

        Assert.Equal(run.TrainingCohortFingerprint, repeated.TrainingCohortFingerprint);
        Assert.Equal(run.MeanModelFingerprint, repeated.MeanModelFingerprint);
        Assert.Equal(run.KnnModelFingerprint, repeated.KnnModelFingerprint);
        Assert.Equal(run.SelectedK, repeated.SelectedK);
        Assert.Equal(run.Predictions, repeated.Predictions);

        var splitByRow = run.SplitManifest.ToDictionary(row => row.SourceRowNumber);
        Assert.Equal(splitByRow[1].Partition, splitByRow[25].Partition);
        Assert.Equal(splitByRow[1].IdentityGroupKey, splitByRow[25].IdentityGroupKey);
        Assert.Equal("CONFLICTING_COMPOUND_IDENTIFIER", splitByRow[26].ExclusionReason);
        Assert.Equal("CONFLICTING_COMPOUND_IDENTIFIER", splitByRow[27].ExclusionReason);
        Assert.Equal("MISSING_OR_INVALID_MEASURED_TARGET", splitByRow[28].ExclusionReason);
        Assert.All(run.SplitManifest.Where(row => row.Partition is not null)
            .GroupBy(row => row.IdentityGroupKey), group => Assert.Single(group.Select(row => row.Partition).Distinct()));
        Assert.All(run.Predictions, prediction => Assert.Equal(MolecularPropertyPartition.Test, prediction.Partition));
        Assert.Equal(run.SplitManifest.Count(row => row.Partition == MolecularPropertyPartition.Test) * 2, run.Predictions.Count);
    }

    [Fact]
    public void Test_targets_do_not_change_fitted_models_or_test_predictions()
    {
        var engine = new MolecularPropertyModelEngine();
        var records = CreateRecords();
        var first = engine.TrainAndPredict(records, new string('B', 64));
        var testRows = first.SplitManifest
            .Where(row => row.Partition == MolecularPropertyPartition.Test)
            .Select(row => row.SourceRowNumber)
            .ToHashSet();
        var changedTestTargets = records.Select(record => testRows.Contains(record.SourceRowNumber)
            ? record with { MeasuredLogSolubility = record.MeasuredLogSolubility + 1000 }
            : record).ToArray();

        var second = engine.TrainAndPredict(changedTestTargets, new string('B', 64));

        Assert.Equal(first.TrainingCohortFingerprint, second.TrainingCohortFingerprint);
        Assert.Equal(first.MeanModelFingerprint, second.MeanModelFingerprint);
        Assert.Equal(first.KnnModelFingerprint, second.KnnModelFingerprint);
        Assert.Equal(first.Predictions, second.Predictions);
    }

    [Fact]
    public void Training_rejects_non_unique_source_row_numbers()
    {
        var duplicateRows = new[]
        {
            new MolecularPropertyRecord(1, "A", "A", [1, 2, 3, 4, 5, 6], -1, null),
            new MolecularPropertyRecord(1, "B", "B", [2, 3, 4, 5, 6, 7], -2, null),
        };

        Assert.Throws<ArgumentException>(() =>
            new MolecularPropertyModelEngine().TrainAndPredict(duplicateRows, new string('C', 64)));
    }

    private static List<MolecularPropertyRecord> CreateRecords() =>
        Enumerable.Range(0, 18)
            .Select(index => new MolecularPropertyRecord(
                index + 1,
                $"C-{index}",
                $"SMILES-{index}",
                Enumerable.Range(0, MolecularPropertyModelEngine.FeatureCount)
                    .Select(feature => (double?)(index + feature))
                    .ToArray(),
                -2 + index * 0.1,
                PublishedEsolPrediction: 100 + index))
            .ToList();
}
