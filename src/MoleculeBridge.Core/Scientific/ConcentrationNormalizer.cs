namespace MoleculeBridge.Core.Scientific;

/// <summary>
/// Converts concentrations in the supported units (M, mM, µM/uM, nM, pM) to molar. Any value it
/// cannot convert yields null. It never substitutes zero or a default.
/// </summary>
public static class ConcentrationNormalizer
{
    public const string MolarUnit = "M";
    public const string MethodVersion = "concentration-to-molar/1";

    private static readonly Dictionary<string, double> MolarFactors = new(StringComparer.Ordinal)
    {
        ["M"] = 1d,
        ["mM"] = 1e-3,
        ["µM"] = 1e-6,
        ["μM"] = 1e-6, // Greek mu (U+03BC); the entry above uses the micro sign (U+00B5).
        ["uM"] = 1e-6,
        ["nM"] = 1e-9,
        ["pM"] = 1e-12,
    };

    /// <summary>Returns the value in molar, or null when the unit is missing or unsupported, or the value is not finite and positive.</summary>
    public static double? TryToMolar(double? value, string? unit)
    {
        if (value is not { } v || !double.IsFinite(v) || v <= 0 || string.IsNullOrWhiteSpace(unit))
        {
            return null;
        }

        if (!MolarFactors.TryGetValue(unit.Trim(), out var factor))
        {
            return null;
        }

        var molar = v * factor;
        return double.IsFinite(molar) && molar > 0 ? molar : null;
    }

    /// <summary>pX = -log10(molar). Returns null for non-positive or non-finite input.</summary>
    public static double? ToNegativeLog10(double? molar) =>
        molar is { } m && double.IsFinite(m) && m > 0 ? -Math.Log10(m) : null;

    public static bool IsSupportedUnit(string? unit) =>
        !string.IsNullOrWhiteSpace(unit) && MolarFactors.ContainsKey(unit.Trim());
}
