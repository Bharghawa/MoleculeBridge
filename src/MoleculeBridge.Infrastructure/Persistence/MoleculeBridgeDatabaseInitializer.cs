using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Infrastructure.Fixtures;

namespace MoleculeBridge.Infrastructure.Persistence;

/// <summary>Creates the local database directory, applies EF Core migrations and can seed isolated synthetic fixtures.</summary>
public sealed class MoleculeBridgeDatabaseInitializer(IDbContextFactory<MoleculeBridgeDbContext> contextFactory)
{
    public async Task InitializeAsync(
        bool seedSyntheticDemo,
        bool seedSyntheticPropertyDemo = false,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var databasePath = SqliteConnectionStringResolver.GetDatabaseFilePath(context.Database.GetConnectionString()!);
        var directory = databasePath is null ? null : Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await context.Database.MigrateAsync(cancellationToken);

        if (seedSyntheticDemo)
        {
            await SyntheticDemoSeeder.SeedAsync(context, cancellationToken);
        }

        if (seedSyntheticPropertyDemo)
        {
            await SyntheticPropertyGoldenSeeder.SeedAsync(context, cancellationToken);
        }
    }
}
