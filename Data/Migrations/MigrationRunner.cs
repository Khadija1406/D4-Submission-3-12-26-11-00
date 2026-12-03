using System.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace PulseMvc.Data.Migrations;

public class MigrationRunner : IMigrationRunner
{
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<MigrationRunner> _logger;

    public MigrationRunner(
        IDbConnectionFactory connectionFactory,
        IWebHostEnvironment environment,
        ILogger<MigrationRunner> logger)
    {
        _connectionFactory = connectionFactory;
        _environment = environment;
        _logger = logger;
    }

    public async Task RunMigrationsAsync()
    {
        using var connection = (SqliteConnection)_connectionFactory.CreateConnection();
        if (connection.State != ConnectionState.Open)
            await connection.OpenAsync();

        // 1. Ensure migrations history table exists via native ADO.NET
        using (var initCmd = new SqliteCommand(@"
            CREATE TABLE IF NOT EXISTS __MigrationsHistory (
                MigrationId TEXT PRIMARY KEY,
                AppliedAt TEXT NOT NULL
            );", connection))
        {
            await initCmd.ExecuteNonQueryAsync();
        }

        var appliedMigrations = new HashSet<string>();
        using (var listCmd = new SqliteCommand("SELECT MigrationId FROM __MigrationsHistory;", connection))
        using (var reader = await listCmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                appliedMigrations.Add(reader.GetString(0));
            }
        }

        // 2. Discover scripts directory reliably across Visual Studio, Local & Azure App Service
        var scriptsDir = Path.Combine(_environment.ContentRootPath, "Data", "Migrations", "Scripts");
        if (!Directory.Exists(scriptsDir))
        {
            scriptsDir = Path.Combine(AppContext.BaseDirectory, "Data", "Migrations", "Scripts");
        }

        if (Directory.Exists(scriptsDir))
        {
            var files = Directory.GetFiles(scriptsDir, "*.sql").OrderBy(f => f).ToList();
            foreach (var file in files)
            {
                var migrationId = Path.GetFileNameWithoutExtension(file);
                if (appliedMigrations.Contains(migrationId))
                {
                    continue;
                }

                _logger.LogInformation("Applying migration: {MigrationId}", migrationId);
                var sql = await File.ReadAllTextAsync(file);

                using var trans = connection.BeginTransaction();
                try
                {
                    using (var sqlCmd = new SqliteCommand(sql, connection, trans))
                    {
                        await sqlCmd.ExecuteNonQueryAsync();
                    }

                    using (var recCmd = new SqliteCommand(
                        "INSERT INTO __MigrationsHistory (MigrationId, AppliedAt) VALUES (@MigrationId, @AppliedAt);",
                        connection, trans))
                    {
                        recCmd.Parameters.Add(new SqliteParameter("@MigrationId", migrationId));
                        recCmd.Parameters.Add(new SqliteParameter("@AppliedAt", DateTime.UtcNow.ToString("o")));
                        await recCmd.ExecuteNonQueryAsync();
                    }

                    trans.Commit();
                    _logger.LogInformation("Successfully applied migration: {MigrationId}", migrationId);
                }
                catch (Exception ex)
                {
                    trans.Rollback();
                    _logger.LogError(ex, "Failed to apply migration: {MigrationId}", migrationId);
                    throw;
                }
            }
        }
        else
        {
            _logger.LogWarning("Migration scripts folder not found: {ScriptsDir}", scriptsDir);
        }

        // 3. Safely upgrade existing Problems table columns for Pulse-final UI support
        await EnsureColumnAsync(connection, "Problems", "Domain", "TEXT NOT NULL DEFAULT 'health'");
        await EnsureColumnAsync(connection, "Problems", "Feeling", "TEXT NOT NULL DEFAULT 'Good'");
        await EnsureColumnAsync(connection, "Problems", "Score", "INTEGER NOT NULL DEFAULT 8");
        await EnsureColumnAsync(connection, "Problems", "TimeLabel", "TEXT NOT NULL DEFAULT 'Morning check-in'");
        await EnsureColumnAsync(connection, "Problems", "Tag", "TEXT NOT NULL DEFAULT 'Good'");
    }

    private static async Task EnsureColumnAsync(SqliteConnection connection, string tableName, string columnName, string columnDef)
    {
        var exists = false;
        using (var cmd = new SqliteCommand($"PRAGMA table_info({tableName});", connection))
        using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                var col = reader.GetString(reader.GetOrdinal("name"));
                if (string.Equals(col, columnName, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }
        }

        if (!exists)
        {
            using var alterCmd = new SqliteCommand($"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDef};", connection);
            await alterCmd.ExecuteNonQueryAsync();
        }
    }
}
