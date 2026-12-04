using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MoleculeBridge.Core.Ingestion;
using MoleculeBridge.Core.Scientific;
using MoleculeBridge.Infrastructure.Ingestion;
using MoleculeBridge.Infrastructure.Scientific;
using MoleculeBridge.Infrastructure.Validation;

namespace MoleculeBridge.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    /// <summary>
    /// Registers the SQLite-backed <see cref="MoleculeBridgeDbContext"/> as a context factory, which
    /// suits Blazor Server circuits, together with the database initializer. A relative data source
    /// is resolved against <paramref name="baseDirectory"/>.
    /// </summary>
    public static IServiceCollection AddMoleculeBridgePersistence(this IServiceCollection services, string connectionString, string baseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        var resolved = SqliteConnectionStringResolver.Resolve(connectionString, baseDirectory);
        var databaseDirectory = Path.GetDirectoryName(SqliteConnectionStringResolver.GetDatabaseFilePath(resolved));
        services.AddDbContextFactory<MoleculeBridgeDbContext>(options =>
        {
            // SQLite creates the file but not its directory; this also covers `dotnet ef database update`.
            if (!string.IsNullOrEmpty(databaseDirectory))
            {
                Directory.CreateDirectory(databaseDirectory);
            }

            options.UseSqlite(resolved);
        });
        services.AddSingleton<MoleculeBridgeDatabaseInitializer>();
        services.AddSingleton<ISourceFileParser, ScientificSourceFileParser>();
        services.AddSingleton<ISourceFileHasher, SourceFileHasher>();
        services.AddSingleton<IScientificDataAdapter, SyntheticPredictionAdapter>();
        services.AddSingleton<IScientificDataAdapter, SyntheticExperimentalAdapter>();
        services.AddSingleton<IScientificDataAdapter, DelaneyEsolAdapter>();
        services.AddSingleton<IScientificDataAdapter, LocalMolecularPropertyPredictionAdapter>();
        services.AddSingleton<IScientificDataAdapter, SyntheticMolecularPropertyObservationAdapter>();
        services.AddSingleton<IScientificDataAdapter, SyntheticMolecularPropertyPredictionAdapter>();
        services.AddSingleton<IScientificDataAdapter, HistoricalNominationAdapter>();
        services.AddSingleton<IScientificDataAdapter, CacheRawSourceAdapter>();
        services.AddSingleton<IImportPreviewService, ScientificImportPreviewService>();
        services.AddSingleton<IScientificImportService, ScientificImportService>();
        services.AddSingleton<IImportQueryService, ImportQueryService>();
        services.AddSingleton<IScientificValidationEngine, ScientificValidationEngine>();
        services.AddScoped<IScientificValidationService, ScientificValidationService>();
        services.AddSingleton<IReconciliationEngine, ReconciliationEngine>();
        services.AddScoped<IReconciliationService, ScientificReconciliationService>();
        services.AddSingleton<IEvaluationEngine, EvaluationEngine>();
        services.AddScoped<IEvaluationService, ScientificEvaluationService>();
        services.AddSingleton<MolecularPropertyModelEngine>();
        services.AddScoped<IMolecularPropertyWorkflowService, MolecularPropertyWorkflowService>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ISyntheticModelComparisonService, SyntheticModelComparisonService>();
        services.Configure<ScientificImportOptions>(settings =>
        {
            settings.EvidenceStorageDirectory = Path.Combine(baseDirectory, "App_Data", "import-evidence");
        });
        return services;
    }
}

public static class SqliteConnectionStringResolver
{
    public static string Resolve(string connectionString, string baseDirectory)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        var dataSource = builder.DataSource;
        if (!string.IsNullOrWhiteSpace(dataSource)
            && dataSource != ":memory:"
            && builder.Mode != SqliteOpenMode.Memory
            && !Path.IsPathRooted(dataSource))
        {
            builder.DataSource = Path.GetFullPath(Path.Combine(baseDirectory, dataSource));
        }

        return builder.ToString();
    }

    public static string? GetDatabaseFilePath(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        return string.IsNullOrWhiteSpace(builder.DataSource) || builder.DataSource == ":memory:" || builder.Mode == SqliteOpenMode.Memory
            ? null
            : builder.DataSource;
    }
}
