using System.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

namespace PulseMvc.Data;

public class SqliteConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public SqliteConnectionFactory(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var raw = configuration.GetConnectionString("DefaultConnection") ?? "Data Source=pulse.db";
        var filePart = raw.Replace("Data Source=", "").Trim();

        // Azure App Service compatibility: when WEBSITE_SITE_NAME is set, anchor SQLite in writable %HOME%/data
        var isAzureAppService = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME"));
        if (isAzureAppService && !Path.IsPathRooted(filePart))
        {
            var azureHome = Environment.GetEnvironmentVariable("HOME") ?? environment.ContentRootPath;
            var dataDir = Path.Combine(azureHome, "data");
            Directory.CreateDirectory(dataDir);

            var azureDbPath = Path.Combine(dataDir, Path.GetFileName(filePart));
            var bundledDbPath = Path.Combine(environment.ContentRootPath, filePart);

            if (!File.Exists(azureDbPath) && File.Exists(bundledDbPath))
            {
                File.Copy(bundledDbPath, azureDbPath, overwrite: false);
            }

            _connectionString = $"Data Source={azureDbPath}";
        }
        else if (!Path.IsPathRooted(filePart))
        {
            var fullPath = Path.Combine(environment.ContentRootPath, filePart);
            _connectionString = $"Data Source={fullPath}";
        }
        else
        {
            _connectionString = raw;
        }
    }

    public IDbConnection CreateConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }
}
