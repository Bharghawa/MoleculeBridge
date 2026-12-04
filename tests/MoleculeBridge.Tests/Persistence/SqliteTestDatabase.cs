using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MoleculeBridge.Infrastructure.Fixtures;
using MoleculeBridge.Infrastructure.Persistence;

namespace MoleculeBridge.Tests.Persistence;

/// <summary>
/// A temporary, file-backed SQLite database created through the real EF Core migrations, so
/// CHECK constraints, unique indexes, foreign keys and triggers are all exercised. The files are
/// deleted on dispose.
/// </summary>
public sealed class SqliteTestDatabase : IAsyncDisposable
{
    private SqliteTestDatabase(string directory)
    {
        Directory = directory;
        DatabasePath = Path.Combine(directory, "moleculebridge-test.db");
        ConnectionString = new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false }.ToString();
    }

    public string Directory { get; }
    public string DatabasePath { get; }
    public string ConnectionString { get; }

    public static async Task<SqliteTestDatabase> CreateAsync(bool seedSyntheticDemo = true)
    {
        var directory = Path.Combine(Path.GetTempPath(), "moleculebridge-tests", Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);
        var database = new SqliteTestDatabase(directory);

        await using var context = database.CreateContext();
        await context.Database.MigrateAsync();
        if (seedSyntheticDemo)
        {
            await SyntheticDemoSeeder.SeedAsync(context);
        }

        return database;
    }

    public MoleculeBridgeDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<MoleculeBridgeDbContext>().UseSqlite(ConnectionString).Options);

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort cleanup of the temporary directory.
        }

        return ValueTask.CompletedTask;
    }
}
