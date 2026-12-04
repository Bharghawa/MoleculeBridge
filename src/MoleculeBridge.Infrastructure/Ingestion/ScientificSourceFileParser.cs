using System.Globalization;
using System.Text;
using System.Text.Json;
using CsvHelper;
using CsvHelper.Configuration;
using MoleculeBridge.Core.Ingestion;

namespace MoleculeBridge.Infrastructure.Ingestion;

public sealed class ScientificSourceFileParser : ISourceFileParser
{
    public async Task<ParsedSourceFile> ParseAsync(
        Stream source,
        string fileName,
        FileParseOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".csv" => await ParseCsvAsync(source, fileName, options, cancellationToken),
            ".json" => await ParseJsonAsync(source, fileName, cancellationToken),
            _ => throw new NotSupportedException($"File type '{extension}' is not supported. Use CSV or JSON."),
        };
    }

    private static async Task<ParsedSourceFile> ParseCsvAsync(
        Stream source,
        string fileName,
        FileParseOptions options,
        CancellationToken cancellationToken)
    {
        if (options.HeaderRecordNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Header record number must be at least one.");
        }

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding encoding;
        try
        {
            encoding = Encoding.GetEncoding(options.EncodingName, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"Unsupported text encoding '{options.EncodingName}'.", exception);
        }

        var diagnostics = new List<ImportDiagnostic>();
        var rows = new List<ParsedSourceRow>();
        var recordNumber = 0;
        var physicalLine = 0;
        IReadOnlyList<SourceColumn> columns = [];

        using var textReader = new StreamReader(source, encoding, detectEncodingFromByteOrderMarks: true, bufferSize: 4096, leaveOpen: true);
        var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = options.Delimiter.ToString(),
            HasHeaderRecord = false,
            IgnoreBlankLines = false,
            DetectDelimiter = false,
            Mode = CsvMode.RFC4180,
            BadDataFound = args => diagnostics.Add(new ImportDiagnostic(
                "PARSER_BAD_CSV_DATA", MoleculeBridge.Core.Domain.FindingSeverity.Error,
                "Malformed quoted CSV content was encountered.", ActualValue: $"record {args.Context?.Parser?.Row.ToString(CultureInfo.InvariantCulture) ?? "unknown"}")),
        };

        using var csv = new CsvReader(textReader, configuration);
        var parser = csv.Parser;
        while (await parser.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();
            recordNumber++;
            var rawRecord = parser.RawRecord ?? string.Empty;
            var startLine = physicalLine + 1;
            physicalLine += CountPhysicalLines(rawRecord);
            var values = (parser.Record ?? []).Select(v => (string?)v).ToArray();

            if (recordNumber == options.HeaderRecordNumber)
            {
                columns = BuildColumns(values, diagnostics);
                continue;
            }

            if (recordNumber < options.HeaderRecordNumber)
            {
                continue;
            }

            var isBlank = values.All(string.IsNullOrEmpty);
            var rowDiagnostics = new List<ImportDiagnostic>();
            if (isBlank)
            {
                rowDiagnostics.Add(new ImportDiagnostic("PARSER_EMPTY_ROW", MoleculeBridge.Core.Domain.FindingSeverity.Information,
                    "The physical source row is empty and is retained as raw evidence."));
            }
            if (!isBlank && values.Length != columns.Count)
            {
                rowDiagnostics.Add(new ImportDiagnostic("PARSER_FIELD_COUNT", MoleculeBridge.Core.Domain.FindingSeverity.Warning,
                    "The row field count differs from the header; all supplied cells are preserved positionally.",
                    columns.Count.ToString(CultureInfo.InvariantCulture), values.Length.ToString(CultureInfo.InvariantCulture)));
            }

            var padded = values.Length < columns.Count
                ? values.Concat(Enumerable.Repeat<string?>(null, columns.Count - values.Length)).ToArray()
                : values;
            var endLine = Math.Max(startLine, physicalLine);
            rows.Add(new ParsedSourceRow(startLine, endLine, $"lines {startLine}-{endLine}", padded,
                JsonSerializer.Serialize(padded), isBlank));
            diagnostics.AddRange(rowDiagnostics);
        }

        if (columns.Count == 0)
        {
            throw new InvalidDataException($"CSV file '{fileName}' does not contain header record {options.HeaderRecordNumber}.");
        }

        return new ParsedSourceFile(fileName, "CSV", GetStreamLength(source), columns, rows, diagnostics);
    }

    private static async Task<ParsedSourceFile> ParseJsonAsync(
        Stream source,
        string fileName,
        CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(source, new JsonDocumentOptions { MaxDepth = 64 }, cancellationToken);
        var root = document.RootElement;
        var sourcePrefix = "$";
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("records", out var records))
        {
            root = records;
            sourcePrefix = "$.records";
        }

        if (root.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("JSON import files must contain an array of objects or an array-of-arrays with a header row.");
        }

        var elements = root.EnumerateArray().ToArray();
        if (elements.Length == 0)
        {
            throw new InvalidDataException("JSON import file contains no records.");
        }

        var diagnostics = new List<ImportDiagnostic>();
        var rows = new List<ParsedSourceRow>();
        IReadOnlyList<SourceColumn> columns;
        var first = elements[0];
        var dataStart = 0;
        if (first.ValueKind == JsonValueKind.Object)
        {
            if (elements.Any(element => element.ValueKind != JsonValueKind.Object))
            {
                throw new InvalidDataException("A JSON object-record import cannot contain positional arrays or scalar records.");
            }
            if (elements.Any(element => element.EnumerateObject()
                    .GroupBy(property => property.Name, StringComparer.Ordinal).Any(group => group.Count() > 1)))
            {
                throw new InvalidDataException("JSON object records must not contain duplicate property names.");
            }
            columns = BuildColumns(elements.SelectMany(element => element.EnumerateObject().Select(p => p.Name))
                .Distinct(StringComparer.Ordinal).ToArray(), diagnostics);
        }
        else if (first.ValueKind == JsonValueKind.Array)
        {
            columns = BuildColumns(first.EnumerateArray().Select(ToCellString).ToArray(), diagnostics);
            dataStart = 1;
        }
        else
        {
            throw new InvalidDataException("JSON records must be objects or arrays.");
        }

        for (var index = dataStart; index < elements.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var element = elements[index];
            string?[] values;
            if (element.ValueKind == JsonValueKind.Object)
            {
                values = columns.Select(column => element.TryGetProperty(column.OriginalHeader, out var value)
                    ? ToCellString(value) : null).ToArray();
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                values = element.EnumerateArray().Select(ToCellString).ToArray();
            }
            else
            {
                values = [element.GetRawText()];
                diagnostics.Add(new ImportDiagnostic("PARSER_JSON_RECORD", MoleculeBridge.Core.Domain.FindingSeverity.Warning,
                    "A JSON array element is not an object or array and is retained as a single raw value.",
                    ActualValue: $"record {index + 1}"));
            }

            var isBlank = values.All(string.IsNullOrEmpty);
            if (!isBlank && values.Length != columns.Count)
            {
                diagnostics.Add(new ImportDiagnostic("PARSER_FIELD_COUNT", MoleculeBridge.Core.Domain.FindingSeverity.Warning,
                    "The record field count differs from the first record; all supplied cells are preserved positionally.",
                    columns.Count.ToString(CultureInfo.InvariantCulture), values.Length.ToString(CultureInfo.InvariantCulture)));
            }

            var padded = values.Length < columns.Count
                ? values.Concat(Enumerable.Repeat<string?>(null, columns.Count - values.Length)).ToArray()
                : values;
            var rowNumber = index + 1;
            rows.Add(new ParsedSourceRow(rowNumber, rowNumber, $"{sourcePrefix}[{index}]", padded, JsonSerializer.Serialize(padded), isBlank));
        }

        return new ParsedSourceFile(fileName, "JSON", GetStreamLength(source), columns, rows, diagnostics);
    }

    private static IReadOnlyList<SourceColumn> BuildColumns(IReadOnlyList<string?> headers, ICollection<ImportDiagnostic> diagnostics)
    {
        var columns = headers.Select((header, index) =>
        {
            var original = header ?? string.Empty;
            var normalized = original.Trim().TrimStart('\uFEFF').Trim().ToUpperInvariant();
            return new SourceColumn(index + 1, original, normalized);
        }).ToArray();

        foreach (var column in columns.Where(c => string.IsNullOrWhiteSpace(c.NormalizedHeader)))
        {
            diagnostics.Add(new ImportDiagnostic("PARSER_BLANK_HEADER", MoleculeBridge.Core.Domain.FindingSeverity.Warning,
                "A blank header is retained at its original column position.", ActualValue: column.Position.ToString(CultureInfo.InvariantCulture)));
        }

        foreach (var duplicate in columns.Where(c => c.NormalizedHeader.Length > 0)
                     .GroupBy(c => c.NormalizedHeader, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            diagnostics.Add(new ImportDiagnostic("PARSER_DUPLICATE_HEADER", MoleculeBridge.Core.Domain.FindingSeverity.Warning,
                "Duplicate headers are preserved as separate positional columns and are not name-collapsed.",
                ActualValue: $"{duplicate.Key} at positions {string.Join(", ", duplicate.Select(c => c.Position))}"));
        }

        return columns;
    }

    private static string? ToCellString(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => element.GetRawText(),
            _ => element.GetRawText(),
        };

    private static int CountPhysicalLines(string text)
    {
        var lines = 0;
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == '\r')
            {
                lines++;
                if (index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }
            }
            else if (text[index] == '\n')
            {
                lines++;
            }
        }
        return lines;
    }

    private static long GetStreamLength(Stream source) => source.CanSeek ? source.Length : 0;
}
