using System.Collections.Concurrent;
using System.Data;
using System.Reflection;
using Microsoft.Data.Sqlite;
using PulseMvc.Data;
using PulseMvc.Models.Attributes;
using PulseMvc.Repositories.Interfaces;

namespace PulseMvc.Repositories;

/// <summary>
/// Generic Repository implemented strictly with native ADO.NET
/// (SqliteConnection, SqliteCommand, SqliteParameter, SqliteDataReader).
/// </summary>
public class GenericRepository<T> : IGenericRepository<T> where T : class, new()
{
    protected readonly IDbConnectionFactory _connectionFactory;

    private sealed class EntityMetadata
    {
        public string TableName { get; init; } = string.Empty;
        public PropertyInfo KeyProperty { get; init; } = default!;
        public List<PropertyInfo> Properties { get; init; } = new();
    }

    private static readonly ConcurrentDictionary<Type, EntityMetadata> _metaCache = new();

    public GenericRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    protected async Task<SqliteConnection> OpenConnectionAsync()
    {
        var connection = (SqliteConnection)_connectionFactory.CreateConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync();
        }
        using var pragma = new SqliteCommand("PRAGMA foreign_keys = ON;", connection);
        await pragma.ExecuteNonQueryAsync();
        return connection;
    }

    private static EntityMetadata GetMetadata()
    {
        return _metaCache.GetOrAdd(typeof(T), type =>
        {
            var tableAttr = type.GetCustomAttribute<DbTableAttribute>();
            var tableName = tableAttr?.Name ?? type.Name + "s";

            var props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite && p.GetCustomAttribute<DbIgnoreAttribute>() == null)
                .Where(p => IsSimpleType(p.PropertyType))
                .ToList();

            var keyProp = props.FirstOrDefault(p => p.GetCustomAttribute<DbKeyAttribute>() != null)
                          ?? props.FirstOrDefault(p => string.Equals(p.Name, "Id", StringComparison.OrdinalIgnoreCase))
                          ?? props.FirstOrDefault(p => string.Equals(p.Name, "UserId", StringComparison.OrdinalIgnoreCase))
                          ?? props.First();

            return new EntityMetadata
            {
                TableName = tableName,
                KeyProperty = keyProp,
                Properties = props
            };
        });
    }

    private static bool IsSimpleType(Type t)
    {
        var underlying = Nullable.GetUnderlyingType(t) ?? t;
        return underlying.IsPrimitive
               || underlying == typeof(string)
               || underlying == typeof(decimal)
               || underlying == typeof(DateTime)
               || underlying == typeof(DateTimeOffset)
               || underlying == typeof(Guid);
    }

    public virtual async Task<T?> GetByIdAsync(string id)
    {
        var meta = GetMetadata();
        using var connection = await OpenConnectionAsync();

        var sql = $"SELECT * FROM {meta.TableName} WHERE {meta.KeyProperty.Name} = @Id LIMIT 1;";
        using var command = new SqliteCommand(sql, connection);
        command.Parameters.Add(new SqliteParameter("@Id", id));

        using var reader = await command.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return MapEntity(reader, meta);
        }
        return null;
    }

    public virtual async Task<IEnumerable<T>> GetAllAsync()
    {
        var meta = GetMetadata();
        using var connection = await OpenConnectionAsync();

        var sql = $"SELECT * FROM {meta.TableName};";
        using var command = new SqliteCommand(sql, connection);

        var list = new List<T>();
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(MapEntity(reader, meta));
        }
        return list;
    }

    public virtual async Task<IEnumerable<T>> GetByUserIdAsync(string userId)
    {
        var meta = GetMetadata();
        var hasUserId = meta.Properties.Any(p => string.Equals(p.Name, "UserId", StringComparison.OrdinalIgnoreCase));
        if (!hasUserId)
        {
            return await GetAllAsync();
        }

        return await FindAsync("UserId = @UserId", new Dictionary<string, object?> { { "@UserId", userId } });
    }

    public virtual async Task<IEnumerable<T>> FindAsync(string whereSql, Dictionary<string, object?>? parameters = null)
    {
        var meta = GetMetadata();
        using var connection = await OpenConnectionAsync();

        var sql = $"SELECT * FROM {meta.TableName} WHERE {whereSql};";
        using var command = new SqliteCommand(sql, connection);
        if (parameters != null)
        {
            foreach (var kvp in parameters)
            {
                command.Parameters.Add(new SqliteParameter(kvp.Key, ToDbValue(kvp.Value)));
            }
        }

        var list = new List<T>();
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(MapEntity(reader, meta));
        }
        return list;
    }

    public virtual async Task<int> InsertAsync(T entity)
    {
        var meta = GetMetadata();
        using var connection = await OpenConnectionAsync();

        var cols = string.Join(", ", meta.Properties.Select(p => p.Name));
        var paramNames = string.Join(", ", meta.Properties.Select(p => "@" + p.Name));
        var sql = $"INSERT INTO {meta.TableName} ({cols}) VALUES ({paramNames});";

        using var command = new SqliteCommand(sql, connection);
        foreach (var prop in meta.Properties)
        {
            command.Parameters.Add(new SqliteParameter("@" + prop.Name, ToDbValue(prop.GetValue(entity))));
        }

        return await command.ExecuteNonQueryAsync();
    }

    public virtual async Task<int> UpdateAsync(T entity)
    {
        var meta = GetMetadata();
        using var connection = await OpenConnectionAsync();

        var setClauses = meta.Properties
            .Where(p => p != meta.KeyProperty)
            .Select(p => $"{p.Name} = @{p.Name}");
        var sql = $"UPDATE {meta.TableName} SET {string.Join(", ", setClauses)} WHERE {meta.KeyProperty.Name} = @{meta.KeyProperty.Name};";

        using var command = new SqliteCommand(sql, connection);
        foreach (var prop in meta.Properties)
        {
            command.Parameters.Add(new SqliteParameter("@" + prop.Name, ToDbValue(prop.GetValue(entity))));
        }

        return await command.ExecuteNonQueryAsync();
    }

    public virtual async Task<int> DeleteAsync(string id)
    {
        var meta = GetMetadata();
        using var connection = await OpenConnectionAsync();

        var sql = $"DELETE FROM {meta.TableName} WHERE {meta.KeyProperty.Name} = @Id;";
        using var command = new SqliteCommand(sql, connection);
        command.Parameters.Add(new SqliteParameter("@Id", id));

        return await command.ExecuteNonQueryAsync();
    }

    public virtual async Task<T?> GetByIdForUserAsync(string id, string userId)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(userId)) return null;
        var meta = GetMetadata();
        var hasUserId = meta.Properties.Any(p => string.Equals(p.Name, "UserId", StringComparison.OrdinalIgnoreCase));
        if (!hasUserId) return null;

        var rows = await FindAsync($"{meta.KeyProperty.Name} = @Id AND UserId = @UserId LIMIT 1",
            new Dictionary<string, object?> { { "@Id", id }, { "@UserId", userId } });
        return rows.FirstOrDefault();
    }

    public virtual async Task<int> DeleteForUserAsync(string id, string userId)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(userId)) return 0;
        var meta = GetMetadata();
        var hasUserId = meta.Properties.Any(p => string.Equals(p.Name, "UserId", StringComparison.OrdinalIgnoreCase));
        if (!hasUserId) return 0;

        using var connection = await OpenConnectionAsync();
        var sql = $"DELETE FROM {meta.TableName} WHERE {meta.KeyProperty.Name} = @Id AND UserId = @UserId;";
        using var command = new SqliteCommand(sql, connection);
        command.Parameters.Add(new SqliteParameter("@Id", id));
        command.Parameters.Add(new SqliteParameter("@UserId", userId));

        return await command.ExecuteNonQueryAsync();
    }

    protected static object ToDbValue(object? val)
    {
        if (val == null) return DBNull.Value;
        if (val is DateTime dt) return dt.ToString("o");
        if (val is DateTimeOffset dto) return dto.ToString("o");
        if (val is bool b) return b ? 1 : 0;
        if (val is Guid g) return g.ToString("D");
        return val;
    }

    private static T MapEntity(SqliteDataReader reader, EntityMetadata meta)
    {
        var entity = new T();
        var colNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < reader.FieldCount; i++)
        {
            colNames.Add(reader.GetName(i));
        }

        foreach (var prop in meta.Properties)
        {
            if (!colNames.Contains(prop.Name)) continue;
            var ordinal = reader.GetOrdinal(prop.Name);
            if (reader.IsDBNull(ordinal))
            {
                if (Nullable.GetUnderlyingType(prop.PropertyType) != null || !prop.PropertyType.IsValueType)
                {
                    prop.SetValue(entity, null);
                }
                continue;
            }

            var targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
            var rawVal = reader.GetValue(ordinal);

            if (targetType == typeof(string))
            {
                prop.SetValue(entity, rawVal.ToString() ?? string.Empty);
            }
            else if (targetType == typeof(int))
            {
                prop.SetValue(entity, Convert.ToInt32(rawVal));
            }
            else if (targetType == typeof(long))
            {
                prop.SetValue(entity, Convert.ToInt64(rawVal));
            }
            else if (targetType == typeof(double))
            {
                prop.SetValue(entity, Convert.ToDouble(rawVal));
            }
            else if (targetType == typeof(bool))
            {
                prop.SetValue(entity, Convert.ToInt64(rawVal) != 0);
            }
            else if (targetType == typeof(DateTime))
            {
                if (DateTime.TryParse(rawVal.ToString(), out var parsed))
                    prop.SetValue(entity, parsed);
            }
            else if (targetType == typeof(DateTimeOffset))
            {
                if (DateTimeOffset.TryParse(rawVal.ToString(), out var parsed))
                    prop.SetValue(entity, parsed);
            }
            else
            {
                prop.SetValue(entity, Convert.ChangeType(rawVal, targetType));
            }
        }

        return entity;
    }
}
