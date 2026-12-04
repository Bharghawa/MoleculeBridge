using System.Globalization;
using System.Text.Json;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Ingestion;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Infrastructure.Ingestion;

public sealed class DelaneyEsolAdapter : IScientificDataAdapter
{
    public const string AdapterId = "deepchem-delaney-esol";
    public const string ProgramKey = "DELANEY-ESOL";
    public const string CycleKey = "ESOL-DATASET";
    public const string CompoundIdentifierNamespace = "deepchem-delaney-esol";

    public ImportAdapterDescriptor Descriptor { get; } = new(
        AdapterId,
        "DeepChem Delaney ESOL observations",
        "Maps the documented Delaney ESOL CSV columns to target-independent log-solubility observations and six explicit descriptors.",
        DataClassification.PublicHistorical,
        ImportKind.ExperimentalResults,
        "deepchem-delaney-esol/1",
        new SourceDatasetDescriptor(
            "deepchem-delaney-esol",
            "[PUBLIC HISTORICAL] DeepChem Delaney ESOL",
            DataClassification.PublicHistorical,
            Publisher: "DeepChem",
            PublishedIdentifier: "Delaney ESOL",
            KnownLimitations: "No local ESOL file was supplied when this mapping was implemented. Header compatibility, source version, license and attribution must be verified against the supplied file and its source documentation before reporting results. Numeric source values with no stated qualifier retain a null qualifier."),
        [".csv"],
        new FileParseOptions());

    public bool SupportsFile(string fileName) =>
        Path.GetExtension(fileName).Equals(".csv", StringComparison.OrdinalIgnoreCase);

    public AdapterPreview Map(ParsedSourceFile file)
    {
        var header = new HeaderMap(file.Columns);
        var rows = new List<AdaptedSourceRow>(file.Rows.Count);
        foreach (var row in file.Rows)
        {
            var diagnostics = new List<ImportDiagnostic>();
            if (row.IsBlank)
            {
                rows.Add(new AdaptedSourceRow(row, null, false,
                    [new ImportDiagnostic("MAP_EMPTY_ROW", FindingSeverity.Information, "Empty source row is retained as raw evidence.")]));
                continue;
            }

            var compoundId = Read(header, row, diagnostics, "Compound ID", true);
            var smiles = Read(header, row, diagnostics, "SMILES", true);
            var measuredText = Read(header, row, diagnostics, "measured log solubility in mols per litre", true);
            var publishedPredictionText = Read(header, row, diagnostics, "ESOL predicted log solubility in mols per litre", false);
            var descriptorTexts = new[]
            {
                Read(header, row, diagnostics, "Minimum Degree", true),
                Read(header, row, diagnostics, "Molecular Weight", true),
                Read(header, row, diagnostics, "Number of H-Bond Donors", true),
                Read(header, row, diagnostics, "Number of Rings", true),
                Read(header, row, diagnostics, "Number of Rotatable Bonds", true),
                Read(header, row, diagnostics, "Polar Surface Area", true),
            };

            var descriptors = descriptorTexts.Select(text => ParseNumber(text, diagnostics, "descriptor")).ToArray();
            var measured = ParseNumber(measuredText, diagnostics, "measured log solubility");
            var publishedPrediction = ParseNumber(publishedPredictionText, diagnostics, "published ESOL prediction", required: false);
            var identifier = NullIfBlank(compoundId) ?? string.Empty;
            var originalValueText = NullIfBlank(measuredText);
            var input = new MolecularPropertyRecord(
                row.RowNumber,
                identifier,
                NullIfBlank(smiles) ?? string.Empty,
                descriptors,
                measured,
                publishedPrediction);
            var observation = new ExperimentalImportRecord(
                ProgramKey,
                CycleKey,
                identifier,
                TargetIdentifier: null,
                SampleIdentifier: null,
                AssayMethod: null,
                Endpoint: AqueousSolubilityEndpoint.Endpoint,
                ProtocolVersion: null,
                OriginalValueText: originalValueText,
                OriginalValue: measured,
                OriginalUnit: AqueousSolubilityEndpoint.Unit,
                Qualifier: null,
                ReplicateIdentifier: null,
                Status: measured is null ? ExperimentalOutcomeStatus.Unavailable : ExperimentalOutcomeStatus.Measured,
                MeasuredAt: null,
                AvailableAt: null,
                SourceReference: null,
                Notes: null,
                ContextKind: ScientificContextKind.MolecularProperty,
                CompoundIdentifierNamespace: CompoundIdentifierNamespace);

            if (measuredText is not null && measured is null)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_INVALID_MEASUREMENT", FindingSeverity.Warning,
                    "The non-empty measured property text is not a finite invariant-culture number; raw evidence is retained and no numeric value is assigned.",
                    "finite numeric value", measuredText));
            }
            if (compoundId is null || smiles is null)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_MISSING_IDENTITY", FindingSeverity.Warning,
                    "A missing compound identifier or SMILES prevents model eligibility; the original row remains preserved."));
            }

            rows.Add(new AdaptedSourceRow(row, new MolecularPropertyImportRecord(observation, input), false, diagnostics));
        }

        return new AdapterPreview(Descriptor, rows, file.Diagnostics);
    }

    private static string? Read(
        HeaderMap header,
        ParsedSourceRow row,
        ICollection<ImportDiagnostic> diagnostics,
        string name,
        bool required) =>
        header.Get(row, name, diagnostics, required);

    private static double? ParseNumber(string? text, ICollection<ImportDiagnostic> diagnostics, string field, bool required = true)
    {
        if (string.IsNullOrWhiteSpace(text) && !required)
        {
            return null;
        }

        if (AdapterParsing.TryNumber(text, out var value))
        {
            return value;
        }

        diagnostics.Add(new ImportDiagnostic("MAP_INVALID_NUMBER", FindingSeverity.Warning,
            $"The {field} field is not a finite invariant-culture number; its source text remains available in raw evidence.",
            "finite numeric value", text));
        return null;
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class LocalMolecularPropertyPredictionAdapter : IScientificDataAdapter
{
    public const string AdapterId = "local-molecular-property-predictions";

    public ImportAdapterDescriptor Descriptor { get; } = new(
        AdapterId,
        "Local molecular-property model predictions",
        "Imports test-partition outputs produced by the dependency-free local C# molecular-property models.",
        DataClassification.PublicHistorical,
        ImportKind.Predictions,
        "local-molecular-property-predictions/1",
        new SourceDatasetDescriptor(
            "deepchem-delaney-esol-local-model-output",
            "[LOCAL MODEL OUTPUT] Delaney ESOL",
            DataClassification.PublicHistorical,
            Publisher: "MoleculeBridge local C# execution",
            PublishedIdentifier: "Derived from a user-supplied DeepChem Delaney ESOL file",
            KnownLimitations: "This adapter is for local model outputs only. The source-file checksum and training/model fingerprints are carried in model metadata; no prediction time is inferred."),
        [".csv"],
        new FileParseOptions());

    public bool SupportsFile(string fileName) =>
        Path.GetExtension(fileName).Equals(".csv", StringComparison.OrdinalIgnoreCase);

    public AdapterPreview Map(ParsedSourceFile file)
    {
        var header = new HeaderMap(file.Columns);
        var rows = new List<AdaptedSourceRow>(file.Rows.Count);
        foreach (var row in file.Rows)
        {
            var diagnostics = new List<ImportDiagnostic>();
            if (row.IsBlank)
            {
                rows.Add(new AdaptedSourceRow(row, null, false,
                    [new ImportDiagnostic("MAP_EMPTY_ROW", FindingSeverity.Information, "Empty source row is retained as raw evidence.")]));
                continue;
            }

            var program = header.Get(row, "program_key", diagnostics, required: true);
            var cycle = header.Get(row, "cycle_key", diagnostics, required: true);
            var compound = header.Get(row, "compound_id", diagnostics, required: true);
            var endpoint = header.Get(row, "endpoint", diagnostics, required: true);
            var valueText = header.Get(row, "predicted_value", diagnostics, required: true);
            var unit = header.Get(row, "unit", diagnostics, required: true);
            var modelName = header.Get(row, "model_name", diagnostics, required: true);
            var modelVersion = header.Get(row, "model_version", diagnostics, required: true);
            var modelMetadata = header.Get(row, "model_metadata_json", diagnostics, required: true);
            var sourceRowText = header.Get(row, "source_row_number", diagnostics, required: true);
            var partitionText = header.Get(row, "partition", diagnostics, required: true);
            var numericOk = AdapterParsing.TryNumber(valueText, out var value);
            var sourceRowOk = int.TryParse(sourceRowText, NumberStyles.None, CultureInfo.InvariantCulture, out var sourceRowNumber)
                && sourceRowNumber > 0;
            var isTestPartition = Enum.TryParse<MolecularPropertyPartition>(partitionText, true, out var partition)
                && partition == MolecularPropertyPartition.Test;
            if (!numericOk)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_INVALID_NUMBER", FindingSeverity.Error,
                    "Predicted molecular-property value must be finite.", "finite numeric value", valueText));
            }
            if (!sourceRowOk)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_INVALID_SOURCE_ROW", FindingSeverity.Error,
                    "A positive original source row number is required to preserve training/test provenance.", "positive integer", sourceRowText));
            }
            if (!isTestPartition)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_NON_TEST_PARTITION", FindingSeverity.Error,
                    "Only held-out test-partition predictions may enter the evaluation pipeline.", "Test", partitionText));
            }
            if (string.IsNullOrWhiteSpace(modelMetadata) || !TryParseJson(modelMetadata))
            {
                diagnostics.Add(new ImportDiagnostic("MAP_INVALID_MODEL_METADATA", FindingSeverity.Error,
                    "Valid model metadata JSON is required for local model outputs.", "JSON object", modelMetadata));
            }

            var rejected = string.IsNullOrWhiteSpace(program) || string.IsNullOrWhiteSpace(cycle)
                || string.IsNullOrWhiteSpace(compound) || string.IsNullOrWhiteSpace(endpoint)
                || string.IsNullOrWhiteSpace(unit) || string.IsNullOrWhiteSpace(modelName)
                || string.IsNullOrWhiteSpace(modelVersion) || !numericOk || !sourceRowOk || !isTestPartition
                || string.IsNullOrWhiteSpace(modelMetadata) || !TryParseJson(modelMetadata);
            IImportRecord? record = rejected ? null : new PredictionImportRecord(
                program!.Trim(),
                cycle!.Trim(),
                compound!.Trim(),
                TargetIdentifier: null,
                ModelProvider: "MoleculeBridge local C#",
                ModelName: modelName!.Trim(),
                ModelVersion: modelVersion!.Trim(),
                Endpoint: endpoint!.Trim(),
                OriginalValueText: valueText,
                PredictedValue: value,
                Unit: unit!.Trim(),
                ScoreType: ScoreType.MolecularProperty,
                ScoreDirection: ScoreDirection.Unknown,
                Qualifier: MeasurementQualifier.EqualTo,
                PredictedAt: null,
                SourcePredictionIdentifier: $"row-{sourceRowNumber}",
                SourceReference: $"source-row:{sourceRowNumber}",
                SupersedesSourcePredictionId: null,
                RevisionReason: null,
                Origin: PredictionOrigin.LocalModelOutput,
                CompoundIdentifierNamespace: DelaneyEsolAdapter.CompoundIdentifierNamespace,
                ModelMetadataJson: modelMetadata);
            rows.Add(new AdaptedSourceRow(row, record, rejected, diagnostics));
        }

        return new AdapterPreview(Descriptor, rows, file.Diagnostics);
    }

    private static bool TryParseJson(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
