using System.Globalization;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Ingestion;

namespace MoleculeBridge.Infrastructure.Ingestion;

internal sealed class HeaderMap(IReadOnlyList<SourceColumn> columns)
{
    private readonly Dictionary<string, int[]> _columns = columns
        .GroupBy(c => c.NormalizedHeader, StringComparer.Ordinal)
        .ToDictionary(g => g.Key, g => g.Select(c => c.Position - 1).ToArray(), StringComparer.Ordinal);

    public string? Get(ParsedSourceRow row, string header, ICollection<ImportDiagnostic> diagnostics, bool required = false)
    {
        var key = header.Trim().ToUpperInvariant();
        if (!_columns.TryGetValue(key, out var positions))
        {
            if (required)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_REQUIRED_HEADER", FindingSeverity.Error,
                    $"Required source field '{header}' is not present.", header));
            }
            return null;
        }

        if (positions.Length != 1)
        {
            diagnostics.Add(new ImportDiagnostic("MAP_AMBIGUOUS_HEADER", FindingSeverity.Error,
                $"Source field '{header}' has duplicate headers; position-based selection is required before mapping.", header,
                string.Join(",", positions.Select(p => (p + 1).ToString(CultureInfo.InvariantCulture)))));
            return null;
        }

        return positions[0] < row.Values.Count ? row.Values[positions[0]] : null;
    }

    public bool Has(string header) => _columns.TryGetValue(header.Trim().ToUpperInvariant(), out var positions) && positions.Length == 1;
}

internal static class AdapterParsing
{
    public static bool TryNumber(string? text, out double? value)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            value = null;
            return true;
        }

        if (double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && double.IsFinite(parsed))
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }

    public static bool TryTimestamp(string? text, out DateTimeOffset? value)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            value = null;
            return true;
        }

        if (DateTimeOffset.TryParse(text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed))
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }

    public static MeasurementQualifier? Qualifier(string? text, ICollection<ImportDiagnostic> diagnostics)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var parsed = text.Trim() switch
        {
            "=" or "==" or "EqualTo" => MeasurementQualifier.EqualTo,
            "<" or "LessThan" => MeasurementQualifier.LessThan,
            "<=" or "≤" or "LessThanOrEqualTo" => MeasurementQualifier.LessThanOrEqualTo,
            ">" or "GreaterThan" => MeasurementQualifier.GreaterThan,
            ">=" or "≥" or "GreaterThanOrEqualTo" => MeasurementQualifier.GreaterThanOrEqualTo,
            "~" or "≈" or "Approximately" => MeasurementQualifier.Approximately,
            _ => (MeasurementQualifier?)null,
        };

        if (parsed is null)
        {
            diagnostics.Add(new ImportDiagnostic("MAP_UNKNOWN_QUALIFIER", FindingSeverity.Warning,
                "Unknown measurement qualifier is preserved in raw evidence but not assigned a canonical qualifier.",
                ActualValue: text));
        }
        return parsed;
    }

    public static TEnum EnumValue<TEnum>(string? text, TEnum unknown, ICollection<ImportDiagnostic> diagnostics, string field)
        where TEnum : struct, Enum
    {
        if (!string.IsNullOrWhiteSpace(text) && Enum.TryParse<TEnum>(text.Trim(), true, out var value) && Enum.IsDefined(value))
        {
            return value;
        }

        diagnostics.Add(new ImportDiagnostic("MAP_UNKNOWN_ENUM", FindingSeverity.Warning,
            $"The '{field}' value is missing or unknown; the canonical value remains Unknown where supported.",
            field, text));
        return unknown;
    }

    public static ExperimentalOutcomeStatus? Outcome(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return Enum.TryParse<ExperimentalOutcomeStatus>(text.Trim(), true, out var status) && Enum.IsDefined(status)
            ? status
            : null;
    }
}

public sealed class SyntheticPredictionAdapter : IScientificDataAdapter
{
    public ImportAdapterDescriptor Descriptor { get; } = new(
        "synthetic-predictions",
        "Synthetic model predictions",
        "Imports explicitly synthetic numerical predictions from CSV or JSON.",
        DataClassification.Synthetic,
        ImportKind.Predictions,
        "synthetic-predictions/3",
        new SourceDatasetDescriptor(
            "synthetic-prediction-imports-v1", "[SYNTHETIC] Imported prediction files", DataClassification.Synthetic,
            Publisher: "MoleculeBridge synthetic import adapter",
            License: "Synthetic user-provided data; not experimental evidence.",
            Attribution: "User-supplied synthetic records imported for MoleculeBridge testing.",
            KnownLimitations: "All records must be synthetic. Model metadata and timestamps are never inferred."),
        [".csv", ".json"],
        new FileParseOptions());

    public bool SupportsFile(string fileName) => IsCsvOrJson(fileName);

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
            var target = header.Get(row, "target_id", diagnostics);
            var provider = header.Get(row, "provider", diagnostics);
            var modelName = header.Get(row, "model_name", diagnostics);
            var modelVersion = header.Get(row, "model_version", diagnostics);
            var endpoint = header.Get(row, "endpoint", diagnostics);
            var valueText = header.Get(row, "predicted_value", diagnostics);
            var unit = header.Get(row, "unit", diagnostics);
            var scoreTypeText = header.Get(row, "score_type", diagnostics);
            var scoreDirectionText = header.Get(row, "score_direction", diagnostics);
            var qualifierText = header.Get(row, "relation", diagnostics);
            var predictedAtText = header.Get(row, "predicted_at_utc", diagnostics);
            var sourcePredictionIdentifier = header.Get(row, "prediction_id", diagnostics);
            var sourceReference = header.Get(row, "source_reference", diagnostics);
            var supersedes = header.Get(row, "supersedes_prediction_id", diagnostics);
            var revisionReason = header.Get(row, "revision_reason", diagnostics);
            var identifierNamespace = header.Get(row, "compound_identifier_namespace", diagnostics);

            var numericOk = AdapterParsing.TryNumber(valueText, out var numericValue);
            if (!numericOk)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_INVALID_NUMBER", FindingSeverity.Error,
                    "Prediction value is not a finite invariant-culture number.", "finite numeric value", valueText));
            }
            var timestampOk = AdapterParsing.TryTimestamp(predictedAtText, out var predictedAt);
            if (!timestampOk)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_INVALID_TIMESTAMP", FindingSeverity.Error,
                    "Prediction timestamp is not a valid ISO-8601 timestamp.", "ISO-8601 timestamp", predictedAtText));
            }
            if (!string.IsNullOrWhiteSpace(supersedes) && string.IsNullOrWhiteSpace(revisionReason))
            {
                diagnostics.Add(new ImportDiagnostic("MAP_REVISION_REASON_REQUIRED", FindingSeverity.Error,
                    "A correction must identify its source prediction and provide a correction reason.",
                    "non-blank revision_reason", revisionReason));
            }

            var scoreType = AdapterParsing.EnumValue(scoreTypeText, ScoreType.Unknown, diagnostics, "score_type");
            var direction = AdapterParsing.EnumValue(scoreDirectionText, ScoreDirection.Unknown, diagnostics, "score_direction");
            var qualifier = AdapterParsing.Qualifier(qualifierText, diagnostics);
            var requiredMissing = string.IsNullOrWhiteSpace(program) || string.IsNullOrWhiteSpace(cycle) || string.IsNullOrWhiteSpace(compound);
            var rejected = requiredMissing || !numericOk || !timestampOk
                || (!string.IsNullOrWhiteSpace(supersedes) && string.IsNullOrWhiteSpace(revisionReason));

            IImportRecord? record = rejected ? null : new PredictionImportRecord(
                program!.Trim(), cycle!.Trim(), compound!.Trim(), NullIfBlank(target), NullIfBlank(provider), NullIfBlank(modelName),
                NullIfBlank(modelVersion), NullIfBlank(endpoint), valueText, numericValue, NullIfBlank(unit), scoreType, direction, qualifier,
                predictedAt, NullIfBlank(sourcePredictionIdentifier), NullIfBlank(sourceReference), NullIfBlank(supersedes), NullIfBlank(revisionReason),
                Origin: PredictionOrigin.SyntheticFixture,
                CompoundIdentifierNamespace: NullIfBlank(identifierNamespace));
            rows.Add(new AdaptedSourceRow(row, record, rejected, diagnostics));
        }
        return new AdapterPreview(Descriptor, rows, file.Diagnostics);
    }

    internal static bool IsCsvOrJson(string fileName) =>
        Path.GetExtension(fileName).Equals(".csv", StringComparison.OrdinalIgnoreCase)
        || Path.GetExtension(fileName).Equals(".json", StringComparison.OrdinalIgnoreCase);

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class SyntheticExperimentalAdapter : IScientificDataAdapter
{
    public ImportAdapterDescriptor Descriptor { get; } = new(
        "synthetic-experiments",
        "Synthetic experimental measurements",
        "Imports explicitly synthetic experimental observations and result states from CSV or JSON.",
        DataClassification.Synthetic,
        ImportKind.ExperimentalResults,
        "synthetic-experiments/3",
        new SourceDatasetDescriptor(
            "synthetic-experimental-imports-v1", "[SYNTHETIC] Imported experimental files", DataClassification.Synthetic,
            Publisher: "MoleculeBridge synthetic import adapter",
            License: "Synthetic user-provided data; not experimental evidence.",
            Attribution: "User-supplied synthetic records imported for MoleculeBridge testing.",
            KnownLimitations: "All records must be synthetic. Unsupported units remain unnormalized."),
        [".csv", ".json"],
        new FileParseOptions());

    public bool SupportsFile(string fileName) => SyntheticPredictionAdapter.IsCsvOrJson(fileName);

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
            var target = header.Get(row, "target_id", diagnostics);
            var sample = header.Get(row, "sample_id", diagnostics);
            var contextText = header.Get(row, "context_kind", diagnostics);
            var contextKind = ScientificContextKind.Assay;
            var contextOk = string.IsNullOrWhiteSpace(contextText)
                || (Enum.TryParse(contextText.Trim(), true, out contextKind) && Enum.IsDefined(contextKind));
            if (!contextOk)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_INVALID_CONTEXT", FindingSeverity.Error,
                    "Scientific context must be Assay or MolecularProperty.", "Assay or MolecularProperty", contextText));
            }
            var method = header.Get(row, "assay_method", diagnostics, required: contextKind == ScientificContextKind.Assay);
            var endpoint = header.Get(row, "endpoint", diagnostics, required: true);
            var protocol = header.Get(row, "protocol_version", diagnostics);
            var valueText = header.Get(row, "value", diagnostics);
            var unit = header.Get(row, "unit", diagnostics);
            var qualifierText = header.Get(row, "relation", diagnostics);
            var replicate = header.Get(row, "replicate_id", diagnostics);
            var statusText = header.Get(row, "result_status", diagnostics, required: true);
            var measuredAtText = header.Get(row, "measured_at_utc", diagnostics);
            var availableAtText = header.Get(row, "available_at_utc", diagnostics);
            var sourceReference = header.Get(row, "source_reference", diagnostics);
            var notes = header.Get(row, "notes", diagnostics);
            var identifierNamespace = header.Get(row, "compound_identifier_namespace", diagnostics);
            var propertyOk = contextKind != ScientificContextKind.MolecularProperty
                || (MoleculeBridge.Core.Scientific.AqueousSolubilityEndpoint.IsEndpoint(endpoint)
                    && string.Equals(unit?.Trim(), MoleculeBridge.Core.Scientific.AqueousSolubilityEndpoint.Unit, StringComparison.Ordinal)
                    && string.IsNullOrWhiteSpace(target));
            if (!propertyOk)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_INVALID_PROPERTY_CONTEXT", FindingSeverity.Error,
                    "Molecular-property imports require target-free LogSolubility in log10(mol/L).",
                    "LogSolubility; log10(mol/L); no target", $"{endpoint}; {unit}; {target}"));
            }

            var numberOk = AdapterParsing.TryNumber(valueText, out var numericValue);
            if (!numberOk)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_INVALID_NUMBER", FindingSeverity.Error,
                    "Measurement value is not a finite invariant-culture number.", "finite numeric value", valueText));
            }
            var measuredTimeOk = AdapterParsing.TryTimestamp(measuredAtText, out var measuredAt);
            var availableTimeOk = AdapterParsing.TryTimestamp(availableAtText, out var availableAt);
            if (!measuredTimeOk || !availableTimeOk)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_INVALID_TIMESTAMP", FindingSeverity.Error,
                    "Measurement or availability timestamp is not a valid ISO-8601 timestamp.", "ISO-8601 timestamp",
                    !measuredTimeOk ? measuredAtText : availableAtText));
            }

            var status = AdapterParsing.Outcome(statusText);
            if (status is null)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_UNKNOWN_OUTCOME", FindingSeverity.Error,
                    "A recognized experimental result status is required.", "Measured, Pending, Failed, Inconclusive, or Unavailable", statusText));
            }
            if (status is ExperimentalOutcomeStatus.Pending or ExperimentalOutcomeStatus.Unavailable && numericValue is not null)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_VALUE_CONFLICTS_WITH_STATUS", FindingSeverity.Error,
                    "Pending and unavailable results cannot have a numeric measurement.", "NULL measurement", valueText));
            }

            var requiredMissing = string.IsNullOrWhiteSpace(program) || string.IsNullOrWhiteSpace(cycle)
                || string.IsNullOrWhiteSpace(compound) || (contextKind == ScientificContextKind.Assay && string.IsNullOrWhiteSpace(method)) || string.IsNullOrWhiteSpace(endpoint);
            var rejected = requiredMissing || !contextOk || !propertyOk || !numberOk || !measuredTimeOk || !availableTimeOk || status is null
                || (status is ExperimentalOutcomeStatus.Pending or ExperimentalOutcomeStatus.Unavailable && numericValue is not null);
            var qualifier = AdapterParsing.Qualifier(qualifierText, diagnostics);

            IImportRecord? record = rejected ? null : new ExperimentalImportRecord(
                program!.Trim(), cycle!.Trim(), compound!.Trim(), NullIfBlank(target), NullIfBlank(sample), NullIfBlank(method), endpoint!.Trim(),
                NullIfBlank(protocol), valueText, numericValue, NullIfBlank(unit), qualifier, NullIfBlank(replicate), status!.Value,
                measuredAt, availableAt, NullIfBlank(sourceReference), NullIfBlank(notes), contextKind, NullIfBlank(identifierNamespace));
            rows.Add(new AdaptedSourceRow(row, record, rejected, diagnostics));
        }
        return new AdapterPreview(Descriptor, rows, file.Diagnostics);
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class HistoricalNominationAdapter : IScientificDataAdapter
{
    public ImportAdapterDescriptor Descriptor { get; } = new(
        "historical-nominations",
        "Historical computational nominations",
        "Maps nomination rows only when the source explicitly supplies program, round, participant, compound and nomination status.",
        DataClassification.PublicHistorical,
        ImportKind.Nominations,
        "historical-nominations/1",
        new SourceDatasetDescriptor(
            "historical-explicit-nominations-v1", "Historical computational nominations (explicit source mapping)", DataClassification.PublicHistorical,
            KnownLimitations: "No current CACHE file is mapped through this adapter. Source-specific nomination semantics require explicit field values."),
        [".csv", ".json"],
        new FileParseOptions());

    public bool SupportsFile(string fileName) => SyntheticPredictionAdapter.IsCsvOrJson(fileName);

    public AdapterPreview Map(ParsedSourceFile file)
    {
        var header = new HeaderMap(file.Columns);
        var rows = new List<AdaptedSourceRow>(file.Rows.Count);
        foreach (var row in file.Rows)
        {
            var diagnostics = new List<ImportDiagnostic>();
            if (row.IsBlank)
            {
                rows.Add(new AdaptedSourceRow(row, null, false, []));
                continue;
            }

            var program = header.Get(row, "program_key", diagnostics, required: true);
            var round = header.Get(row, "research_round", diagnostics, required: true);
            var participant = header.Get(row, "participant_id", diagnostics, required: true);
            var compound = header.Get(row, "compound_id", diagnostics, required: true);
            var statusText = header.Get(row, "nomination_status", diagnostics, required: true);
            var sourceReference = header.Get(row, "source_reference", diagnostics);

            var status = statusText?.Trim() switch
            {
                "Nominated" => NominationStatus.Nominated,
                "Withdrawn" => NominationStatus.Withdrawn,
                _ => (NominationStatus?)null,
            };
            if (status is null)
            {
                diagnostics.Add(new ImportDiagnostic("MAP_UNKNOWN_NOMINATION_STATUS", FindingSeverity.Error,
                    "Nomination status must be stated explicitly as Nominated or Withdrawn.", "Nominated or Withdrawn", statusText));
            }
            var rejected = string.IsNullOrWhiteSpace(program) || string.IsNullOrWhiteSpace(round)
                || string.IsNullOrWhiteSpace(participant) || string.IsNullOrWhiteSpace(compound) || status is null;
            IImportRecord? record = rejected ? null : new HistoricalNominationImportRecord(
                program!.Trim(), round!.Trim(), participant!.Trim(), compound!.Trim(), status!.Value,
                string.IsNullOrWhiteSpace(sourceReference) ? null : sourceReference.Trim());
            rows.Add(new AdaptedSourceRow(row, record, rejected, diagnostics));
        }

        return new AdapterPreview(Descriptor, rows, file.Diagnostics);
    }
}

public sealed class CacheRawSourceAdapter : IScientificDataAdapter
{
    private const string MainFile = "all_data_with_structures.csv";
    private const string ProgressionFile = "Round1_hits_advanced_to_Round2.csv";
    private static readonly SourceDatasetDescriptor CacheDataset = new(
        "cache1-zenodo-13820554-v2",
        "CACHE Challenge #1 — WDR domain of LRRK2",
        DataClassification.PublicHistorical,
        Publisher: "CACHE Challenge",
        PublishedIdentifier: "10.5281/zenodo.13820554",
        SourceUri: "https://zenodo.org/records/13820554",
        SourceVersion: "Zenodo record version 2",
        License: "CC BY 4.0",
        LicenseUri: "https://creativecommons.org/licenses/by/4.0/",
        Attribution: "CACHE Challenge #1, Zenodo record 13820554, CC BY 4.0.",
        KnownLimitations: "Repeated participant/CACHE-ID rows have unresolved grain. Rows are preserved without deduplication or inferred assay outcomes.");

    public ImportAdapterDescriptor Descriptor { get; } = new(
        "cache1-raw",
        "CACHE Challenge #1 raw source records",
        "Stages observed CACHE CSV rows as positional raw evidence; unresolved scientific mappings are recorded without creating predictions, nominations or experimental results.",
        DataClassification.PublicHistorical,
        ImportKind.RawSourceRecords,
        "cache1-raw/1",
        CacheDataset,
        [".csv"],
        new FileParseOptions());

    public bool SupportsFile(string fileName) =>
        Path.GetFileName(fileName).Equals(MainFile, StringComparison.OrdinalIgnoreCase)
        || Path.GetFileName(fileName).Equals(ProgressionFile, StringComparison.OrdinalIgnoreCase);

    public FileParseOptions GetParseOptions(string fileName) =>
        Path.GetFileName(fileName).Equals(ProgressionFile, StringComparison.OrdinalIgnoreCase)
            ? new FileParseOptions(';', HeaderRecordNumber: 2, EncodingName: "windows-1252")
            : new FileParseOptions(',', HeaderRecordNumber: 1, EncodingName: "utf-8");

    public AdapterPreview Map(ParsedSourceFile file)
    {
        var participantIndex = FindColumn(file.Columns, "PARTICIPANT", "PARTICIPANT ID");
        var compoundIndex = FindColumn(file.Columns, "CACHE ID", "CID");
        var roundIndex = FindColumn(file.Columns, "RESEARCH ROUND", "ROUND");
        var rows = new List<AdaptedSourceRow>(file.Rows.Count);
        foreach (var row in file.Rows)
        {
            if (row.IsBlank)
            {
                rows.Add(new AdaptedSourceRow(row, new RawOnlyImportRecord(null, null, null,
                    "Blank physical source row; no scientific record is inferred."), false,
                    [new ImportDiagnostic("CACHE_EMPTY_ROW", FindingSeverity.Information, "Blank source row is retained at its original physical location.")]));
                continue;
            }

            string? Get(int? index) => index is { } i && i < row.Values.Count && !string.IsNullOrWhiteSpace(row.Values[i])
                ? row.Values[i]!.Trim()
                : null;

            var participant = Get(participantIndex);
            var compound = Get(compoundIndex);
            var round = Get(roundIndex);
            var diagnostics = new List<ImportDiagnostic>
            {
                new("R19", FindingSeverity.Warning,
                    "CACHE source row retained as raw evidence; scientific record mapping is unresolved and no canonical prediction, nomination, or experimental result was generated.",
                    "source-grain and assay semantics reviewed", $"participant={participant ?? "unknown"}; compound_id={compound ?? "unknown"}; research_round={round ?? "not stated"}"),
            };
            rows.Add(new AdaptedSourceRow(row, new RawOnlyImportRecord(participant, compound, round,
                "Source row is preserved positionally. Participant/CACHE ID repeats and assay meanings have not been adjudicated."), false, diagnostics));
        }

        return new AdapterPreview(Descriptor, rows, file.Diagnostics);
    }

    private static int? FindColumn(IReadOnlyList<SourceColumn> columns, params string[] aliases)
    {
        var matching = columns.Where(c => aliases.Contains(c.NormalizedHeader, StringComparer.Ordinal)).ToArray();
        return matching.Length == 1 ? matching[0].Position - 1 : null;
    }
}
