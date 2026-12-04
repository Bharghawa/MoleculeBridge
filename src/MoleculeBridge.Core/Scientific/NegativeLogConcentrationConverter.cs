using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Core.Scientific;

public sealed record NegativeLogConcentration(
    string Endpoint,
    double Value,
    MeasurementQualifier? Qualifier,
    double MolarValue);

public static class NegativeLogConcentrationConverter
{
    public const string MethodVersion = "concentration-to-negative-log10/1";

    public static NegativeLogConcentration? TryConvert(
        string? endpoint,
        double? value,
        string? unit,
        MeasurementQualifier? qualifier)
    {
        var (source, target) = endpoint?.Trim().ToUpperInvariant() switch
        {
            "KD" => ("KD", "pKD"),
            "KI" => ("KI", "pKi"),
            "IC50" => ("IC50", "pIC50"),
            "EC50" => ("EC50", "pEC50"),
            _ => (null, null),
        };

        if (source is null || target is null)
        {
            return null;
        }

        var molar = ConcentrationNormalizer.TryToMolar(value, unit);
        var logValue = ConcentrationNormalizer.ToNegativeLog10(molar);
        return molar is null || logValue is null
            ? null
            : new NegativeLogConcentration(target, logValue.Value, Reverse(qualifier), molar.Value);
    }

    public static MeasurementQualifier? Reverse(MeasurementQualifier? qualifier) => qualifier switch
    {
        MeasurementQualifier.LessThan => MeasurementQualifier.GreaterThan,
        MeasurementQualifier.LessThanOrEqualTo => MeasurementQualifier.GreaterThanOrEqualTo,
        MeasurementQualifier.GreaterThan => MeasurementQualifier.LessThan,
        MeasurementQualifier.GreaterThanOrEqualTo => MeasurementQualifier.LessThanOrEqualTo,
        _ => qualifier,
    };
}
