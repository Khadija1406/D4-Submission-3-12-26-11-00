using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using PulseMvc.Data;
using PulseMvc.Repositories.Interfaces;
using System.Data;

namespace PulseMvc.Repositories;

/// <summary>
/// Role repository implemented strictly with native ADO.NET.
/// </summary>
public class RoleRepository : IRoleRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public RoleRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    private async Task<SqliteConnection> OpenAsync()
    {
        var conn = (SqliteConnection)_connectionFactory.CreateConnection();
        if (conn.State != ConnectionState.Open) await conn.OpenAsync();
        return conn;
    }

    public async Task<IdentityRole?> FindByIdAsync(string id)
    {
        using var conn = await OpenAsync();
        using var cmd = new SqliteCommand("SELECT Id, Name, NormalizedName, ConcurrencyStamp FROM AspNetRoles WHERE Id = @Id LIMIT 1;", conn);
        cmd.Parameters.Add(new SqliteParameter("@Id", id));
        using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? MapRole(r) : null;
    }

    public async Task<IdentityRole?> FindByNameAsync(string normalizedName)
    {
        using var conn = await OpenAsync();
        using var cmd = new SqliteCommand("SELECT Id, Name, NormalizedName, ConcurrencyStamp FROM AspNetRoles WHERE NormalizedName = @Name LIMIT 1;", conn);
        cmd.Parameters.Add(new SqliteParameter("@Name", normalizedName.ToUpperInvariant()));
        using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? MapRole(r) : null;
    }

    public async Task<bool> CreateAsync(IdentityRole role)
    {
        using var conn = await OpenAsync();
        using var cmd = new SqliteCommand("INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp) VALUES (@Id, @Name, @Norm, @Stamp);", conn);
        cmd.Parameters.Add(new SqliteParameter("@Id", role.Id));
        cmd.Parameters.Add(new SqliteParameter("@Name", role.Name ?? (object)DBNull.Value));
        cmd.Parameters.Add(new SqliteParameter("@Norm", role.NormalizedName ?? (object)DBNull.Value));
        cmd.Parameters.Add(new SqliteParameter("@Stamp", role.ConcurrencyStamp ?? Guid.NewGuid().ToString("D")));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(IdentityRole role)
    {
        using var conn = await OpenAsync();
        using var cmd = new SqliteCommand("UPDATE AspNetRoles SET Name = @Name, NormalizedName = @Norm, ConcurrencyStamp = @Stamp WHERE Id = @Id;", conn);
        cmd.Parameters.Add(new SqliteParameter("@Name", role.Name ?? (object)DBNull.Value));
        cmd.Parameters.Add(new SqliteParameter("@Norm", role.NormalizedName ?? (object)DBNull.Value));
        cmd.Parameters.Add(new SqliteParameter("@Stamp", role.ConcurrencyStamp ?? Guid.NewGuid().ToString("D")));
        cmd.Parameters.Add(new SqliteParameter("@Id", role.Id));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        using var conn = await OpenAsync();
        using var cmd = new SqliteCommand("DELETE FROM AspNetRoles WHERE Id = @Id;", conn);
        cmd.Parameters.Add(new SqliteParameter("@Id", id));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<IList<string>> GetRolesForUserAsync(string userId)
    {
        using var conn = await OpenAsync();
        const string sql = @"
            SELECT r.Name
            FROM AspNetRoles r
            INNER JOIN AspNetUserRoles ur ON ur.RoleId = r.Id
            WHERE ur.UserId = @UserId;";
        using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.Add(new SqliteParameter("@UserId", userId));

        var list = new List<string>();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(0)) list.Add(reader.GetString(0));
        }
        return list;
    }

    public async Task<bool> AddUserToRoleAsync(string userId, string normalizedRoleName)
    {
        var role = await FindByNameAsync(normalizedRoleName);
        if (role == null) return false;

        using var conn = await OpenAsync();
        const string sql = "INSERT OR IGNORE INTO AspNetUserRoles (UserId, RoleId) VALUES (@UserId, @RoleId);";
        using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.Add(new SqliteParameter("@UserId", userId));
        cmd.Parameters.Add(new SqliteParameter("@RoleId", role.Id));
        return await cmd.ExecuteNonQueryAsync() >= 0;
    }

    public async Task<bool> RemoveUserFromRoleAsync(string userId, string normalizedRoleName)
    {
        var role = await FindByNameAsync(normalizedRoleName);
        if (role == null) return false;

        using var conn = await OpenAsync();
        const string sql = "DELETE FROM AspNetUserRoles WHERE UserId = @UserId AND RoleId = @RoleId;";
        using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.Add(new SqliteParameter("@UserId", userId));
        cmd.Parameters.Add(new SqliteParameter("@RoleId", role.Id));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> IsUserInRoleAsync(string userId, string normalizedRoleName)
    {
        using var conn = await OpenAsync();
        const string sql = @"
            SELECT COUNT(*)
            FROM AspNetUserRoles ur
            INNER JOIN AspNetRoles r ON ur.RoleId = r.Id
            WHERE ur.UserId = @UserId AND r.NormalizedName = @Norm;";
        using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.Add(new SqliteParameter("@UserId", userId));
        cmd.Parameters.Add(new SqliteParameter("@Norm", normalizedRoleName.ToUpperInvariant()));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
    }

    private static IdentityRole MapRole(SqliteDataReader r) => new()
    {
        Id = r.GetString(0),
        Name = r.IsDBNull(1) ? null : r.GetString(1),
        NormalizedName = r.IsDBNull(2) ? null : r.GetString(2),
        ConcurrencyStamp = r.IsDBNull(3) ? null : r.GetString(3)
    };
}
