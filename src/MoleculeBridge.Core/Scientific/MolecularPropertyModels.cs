using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Core.Scientific;

public static class AqueousSolubilityEndpoint
{
    public const string Endpoint = "LogSolubility";
    public const string Unit = "log10(mol/L)";
    public const string ComparisonMethod = "identity-log-solubility/1";

    public static bool IsEndpoint(string? endpoint) =>
        string.Equals(endpoint?.Trim(), Endpoint, StringComparison.OrdinalIgnoreCase);
}

public sealed record MolecularPropertyRecord(
    int SourceRowNumber,
    string CompoundIdentifier,
    string Smiles,
    IReadOnlyList<double?> Descriptors,
    double? MeasuredLogSolubility,
    double? PublishedEsolPrediction);

public enum MolecularPropertyPartition
{
    Training,
    Validation,
    Test,
}

public sealed record MolecularPropertyPrediction(
    int SourceRowNumber,
    string CompoundIdentifier,
    string Smiles,
    MolecularPropertyPartition Partition,
    string ModelName,
    string ModelVersion,
    double PredictedLogSolubility);

public sealed record MolecularPropertySplitRow(
    int SourceRowNumber,
    string IdentityGroupKey,
    MolecularPropertyPartition? Partition,
    string? ExclusionReason);

public sealed record MolecularPropertyRun(
    string DatasetFingerprint,
    string TrainingCohortFingerprint,
    string MeanModelFingerprint,
    string KnnModelFingerprint,
    int RandomSeed,
    int SelectedK,
    IReadOnlyList<double> TrainingFeatureMeans,
    IReadOnlyList<double> TrainingFeatureScales,
    IReadOnlyList<MolecularPropertySplitRow> SplitManifest,
    IReadOnlyList<MolecularPropertyPrediction> Predictions,
    IReadOnlyDictionary<int, double> ValidationMaeByK);

public sealed class MolecularPropertyModelEngine
{
    public const int FeatureCount = 6;
    public const int DefaultRandomSeed = 42;
    public const string FeatureConfiguration = "MinimumDegree|MolecularWeight|HBD|Rings|RotatableBonds|PolarSurfaceArea";
    private static readonly int[] CandidateKValues = [3, 5, 7];

    public MolecularPropertyRun TrainAndPredict(
        IReadOnlyList<MolecularPropertyRecord> records,
        string datasetFingerprint,
        int randomSeed = DefaultRandomSeed)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (records.Count == 0)
        {
            throw new ArgumentException("At least one source record is required.", nameof(records));
        }
        if (!IsSha256(datasetFingerprint))
        {
            throw new ArgumentException("Dataset fingerprint must be a SHA-256 hex digest.", nameof(datasetFingerprint));
        }
        if (records.Any(record => record is null || record.Descriptors is null))
        {
            throw new ArgumentException("Records and descriptor vectors cannot be null.", nameof(records));
        }
        if (records.Any(record => record.SourceRowNumber < 1)
            || records.Select(record => record.SourceRowNumber).Distinct().Count() != records.Count)
        {
            throw new ArgumentException("Source row numbers must be positive and unique.", nameof(records));
        }

        var groupedRecords = BuildIdentityGroups(records);
        var splitRows = new List<MolecularPropertySplitRow>(records.Count);
        var eligible = new List<EligibleRecord>();
        foreach (var group in groupedRecords)
        {
            var conflictingIdentity = group.Records
                .Where(record => !string.IsNullOrWhiteSpace(record.CompoundIdentifier)
                    && !string.IsNullOrWhiteSpace(record.Smiles))
                .GroupBy(record => record.CompoundIdentifier, StringComparer.Ordinal)
                .Any(identifier => identifier.Select(record => record.Smiles).Distinct(StringComparer.Ordinal).Count() > 1);
            foreach (var record in group.Records)
            {
                var reason = GetExclusionReason(record, conflictingIdentity);
                if (reason is null)
                {
                    eligible.Add(new EligibleRecord(record, group.Key));
                }
                else
                {
                    splitRows.Add(new MolecularPropertySplitRow(record.SourceRowNumber, group.Key, null, reason));
                }
            }
        }

        if (eligible.Count < 5)
        {
            throw new InvalidOperationException("At least five eligible records are required for non-empty train, validation and test partitions.");
        }

        var partitions = AssignPartitions(eligible, randomSeed);
        splitRows.AddRange(eligible.Select(item =>
            new MolecularPropertySplitRow(item.Record.SourceRowNumber, item.IdentityGroupKey,
                partitions[item.Record.SourceRowNumber], null)));

        var training = eligible.Where(item => partitions[item.Record.SourceRowNumber] == MolecularPropertyPartition.Training).ToArray();
        var validation = eligible.Where(item => partitions[item.Record.SourceRowNumber] == MolecularPropertyPartition.Validation).ToArray();
        var test = eligible.Where(item => partitions[item.Record.SourceRowNumber] == MolecularPropertyPartition.Test).ToArray();
        if (training.Length == 0 || validation.Length == 0 || test.Length == 0)
        {
            throw new InvalidOperationException("The identity-grouped split did not produce non-empty train, validation and test partitions.");
        }

        var means = new double[FeatureCount];
        var scales = new double[FeatureCount];
        for (var feature = 0; feature < FeatureCount; feature++)
        {
            means[feature] = training.Average(item => item.Record.Descriptors[feature]!.Value);
            var variance = training.Average(item =>
            {
                var delta = item.Record.Descriptors[feature]!.Value - means[feature];
                return delta * delta;
            });
            scales[feature] = variance <= 0 || !double.IsFinite(variance) ? 1d : Math.Sqrt(variance);
        }

        var validationMae = new SortedDictionary<int, double>();
        foreach (var k in CandidateKValues.Where(candidate => candidate <= training.Length))
        {
            var errors = validation.Select(item => Math.Abs(
                PredictKnn(item.Record, training, means, scales, k) - item.Record.MeasuredLogSolubility!.Value));
            validationMae.Add(k, errors.Average());
        }
        if (validationMae.Count == 0)
        {
            throw new InvalidOperationException("The training partition is too small for the predefined KNN candidate values [3, 5, 7].");
        }

        var selectedK = validationMae.OrderBy(pair => pair.Value).ThenBy(pair => pair.Key).First().Key;
        var trainingMean = training.Average(item => item.Record.MeasuredLogSolubility!.Value);
        var trainingFingerprint = HashLines(training
            .OrderBy(item => item.Record.SourceRowNumber)
            .Select(item => $"{item.Record.SourceRowNumber}|{item.Record.CompoundIdentifier}|{item.Record.Smiles}|{string.Join('|', item.Record.Descriptors.Select(value => value!.Value.ToString("R", CultureInfo.InvariantCulture)))}|{item.Record.MeasuredLogSolubility!.Value.ToString("R", CultureInfo.InvariantCulture)}"));
        var preprocessingFingerprint = HashLines(means.Zip(scales, (mean, scale) =>
            $"{mean.ToString("R", CultureInfo.InvariantCulture)}|{scale.ToString("R", CultureInfo.InvariantCulture)}"));
        var meanFingerprint = HashLines([$"mean-v1|{datasetFingerprint}|{trainingFingerprint}|{trainingMean.ToString("R", CultureInfo.InvariantCulture)}"]);
        var knnFingerprint = HashLines([$"knn-v1|{datasetFingerprint}|{trainingFingerprint}|{preprocessingFingerprint}|{FeatureConfiguration}|k={selectedK}"]);
        var predictions = test
            .OrderBy(item => item.Record.SourceRowNumber)
            .SelectMany(item => new[]
            {
                new MolecularPropertyPrediction(item.Record.SourceRowNumber, item.Record.CompoundIdentifier, item.Record.Smiles,
                    MolecularPropertyPartition.Test, "TrainingMean", $"mean-v1-{meanFingerprint[..12]}", trainingMean),
                new MolecularPropertyPrediction(item.Record.SourceRowNumber, item.Record.CompoundIdentifier, item.Record.Smiles,
                    MolecularPropertyPartition.Test, "KNearestNeighbors", $"knn-v1-k{selectedK}-{knnFingerprint[..12]}",
                    PredictKnn(item.Record, training, means, scales, selectedK)),
            }).ToArray();

        return new MolecularPropertyRun(
            datasetFingerprint.ToLowerInvariant(),
            trainingFingerprint,
            meanFingerprint,
            knnFingerprint,
            randomSeed,
            selectedK,
            means,
            scales,
            splitRows.OrderBy(row => row.SourceRowNumber).ToArray(),
            predictions,
            validationMae);
    }

    private static IReadOnlyList<IdentityGroup> BuildIdentityGroups(IReadOnlyList<MolecularPropertyRecord> records)
    {
        var parent = Enumerable.Range(0, records.Count).ToArray();
        var identityOwners = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < records.Count; index++)
        {
            var record = records[index];
            Link($"id:{record.CompoundIdentifier}", index);
            Link($"smiles:{record.Smiles}", index);
        }

        var result = Enumerable.Range(0, records.Count)
            .GroupBy(Find)
            .Select(group =>
            {
                var members = group.Select(index => records[index]).ToArray();
                var groupKey = HashLines(members
                    .Select(record => $"{record.CompoundIdentifier}\u001f{record.Smiles}")
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal));
                return new IdentityGroup(groupKey, members);
            })
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .ToArray();
        return result;

        void Link(string identity, int index)
        {
            if (identity is "id:" or "smiles:")
            {
                return;
            }
            if (identityOwners.TryGetValue(identity, out var owner))
            {
                Union(owner, index);
            }
            else
            {
                identityOwners.Add(identity, index);
            }
        }

        int Find(int index)
        {
            if (parent[index] != index)
            {
                parent[index] = Find(parent[index]);
            }
            return parent[index];
        }

        void Union(int left, int right)
        {
            var leftRoot = Find(left);
            var rightRoot = Find(right);
            if (leftRoot != rightRoot)
            {
                parent[Math.Max(leftRoot, rightRoot)] = Math.Min(leftRoot, rightRoot);
            }
        }
    }

    private static string? GetExclusionReason(MolecularPropertyRecord record, bool conflictingIdentity)
    {
        if (conflictingIdentity) return "CONFLICTING_COMPOUND_IDENTIFIER";
        if (string.IsNullOrWhiteSpace(record.CompoundIdentifier)) return "MISSING_COMPOUND_IDENTIFIER";
        if (string.IsNullOrWhiteSpace(record.Smiles)) return "MISSING_SMILES";
        if (record.Descriptors.Count != FeatureCount) return "INVALID_DESCRIPTOR_COUNT";
        if (record.Descriptors.Any(value => value is null || !double.IsFinite(value.Value)))
            return "MISSING_OR_INVALID_DESCRIPTOR";
        if (record.MeasuredLogSolubility is not { } target || !double.IsFinite(target))
            return "MISSING_OR_INVALID_MEASURED_TARGET";
        return null;
    }

    private static Dictionary<int, MolecularPropertyPartition> AssignPartitions(
        IReadOnlyList<EligibleRecord> records,
        int randomSeed)
    {
        var groups = records.GroupBy(record => record.IdentityGroupKey, StringComparer.Ordinal)
            .Select(group => new
            {
                Key = group.Key,
                Records = group.ToArray(),
                Order = HashLines([$"{randomSeed}|{group.Key}"]),
            })
            .OrderBy(group => group.Order, StringComparer.Ordinal)
            .ToArray();
        var total = records.Count;
        var trainingTarget = (int)Math.Round(total * 0.70, MidpointRounding.AwayFromZero);
        var validationTarget = (int)Math.Round(total * 0.15, MidpointRounding.AwayFromZero);
        var assigned = new Dictionary<int, MolecularPropertyPartition>();
        var trainingCount = 0;
        var validationCount = 0;
        var remainingGroups = groups.Length;
        foreach (var group in groups)
        {
            var partition = trainingCount < trainingTarget && remainingGroups > 2
                ? MolecularPropertyPartition.Training
                : validationCount < validationTarget && remainingGroups > 1
                    ? MolecularPropertyPartition.Validation
                    : MolecularPropertyPartition.Test;
            foreach (var record in group.Records)
            {
                assigned.Add(record.Record.SourceRowNumber, partition);
            }
            if (partition == MolecularPropertyPartition.Training) trainingCount += group.Records.Length;
            if (partition == MolecularPropertyPartition.Validation) validationCount += group.Records.Length;
            remainingGroups--;
        }
        return assigned;
    }

    private static double PredictKnn(
        MolecularPropertyRecord query,
        IReadOnlyList<EligibleRecord> training,
        IReadOnlyList<double> means,
        IReadOnlyList<double> scales,
        int k)
    {
        return training
            .Select(item => new
            {
                item.Record.SourceRowNumber,
                item.Record.MeasuredLogSolubility,
                Distance = Enumerable.Range(0, FeatureCount)
                    .Sum(feature =>
                    {
                        var delta = (query.Descriptors[feature]!.Value - means[feature]) / scales[feature]
                            - (item.Record.Descriptors[feature]!.Value - means[feature]) / scales[feature];
                        return delta * delta;
                    }),
            })
            .OrderBy(item => item.Distance)
            .ThenBy(item => item.SourceRowNumber)
            .Take(k)
            .Average(item => item.MeasuredLogSolubility!.Value);
    }

    private static string HashLines(IEnumerable<string> lines)
    {
        var content = string.Join('\n', lines);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }

    private static bool IsSha256(string value) =>
        value.Length == 64 && value.All(Uri.IsHexDigit);

    private sealed record IdentityGroup(string Key, IReadOnlyList<MolecularPropertyRecord> Records);
    private sealed record EligibleRecord(MolecularPropertyRecord Record, string IdentityGroupKey);
}
