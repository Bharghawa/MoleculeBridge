using System.Text;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Ingestion;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Ingestion;

namespace MoleculeBridge.Tests.Ingestion;

public sealed class DelaneyEsolAdapterTests
{
    [Fact]
    public async Task Maps_public_log_solubility_as_target_independent_evidence_without_inventing_qualifier()
    {
        const string csv = "Compound ID,ESOL predicted log solubility in mols per litre,Minimum Degree,Molecular Weight,Number of H-Bond Donors,Number of Rings,Number of Rotatable Bonds,Polar Surface Area,SMILES,measured log solubility in mols per litre\n"
            + "ESOL-1,-1.2,1,100.5,1,2,3,45.6,CCO,-1.4\n";
        var parsed = await new ScientificSourceFileParser().ParseAsync(
            new MemoryStream(Encoding.UTF8.GetBytes(csv)), "delaney-esol.csv", new FileParseOptions());
        var adapter = new DelaneyEsolAdapter();

        var preview = adapter.Map(parsed);

        Assert.Equal(DataClassification.PublicHistorical, preview.Adapter.Classification);
        Assert.Null(preview.Adapter.Dataset.License);
        var mapped = Assert.Single(preview.Rows).Record as MolecularPropertyImportRecord;
        Assert.NotNull(mapped);
        Assert.Equal(-1.4, mapped.ModelInput.MeasuredLogSolubility);
        Assert.Equal(-1.2, mapped.ModelInput.PublishedEsolPrediction);
        Assert.Equal(new double?[] { 1, 100.5, 1, 2, 3, 45.6 }, mapped.ModelInput.Descriptors);
        Assert.Equal(AqueousSolubilityEndpoint.Endpoint, mapped.Observation.Endpoint);
        Assert.Equal(AqueousSolubilityEndpoint.Unit, mapped.Observation.OriginalUnit);
        Assert.Equal(ScientificContextKind.MolecularProperty, mapped.Observation.ContextKind);
        Assert.Null(mapped.Observation.TargetIdentifier);
        Assert.Null(mapped.Observation.AssayMethod);
        Assert.Null(mapped.Observation.Qualifier);
        Assert.Null(mapped.Observation.MeasuredAt);
        Assert.Null(mapped.Observation.AvailableAt);
    }

    [Fact]
    public async Task Keeps_missing_measurements_nullable_and_model_ineligible()
    {
        const string csv = "Compound ID,ESOL predicted log solubility in mols per litre,Minimum Degree,Molecular Weight,Number of H-Bond Donors,Number of Rings,Number of Rotatable Bonds,Polar Surface Area,SMILES,measured log solubility in mols per litre\n"
            + "ESOL-1,,1,100.5,1,2,3,45.6,CCO,\n";
        var parsed = await new ScientificSourceFileParser().ParseAsync(
            new MemoryStream(Encoding.UTF8.GetBytes(csv)), "delaney-esol.csv", new FileParseOptions());

        var adapted = Assert.Single(new DelaneyEsolAdapter().Map(parsed).Rows);
        var mapped = Assert.IsType<MolecularPropertyImportRecord>(adapted.Record);

        Assert.Null(mapped.Observation.OriginalValue);
        Assert.Equal(ExperimentalOutcomeStatus.Unavailable, mapped.Observation.Status);
        Assert.Null(mapped.ModelInput.MeasuredLogSolubility);
        Assert.False(adapted.IsRejected);
    }

    [Fact]
    public async Task Allows_a_missing_published_prediction_without_mapping_warning()
    {
        const string csv = "Compound ID,ESOL predicted log solubility in mols per litre,Minimum Degree,Molecular Weight,Number of H-Bond Donors,Number of Rings,Number of Rotatable Bonds,Polar Surface Area,SMILES,measured log solubility in mols per litre\n"
            + "ESOL-1,,1,100.5,1,2,3,45.6,CCO,-1.4\n";
        var parsed = await new ScientificSourceFileParser().ParseAsync(
            new MemoryStream(Encoding.UTF8.GetBytes(csv)), "delaney-esol.csv", new FileParseOptions());

        var adapted = Assert.Single(new DelaneyEsolAdapter().Map(parsed).Rows);
        var mapped = Assert.IsType<MolecularPropertyImportRecord>(adapted.Record);

        Assert.Null(mapped.ModelInput.PublishedEsolPrediction);
        Assert.DoesNotContain(adapted.Diagnostics,
            diagnostic => diagnostic.RuleCode == "MAP_INVALID_NUMBER"
                && diagnostic.Message.Contains("published ESOL prediction", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Marks_imported_local_outputs_as_model_origin_with_explicit_metadata()
    {
        const string metadata = "{\"dataset\":\"" + "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" + "\",\"seed\":42}";
        var csv = "program_key,cycle_key,compound_id,endpoint,predicted_value,unit,model_name,model_version,model_metadata_json,source_row_number,partition\n"
            + $"DELANEY-ESOL,ESOL-DATASET,ESOL-1,LogSolubility,-1.1,log10(mol/L),KNearestNeighbors,knn-v1,{Csv(metadata)},2,Test\n";
        var parsed = await new ScientificSourceFileParser().ParseAsync(
            new MemoryStream(Encoding.UTF8.GetBytes(csv)), "predictions.csv", new FileParseOptions());

        var adapter = new LocalMolecularPropertyPredictionAdapter();
        var mapped = Assert.IsType<PredictionImportRecord>(Assert.Single(adapter.Map(parsed).Rows).Record);

        Assert.Equal(DataClassification.PublicHistorical, adapter.Descriptor.Classification);
        Assert.Equal(PredictionOrigin.LocalModelOutput, mapped.Origin);
        Assert.Equal(ScoreType.MolecularProperty, mapped.ScoreType);
        Assert.Equal(ScoreDirection.Unknown, mapped.ScoreDirection);
        Assert.Equal(MeasurementQualifier.EqualTo, mapped.Qualifier);
        Assert.Null(mapped.PredictedAt);
        Assert.Equal(DelaneyEsolAdapter.CompoundIdentifierNamespace, mapped.CompoundIdentifierNamespace);
    }

    [Theory]
    [InlineData("Training")]
    [InlineData("Validation")]
    [InlineData("Unknown")]
    public async Task Rejects_local_model_outputs_outside_the_held_out_test_partition(string partition)
    {
        const string metadata = "{\"dataset\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\",\"seed\":42}";
        var csv = "program_key,cycle_key,compound_id,endpoint,predicted_value,unit,model_name,model_version,model_metadata_json,source_row_number,partition\n"
            + $"DELANEY-ESOL,ESOL-DATASET,ESOL-1,LogSolubility,-1.1,log10(mol/L),KNearestNeighbors,knn-v1,{Csv(metadata)},2,{partition}\n";
        var parsed = await new ScientificSourceFileParser().ParseAsync(
            new MemoryStream(Encoding.UTF8.GetBytes(csv)), "predictions.csv", new FileParseOptions());

        var mapped = Assert.Single(new LocalMolecularPropertyPredictionAdapter().Map(parsed).Rows);

        Assert.True(mapped.IsRejected);
        Assert.Null(mapped.Record);
        Assert.Contains(mapped.Diagnostics, diagnostic => diagnostic.RuleCode == "MAP_NON_TEST_PARTITION");
    }

    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
