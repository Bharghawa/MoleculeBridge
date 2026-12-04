using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Ingestion;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Infrastructure.Ingestion;

public sealed class ScientificImportOptions
{
    public long MaximumFileSizeBytes { get; set; } = 25 * 1024 * 1024;
    public string EvidenceStorageDirectory { get; set; } = "App_Data/import-evidence";
}

public sealed class ImportAdapterNotFoundException(string adapterId)
    : KeyNotFoundException($"Import adapter '{adapterId}' is not registered.");

public sealed class ImportFileChangedException()
    : Exception("The uploaded file checksum differs from the preview checksum. Preview the current file before committing it.");

public sealed class ImportFileTooLargeException(long maximumBytes)
    : Exception($"The file exceeds the configured {maximumBytes.ToString(CultureInfo.InvariantCulture)} byte limit.");

public sealed class DuplicateImportException(Guid existingBatchId)
    : InvalidOperationException($"This dataset, file checksum, mapping version, and import kind have already been committed as batch {existingBatchId:D}.")
{
    public Guid ExistingBatchId { get; } = existingBatchId;
}

public sealed class ImportClassificationException(string message) : InvalidOperationException(message);

public sealed class SourceFileHasher : ISourceFileHasher
{
    public async Task<string> ComputeSha256Async(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        var digest = await SHA256.HashDataAsync(source, cancellationToken);
        return Convert.ToHexStringLower(digest);
    }
}

public sealed class ScientificImportPreviewService(
    IEnumerable<IScientificDataAdapter> adapters,
    ISourceFileParser parser,
    ISourceFileHasher hasher,
    Microsoft.EntityFrameworkCore.IDbContextFactory<MoleculeBridgeDbContext> contextFactory,
    Microsoft.Extensions.Options.IOptions<ScientificImportOptions> options) : IImportPreviewService
{
    private readonly IReadOnlyDictionary<string, IScientificDataAdapter> _adapters =
        adapters.ToDictionary(a => a.Descriptor.Id, StringComparer.OrdinalIgnoreCase);

    public async Task<ImportPreviewResult> PreviewAsync(
        string adapterId,
        string fileName,
        Stream source,
        CancellationToken cancellationToken = default)
    {
        var adapter = ResolveAdapter(adapterId);
        var safeName = ImportFileUtilities.SanitizeFileName(fileName);
        EnsureSupportedFile(adapter, safeName);
        var bytes = await ImportFileUtilities.ReadBoundedAsync(source, options.Value.MaximumFileSizeBytes, cancellationToken);
        var hash = await HashAsync(bytes, cancellationToken);
        var parsed = await ParseAsync(bytes, safeName, adapter, cancellationToken);
        var mapped = adapter.Map(parsed);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var dataset = await context.SourceDatasets.AsNoTracking()
            .SingleOrDefaultAsync(d => d.Key == adapter.Descriptor.Dataset.Key, cancellationToken);
        var duplicate = dataset is not null && await context.FindExistingImportAsync(
            dataset.Id, hash, adapter.Descriptor.MappingVersion, adapter.Descriptor.Kind, cancellationToken) is not null;

        var previewRows = mapped.Rows.Take(20).Select(r => new PreviewSourceRecord(
            r.SourceRow.RowNumber,
            r.SourceRow.EndRowNumber,
            r.SourceRow.SourceLocation,
            r.SourceRow.Values,
            r.SourceRow.IsBlank,
            !r.IsRejected && r.Record is not null and not RawOnlyImportRecord,
            !r.IsRejected && r.Record is RawOnlyImportRecord,
            r.Diagnostics)).ToArray();

        return new ImportPreviewResult(
            adapter.Descriptor.Id,
            safeName,
            parsed.FileType,
            bytes.LongLength,
            hash,
            adapter.Descriptor.Dataset,
            adapter.Descriptor.Classification,
            adapter.Descriptor.MappingVersion,
            adapter.Descriptor.Kind,
            mapped.Rows.Count,
            parsed.Columns,
            previewRows,
            SummarizeDiagnostics(mapped),
            mapped.Rows.Count(r => !r.IsRejected && r.Record is not null and not RawOnlyImportRecord),
            mapped.Rows.Count(r => r.IsRejected),
            mapped.Rows.Count(r => !r.IsRejected && r.Record is RawOnlyImportRecord),
            duplicate);
    }

    internal static IScientificDataAdapter ResolveAdapter(
        IEnumerable<IScientificDataAdapter> adapters,
        string adapterId)
    {
        var adapter = adapters.SingleOrDefault(a => string.Equals(a.Descriptor.Id, adapterId, StringComparison.OrdinalIgnoreCase));
        return adapter ?? throw new ImportAdapterNotFoundException(adapterId);
    }

    private IScientificDataAdapter ResolveAdapter(string adapterId) => ResolveAdapter(
        _adapters.Values, adapterId);

    internal static void EnsureSupportedFile(IScientificDataAdapter adapter, string fileName)
    {
        if (!adapter.SupportsFile(fileName))
        {
            throw new NotSupportedException($"Adapter '{adapter.Descriptor.Id}' does not support file '{fileName}'. Supported extensions: {string.Join(", ", adapter.Descriptor.SupportedExtensions)}.");
        }
    }

    internal async Task<ParsedSourceFile> ParseAsync(
        byte[] bytes,
        string fileName,
        IScientificDataAdapter adapter,
        CancellationToken cancellationToken)
    {
        await using var stream = new MemoryStream(bytes, writable: false);
        return await parser.ParseAsync(stream, fileName, adapter.GetParseOptions(fileName), cancellationToken);
    }

    internal async Task<string> HashAsync(byte[] bytes, CancellationToken cancellationToken)
    {
        await using var stream = new MemoryStream(bytes, writable: false);
        return await hasher.ComputeSha256Async(stream, cancellationToken);
    }

    private static IReadOnlyList<ImportDiagnostic> SummarizeDiagnostics(AdapterPreview preview) =>
        preview.Diagnostics
            .Concat(preview.Rows.SelectMany(r => r.Diagnostics))
            .GroupBy(d => (d.RuleCode, d.Severity, d.Message, d.ExpectedValue), StringTupleComparer.Instance)
            .Select(g => new ImportDiagnostic(g.Key.RuleCode, g.Key.Severity, g.Key.Message, g.Key.ExpectedValue,
                g.Count() == 1 ? g.First().ActualValue : $"{g.Count().ToString(CultureInfo.InvariantCulture)} occurrence(s)"))
            .Take(100)
            .ToArray();

    private sealed class StringTupleComparer : IEqualityComparer<(string RuleCode, FindingSeverity Severity, string Message, string? ExpectedValue)>
    {
        public static StringTupleComparer Instance { get; } = new();
        public bool Equals((string RuleCode, FindingSeverity Severity, string Message, string? ExpectedValue) x,
            (string RuleCode, FindingSeverity Severity, string Message, string? ExpectedValue) y) =>
            x.RuleCode == y.RuleCode && x.Severity == y.Severity && x.Message == y.Message && x.ExpectedValue == y.ExpectedValue;

        public int GetHashCode((string RuleCode, FindingSeverity Severity, string Message, string? ExpectedValue) value) =>
            HashCode.Combine(value.RuleCode, value.Severity, value.Message, value.ExpectedValue);
    }
}

public sealed class ScientificImportService(
    IEnumerable<IScientificDataAdapter> adapters,
    ISourceFileParser parser,
    ISourceFileHasher hasher,
    Microsoft.EntityFrameworkCore.IDbContextFactory<MoleculeBridgeDbContext> contextFactory,
    Microsoft.Extensions.Options.IOptions<ScientificImportOptions> options,
    Microsoft.Extensions.Logging.ILogger<ScientificImportService> logger) : IScientificImportService
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> ImportLocks = new(StringComparer.Ordinal);
    private readonly IReadOnlyDictionary<string, IScientificDataAdapter> _adapters =
        adapters.ToDictionary(a => a.Descriptor.Id, StringComparer.OrdinalIgnoreCase);

    public async Task<ImportSummary> CommitAsync(
        string adapterId,
        string fileName,
        Stream source,
        string expectedSha256,
        CancellationToken cancellationToken = default)
    {
        if (!EvidenceHash.IsSha256(expectedSha256))
        {
            throw new ArgumentException("Expected SHA-256 must be 64 hexadecimal characters.", nameof(expectedSha256));
        }

        var adapter = ScientificImportPreviewService.ResolveAdapter(_adapters.Values, adapterId);
        var safeName = ImportFileUtilities.SanitizeFileName(fileName);
        ScientificImportPreviewService.EnsureSupportedFile(adapter, safeName);
        var bytes = await ImportFileUtilities.ReadBoundedAsync(source, options.Value.MaximumFileSizeBytes, cancellationToken);

        await using var hashStream = new MemoryStream(bytes, writable: false);
        var checksum = await hasher.ComputeSha256Async(hashStream, cancellationToken);
        if (!string.Equals(checksum, expectedSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new ImportFileChangedException();
        }

        var parsed = await ParseAsync(bytes, safeName, adapter, cancellationToken);
        var mapped = adapter.Map(parsed);
        ValidateAdapterClassification(adapter);

        var lockKey = $"{adapter.Descriptor.Dataset.Key}|{checksum}|{adapter.Descriptor.MappingVersion}|{adapter.Descriptor.Kind}";
        var gate = ImportLocks.GetOrAdd(lockKey, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            var dataset = await EnsureDatasetAsync(context, adapter.Descriptor.Dataset, cancellationToken);
            EnsureClassification(dataset.DataClassification, adapter.Descriptor.Classification, "Source dataset");
            var existing = await context.FindExistingImportAsync(dataset.Id, checksum, adapter.Descriptor.MappingVersion,
                adapter.Descriptor.Kind, cancellationToken);
            if (existing is not null)
            {
                throw new DuplicateImportException(existing.Id);
            }

            var evidenceDirectory = ResolveEvidenceDirectory(options.Value.EvidenceStorageDirectory);
            await ImportEvidenceStore.PreserveAsync(evidenceDirectory, safeName, checksum, bytes, cancellationToken);

            var now = DateTimeOffset.UtcNow;
            var importBatch = new ImportBatch
            {
                SourceDatasetId = dataset.Id,
                Kind = adapter.Descriptor.Kind,
                SourceFileName = safeName,
                SourceFileSha256 = checksum,
                SourceFileSizeBytes = bytes.LongLength,
                MappingVersion = adapter.Descriptor.MappingVersion,
                Status = ImportBatchStatus.Staged,
                SourceRowCount = mapped.Rows.Count,
                StartedAt = now,
            };
            context.ImportBatches.Add(importBatch);

            var addedPredictions = new Dictionary<string, PredictionBatch>(StringComparer.Ordinal);
            var counters = new ImportCounters();
            var stagedRows = new List<(AdaptedSourceRow Adapted, RawSourceRecord Raw, IReadOnlyList<ImportDiagnostic> Diagnostics)>();
            foreach (var adapted in mapped.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var raw = new RawSourceRecord
                {
                    ImportBatch = importBatch,
                    RowNumber = adapted.SourceRow.RowNumber,
                    ColumnRange = adapted.SourceRow.Values.Count == 0 ? null : $"1-{adapted.SourceRow.Values.Count}",
                    RawContentJson = adapted.SourceRow.RawContentJson,
                    RawContentSha256 = EvidenceHash.Sha256Hex(adapted.SourceRow.RawContentJson),
                    ParseStatus = adapted.SourceRow.IsBlank ? RawRecordParseStatus.Blank
                        : adapted.Diagnostics.Any(d => d.RuleCode.StartsWith("PARSER_", StringComparison.Ordinal) && d.Severity == FindingSeverity.Error)
                            ? RawRecordParseStatus.Failed
                            : adapted.Diagnostics.Any(d => d.RuleCode.StartsWith("PARSER_", StringComparison.Ordinal) && d.Severity == FindingSeverity.Warning)
                                ? RawRecordParseStatus.ParsedWithWarnings
                                : RawRecordParseStatus.Parsed,
                };
                context.RawSourceRecords.Add(raw);
                stagedRows.Add((adapted, raw, adapted.Diagnostics));
                counters.StagedRawRecordCount++;
                if (adapted.IsRejected)
                {
                    counters.RejectedRecordCount++;
                }
                else if (adapted.Record is RawOnlyImportRecord)
                {
                    counters.StagedOnlyRecordCount++;
                }
                else if (adapted.Record is not null)
                {
                    counters.MappedRecordCount++;
                }
            }

            // Persist the batch and raw rows first so every downstream record/finding has a durable FK target
            // within the same transaction. The transaction is committed only after all mapped records are saved.
            await context.ExecuteInTransactionAsync(async ct =>
            {
                await context.SaveChangesAsync(ct);
                AddFindings(context, importBatch, null, mapped.Diagnostics, now);
                foreach (var item in stagedRows)
                {
                    var diagnostics = item.Diagnostics.ToList();
                    if (item.Adapted.IsRejected)
                    {
                        AddFindings(context, importBatch, item.Raw, diagnostics, now);
                        continue;
                    }

                    var pendingBeforeRow = context.ChangeTracker.Entries()
                        .Where(entry => entry.State == EntityState.Added)
                        .Select(entry => entry.Entity)
                        .ToHashSet(ReferenceEqualityComparer.Instance);
                    var predictionBatchesBeforeRow = addedPredictions.Keys.ToHashSet(StringComparer.Ordinal);
                    try
                    {
                        switch (item.Adapted.Record)
                        {
                            case PredictionImportRecord prediction:
                                await AddPredictionAsync(context, importBatch, item.Raw, prediction, adapter.Descriptor.Classification,
                                    safeName, parsed.Columns, addedPredictions, now, diagnostics, ct);
                                break;
                            case ExperimentalImportRecord experiment:
                                await AddExperimentAsync(context, importBatch, item.Raw, experiment, adapter.Descriptor.Classification,
                                    parsed.Columns, now, diagnostics, ct);
                                break;
                            case MolecularPropertyImportRecord property:
                                if (!string.IsNullOrWhiteSpace(property.Observation.CompoundIdentifier))
                                {
                                    await AddExperimentAsync(context, importBatch, item.Raw, property.Observation, adapter.Descriptor.Classification,
                                        parsed.Columns, now, diagnostics, ct);
                                }
                                break;
                            case HistoricalNominationImportRecord nomination:
                                await AddNominationAsync(context, importBatch, item.Raw, nomination, adapter.Descriptor.Classification,
                                    now, ct);
                                break;
                            case RawOnlyImportRecord rawOnly:
                                _ = rawOnly;
                                break;
                            case null:
                                // Empty physical rows are intentionally retained without a canonical record.
                                break;
                            default:
                                throw new InvalidOperationException($"Unsupported import record type '{item.Adapted.Record.GetType().Name}'.");
                        }
                    }
                    catch (ImportRowMappingException exception)
                    {
                        foreach (var entry in context.ChangeTracker.Entries()
                                     .Where(entry => entry.State == EntityState.Added && !pendingBeforeRow.Contains(entry.Entity))
                                     .ToArray())
                        {
                            entry.State = EntityState.Detached;
                        }
                        foreach (var key in addedPredictions.Keys
                                     .Where(key => !predictionBatchesBeforeRow.Contains(key))
                                     .ToArray())
                        {
                            addedPredictions.Remove(key);
                        }

                        counters.RejectedRecordCount++;
                        counters.MappedRecordCount--;
                        diagnostics.Add(new ImportDiagnostic(exception.RuleCode, FindingSeverity.Error, exception.Message));
                    }

                    AddFindings(context, importBatch, item.Raw, diagnostics, now);
                }

                counters.StagedOnlyRecordCount = counters.StagedRawRecordCount - counters.MappedRecordCount - counters.RejectedRecordCount;
                importBatch.AcceptedRowCount = counters.MappedRecordCount;
                importBatch.RejectedRowCount = counters.RejectedRecordCount;
                importBatch.StagedRawRecordCount = counters.StagedRawRecordCount;
                importBatch.MappedRecordCount = counters.MappedRecordCount;
                importBatch.StagedOnlyRecordCount = counters.StagedOnlyRecordCount;
                importBatch.Status = ImportBatchStatus.Committed;
                importBatch.CompletedAt = DateTimeOffset.UtcNow;
                await context.SaveChangesAsync(ct);
                return true;
            }, cancellationToken);

            logger.LogInformation("Committed import {ImportBatchId} ({ImportKind}); rows={SourceRows}, mapped={MappedRows}, stagedOnly={StagedOnlyRows}, rejected={RejectedRows}, sha256={Sha256}.",
                importBatch.Id, importBatch.Kind, counters.StagedRawRecordCount, counters.MappedRecordCount,
                counters.StagedOnlyRecordCount, counters.RejectedRecordCount, checksum);

            return new ImportSummary(
                importBatch.Id, adapter.Descriptor.Id, safeName, checksum, adapter.Descriptor.Kind, adapter.Descriptor.Classification,
                counters.StagedRawRecordCount, counters.StagedRawRecordCount, counters.MappedRecordCount,
                counters.RejectedRecordCount, counters.StagedOnlyRecordCount, false);
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException exception)
        {
            await using var verify = await contextFactory.CreateDbContextAsync(cancellationToken);
            var dataset = await verify.SourceDatasets.AsNoTracking()
                .SingleOrDefaultAsync(d => d.Key == adapter.Descriptor.Dataset.Key, cancellationToken);
            var existing = dataset is null ? null : await verify.FindExistingImportAsync(
                dataset.Id, checksum, adapter.Descriptor.MappingVersion, adapter.Descriptor.Kind, cancellationToken);
            if (existing is not null)
            {
                throw new DuplicateImportException(existing.Id);
            }

            logger.LogError(exception, "Import persistence failed for adapter {AdapterId} and checksum {Sha256}.", adapterId, checksum);
            throw;
        }
        finally
        {
            gate.Release();
        }
    }

    private static void ValidateAdapterClassification(IScientificDataAdapter adapter)
    {
        if (adapter.Descriptor.Classification is not (DataClassification.Synthetic or DataClassification.PublicHistorical)
            || adapter.Descriptor.Dataset.Classification != adapter.Descriptor.Classification)
        {
            throw new ImportClassificationException("Adapter and dataset classifications must match one of the supported data modes.");
        }
    }

    private static void EnsureClassification(DataClassification existing, DataClassification expected, string item)
    {
        if (existing != expected)
        {
            throw new ImportClassificationException($"{item} classification ({existing}) does not match adapter classification ({expected}).");
        }
    }

    private static async Task<SourceDataset> EnsureDatasetAsync(
        MoleculeBridgeDbContext context,
        SourceDatasetDescriptor descriptor,
        CancellationToken cancellationToken)
    {
        var existing = await context.SourceDatasets.SingleOrDefaultAsync(d => d.Key == descriptor.Key, cancellationToken);
        if (existing is not null)
        {
            EnsureClassification(existing.DataClassification, descriptor.Classification, "Source dataset");
            return existing;
        }

        var dataset = new SourceDataset
        {
            Key = descriptor.Key,
            Name = descriptor.Name,
            DataClassification = descriptor.Classification,
            Publisher = descriptor.Publisher,
            PublishedIdentifier = descriptor.PublishedIdentifier,
            SourceUri = descriptor.SourceUri,
            SourceVersion = descriptor.SourceVersion,
            License = descriptor.License,
            LicenseUri = descriptor.LicenseUri,
            Attribution = descriptor.Attribution,
            KnownLimitations = descriptor.KnownLimitations,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        context.SourceDatasets.Add(dataset);
        return dataset;
    }

    private async Task<ParsedSourceFile> ParseAsync(byte[] bytes, string fileName, IScientificDataAdapter adapter, CancellationToken ct)
    {
        await using var stream = new MemoryStream(bytes, writable: false);
        return await parser.ParseAsync(stream, fileName, adapter.GetParseOptions(fileName), ct);
    }

    private string ResolveEvidenceDirectory(string configuredPath)
    {
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            throw new InvalidOperationException("Import evidence storage directory is not configured.");
        }
        return Path.GetFullPath(configuredPath);
    }

    private static void AddFindings(
        MoleculeBridgeDbContext context,
        ImportBatch batch,
        RawSourceRecord? raw,
        IEnumerable<ImportDiagnostic> diagnostics,
        DateTimeOffset now)
    {
        foreach (var diagnostic in diagnostics)
        {
            context.ValidationFindings.Add(new ValidationFinding
            {
                RuleCode = diagnostic.RuleCode,
                RuleVersion = "ingestion/1",
                Severity = diagnostic.Severity,
                Message = diagnostic.Message,
                ExpectedValue = diagnostic.ExpectedValue,
                ActualValue = diagnostic.ActualValue,
                ImportBatchId = batch.Id,
                RawSourceRecordId = raw?.Id,
                CreatedAt = now,
            });
        }
    }

    private static int? FindColumnPosition(IReadOnlyList<SourceColumn> columns, string normalizedName)
    {
        var matches = columns.Where(c => c.NormalizedHeader == normalizedName).ToArray();
        return matches.Length == 1 ? matches[0].Position : null;
    }

    private async Task AddPredictionAsync(
        MoleculeBridgeDbContext context,
        ImportBatch importBatch,
        RawSourceRecord raw,
        PredictionImportRecord record,
        DataClassification classification,
        string fileName,
        IReadOnlyList<SourceColumn> columns,
        IDictionary<string, PredictionBatch> batches,
        DateTimeOffset now,
        ICollection<ImportDiagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        var program = await GetProgramAsync(context, record.ProgramKey, classification, cancellationToken);
        var cycle = await GetCycleAsync(context, program, record.CycleKey, cancellationToken);
        var compound = await GetCompoundAsync(context, record.CompoundIdentifier,
            record.CompoundIdentifierNamespace ?? $"synthetic:{record.ProgramKey}", classification, cancellationToken);
        var target = string.IsNullOrWhiteSpace(record.TargetIdentifier)
            ? null
            : await GetTargetAsync(context, record.TargetIdentifier, classification, cancellationToken);
        var modelVersion = await GetModelVersionAsync(context, record, classification, cancellationToken);

        if (!string.IsNullOrWhiteSpace(record.SupersedesSourcePredictionId))
        {
            var matches = await context.PredictionRecords
                .Include(p => p.PredictionBatch)
                .Where(p => p.SourcePredictionIdentifier == record.SupersedesSourcePredictionId
                            && p.DataClassification == classification)
                .ToListAsync(cancellationToken);
            if (matches.Count != 1)
            {
                throw new ImportRowMappingException("MAP_REVISION_SOURCE_NOT_UNIQUE",
                    matches.Count == 0
                        ? "The explicitly superseded prediction identifier was not found; the row remains raw evidence only."
                        : "The explicitly superseded prediction identifier is ambiguous across existing prediction batches.");
            }

            var original = matches[0];
            if (original.CompoundId != compound.Id || original.PredictionBatch?.ResearchProgramId != program.Id)
            {
                throw new ImportRowMappingException("MAP_REVISION_IDENTITY_MISMATCH",
                    "The correction refers to a different compound or research program than the source prediction.");
            }

            var batchKey = $"{program.Id:N}|{cycle.Id:N}|{modelVersion?.Id.ToString("N") ?? "unknown"}";
            var predictionBatch = await GetPredictionBatchAsync(context, batches, batchKey, program, cycle, modelVersion, importBatch, fileName, now, classification, record.Origin);
            var revision = original.CreateRevision(record.RevisionReason!, now, corrected =>
            {
                corrected.Endpoint = record.Endpoint;
                corrected.ScoreType = record.ScoreType;
                corrected.OriginalValueText = record.OriginalValueText;
                corrected.PredictedValue = record.PredictedValue;
                corrected.Unit = record.Unit;
                corrected.Qualifier = record.Qualifier;
                corrected.PredictedAt = record.PredictedAt;
                corrected.ScientificTargetId = target?.Id;
                corrected.RawSourceRecordId = raw.Id;
                corrected.SourcePredictionIdentifier = record.SourcePredictionIdentifier ?? record.SupersedesSourcePredictionId;
                corrected.PredictionBatchId = predictionBatch.Id;
            });
            context.PredictionRecords.Add(revision);
            return;
        }

        var predictionBatchKey = $"{program.Id:N}|{cycle.Id:N}|{modelVersion?.Id.ToString("N") ?? "unknown"}";
        var batch = await GetPredictionBatchAsync(context, batches, predictionBatchKey, program, cycle, modelVersion, importBatch, fileName, now, classification, record.Origin);
        var sourceValuePosition = FindColumnPosition(columns, "PREDICTED_VALUE");
        context.PredictionRecords.Add(new PredictionRecord
        {
            PredictionBatchId = batch.Id,
            CompoundId = compound.Id,
            ScientificTargetId = target?.Id,
            Endpoint = record.Endpoint,
            ScoreType = record.ScoreType,
            Origin = record.Origin,
            OriginalValueText = record.OriginalValueText,
            PredictedValue = record.PredictedValue,
            Unit = record.Unit,
            Qualifier = record.Qualifier,
            PredictedAt = record.PredictedAt,
            RecordedAt = now,
            RawSourceRecordId = raw.Id,
            SourceColumnReference = sourceValuePosition is null ? null : $"predicted_value [column {sourceValuePosition}]",
            SourcePredictionIdentifier = record.SourcePredictionIdentifier,
            DataClassification = classification,
        });
    }

    private async Task AddExperimentAsync(
        MoleculeBridgeDbContext context,
        ImportBatch importBatch,
        RawSourceRecord raw,
        ExperimentalImportRecord record,
        DataClassification classification,
        IReadOnlyList<SourceColumn> columns,
        DateTimeOffset now,
        ICollection<ImportDiagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        var program = await GetProgramAsync(context, record.ProgramKey, classification, cancellationToken);
        var cycle = await GetCycleAsync(context, program, record.CycleKey, cancellationToken);
        var compound = await GetCompoundAsync(context, record.CompoundIdentifier,
            record.CompoundIdentifierNamespace ?? $"synthetic:{record.ProgramKey}", classification, cancellationToken);
        var target = string.IsNullOrWhiteSpace(record.TargetIdentifier)
            ? null
            : await GetTargetAsync(context, record.TargetIdentifier, classification, cancellationToken);
        var assay = await GetAssayAsync(context, record, target, classification, cancellationToken);

        var normalized = record.ContextKind == ScientificContextKind.Assay
            ? ConcentrationNormalizer.TryToMolar(record.OriginalValue, record.OriginalUnit)
            : null;
        if (record.OriginalValue is not null && record.OriginalUnit is not null && normalized is null)
        {
            diagnostics.Add(new ImportDiagnostic("R08", FindingSeverity.Warning,
                "The original measurement is preserved but its unit is not supported for molar normalization.",
                "supported concentration unit", record.OriginalUnit));
        }

        context.ExperimentalResults.Add(new ExperimentalResult
        {
            ResearchProgramId = program.Id,
            DiscoveryCycleId = cycle.Id,
            CompoundId = compound.Id,
            AssayDefinitionId = assay.Id,
            ScientificTargetId = target?.Id,
            ImportBatchId = importBatch.Id,
            RawSourceRecordId = raw.Id,
            SourceColumnReference = FindColumnPosition(columns,
                record.ContextKind == ScientificContextKind.MolecularProperty
                    ? "MEASURED LOG SOLUBILITY IN MOLS PER LITRE"
                    : "VALUE") is { } position
                ? $"{columns[position - 1].OriginalHeader} [column {position}]"
                : null,
            SampleReference = record.SampleIdentifier,
            ReplicateReference = record.ReplicateIdentifier,
            OriginalValueText = record.OriginalValueText,
            OriginalValue = record.OriginalValue,
            OriginalUnit = record.OriginalUnit,
            Qualifier = record.Qualifier,
            NormalizedValue = normalized,
            NormalizedUnit = normalized is null ? null : ConcentrationNormalizer.MolarUnit,
            NormalizationMethod = normalized is null ? null : ConcentrationNormalizer.MethodVersion,
            OutcomeStatus = record.Status,
            MeasuredAt = record.MeasuredAt,
            AvailableAt = record.AvailableAt,
            RecordedAt = now,
            Notes = record.Notes,
            DataClassification = classification,
        });
    }

    private async Task AddNominationAsync(
        MoleculeBridgeDbContext context,
        ImportBatch importBatch,
        RawSourceRecord raw,
        HistoricalNominationImportRecord record,
        DataClassification classification,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var program = await GetProgramAsync(context, record.ProgramKey, classification, cancellationToken);
        var cycle = await GetCycleAsync(context, program, record.ResearchRound, cancellationToken);
        var compound = await GetCompoundAsync(context, record.CompoundIdentifier,
            $"historical:{importBatch.SourceDatasetId:N}:participant:{record.ParticipantIdentifier}", classification, cancellationToken);
        context.CompoundNominations.Add(new CompoundNomination
        {
            ResearchProgramId = program.Id,
            DiscoveryCycleId = cycle.Id,
            CompoundId = compound.Id,
            NominatedBy = record.ParticipantIdentifier,
            Status = record.Status,
            RecordedAt = now,
            RawSourceRecordId = raw.Id,
            DataClassification = classification,
        });
    }

    private static async Task<ResearchProgram> GetProgramAsync(
        MoleculeBridgeDbContext context,
        string key,
        DataClassification classification,
        CancellationToken cancellationToken)
    {
        var existing = context.ResearchPrograms.Local.FirstOrDefault(p => p.Key == key)
            ?? await context.ResearchPrograms.SingleOrDefaultAsync(p => p.Key == key, cancellationToken);
        if (existing is not null)
        {
            EnsureClassification(existing.DataClassification, classification, "Research program");
            return existing;
        }

        var program = new ResearchProgram
        {
            Key = key,
            Name = classification == DataClassification.Synthetic ? $"[SYNTHETIC] {key}" : $"[HISTORICAL] {key}",
            DataClassification = classification,
            Status = ProgramStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        context.ResearchPrograms.Add(program);
        return program;
    }

    private static async Task<DiscoveryCycle> GetCycleAsync(
        MoleculeBridgeDbContext context,
        ResearchProgram program,
        string sourceRoundKey,
        CancellationToken cancellationToken)
    {
        var existing = context.DiscoveryCycles.Local.FirstOrDefault(
            c => c.ResearchProgramId == program.Id && c.SourceRoundKey == sourceRoundKey)
            ?? await context.DiscoveryCycles.SingleOrDefaultAsync(
            c => c.ResearchProgramId == program.Id && c.SourceRoundKey == sourceRoundKey, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var cycle = new DiscoveryCycle
        {
            ResearchProgramId = program.Id,
            SourceRoundKey = sourceRoundKey,
            Name = sourceRoundKey,
        };
        context.DiscoveryCycles.Add(cycle);
        return cycle;
    }

    private static async Task<Compound> GetCompoundAsync(
        MoleculeBridgeDbContext context,
        string externalId,
        string identifierNamespace,
        DataClassification classification,
        CancellationToken cancellationToken)
    {
        var existingIdentifier = context.CompoundIdentifiers.Local.FirstOrDefault(i =>
            i.Namespace == identifierNamespace && i.ExternalId == externalId)
            ?? await context.CompoundIdentifiers.Include(i => i.Compound)
            .SingleOrDefaultAsync(i => i.Namespace == identifierNamespace && i.ExternalId == externalId, cancellationToken);
        if (existingIdentifier?.Compound is { } existing)
        {
            EnsureClassification(existing.DataClassification, classification, "Compound");
            return existing;
        }

        var compound = new Compound
        {
            DisplayLabel = classification == DataClassification.Synthetic
                ? $"[SYNTHETIC] {externalId}"
                : $"[HISTORICAL] {identifierNamespace} / {externalId}",
            DataClassification = classification,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        var identifier = new CompoundIdentifier
        {
            Compound = compound,
            Namespace = identifierNamespace,
            ExternalId = externalId,
            MappingStatus = IdentifierMappingStatus.SourceAsserted,
        };
        context.Compounds.Add(compound);
        context.CompoundIdentifiers.Add(identifier);
        return compound;
    }

    private static async Task<ScientificTarget> GetTargetAsync(
        MoleculeBridgeDbContext context,
        string targetIdentifier,
        DataClassification classification,
        CancellationToken cancellationToken)
    {
        var existing = context.ScientificTargets.Local.FirstOrDefault(t => t.Key == targetIdentifier)
            ?? await context.ScientificTargets.SingleOrDefaultAsync(t => t.Key == targetIdentifier, cancellationToken);
        if (existing is not null)
        {
            EnsureClassification(existing.DataClassification, classification, "Scientific target");
            return existing;
        }

        var target = new ScientificTarget
        {
            Key = targetIdentifier,
            Symbol = targetIdentifier,
            DataClassification = classification,
        };
        context.ScientificTargets.Add(target);
        return target;
    }

    private static async Task<ModelVersion?> GetModelVersionAsync(
        MoleculeBridgeDbContext context,
        PredictionImportRecord record,
        DataClassification classification,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(record.ModelProvider) || string.IsNullOrWhiteSpace(record.ModelName))
        {
            return null;
        }

        var provider = context.ModelProviders.Local.FirstOrDefault(p => p.Name == record.ModelProvider)
            ?? await context.ModelProviders.SingleOrDefaultAsync(p => p.Name == record.ModelProvider, cancellationToken);
        if (provider is null)
        {
            provider = new ModelProvider { Name = record.ModelProvider, DataClassification = classification };
            context.ModelProviders.Add(provider);
        }
        else
        {
            EnsureClassification(provider.DataClassification, classification, "Model provider");
        }

        var version = context.ModelVersions.Local.FirstOrDefault(m =>
            m.ModelProviderId == provider.Id && m.ModelName == record.ModelName && m.Version == record.ModelVersion)
            ?? await context.ModelVersions.SingleOrDefaultAsync(m =>
            m.ModelProviderId == provider.Id && m.ModelName == record.ModelName && m.Version == record.ModelVersion, cancellationToken);
        if (version is not null)
        {
            EnsureClassification(version.DataClassification, classification, "Model version");
            if (record.ModelMetadataJson is not null && version.ModelMetadataJson is not null
                && !string.Equals(record.ModelMetadataJson, version.ModelMetadataJson, StringComparison.Ordinal))
            {
                throw new ImportRowMappingException("MAP_MODEL_METADATA_CONFLICT",
                    "The model version is already registered with different run metadata.");
            }
            if (version.ModelMetadataJson is null && record.ModelMetadataJson is not null)
            {
                version.ModelMetadataJson = record.ModelMetadataJson;
            }
            return version;
        }

        version = new ModelVersion
        {
            ModelProvider = provider,
            ModelName = record.ModelName,
            Version = record.ModelVersion,
            ScoreType = record.ScoreType,
            ScoreDirection = record.ScoreDirection,
            Endpoint = record.Endpoint,
            ScoreUnit = record.Unit,
            ModelMetadataJson = record.ModelMetadataJson,
            DataClassification = classification,
        };
        context.ModelVersions.Add(version);
        return version;
    }

    private static async Task<PredictionBatch> GetPredictionBatchAsync(
        MoleculeBridgeDbContext context,
        IDictionary<string, PredictionBatch> batches,
        string key,
        ResearchProgram program,
        DiscoveryCycle cycle,
        ModelVersion? modelVersion,
        ImportBatch importBatch,
        string fileName,
        DateTimeOffset recordedAt,
        DataClassification classification,
        PredictionOrigin origin)
    {
        if (batches.TryGetValue(key, out var existingBatch))
        {
            return existingBatch;
        }

        var batch = new PredictionBatch
        {
            ResearchProgram = program,
            DiscoveryCycle = cycle,
            ModelVersion = modelVersion,
            ImportBatch = importBatch,
            Label = origin switch
            {
                PredictionOrigin.LocalModelOutput => $"[LOCAL MODEL OUTPUT] {modelVersion?.ModelName ?? fileName} {modelVersion?.Version ?? "(version unknown)"}",
                PredictionOrigin.SyntheticFixture => $"[SYNTHETIC] {modelVersion?.ModelName ?? fileName} {modelVersion?.Version ?? "(version unknown)"}",
                _ when classification == DataClassification.Synthetic => $"[SYNTHETIC SOURCE PREDICTIONS] {modelVersion?.ModelName ?? fileName}",
                _ => $"[PUBLIC HISTORICAL SOURCE PREDICTIONS] {modelVersion?.ModelName ?? fileName}",
            },
            RecordedAt = recordedAt,
            DataClassification = classification,
        };
        batches.Add(key, batch);
        context.PredictionBatches.Add(batch);
        await Task.CompletedTask;
        return batch;
    }

    private static async Task<AssayDefinition> GetAssayAsync(
        MoleculeBridgeDbContext context,
        ExperimentalImportRecord record,
        ScientificTarget? target,
        DataClassification classification,
        CancellationToken cancellationToken)
    {
        var key = $"import:{record.ContextKind}:{record.AssayMethod ?? "not-applicable"}:{record.Endpoint}:{record.ProtocolVersion ?? "unknown"}:{target?.Id.ToString("N") ?? "unknown"}";
        if (record.ContextKind == ScientificContextKind.MolecularProperty && classification == DataClassification.Synthetic)
        {
            // Keeps synthetic property observations from sharing a definition with public-historical ESOL data.
            key += ":synthetic";
        }
        var existing = context.AssayDefinitions.Local.FirstOrDefault(a => a.Key == key)
            ?? await context.AssayDefinitions.SingleOrDefaultAsync(a => a.Key == key, cancellationToken);
        if (existing is not null)
        {
            EnsureClassification(existing.DataClassification, classification, "Assay definition");
            return existing;
        }

        var assay = new AssayDefinition
        {
            Key = key,
            Name = record.ContextKind == ScientificContextKind.MolecularProperty
                ? $"Molecular property: {record.Endpoint}"
                : $"{record.AssayMethod} {record.Endpoint}",
            Method = record.AssayMethod,
            ContextKind = record.ContextKind,
            Endpoint = record.Endpoint,
            ProtocolVersion = record.ProtocolVersion,
            ScientificTargetId = target?.Id,
            DefaultUnit = record.OriginalUnit,
            DataClassification = classification,
        };
        context.AssayDefinitions.Add(assay);
        return assay;
    }

    private sealed class ImportCounters
    {
        public int StagedRawRecordCount { get; set; }
        public int MappedRecordCount { get; set; }
        public int RejectedRecordCount { get; set; }
        public int StagedOnlyRecordCount { get; set; }
    }

    private sealed class ImportRowMappingException(string ruleCode, string message) : Exception(message)
    {
        public string RuleCode { get; } = ruleCode;
    }
}

internal static class ImportFileUtilities
{
    public static string SanitizeFileName(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        var leaf = fileName.Replace('\\', '/').Split('/').Last();
        var safe = new string(leaf.Where(c => !Path.GetInvalidFileNameChars().Contains(c) && !char.IsControl(c)).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(safe) || safe is "." or ".." || safe.Length > 200)
        {
            throw new ArgumentException("File name is empty, unsafe, or too long.", nameof(fileName));
        }
        return safe;
    }

    public static async Task<byte[]> ReadBoundedAsync(Stream source, long maximumBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (maximumBytes <= 0)
        {
            throw new InvalidOperationException("Maximum import file size must be positive.");
        }
        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long total = 0;
        while (true)
        {
            var read = await source.ReadAsync(chunk, cancellationToken);
            if (read == 0)
            {
                break;
            }
            total += read;
            if (total > maximumBytes)
            {
                throw new ImportFileTooLargeException(maximumBytes);
            }
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        if (total == 0)
        {
            throw new InvalidDataException("Uploaded file is empty.");
        }
        return buffer.ToArray();
    }
}

internal static class ImportEvidenceStore
{
    public static async Task PreserveAsync(
        string rootDirectory,
        string safeFileName,
        string checksum,
        byte[] bytes,
        CancellationToken cancellationToken)
    {
        var root = Path.GetFullPath(rootDirectory);
        var directory = Path.GetFullPath(Path.Combine(root, checksum));
        var destination = Path.GetFullPath(Path.Combine(directory, safeFileName));
        var rootPrefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        if (!directory.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)
            || !destination.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Resolved import evidence path escaped its configured storage directory.");
        }

        Directory.CreateDirectory(directory);
        if (File.Exists(destination))
        {
            await using var existing = File.OpenRead(destination);
            var existingHash = await SHA256.HashDataAsync(existing, cancellationToken);
            if (!string.Equals(Convert.ToHexStringLower(existingHash), checksum, StringComparison.Ordinal))
            {
                throw new IOException("An evidence file exists at the checksum path but does not match the expected source checksum.");
            }
            return;
        }

        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous);
        await output.WriteAsync(bytes, cancellationToken);
        await output.FlushAsync(cancellationToken);
    }
}
