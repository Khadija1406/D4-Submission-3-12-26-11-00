using Microsoft.Data.Sqlite;
using PulseMvc.Data;
using PulseMvc.Models;
using PulseMvc.Models.ViewModels;
using PulseMvc.Repositories.Interfaces;

namespace PulseMvc.Repositories;

/// <summary>
/// Problem/Report repository inheriting GenericRepository&lt;Problem&gt; using native ADO.NET.
/// </summary>
public class ProblemRepository : GenericRepository<Problem>, IProblemRepository
{
    public ProblemRepository(IDbConnectionFactory connectionFactory) : base(connectionFactory)
    {
    }

    private static (string domain, string categoryName) NormalizeDomain(string? domainOrCat)
    {
        var key = (domainOrCat ?? "health").Trim().ToLowerInvariant();
        return key switch
        {
            "health" or "lifestyle" => ("health", "Health and wellbeing"),
            "mind" or "personal" => ("mind", "Mind and feelings"),
            "study" or "academic" or "technical" or "managerial" => ("study", "Study and productivity"),
            "finance" => ("finance", "Money and finance"),
            "everyday" or "household" => ("everyday", "Everyday life"),
            _ => ("health", "Health and wellbeing")
        };
    }

    public async Task<IEnumerable<ProblemDto>> GetAllAsync(string? userId = null)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Array.Empty<ProblemDto>();
        }

        using var connection = await OpenConnectionAsync();
        var problems = new List<ProblemDto>();

        const string sqlProblems = "SELECT Id, UserId, Title, Description, Category, Domain, Feeling, Score, TimeLabel, Tag, Status, Impact, CreatedAt FROM Problems WHERE UserId = @UserId ORDER BY CreatedAt DESC, Id DESC;";

        using (var command = new SqliteCommand(sqlProblems, connection))
        {
            command.Parameters.Add(new SqliteParameter("@UserId", userId));

            using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var rawCat = reader.GetString(reader.GetOrdinal("Category"));
                var rawDomain = reader.IsDBNull(reader.GetOrdinal("Domain")) ? rawCat : reader.GetString(reader.GetOrdinal("Domain"));
                var (domain, catDisplay) = NormalizeDomain(string.IsNullOrWhiteSpace(rawDomain) ? rawCat : rawDomain);
                if (!rawCat.Contains(' '))
                {
                    // Upgrade legacy single-word category name smoothly for the UI
                    rawCat = catDisplay;
                }

                var created = reader.GetString(reader.GetOrdinal("CreatedAt"));
                problems.Add(new ProblemDto
                {
                    Id = reader.GetString(reader.GetOrdinal("Id")),
                    UserId = reader.IsDBNull(reader.GetOrdinal("UserId")) ? "" : reader.GetString(reader.GetOrdinal("UserId")),
                    Title = reader.GetString(reader.GetOrdinal("Title")),
                    Desc = reader.IsDBNull(reader.GetOrdinal("Description")) ? "" : reader.GetString(reader.GetOrdinal("Description")),
                    Cat = domain,
                    Domain = domain,
                    Category = rawCat,
                    Feeling = reader.IsDBNull(reader.GetOrdinal("Feeling")) ? "Good" : reader.GetString(reader.GetOrdinal("Feeling")),
                    Score = reader.IsDBNull(reader.GetOrdinal("Score")) ? 8 : reader.GetInt32(reader.GetOrdinal("Score")),
                    Date = created,
                    Created = created,
                    Time = reader.IsDBNull(reader.GetOrdinal("TimeLabel")) ? "Morning check-in" : reader.GetString(reader.GetOrdinal("TimeLabel")),
                    Tag = reader.IsDBNull(reader.GetOrdinal("Tag")) ? "Good" : reader.GetString(reader.GetOrdinal("Tag")),
                    Status = reader.GetString(reader.GetOrdinal("Status")),
                    Impact = reader.GetString(reader.GetOrdinal("Impact")),
                    Occ = new List<OccurrenceDto>(),
                    Tried = new Dictionary<string, TriedDto>()
                });
            }
        }

        if (problems.Count == 0)
        {
            return Enumerable.Empty<ProblemDto>();
        }

        var problemMap = problems.ToDictionary(p => p.Id);
        const string sqlOcc = "SELECT ProblemId, OccurrenceDate, Note FROM ProblemOccurrences ORDER BY OccurrenceDate DESC;";
        using (var occCommand = new SqliteCommand(sqlOcc, connection))
        using (var occReader = await occCommand.ExecuteReaderAsync())
        {
            while (await occReader.ReadAsync())
            {
                var pid = occReader.GetString(occReader.GetOrdinal("ProblemId"));
                if (problemMap.TryGetValue(pid, out var p))
                {
                    p.Occ.Add(new OccurrenceDto
                    {
                        D = occReader.GetString(occReader.GetOrdinal("OccurrenceDate")),
                        N = occReader.IsDBNull(occReader.GetOrdinal("Note")) ? "" : occReader.GetString(occReader.GetOrdinal("Note"))
                    });
                }
            }
        }

        const string sqlTried = "SELECT ProblemId, SolutionKey, Status, Note FROM ProblemTriedSolutions;";
        using (var triedCommand = new SqliteCommand(sqlTried, connection))
        using (var triedReader = await triedCommand.ExecuteReaderAsync())
        {
            while (await triedReader.ReadAsync())
            {
                var pid = triedReader.GetString(triedReader.GetOrdinal("ProblemId"));
                if (problemMap.TryGetValue(pid, out var p))
                {
                    var key = triedReader.GetString(triedReader.GetOrdinal("SolutionKey"));
                    p.Tried[key] = new TriedDto
                    {
                        S = triedReader.GetString(triedReader.GetOrdinal("Status")),
                        N = triedReader.IsDBNull(triedReader.GetOrdinal("Note")) ? "" : triedReader.GetString(triedReader.GetOrdinal("Note"))
                    };
                }
            }
        }

        return problems;
    }

    public new async Task<ProblemDto?> GetByIdAsync(string id)
    {
        using var connection = await OpenConnectionAsync();
        ProblemDto? problem = null;

        const string sql = "SELECT Id, UserId, Title, Description, Category, Domain, Feeling, Score, TimeLabel, Tag, Status, Impact, CreatedAt FROM Problems WHERE Id = @Id LIMIT 1;";
        using (var command = new SqliteCommand(sql, connection))
        {
            command.Parameters.Add(new SqliteParameter("@Id", id));
            using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                var rawCat = reader.GetString(reader.GetOrdinal("Category"));
                var rawDomain = reader.IsDBNull(reader.GetOrdinal("Domain")) ? rawCat : reader.GetString(reader.GetOrdinal("Domain"));
                var (domain, catDisplay) = NormalizeDomain(string.IsNullOrWhiteSpace(rawDomain) ? rawCat : rawDomain);
                if (!rawCat.Contains(' ')) rawCat = catDisplay;
                var created = reader.GetString(reader.GetOrdinal("CreatedAt"));

                problem = new ProblemDto
                {
                    Id = reader.GetString(reader.GetOrdinal("Id")),
                    UserId = reader.IsDBNull(reader.GetOrdinal("UserId")) ? "" : reader.GetString(reader.GetOrdinal("UserId")),
                    Title = reader.GetString(reader.GetOrdinal("Title")),
                    Desc = reader.IsDBNull(reader.GetOrdinal("Description")) ? "" : reader.GetString(reader.GetOrdinal("Description")),
                    Cat = domain,
                    Domain = domain,
                    Category = rawCat,
                    Feeling = reader.IsDBNull(reader.GetOrdinal("Feeling")) ? "Good" : reader.GetString(reader.GetOrdinal("Feeling")),
                    Score = reader.IsDBNull(reader.GetOrdinal("Score")) ? 8 : reader.GetInt32(reader.GetOrdinal("Score")),
                    Date = created,
                    Created = created,
                    Time = reader.IsDBNull(reader.GetOrdinal("TimeLabel")) ? "Morning check-in" : reader.GetString(reader.GetOrdinal("TimeLabel")),
                    Tag = reader.IsDBNull(reader.GetOrdinal("Tag")) ? "Good" : reader.GetString(reader.GetOrdinal("Tag")),
                    Status = reader.GetString(reader.GetOrdinal("Status")),
                    Impact = reader.GetString(reader.GetOrdinal("Impact")),
                    Occ = new List<OccurrenceDto>(),
                    Tried = new Dictionary<string, TriedDto>()
                };
            }
        }

        if (problem == null) return null;

        const string sqlOcc = "SELECT OccurrenceDate, Note FROM ProblemOccurrences WHERE ProblemId = @ProblemId ORDER BY OccurrenceDate DESC;";
        using (var occCmd = new SqliteCommand(sqlOcc, connection))
        {
            occCmd.Parameters.Add(new SqliteParameter("@ProblemId", id));
            using var occReader = await occCmd.ExecuteReaderAsync();
            while (await occReader.ReadAsync())
            {
                problem.Occ.Add(new OccurrenceDto
                {
                    D = occReader.GetString(occReader.GetOrdinal("OccurrenceDate")),
                    N = occReader.IsDBNull(occReader.GetOrdinal("Note")) ? "" : occReader.GetString(occReader.GetOrdinal("Note"))
                });
            }
        }

        const string sqlTried = "SELECT SolutionKey, Status, Note FROM ProblemTriedSolutions WHERE ProblemId = @ProblemId;";
        using (var triedCmd = new SqliteCommand(sqlTried, connection))
        {
            triedCmd.Parameters.Add(new SqliteParameter("@ProblemId", id));
            using var triedReader = await triedCmd.ExecuteReaderAsync();
            while (await triedReader.ReadAsync())
            {
                var key = triedReader.GetString(triedReader.GetOrdinal("SolutionKey"));
                problem.Tried[key] = new TriedDto
                {
                    S = triedReader.GetString(triedReader.GetOrdinal("Status")),
                    N = triedReader.IsDBNull(triedReader.GetOrdinal("Note")) ? "" : triedReader.GetString(triedReader.GetOrdinal("Note"))
                };
            }
        }

        return problem;
    }

    public new async Task<ProblemDto?> GetByIdForUserAsync(string id, string userId)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(userId)) return null;
        var problem = await GetByIdAsync(id);
        return problem != null && string.Equals(problem.UserId, userId, StringComparison.Ordinal)
            ? problem
            : null;
    }

    public async Task<string> CreateAsync(CreateProblemRequest request, string userId)
    {
        var id = "rep-" + Guid.NewGuid().ToString("N")[..6];
        var created = string.IsNullOrWhiteSpace(request.Created) ? DateTime.UtcNow.ToString("yyyy-MM-dd") : request.Created;
        var (domain, catDisplay) = NormalizeDomain(request.Domain ?? request.Cat);
        var feeling = string.IsNullOrWhiteSpace(request.Feeling) ? "Good" : request.Feeling.Trim();
        var score = request.Score ?? 8;
        var timeLabel = string.IsNullOrWhiteSpace(request.Time) ? DateTime.Now.ToString("h:mm tt").ToLowerInvariant() : request.Time;
        var tag = string.IsNullOrWhiteSpace(request.Tag) ? feeling : request.Tag;

        var entity = new Problem
        {
            Id = id,
            UserId = userId,
            Title = request.Title?.Trim() ?? "Untitled report",
            Description = request.Desc?.Trim() ?? "Logged moment from quick report form.",
            Category = string.IsNullOrWhiteSpace(request.Category) ? catDisplay : request.Category,
            Domain = domain,
            Feeling = feeling,
            Score = score,
            TimeLabel = timeLabel,
            Tag = tag,
            Status = request.Status ?? "active",
            Impact = request.Impact ?? (score >= 8 ? "High" : score >= 5 ? "Medium" : "Low"),
            CreatedAt = created,
            UpdatedAt = created
        };

        // Insert via GenericRepository ADO.NET
        await InsertAsync(entity);

        using var connection = await OpenConnectionAsync();
        var occId = Guid.NewGuid().ToString("N")[..8];
        const string occSql = "INSERT INTO ProblemOccurrences (Id, ProblemId, OccurrenceDate, Note) VALUES (@Id, @ProblemId, @Date, @Note);";
        using var occCmd = new SqliteCommand(occSql, connection);
        occCmd.Parameters.Add(new SqliteParameter("@Id", occId));
        occCmd.Parameters.Add(new SqliteParameter("@ProblemId", id));
        occCmd.Parameters.Add(new SqliteParameter("@Date", created));
        occCmd.Parameters.Add(new SqliteParameter("@Note", "Initial report logged"));
        await occCmd.ExecuteNonQueryAsync();

        return id;
    }

    public async Task<bool> UpdateStatusAsync(string id, string status, string? userId = null)
    {
        if (string.IsNullOrWhiteSpace(userId)) return false;
        using var connection = await OpenConnectionAsync();
        const string sql = "UPDATE Problems SET Status = @Status, UpdatedAt = @UpdatedAt WHERE Id = @Id AND UserId = @UserId;";
        using var command = new SqliteCommand(sql, connection);
        command.Parameters.Add(new SqliteParameter("@Status", status));
        command.Parameters.Add(new SqliteParameter("@UpdatedAt", DateTime.UtcNow.ToString("yyyy-MM-dd")));
        command.Parameters.Add(new SqliteParameter("@Id", id));
        command.Parameters.Add(new SqliteParameter("@UserId", userId));
        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> AddOccurrenceAsync(string problemId, string date, string note, string? userId = null)
    {
        if (string.IsNullOrWhiteSpace(userId)) return false;
        var ownerCheck = await GetByIdForUserAsync(problemId, userId);
        if (ownerCheck == null) return false;

        using var connection = await OpenConnectionAsync();
        var occId = Guid.NewGuid().ToString("N")[..8];
        const string sql = "INSERT INTO ProblemOccurrences (Id, ProblemId, OccurrenceDate, Note) VALUES (@Id, @ProblemId, @Date, @Note);";
        using var command = new SqliteCommand(sql, connection);
        command.Parameters.Add(new SqliteParameter("@Id", occId));
        command.Parameters.Add(new SqliteParameter("@ProblemId", problemId));
        command.Parameters.Add(new SqliteParameter("@Date", date));
        command.Parameters.Add(new SqliteParameter("@Note", note ?? ""));
        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> SetTriedSolutionAsync(string problemId, string solutionKey, string status, string note, string? userId = null)
    {
        if (string.IsNullOrWhiteSpace(userId)) return false;
        var ownerCheck = await GetByIdForUserAsync(problemId, userId);
        if (ownerCheck == null) return false;

        using var connection = await OpenConnectionAsync();
        const string checkSql = "SELECT COUNT(*) FROM ProblemTriedSolutions WHERE ProblemId = @ProblemId AND SolutionKey = @SolutionKey;";
        int exists;
        using (var checkCmd = new SqliteCommand(checkSql, connection))
        {
            checkCmd.Parameters.Add(new SqliteParameter("@ProblemId", problemId));
            checkCmd.Parameters.Add(new SqliteParameter("@SolutionKey", solutionKey));
            exists = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());
        }

        if (exists > 0)
        {
            const string updateSql = "UPDATE ProblemTriedSolutions SET Status = @Status, Note = @Note WHERE ProblemId = @ProblemId AND SolutionKey = @SolutionKey;";
            using var updateCmd = new SqliteCommand(updateSql, connection);
            updateCmd.Parameters.Add(new SqliteParameter("@Status", status));
            updateCmd.Parameters.Add(new SqliteParameter("@Note", note ?? ""));
            updateCmd.Parameters.Add(new SqliteParameter("@ProblemId", problemId));
            updateCmd.Parameters.Add(new SqliteParameter("@SolutionKey", solutionKey));
            return await updateCmd.ExecuteNonQueryAsync() > 0;
        }
        else
        {
            const string insertSql = "INSERT INTO ProblemTriedSolutions (Id, ProblemId, SolutionKey, Status, Note) VALUES (@Id, @ProblemId, @SolutionKey, @Status, @Note);";
            using var insertCmd = new SqliteCommand(insertSql, connection);
            insertCmd.Parameters.Add(new SqliteParameter("@Id", Guid.NewGuid().ToString("N")[..8]));
            insertCmd.Parameters.Add(new SqliteParameter("@ProblemId", problemId));
            insertCmd.Parameters.Add(new SqliteParameter("@SolutionKey", solutionKey));
            insertCmd.Parameters.Add(new SqliteParameter("@Status", status));
            insertCmd.Parameters.Add(new SqliteParameter("@Note", note ?? ""));
            return await insertCmd.ExecuteNonQueryAsync() > 0;
        }
    }

    public async Task<bool> DeleteAsync(string id, string? userId = null)
    {
        if (string.IsNullOrWhiteSpace(userId)) return false;
        return await base.DeleteForUserAsync(id, userId) > 0;
    }
}
