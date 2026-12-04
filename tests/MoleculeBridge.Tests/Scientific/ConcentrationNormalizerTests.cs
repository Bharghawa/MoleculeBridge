using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Tests.Scientific;

public class ConcentrationNormalizerTests
{
    [Theory]
    [InlineData(100, "nM", 1e-7)]
    [InlineData(0.1, "µM", 1e-7)]
    [InlineData(0.1, "μM", 1e-7)]
    [InlineData(0.1, "uM", 1e-7)]
    [InlineData(2, "mM", 2e-3)]
    [InlineData(500, "pM", 5e-10)]
    [InlineData(1e-7, "M", 1e-7)]
    public void Supported_concentration_units_normalize_to_molar(double value, string unit, double expectedMolar)
    {
        var molar = ConcentrationNormalizer.TryToMolar(value, unit);
        Assert.NotNull(molar);
        Assert.Equal(expectedMolar, molar.Value, 1e-18);
    }

    [Fact]
    public void One_hundred_nanomolar_is_pX_7()
    {
        Assert.Equal(7d, ConcentrationNormalizer.ToNegativeLog10(ConcentrationNormalizer.TryToMolar(100, "nM"))!.Value, 1e-9);
    }

    [Theory]
    [InlineData(null, "nM")]
    [InlineData(10d, null)]
    [InlineData(10d, "")]
    [InlineData(45d, "%")]
    [InlineData(10d, "ug/mL")]
    [InlineData(0d, "nM")]
    [InlineData(-5d, "nM")]
    [InlineData(double.NaN, "nM")]
    [InlineData(double.PositiveInfinity, "nM")]
    public void Unknown_missing_or_invalid_inputs_are_not_normalized_and_never_become_zero(double? value, string? unit)
    {
        Assert.Null(ConcentrationNormalizer.TryToMolar(value, unit));
    }

    [Fact]
    public void Underflow_does_not_create_a_zero_molar_measurement()
    {
        Assert.Null(ConcentrationNormalizer.TryToMolar(1e-320, "pM"));
    }

    [Theory]
    [InlineData("KD", 100, "nM", MeasurementQualifier.GreaterThan, "pKD", MeasurementQualifier.LessThan, 7)]
    [InlineData("Ki", 1, "µM", MeasurementQualifier.LessThanOrEqualTo, "pKi", MeasurementQualifier.GreaterThanOrEqualTo, 6)]
    [InlineData("IC50", 10, "nM", MeasurementQualifier.LessThan, "pIC50", MeasurementQualifier.GreaterThan, 8)]
    [InlineData("EC50", 1, "mM", MeasurementQualifier.GreaterThanOrEqualTo, "pEC50", MeasurementQualifier.LessThanOrEqualTo, 3)]
    public void Negative_log_conversion_uses_molar_scale_and_reverses_censored_inequalities(
        string endpoint,
        double value,
        string unit,
        MeasurementQualifier qualifier,
        string expectedEndpoint,
        MeasurementQualifier expectedQualifier,
        double expectedValue)
    {
        var converted = NegativeLogConcentrationConverter.TryConvert(endpoint, value, unit, qualifier);

        Assert.NotNull(converted);
        Assert.Equal(expectedEndpoint, converted.Endpoint);
        Assert.Equal(expectedQualifier, converted.Qualifier);
        Assert.Equal(expectedValue, converted.Value, 10);
    }

    [Theory]
    [InlineData("KD", 0, "nM")]
    [InlineData("KD", -1, "µM")]
    [InlineData("KD", 1, "µg/mL")]
    [InlineData("PercentBinding", 50, "%")]
    [InlineData("Unknown", 1, "M")]
    public void Log_conversion_rejects_invalid_units_values_and_endpoints(string endpoint, double value, string unit)
    {
        Assert.Null(NegativeLogConcentrationConverter.TryConvert(endpoint, value, unit, MeasurementQualifier.EqualTo));
    }
}
