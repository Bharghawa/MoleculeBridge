using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MoleculeBridge.Core.Scientific;

/// <summary>
/// One generated synthetic row. Descriptor and measurement values come from a documented formula with
/// pseudo-random noise; they are software-demonstration data, not chemistry or laboratory evidence.
/// </summary>
public sealed record SyntheticMolecularPropertyRow(
    int SourceRowNumber,
    string CompoundIdentifier,
    string StructureToken,
    IReadOnlyList<double> Descriptors,
    double? MeasuredLogSolubility);

public sealed record SyntheticMolecularPropertyDataset(
    string GeneratorVersion,
    ulong Seed,
    IReadOnlyList<SyntheticMolecularPropertyRow> Rows,
    string Sha256)
{
    public const string CurrentGeneratorVersion = "synthetic-molecular-property-generator/1";
    public const ulong DefaultSeed = 20260901UL;
    public const int DefaultRowCount = 160;
    public const string IdentifierPrefix = "SYN-MOL-";
    public const string StructureTokenPrefix = "SYNTHETIC-NO-STRUCTURE-";

    /// <summary>Rows deliberately generated without a measurement to exercise missing-value handling.</summary>
    public static readonly IReadOnlyList<int> MissingMeasurementRows = [17, 58, 101, 143];

    public const string FormulaDescription =
        "logS = 0.80 - 0.0070*MW - 0.30*Rings - 0.05*RotatableBonds + 0.25*HBD + 0.004*PSA - 0.10*MinimumDegree + N(0, 0.45)";

    public IReadOnlyList<MolecularPropertyRecord> ToModelRecords() =>
        Rows.Select(row => new MolecularPropertyRecord(
            row.SourceRowNumber,
            row.CompoundIdentifier,
            row.StructureToken,
            row.Descriptors.Select(value => (double?)value).ToArray(),
            row.MeasuredLogSolubility,
            null)).ToArray();

    public static SyntheticMolecularPropertyDataset Generate(ulong seed = DefaultSeed, int rowCount = DefaultRowCount)
    {
        if (rowCount is < 20 or > 999)
        {
            throw new ArgumentOutOfRangeException(nameof(rowCount), "Synthetic dataset size must be between 20 and 999 rows.");
        }

        var random = new SplitMix64(seed);
        var rows = new List<SyntheticMolecularPropertyRow>(rowCount);
        var missing = MissingMeasurementRows.ToHashSet();
        for (var index = 1; index <= rowCount; index++)
        {
            var size = random.NextGaussian();
            var minimumDegree = random.NextDouble() switch { < 0.55 => 1d, < 0.90 => 2d, _ => 3d };
            var molecularWeight = Math.Round(Math.Clamp(260 + 85 * size + 25 * random.NextGaussian(), 80, 520), 2);
            var rings = Math.Clamp(Math.Round(1.6 + 1.1 * size + 0.6 * random.NextGaussian()), 0, 5);
            var rotatable = Math.Clamp(Math.Round(3.5 + 2.0 * size + 1.5 * random.NextGaussian()), 0, 10);
            var donors = Math.Clamp(Math.Round(1.2 + 1.0 * random.NextGaussian()), 0, 5);
            var polarSurfaceArea = Math.Round(Math.Clamp(20 + 18 * donors + 10 * size + 12 * random.NextGaussian(), 0, 140), 2);
            var noise = 0.45 * random.NextGaussian();
            var logSolubility = Math.Round(
                0.80 - 0.0070 * molecularWeight - 0.30 * rings - 0.05 * rotatable + 0.25 * donors
                + 0.004 * polarSurfaceArea - 0.10 * minimumDegree + noise, 3);
            rows.Add(new SyntheticMolecularPropertyRow(
                index,
                $"{IdentifierPrefix}{index:000}",
                $"{StructureTokenPrefix}{index:000}",
                [minimumDegree, molecularWeight, donors, rings, rotatable, polarSurfaceArea],
                missing.Contains(index) ? null : logSolubility));
        }

        var canonical = BuildCanonicalText(rows);
        var sha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        return new SyntheticMolecularPropertyDataset(CurrentGeneratorVersion, seed, rows, sha);
    }

    public static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string BuildCanonicalText(IEnumerable<SyntheticMolecularPropertyRow> rows)
    {
        var builder = new StringBuilder();
        builder.Append(CurrentGeneratorVersion).Append('\n');
        foreach (var row in rows)
        {
            builder.Append(row.SourceRowNumber.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(row.CompoundIdentifier).Append('|')
                .Append(row.StructureToken).Append('|')
                .Append(string.Join('|', row.Descriptors.Select(Format))).Append('|')
                .Append(row.MeasuredLogSolubility is { } value ? Format(value) : string.Empty)
                .Append('\n');
        }
        return builder.ToString();
    }

    private sealed class SplitMix64(ulong seed)
    {
        private ulong _state = seed;
        private double? _spare;

        public ulong Next()
        {
            var z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public double NextDouble() => (Next() >> 11) * (1.0 / (1UL << 53));

        public double NextGaussian()
        {
            if (_spare is { } spare)
            {
                _spare = null;
                return spare;
            }

            double u;
            do
            {
                u = NextDouble();
            }
            while (u <= double.Epsilon);
            var v = NextDouble();
            var radius = Math.Sqrt(-2.0 * Math.Log(u));
            _spare = radius * Math.Sin(2 * Math.PI * v);
            return radius * Math.Cos(2 * Math.PI * v);
        }
    }
}
