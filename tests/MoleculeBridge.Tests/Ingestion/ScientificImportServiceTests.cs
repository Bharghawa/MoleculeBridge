using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Ingestion;
using MoleculeBridge.Infrastructure.Ingestion;
using MoleculeBridge.Infrastructure.Persistence;
using MoleculeBridge.Tests.Persistence;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Fixtures;
using MoleculeBridge.Infrastructure.Validation;
using MoleculeBridge.Web.Services;

namespace MoleculeBridge.Tests.Ingestion;

public sealed class ScientificImportServiceTests
{
    private const string PredictionHeader =
        "program_key,cycle_key,compound_id,target_id,provider,model_name,model_version,endpoint,predicted_value,unit,score_type,score_direction,relation,predicted_at_utc,prediction_id,source_reference,supersedes_prediction_id,revision_reason";

    [Fact]
    public async Task Golden_upload_samples_use_existing_reviewed_identity_and_preserve_source_evidence_end_to_end()
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        await using (var setup = database.CreateContext())
        {
            await SyntheticPropertyGoldenSeeder.SeedAsync(setup);
        }
        var (previewService, importer) = CreateServices(database);
        var imports = new List<ImportSummary>();
        foreach (var (adapter, fileName) in new[]
        {
            ("synthetic-predictions", "synthetic-property-predictions.csv"),
            ("synthetic-experiments", "synthetic-property-observations.json"),
        })
        {
            var content = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "samples", fileName));
            var preview = await previewService.PreviewAsync(adapter, fileName, StreamOf(content));
            Assert.Equal(6, preview.EligibleRecordCount);
            Assert.Equal(0, preview.RejectedRecordCount);
            imports.Add(await importer.CommitAsync(adapter, fileName, StreamOf(content), preview.Sha256));
            var duplicate = await previewService.PreviewAsync(adapter, fileName, StreamOf(content));
            Assert.True(duplicate.DuplicateImportDetected);
        }

        var factory = new TestContextFactory(database);
        var validation = new ScientificValidationService(factory, new ScientificValidationEngine());
        await using var context = database.CreateContext();
        var program = await context.ResearchPrograms.SingleAsync();
        var cycle = await context.DiscoveryCycles.SingleAsync();
        var plan = await context.EvaluationPlans.SingleAsync();
        var predictionBatch = await context.PredictionBatches.SingleAsync(batch => batch.ImportBatchId == imports[0].ImportBatchId);
        Assert.Equal(6, await context.Compounds.CountAsync());
        Assert.All(await context.CompoundIdentifiers.ToArrayAsync(), identifier => Assert.Equal(IdentifierMappingStatus.Reviewed, identifier.MappingStatus));
        var experiments = await context.ExperimentalResults.Where(result => result.ImportBatchId == imports[1].ImportBatchId).ToArrayAsync();
        var workspace = new WorkspaceQueryService(factory);
        var selectableImports = await workspace.GetImportBatchesAsync(program.Id, cycle.Id, ImportKind.ExperimentalResults, DataClassification.Synthetic, default);
        Assert.Contains(selectableImports, batch => batch.Id == imports[1].ImportBatchId);
        Assert.DoesNotContain(await workspace.GetImportBatchesAsync(Guid.NewGuid(), cycle.Id, ImportKind.ExperimentalResults, DataClassification.Synthetic, default),
            batch => batch.Id == imports[1].ImportBatchId);
        Assert.All(experiments, result => { Assert.Equal(-1.25, result.OriginalValue); Assert.Null(result.ScientificTargetId); });
        var validationRun = await validation.RunAsync(new ScientificValidationRequest(DataClassification.Synthetic, program.Id, imports[1].ImportBatchId, plan.Id), default);
        Assert.Equal(0, validationRun.BlockedCount);
        var reconciliation = new ScientificReconciliationService(factory, new ReconciliationEngine(new ScientificValidationEngine()));
        var run = await reconciliation.RunAsync(new ReconciliationRequest(
            ReconciliationWorkflow.PredictionToExperiment, program.Id, cycle.Id, DataClassification.Synthetic, plan.Id,
            predictionBatch.Id, null, [], [], null, experiments.Select(result => result.Id).ToArray(),
            RevisionSelectionPolicy.CurrentOnly, ScientificValidationEngine.RuleSetVersion, ReconciliationPolicy.CurrentVersion), default);
        Assert.Equal(0, run.Summary.AbsoluteErrorEligiblePairCount);
        var resultPage = await reconciliation.GetResultsAsync(new ReconciliationResultQuery(run.Id, null, null, null), default);
        Assert.All(resultPage!.Results, result => Assert.Equal("V11", result.ReasonCode));
        // Reimporting a historical synthetic prediction today cannot backdate its recording.
        var originalBatch = await context.PredictionBatches.SingleAsync(batch => batch.ImportBatchId != imports[0].ImportBatchId);
        run = await reconciliation.RunAsync(new ReconciliationRequest(
            ReconciliationWorkflow.PredictionToExperiment, program.Id, cycle.Id, DataClassification.Synthetic, plan.Id,
            originalBatch.Id, null, [], [], null, experiments.Select(result => result.Id).ToArray(),
            RevisionSelectionPolicy.CurrentOnly, ScientificValidationEngine.RuleSetVersion, ReconciliationPolicy.CurrentVersion), default);
        Assert.Equal(6, run.Summary.AbsoluteErrorEligiblePairCount);
        var evaluation = new ScientificEvaluationService(factory, new EvaluationEngine());
        var evaluated = await evaluation.RunAsync(new EvaluationRequest(run.Id, plan.Id, DataClassification.Synthetic, ScientificEvaluationRules.CurrentVersion), default);
        var report = await evaluation.GetMetricsAsync(evaluated.Id, default);
        Assert.NotNull(report);
        var predicted = await context.PredictionRecords.Where(record => record.PredictionBatchId == originalBatch.Id).Select(record => record.PredictedValue!.Value).ToArrayAsync();
        var differences = predicted.Zip(experiments.Select(result => result.OriginalValue!.Value), (prediction, observed) => prediction - observed).ToArray();
        Assert.Equal(differences.Select(Math.Abs).Average(), report.Metrics.Single(metric => metric.Name == "MAE").Value!.Value, 12);
        Assert.Equal(Math.Sqrt(differences.Select(error => error * error).Average()), report.Metrics.Single(metric => metric.Name == "RMSE").Value!.Value, 12);
        var manifest = await evaluation.GetEvidenceAsync(evaluated.Id, default);
        Assert.NotNull(manifest);
        Assert.Equal(12, manifest.Inputs.Count(input => input.RawSourceRecordId != null && input.SourceFileSha256?.Length == 64));
        Assert.Contains(manifest.Inputs, input => input.ImportBatchId == originalBatch.ImportBatchId);
        Assert.Contains(manifest.Inputs, input => input.ImportBatchId == imports[1].ImportBatchId);
    }

    [Theory]
    [InlineData("MolecularProperty", "KD", "nM", "")]
    [InlineData("MolecularProperty", "LogSolubility", "nM", "")]
    [InlineData("MolecularProperty", "LogSolubility", "log10(mol/L)", "SYN-TGT-A")]
    [InlineData("Unsupported", "LogSolubility", "log10(mol/L)", "")]
    public async Task Explicit_property_import_rejects_incompatible_context_without_canonical_records(string kind, string endpoint, string unit, string target)
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        var (previewService, importer) = CreateServices(database);
        var content = $"program_key,cycle_key,compound_id,context_kind,endpoint,value,unit,target_id,result_status\nSYN-IMPORT,C1,C001,{kind},{endpoint},-1.25,{unit},{target},Measured\n";
        var preview = await previewService.PreviewAsync("synthetic-experiments", "incompatible.csv", StreamOf(content));
        Assert.Equal(0, preview.EligibleRecordCount);
        Assert.Equal(1, preview.RejectedRecordCount);
        await importer.CommitAsync("synthetic-experiments", "incompatible.csv", StreamOf(content), preview.Sha256);
        await using var context = database.CreateContext();
        Assert.Empty(await context.ExperimentalResults.ToArrayAsync());
        Assert.Single(await context.RawSourceRecords.ToArrayAsync());
        Assert.NotEmpty(await context.ValidationFindings.ToArrayAsync());
    }

    [Fact]
    public async Task Preview_is_read_only_and_commit_preserves_prediction_revisions_and_rejects_reimport()
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        var (previewService, importService) = CreateServices(database);
        var original = $"{PredictionHeader}\nSYN-IMPORT,cycle-1,SYN-CMP-001,SYN-TGT-A,DemoLab,SimAffinity,0.1,pKd,7.2,log10(M),PActivity,HigherIsBetter,=,,pred-001,source-1,,";
        var preview = await previewService.PreviewAsync("synthetic-predictions", "predictions.csv", StreamOf(original));

        Assert.Equal(1, preview.EligibleRecordCount);
        await using (var beforeCommit = database.CreateContext())
        {
            Assert.Empty(await beforeCommit.ImportBatches.ToListAsync());
            Assert.Empty(await beforeCommit.PredictionRecords.ToListAsync());
        }

        var committed = await importService.CommitAsync("synthetic-predictions", "predictions.csv", StreamOf(original), preview.Sha256);
        Assert.Equal(1, committed.MappedRecordCount);
        Assert.Equal(1, committed.StagedRawRecordCount);
        var storedEvidence = Path.Combine(database.Directory, "import-evidence", preview.Sha256, "predictions.csv");
        Assert.Equal(original, await File.ReadAllTextAsync(storedEvidence));

        var correction = $"{PredictionHeader}\nSYN-IMPORT,cycle-1,SYN-CMP-001,SYN-TGT-A,DemoLab,SimAffinity,0.1,pKd,7.5,log10(M),PActivity,HigherIsBetter,=,,pred-002,source-2,pred-001,corrected source value";
        var correctionPreview = await previewService.PreviewAsync("synthetic-predictions", "correction.csv", StreamOf(correction));
        await importService.CommitAsync("synthetic-predictions", "correction.csv", StreamOf(correction), correctionPreview.Sha256);

        await using var context = database.CreateContext();
        var records = await context.PredictionRecords.OrderBy(p => p.RevisionNumber).ToListAsync();
        Assert.Equal(2, records.Count);
        Assert.Equal(7.2, records[0].PredictedValue);
        Assert.Null(records[0].SupersedesPredictionId);
        Assert.Equal(records[0].Id, records[1].SupersedesPredictionId);
        Assert.Equal("corrected source value", records[1].RevisionReason);
        Assert.Equal(7.5, records[1].PredictedValue);
        Assert.All(records, record => Assert.Equal(DataClassification.Synthetic, record.DataClassification));
        Assert.Equal(2, await context.RawSourceRecords.CountAsync());

        await Assert.ThrowsAsync<DuplicateImportException>(() =>
            importService.CommitAsync("synthetic-predictions", "predictions.csv", StreamOf(original), preview.Sha256));
    }

    [Fact]
    public async Task Changed_checksum_is_rejected_without_persisting_an_import()
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        var (previewService, importService) = CreateServices(database);
        var original = $"{PredictionHeader}\nSYN-IMPORT,cycle-1,SYN-CMP-001,,,,,pKd,7.2,,,,,,,,,,";
        var preview = await previewService.PreviewAsync("synthetic-predictions", "predictions.csv", StreamOf(original));

        await Assert.ThrowsAsync<ImportFileChangedException>(() =>
            importService.CommitAsync("synthetic-predictions", "predictions.csv", StreamOf(original + "\n"), preview.Sha256));

        await using var context = database.CreateContext();
        Assert.Empty(await context.ImportBatches.ToListAsync());
        Assert.Empty(await context.SourceDatasets.ToListAsync());
    }

    [Fact]
    public async Task Cache_adapter_stages_repeated_rows_as_raw_historical_evidence_only()
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        var (previewService, importService) = CreateServices(database);
        const string source = "Compound,Participant,CACHE ID,Smiles\n,Participant-A,CACHE-001,CCO\n,Participant-A,CACHE-001,CCO\n";
        var preview = await previewService.PreviewAsync("cache1-raw", "all_data_with_structures.csv", StreamOf(source));

        Assert.Equal(DataClassification.PublicHistorical, preview.DataClassification);
        Assert.Equal(2, preview.UnresolvedMappingCount);
        Assert.Equal(0, preview.EligibleRecordCount);

        var result = await importService.CommitAsync("cache1-raw", "all_data_with_structures.csv", StreamOf(source), preview.Sha256);
        Assert.Equal(0, result.MappedRecordCount);
        Assert.Equal(2, result.StagedOnlyRecordCount);

        await using var context = database.CreateContext();
        Assert.Equal(2, await context.RawSourceRecords.CountAsync());
        Assert.Equal(2, await context.ValidationFindings.CountAsync(f => f.RuleCode == "R19"));
        Assert.Empty(await context.PredictionRecords.ToListAsync());
        Assert.Empty(await context.CompoundNominations.ToListAsync());
        Assert.Empty(await context.ExperimentalResults.ToListAsync());
        Assert.Empty(await context.Compounds.ToListAsync());
        Assert.Equal(DataClassification.PublicHistorical, await context.SourceDatasets.Select(d => d.DataClassification).SingleAsync());
    }

    [Fact]
    public async Task Rejected_prediction_revision_does_not_leave_unreferenced_master_entities()
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        var (previewService, importService) = CreateServices(database);
        var original = $"{PredictionHeader}\nSYN-IMPORT,cycle-1,SYN-CMP-001,,,,,pKd,7.2,,,,,,pred-001,,,,";
        var originalPreview = await previewService.PreviewAsync("synthetic-predictions", "original.csv", StreamOf(original));
        await importService.CommitAsync("synthetic-predictions", "original.csv", StreamOf(original), originalPreview.Sha256);

        var mismatchedCorrection = $"{PredictionHeader}\nSYN-IMPORT,cycle-1,SHOULD-NOT-PERSIST,,,,,pKd,7.5,,,,,,pred-002,,pred-001,incorrect compound";
        var correctionPreview = await previewService.PreviewAsync("synthetic-predictions", "correction.csv", StreamOf(mismatchedCorrection));
        var result = await importService.CommitAsync("synthetic-predictions", "correction.csv", StreamOf(mismatchedCorrection), correctionPreview.Sha256);

        Assert.Equal(0, result.MappedRecordCount);
        Assert.Equal(1, result.RejectedRecordCount);
        await using var context = database.CreateContext();
        Assert.Equal(1, await context.Compounds.CountAsync());
        Assert.Equal(1, await context.PredictionRecords.CountAsync());
        Assert.Contains(await context.ValidationFindings.Select(f => f.RuleCode).ToListAsync(), code => code == "MAP_REVISION_IDENTITY_MISMATCH");
    }

    [Fact]
    public async Task Experimental_import_preserves_replicates_units_and_unavailable_null_measurement()
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        var (previewService, importService) = CreateServices(database);
        const string json = """
            {
              "records": [
                {"program_key":"SYN-IMPORT","cycle_key":"cycle-1","compound_id":"SYN-CMP-001","target_id":"SYN-TGT-A","sample_id":"sample-001","assay_method":"SPR","endpoint":"KD","protocol_version":"v1","value":100,"unit":"nM","relation":"=","replicate_id":"replicate-1","result_status":"Measured","measured_at_utc":null,"available_at_utc":null,"source_reference":"synthetic-example","notes":"Synthetic replicate one"},
                {"program_key":"SYN-IMPORT","cycle_key":"cycle-1","compound_id":"SYN-CMP-001","target_id":"SYN-TGT-A","sample_id":"sample-001","assay_method":"SPR","endpoint":"KD","protocol_version":"v1","value":0.1,"unit":"uM","relation":"=","replicate_id":"replicate-2","result_status":"Measured","measured_at_utc":null,"available_at_utc":null,"source_reference":"synthetic-example","notes":"Synthetic replicate two"},
                {"program_key":"SYN-IMPORT","cycle_key":"cycle-1","compound_id":"SYN-CMP-001","target_id":"SYN-TGT-A","sample_id":"sample-001","assay_method":"SPR","endpoint":"KD","protocol_version":"v1","value":null,"unit":null,"relation":null,"replicate_id":"replicate-3","result_status":"Unavailable","measured_at_utc":null,"available_at_utc":null,"source_reference":"synthetic-example","notes":"No result"}
              ]
            }
            """;
        var preview = await previewService.PreviewAsync("synthetic-experiments", "experiments.json", StreamOf(json));

        Assert.Equal(3, preview.EligibleRecordCount);
        await importService.CommitAsync("synthetic-experiments", "experiments.json", StreamOf(json), preview.Sha256);

        await using var context = database.CreateContext();
        var results = await context.ExperimentalResults.OrderBy(r => r.ReplicateReference).ToListAsync();
        Assert.Equal(3, results.Count);
        Assert.Equal(new[] { "replicate-1", "replicate-2", "replicate-3" }, results.Select(r => r.ReplicateReference));
        Assert.Equal(1e-7, results[0].NormalizedValue!.Value, 15);
        Assert.Equal(1e-7, results[1].NormalizedValue!.Value, 15);
        Assert.Equal("nM", results[0].OriginalUnit);
        Assert.Equal("uM", results[1].OriginalUnit);
        Assert.Null(results[2].OriginalValue);
        Assert.Null(results[2].NormalizedValue);
        Assert.Equal(ExperimentalOutcomeStatus.Unavailable, results[2].OutcomeStatus);
        Assert.All(results, result => Assert.Equal(DataClassification.Synthetic, result.DataClassification));
    }

    [Fact]
    public async Task Parser_keeps_duplicate_headers_and_multiline_source_locations()
    {
        var parser = new ScientificSourceFileParser();
        const string csv = "Value,,Value\r\n\"first line\r\nsecond line\",,9\r\n";

        var parsed = await parser.ParseAsync(StreamOf(csv), "source.csv", new FileParseOptions());

        Assert.Equal(new[] { "VALUE", "", "VALUE" }, parsed.Columns.Select(column => column.NormalizedHeader));
        Assert.Contains(parsed.Diagnostics, diagnostic => diagnostic.RuleCode == "PARSER_DUPLICATE_HEADER");
        Assert.Single(parsed.Rows);
        Assert.Equal(2, parsed.Rows[0].RowNumber);
        Assert.Equal(3, parsed.Rows[0].EndRowNumber);
        Assert.Equal("first line\r\nsecond line", parsed.Rows[0].Values[0]);
        Assert.Equal("9", parsed.Rows[0].Values[2]);
    }

    [Fact]
    public async Task Json_objects_bind_by_property_name_and_preserve_missing_and_additional_fields()
    {
        var parser = new ScientificSourceFileParser();
        const string json = """{"records":[{"compound_id":"A","value":100},{"value":200,"compound_id":"B","note":"retained"},{"compound_id":"C"}]}""";

        var parsed = await parser.ParseAsync(StreamOf(json), "source.json", new FileParseOptions());

        Assert.Equal(new[] { "compound_id", "value", "note" }, parsed.Columns.Select(c => c.OriginalHeader));
        Assert.Equal(new string?[] { "B", "200", "retained" }, parsed.Rows[1].Values);
        Assert.Equal(new string?[] { "C", null, null }, parsed.Rows[2].Values);
        Assert.Equal("$.records[1]", parsed.Rows[1].SourceLocation);
    }

    [Theory]
    [InlineData("""[{"value":100,"value":200}]""")]
    [InlineData("""[{"value":100},[200]]""")]
    public async Task Ambiguous_json_object_records_are_rejected(string json)
    {
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new ScientificSourceFileParser().ParseAsync(StreamOf(json), "source.json", new FileParseOptions()));
    }

    [Fact]
    public async Task Classification_conflict_rolls_back_raw_and_canonical_records()
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        await using (var setup = database.CreateContext())
        {
            setup.ResearchPrograms.Add(new ResearchProgram
            {
                Key = "SYN-IMPORT", Name = "Historical namespace collision",
                DataClassification = DataClassification.PublicHistorical,
            });
            await setup.SaveChangesAsync();
        }
        var (previewService, importer) = CreateServices(database);
        var source = $"{PredictionHeader}\nSYN-IMPORT,cycle-1,SYN-CMP-001,SYN-TGT-A,DemoLab,SimAffinity,0.1,pKd,7.2,log10(M),PActivity,HigherIsBetter,=,,pred-001,source-1,,";
        var preview = await previewService.PreviewAsync("synthetic-predictions", "predictions.csv", StreamOf(source));

        await Assert.ThrowsAsync<ImportClassificationException>(() =>
            importer.CommitAsync("synthetic-predictions", "predictions.csv", StreamOf(source), preview.Sha256));

        await using var context = database.CreateContext();
        Assert.Empty(await context.ImportBatches.ToListAsync());
        Assert.Empty(await context.RawSourceRecords.ToListAsync());
        Assert.Empty(await context.SourceDatasets.ToListAsync());
        Assert.Empty(await context.PredictionRecords.ToListAsync());
        Assert.Equal(DataClassification.PublicHistorical, (await context.ResearchPrograms.SingleAsync()).DataClassification);
    }

    [Fact]
    public async Task Failure_after_raw_staging_rolls_back_the_entire_import()
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        var interceptor = new FailSecondSaveInterceptor();
        var (previewService, importer) = CreateServices(database, new TestContextFactory(database, interceptor));
        var source = $"{PredictionHeader}\nSYN-IMPORT,cycle-1,SYN-CMP-001,SYN-TGT-A,DemoLab,SimAffinity,0.1,pKd,7.2,log10(M),PActivity,HigherIsBetter,=,,pred-001,source-1,,";
        var preview = await previewService.PreviewAsync("synthetic-predictions", "predictions.csv", StreamOf(source));

        await Assert.ThrowsAsync<IOException>(() =>
            importer.CommitAsync("synthetic-predictions", "predictions.csv", StreamOf(source), preview.Sha256));

        Assert.Equal(2, interceptor.SaveAttempts);
        await using var context = database.CreateContext();
        Assert.Empty(await context.ImportBatches.ToListAsync());
        Assert.Empty(await context.RawSourceRecords.ToListAsync());
        Assert.Empty(await context.PredictionRecords.ToListAsync());
        Assert.Empty(await context.ResearchPrograms.ToListAsync());
        Assert.Empty(await context.ValidationFindings.ToListAsync());
    }

    [Fact]
    public async Task Concurrent_duplicate_commits_preserve_only_one_evidence_batch()
    {
        await using var database = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        var (previewService, importer) = CreateServices(database);
        const string source = "Compound,Participant,CACHE ID,Smiles\n,Participant-A,CACHE-001,CCO\n";
        var preview = await previewService.PreviewAsync("cache1-raw", "all_data_with_structures.csv", StreamOf(source));

        var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            try
            {
                await importer.CommitAsync("cache1-raw", "all_data_with_structures.csv", StreamOf(source), preview.Sha256);
                return true;
            }
            catch (DuplicateImportException)
            {
                return false;
            }
        }));

        Assert.Single(attempts, committed => committed);
        await using var context = database.CreateContext();
        Assert.Single(await context.ImportBatches.ToListAsync());
        Assert.Single(await context.RawSourceRecords.ToListAsync());
    }

    private static (IImportPreviewService Preview, IScientificImportService Import) CreateServices(
        SqliteTestDatabase database, IDbContextFactory<MoleculeBridgeDbContext>? factory = null)
    {
        var adapters = new IScientificDataAdapter[]
        {
            new SyntheticPredictionAdapter(),
            new SyntheticExperimentalAdapter(),
            new HistoricalNominationAdapter(),
            new CacheRawSourceAdapter(),
        };
        var parser = new ScientificSourceFileParser();
        var hasher = new SourceFileHasher();
        factory ??= new TestContextFactory(database);
        var options = Options.Create(new ScientificImportOptions
        {
            EvidenceStorageDirectory = Path.Combine(database.Directory, "import-evidence"),
        });
        var preview = new ScientificImportPreviewService(adapters, parser, hasher, factory, options);
        var importer = new ScientificImportService(adapters, parser, hasher, factory, options,
            NullLogger<ScientificImportService>.Instance);
        return (preview, importer);
    }

    private static MemoryStream StreamOf(string text) => new(Encoding.UTF8.GetBytes(text));

    private sealed class TestContextFactory(SqliteTestDatabase database, SaveChangesInterceptor? interceptor = null) : IDbContextFactory<MoleculeBridgeDbContext>
    {
        public MoleculeBridgeDbContext CreateDbContext() => interceptor is null
            ? database.CreateContext()
            : new(new DbContextOptionsBuilder<MoleculeBridgeDbContext>()
                .UseSqlite(database.ConnectionString).AddInterceptors(interceptor).Options);

        public Task<MoleculeBridgeDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class FailSecondSaveInterceptor : SaveChangesInterceptor
    {
        public int SaveAttempts { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (++SaveAttempts == 2)
            {
                throw new IOException("Injected failure after raw staging and before canonical evidence persistence.");
            }
            return ValueTask.FromResult(result);
        }
    }
}
