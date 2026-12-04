using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Infrastructure.Fixtures;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Tests.Persistence;

public class DatabaseMigrationTests
{
    private static readonly string[] ExpectedTables =
    [
        "AssayDefinitions", "AuditEvents", "CompoundIdentifiers", "CompoundNominations", "Compounds", "DiscoveryCycles",
        "EvaluationPlans", "EvaluationRunInputs", "EvaluationRuns", "ExperimentalResults", "ImportBatches", "ModelProviders",
        "ModelVersions", "PredictionBatches", "PredictionRecords", "RawSourceRecords", "ReconciliationResults", "ReconciliationRuns", "ResearchPrograms",
        "ReviewDecisions", "ScientificTargets", "SourceDatasets", "ValidationFindings", "ValidationRuns",
    ];

    [Fact]
    public async Task Migration_creates_all_domain_tables_and_matches_the_model()
    {
        await using var db = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        await using var context = db.CreateContext();

        var tables = await QueryNamesAsync(context, "table");
        Assert.Equal(ExpectedTables, tables.Where(t => !t.StartsWith("__") && !t.StartsWith("sqlite_")).Order(StringComparer.Ordinal));
        Assert.Contains(await context.Database.GetAppliedMigrationsAsync(), m => m.EndsWith("_InitialCreate"));
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Migration_creates_evidence_protection_triggers_and_import_identity_index()
    {
        await using var db = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        await using var context = db.CreateContext();

        var triggers = await QueryNamesAsync(context, "trigger");
        Assert.Contains("TR_PredictionRecords_PreventUpdate", triggers);
        Assert.Contains("TR_ExperimentalResults_PreventDelete", triggers);
        Assert.Contains("TR_EvaluationPlans_PreventFrozenUpdate", triggers);
        Assert.Contains("TR_ImportBatches_PreventIdentityUpdate", triggers);
        Assert.Contains("TR_ValidationRuns_PreventUpdate", triggers);
        Assert.Contains("TR_ValidationRuns_PreventDelete", triggers);
        Assert.Contains("TR_ValidationFindings_PreventRunUpdate", triggers);
        Assert.Contains("TR_ValidationFindings_PreventRunDelete", triggers);
        Assert.Contains("TR_ReconciliationResults_PreventUpdate", triggers);
        Assert.Contains("TR_ReconciliationResults_PreventDelete", triggers);
        Assert.Contains("TR_ReconciliationRuns_PreventUpdate", triggers);
        Assert.Contains("TR_ReconciliationRuns_PreventDelete", triggers);
        Assert.Contains("TR_EvaluationRuns_PreventUpdate", triggers);
        Assert.Contains("TR_EvaluationRuns_PreventDelete", triggers);
        Assert.Equal(26, triggers.Count);
        Assert.Contains("UX_ImportBatches_ImportIdentity", await QueryNamesAsync(context, "index"));
    }

    [Fact]
    public async Task Initializer_creates_database_directory_applies_migrations_and_seeds_idempotently()
    {
        var root = Path.Combine(Path.GetTempPath(), "moleculebridge-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var services = new ServiceCollection()
                .AddMoleculeBridgePersistence("Data Source=App_Data/nested/moleculebridge.db;Pooling=False", root)
                .BuildServiceProvider();
            var initializer = services.GetRequiredService<MoleculeBridgeDatabaseInitializer>();

            await initializer.InitializeAsync(seedSyntheticDemo: true);
            await initializer.InitializeAsync(seedSyntheticDemo: true);

            Assert.True(File.Exists(Path.Combine(root, "App_Data", "nested", "moleculebridge.db")));
            await using var context = await services.GetRequiredService<IDbContextFactory<MoleculeBridgeDbContext>>().CreateDbContextAsync();
            Assert.Equal(1, await context.SourceDatasets.CountAsync(s => s.Key == SyntheticDemoFixture.DatasetKey));
            Assert.Equal(12, await context.Compounds.CountAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Transaction_helper_rolls_back_all_work_when_an_import_step_fails()
    {
        await using var db = await SqliteTestDatabase.CreateAsync(seedSyntheticDemo: false);
        await using (var context = db.CreateContext())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => context.ExecuteInTransactionAsync<int>(async ct =>
            {
                context.SourceDatasets.Add(new SourceDataset { Key = "rollback-test", Name = "Rollback test", DataClassification = DataClassification.Synthetic });
                await context.SaveChangesAsync(ct);
                throw new InvalidOperationException("Simulated failure after the first write.");
            }));
        }

        await using var verify = db.CreateContext();
        Assert.False(await verify.SourceDatasets.AnyAsync(s => s.Key == "rollback-test"));
    }

    private static async Task<List<string>> QueryNamesAsync(DbContext context, string type)
    {
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = $type";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "$type";
        parameter.Value = type;
        command.Parameters.Add(parameter);
        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }
}
