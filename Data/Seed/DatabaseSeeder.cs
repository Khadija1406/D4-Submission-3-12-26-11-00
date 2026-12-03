using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using PulseMvc.Services;

namespace PulseMvc.Data.Seed;

public class DatabaseSeeder
{
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly IDemoDataSeeder _demoDataSeeder;
    private readonly DemoAccountOptions _demoOptions;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(
        IDbConnectionFactory connectionFactory,
        IDemoDataSeeder demoDataSeeder,
        IOptions<DemoAccountOptions> demoOptions,
        ILogger<DatabaseSeeder> logger)
    {
        _connectionFactory = connectionFactory;
        _demoDataSeeder = demoDataSeeder;
        _demoOptions = demoOptions.Value;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        using var connection = (SqliteConnection)_connectionFactory.CreateConnection();
        if (connection.State != ConnectionState.Open)
            await connection.OpenAsync();

        // 1. Seed authorization roles ("User", "Admin")
        await EnsureRoleAsync(connection, "role-user", "User");
        await EnsureRoleAsync(connection, "role-admin", "Admin");

        // 2. Ensure every existing user has "User" role and an empty UserProfile record (never injects demo data)
        var userIds = new List<string>();
        using (var usersCmd = new SqliteCommand("SELECT Id FROM AspNetUsers;", connection))
        using (var reader = await usersCmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                userIds.Add(reader.GetString(0));
            }
        }

        foreach (var uid in userIds)
        {
            await EnsureUserBaselineAsync(connection, uid);
        }

        // 3. Seed ONLY the single designated DemoAccount when configured (idempotent)
        if (_demoOptions.AutoSeedOnStartup)
        {
            _logger.LogInformation("Running controlled demo data seeder for configured demo account {Email}", _demoOptions.Email);
            await _demoDataSeeder.SeedDemoAccountAsync();
        }
    }

    /// <summary>
    /// Initializes a newly registered user with ONLY an authorization role and empty UserProfile.
    /// Does NOT seed any demo problems, tasks, habits, check-ins, goals, experiments, or fake metrics.
    /// </summary>
    public async Task InitializeNewUserAsync(string userId)
    {
        using var connection = (SqliteConnection)_connectionFactory.CreateConnection();
        if (connection.State != ConnectionState.Open)
            await connection.OpenAsync();

        await EnsureUserBaselineAsync(connection, userId);
    }

    private static async Task EnsureUserBaselineAsync(SqliteConnection conn, string userId)
    {
        using (var roleAssign = new SqliteCommand("INSERT OR IGNORE INTO AspNetUserRoles (UserId, RoleId) VALUES (@UserId, 'role-user');", conn))
        {
            roleAssign.Parameters.Add(new SqliteParameter("@UserId", userId));
            await roleAssign.ExecuteNonQueryAsync();
        }

        using (var pCmd = new SqliteCommand("INSERT OR IGNORE INTO UserProfiles (UserId, CurrentFeeling) VALUES (@UserId, '');", conn))
        {
            pCmd.Parameters.Add(new SqliteParameter("@UserId", userId));
            await pCmd.ExecuteNonQueryAsync();
        }
    }

    private static async Task EnsureRoleAsync(SqliteConnection conn, string id, string name)
    {
        const string sql = "INSERT OR IGNORE INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp) VALUES (@Id, @Name, @Norm, @Stamp);";
        using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.Add(new SqliteParameter("@Id", id));
        cmd.Parameters.Add(new SqliteParameter("@Name", name));
        cmd.Parameters.Add(new SqliteParameter("@Norm", name.ToUpperInvariant()));
        cmd.Parameters.Add(new SqliteParameter("@Stamp", Guid.NewGuid().ToString("D")));
        await cmd.ExecuteNonQueryAsync();
    }
}
