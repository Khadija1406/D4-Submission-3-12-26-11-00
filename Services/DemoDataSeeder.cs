using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using PulseMvc.Data;
using PulseMvc.Models;

namespace PulseMvc.Services;

public sealed class DemoAccountOptions
{
    public const string SectionName = "DemoAccount";
    public string Email { get; set; } = "alex@pulse.app";
    public string FullName { get; set; } = "Alex Rivera";
    public string Password { get; set; } = "Password123!";
    public bool AutoSeedOnStartup { get; set; } = true;
}

public interface IDemoDataSeeder
{
    DemoAccountOptions Options { get; }
    bool IsDemoEmail(string? email);
    Task<string?> SeedDemoAccountAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Controlled, idempotent seeder that populates realistic historical records
/// ONLY for the single designated DemoAccount configured in appsettings.json.
/// </summary>
public class DemoDataSeeder : IDemoDataSeeder
{
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly IPasswordHasher<ApplicationUser> _passwordHasher;
    private readonly DemoAccountOptions _options;
    private readonly ILogger<DemoDataSeeder> _logger;

    public DemoDataSeeder(
        IDbConnectionFactory connectionFactory,
        IPasswordHasher<ApplicationUser> passwordHasher,
        IOptions<DemoAccountOptions> options,
        ILogger<DemoDataSeeder> logger)
    {
        _connectionFactory = connectionFactory;
        _passwordHasher = passwordHasher;
        _options = options.Value;
        _logger = logger;
    }

    public DemoAccountOptions Options => _options;

    public bool IsDemoEmail(string? email)
    {
        return !string.IsNullOrWhiteSpace(email)
            && string.Equals(email.Trim(), _options.Email.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public async Task<string?> SeedDemoAccountAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.Email))
        {
            return null;
        }

        using var connection = (SqliteConnection)_connectionFactory.CreateConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        using (var pragma = new SqliteCommand("PRAGMA foreign_keys = ON;", connection))
        {
            await pragma.ExecuteNonQueryAsync(cancellationToken);
        }

        var cleanEmail = _options.Email.Trim();
        var normEmail = cleanEmail.ToUpperInvariant();
        string? demoUserId = null;

        string? existingHash = null;
        using (var findCmd = new SqliteCommand("SELECT Id, PasswordHash FROM AspNetUsers WHERE NormalizedEmail = @NormEmail LIMIT 1;", connection))
        {
            findCmd.Parameters.Add(new SqliteParameter("@NormEmail", normEmail));
            using var reader = await findCmd.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                demoUserId = reader.GetString(0);
                existingHash = reader.IsDBNull(1) ? null : reader.GetString(1);
            }
        }

        if (!string.IsNullOrEmpty(demoUserId))
        {
            var isValidBase64 = false;
            if (!string.IsNullOrWhiteSpace(existingHash))
            {
                try { Convert.FromBase64String(existingHash); isValidBase64 = true; } catch { }
            }
            if (!isValidBase64)
            {
                var repairUser = new ApplicationUser { Id = demoUserId, Email = cleanEmail, UserName = cleanEmail };
                var repairedHash = _passwordHasher.HashPassword(repairUser, _options.Password);
                using var fixCmd = new SqliteCommand("UPDATE AspNetUsers SET PasswordHash = @Hash, UserName = @Uname, NormalizedUserName = @Norm WHERE Id = @Id;", connection);
                fixCmd.Parameters.Add(new SqliteParameter("@Hash", repairedHash));
                fixCmd.Parameters.Add(new SqliteParameter("@Uname", cleanEmail));
                fixCmd.Parameters.Add(new SqliteParameter("@Norm", normEmail));
                fixCmd.Parameters.Add(new SqliteParameter("@Id", demoUserId));
                await fixCmd.ExecuteNonQueryAsync(cancellationToken);
                _logger.LogInformation("Updated legacy password hash for designated demo account: {Email}", cleanEmail);
            }
        }

        if (string.IsNullOrEmpty(demoUserId))
        {
            demoUserId = Guid.NewGuid().ToString("D");
            var demoUser = new ApplicationUser
            {
                Id = demoUserId,
                UserName = cleanEmail,
                NormalizedUserName = normEmail,
                Email = cleanEmail,
                NormalizedEmail = normEmail,
                FullName = _options.FullName,
                EmailConfirmed = true,
                SecurityStamp = Guid.NewGuid().ToString("D"),
                ConcurrencyStamp = Guid.NewGuid().ToString("D"),
                CreatedAt = DateTime.UtcNow
            };
            demoUser.PasswordHash = _passwordHasher.HashPassword(demoUser, _options.Password);

            const string insertUserSql = @"
                INSERT INTO AspNetUsers (
                    Id, UserName, NormalizedUserName, Email, NormalizedEmail, EmailConfirmed,
                    PasswordHash, SecurityStamp, ConcurrencyStamp, PhoneNumberConfirmed,
                    TwoFactorEnabled, LockoutEnabled, AccessFailedCount, FullName, CreatedAt
                ) VALUES (
                    @Id, @UserName, @NormalizedUserName, @Email, @NormalizedEmail, 1,
                    @PasswordHash, @SecurityStamp, @ConcurrencyStamp, 0,
                    0, 0, 0, @FullName, @CreatedAt
                );";
            using var cmd = new SqliteCommand(insertUserSql, connection);
            cmd.Parameters.Add(new SqliteParameter("@Id", demoUser.Id));
            cmd.Parameters.Add(new SqliteParameter("@UserName", demoUser.UserName));
            cmd.Parameters.Add(new SqliteParameter("@NormalizedUserName", demoUser.NormalizedUserName));
            cmd.Parameters.Add(new SqliteParameter("@Email", demoUser.Email));
            cmd.Parameters.Add(new SqliteParameter("@NormalizedEmail", demoUser.NormalizedEmail));
            cmd.Parameters.Add(new SqliteParameter("@PasswordHash", demoUser.PasswordHash));
            cmd.Parameters.Add(new SqliteParameter("@SecurityStamp", demoUser.SecurityStamp));
            cmd.Parameters.Add(new SqliteParameter("@ConcurrencyStamp", demoUser.ConcurrencyStamp));
            cmd.Parameters.Add(new SqliteParameter("@FullName", demoUser.FullName));
            cmd.Parameters.Add(new SqliteParameter("@CreatedAt", demoUser.CreatedAt.ToString("o")));
            await cmd.ExecuteNonQueryAsync(cancellationToken);

            _logger.LogInformation("Created designated demo account: {Email}", cleanEmail);
        }

        using (var roleAssign = new SqliteCommand("INSERT OR IGNORE INTO AspNetUserRoles (UserId, RoleId) VALUES (@UserId, 'role-user');", connection))
        {
            roleAssign.Parameters.Add(new SqliteParameter("@UserId", demoUserId));
            await roleAssign.ExecuteNonQueryAsync(cancellationToken);
        }

        using (var profileCmd = new SqliteCommand(
            "INSERT OR IGNORE INTO UserProfiles (UserId, Birthday, Location, Bio, CurrentFeeling, StreakDay5Done) VALUES (@UserId, 'May 14', 'Portland, OR', 'Tracking sleep, focus blocks, and mindful spending.', 'Good', 0);",
            connection))
        {
            profileCmd.Parameters.Add(new SqliteParameter("@UserId", demoUserId));
            await profileCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await SeedDemoProblemsAsync(connection, demoUserId, cancellationToken);
        await SeedDemoCheckInsAsync(connection, demoUserId, cancellationToken);
        await SeedDemoTasksAsync(connection, demoUserId, cancellationToken);
        await SeedDemoHabitsAsync(connection, demoUserId, cancellationToken);
        await SeedDemoGoalsAsync(connection, demoUserId, cancellationToken);
        await SeedDemoExperimentsAsync(connection, demoUserId, cancellationToken);
        await SeedDemoChatAsync(connection, demoUserId, _options.FullName, cancellationToken);

        return demoUserId;
    }

    private static async Task<int> CountForUserAsync(SqliteConnection conn, string table, string userId, CancellationToken ct)
    {
        using var cmd = new SqliteCommand($"SELECT COUNT(*) FROM {table} WHERE UserId = @UserId;", conn);
        cmd.Parameters.Add(new SqliteParameter("@UserId", userId));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
    }

    private static async Task SeedDemoProblemsAsync(SqliteConnection conn, string userId, CancellationToken ct)
    {
        if (await CountForUserAsync(conn, "Problems", userId, ct) > 0) return;

        var today = DateTime.UtcNow.Date;
        var starters = new[]
        {
            ("demo-rep-01", "A better morning starts the night before", "Slept 7h 40m with phone away before bed. Woke up refreshed with clear mental energy.", "Health and wellbeing", "health", "Great", 9.0, "8:15 am", "Sleep · Energy", today.ToString("yyyy-MM-dd")),
            ("demo-rep-02", "Deep work, without the distractions", "Completed two 50-minute focused study sessions before noon without phone alerts.", "Study and productivity", "study", "Good", 8.0, "2:30 pm", "Focus", today.AddDays(-1).ToString("yyyy-MM-dd")),
            ("demo-rep-03", "A no-spend kind of Sunday", "Cooked lunch with fresh market ingredients and enjoyed a quiet reading afternoon.", "Money and finance", "finance", "Great", 9.0, "6:00 pm", "Mindful", today.AddDays(-2).ToString("yyyy-MM-dd")),
            ("demo-rep-04", "A walk between meetings", "20-minute stroll in the crisp air. Helped clear afternoon fatigue.", "Health and wellbeing", "health", "Good", 8.0, "1:30 pm", "Movement", today.AddDays(-3).ToString("yyyy-MM-dd")),
            ("demo-rep-05", "Finally switched off before midnight", "Dimmed lights at 10 pm, made chamomile tea, fell asleep quickly.", "Health and wellbeing", "health", "Good", 8.2, "10:45 pm", "Sleep", today.AddDays(-4).ToString("yyyy-MM-dd"))
        };

        foreach (var (id, title, desc, cat, dom, feel, score, time, tag, dt) in starters)
        {
            const string sql = @"
                INSERT OR IGNORE INTO Problems (Id, UserId, Title, Description, Category, Domain, Feeling, Score, TimeLabel, Tag, Status, Impact, CreatedAt, UpdatedAt)
                VALUES (@Id, @UserId, @Title, @Desc, @Cat, @Domain, @Feeling, @Score, @TimeLabel, @Tag, 'active', 'High', @Created, @Created);";
            using var cmd = new SqliteCommand(sql, conn);
            cmd.Parameters.Add(new SqliteParameter("@Id", id));
            cmd.Parameters.Add(new SqliteParameter("@UserId", userId));
            cmd.Parameters.Add(new SqliteParameter("@Title", title));
            cmd.Parameters.Add(new SqliteParameter("@Desc", desc));
            cmd.Parameters.Add(new SqliteParameter("@Cat", cat));
            cmd.Parameters.Add(new SqliteParameter("@Domain", dom));
            cmd.Parameters.Add(new SqliteParameter("@Feeling", feel));
            cmd.Parameters.Add(new SqliteParameter("@Score", score));
            cmd.Parameters.Add(new SqliteParameter("@TimeLabel", time));
            cmd.Parameters.Add(new SqliteParameter("@Tag", tag));
            cmd.Parameters.Add(new SqliteParameter("@Created", dt));
            await cmd.ExecuteNonQueryAsync(ct);

            using var occCmd = new SqliteCommand(
                "INSERT OR IGNORE INTO ProblemOccurrences (Id, ProblemId, OccurrenceDate, Note) VALUES (@Id, @Pid, @Dt, 'Initial report logged');", conn);
            occCmd.Parameters.Add(new SqliteParameter("@Id", id + "-occ1"));
            occCmd.Parameters.Add(new SqliteParameter("@Pid", id));
            occCmd.Parameters.Add(new SqliteParameter("@Dt", dt));
            await occCmd.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task SeedDemoCheckInsAsync(SqliteConnection conn, string userId, CancellationToken ct)
    {
        if (await CountForUserAsync(conn, "DailyCheckIns", userId, ct) > 0) return;

        var today = DateTime.UtcNow.Date;
        // 14 realistic historical check-ins (oldest -13 days -> today 0)
        var history = new (int Offset, double Mood, double Energy, double Focus, double Stress, double Sleep, int Move, double FocusHrs, double Spend, string SpendCat, int NoSpend, int Mindful, double Peace, string Tag, string Note)[]
        {
            (-13, 6.2, 6.0, 5.9, 5.4, 6.4, 15, 2.0, 32, "Food & groceries", 0, 5, 7.2, "Reflective", "Busy start to the sprint."),
            (-12, 6.8, 6.5, 6.4, 4.9, 6.9, 20, 2.5, 18, "Essentials", 0, 10, 7.5, "Grateful", "Short lunch walk helped."),
            (-11, 7.0, 6.9, 6.8, 4.5, 7.2, 25, 3.0, 0, "Essentials", 1, 10, 7.9, "More present", "Kept evening screen-free."),
            (-10, 5.8, 6.1, 5.6, 5.8, 6.1, 10, 1.8, 44, "Food & groceries", 0, 0, 6.8, "A little tired", "Late night studying."),
            (-9,  7.4, 7.3, 7.2, 4.2, 7.5, 22, 3.2, 0, "Essentials", 1, 8, 8.0, "Grateful", "Morning light and coffee."),
            (-8,  7.6, 7.5, 7.6, 4.0, 7.8, 28, 3.6, 21, "Little joys", 0, 12, 8.1, "More present", "Steady afternoon focus."),
            (-7,  7.9, 7.4, 7.5, 3.8, 7.6, 18, 2.9, 15, "Getting around", 0, 10, 8.2, "Grateful", "Slow Saturday reset."),
            (-6,  6.0, 6.2, 5.5, 5.2, 7.2, 20, 2.5, 24, "Essentials", 0, 6, 7.4, "Grateful", "I felt lighter after getting outside."),
            (-5,  5.0, 5.8, 6.0, 5.8, 6.8, 15, 3.5, 0, "Essentials", 1, 5, 7.6, "A little tired", "A lot on my mind, made space for a break."),
            (-4,  6.6, 6.5, 5.8, 4.8, 7.5, 30, 2.8, 58, "Food & groceries", 0, 8, 7.9, "Reflective", "Long study block after walk."),
            (-3,  8.0, 7.8, 7.2, 3.9, 8.2, 25, 1.5, 0, "Essentials", 1, 10, 8.4, "More present", "Calm morning pages and stretching."),
            (-2,  6.0, 7.2, 6.8, 4.4, 7.9, 12, 0.0, 0, "Essentials", 1, 6, 8.5, "Unsettled", "A slow Sunday was exactly what I needed."),
            (-1,  9.0, 8.4, 8.1, 3.2, 7.4, 15, 4.5, 31, "Little joys", 0, 12, 8.6, "Grateful", "High morning flow after good sleep."),
            (0,   9.2, 8.6, 8.8, 2.9, 7.6, 25, 3.7, 12, "Getting around", 0, 15, 8.9, "More present", "Best morning this week; 7h 40m rested.")
        };

        foreach (var h in history)
        {
            var dt = today.AddDays(h.Offset).ToString("yyyy-MM-dd");
            var id = $"demo-chk-{h.Offset + 14:D2}";
            const string sql = @"
                INSERT OR IGNORE INTO DailyCheckIns (
                    Id, UserId, CheckInDate, MoodScore, EnergyScore, FocusScore, StressScore, SleepHours,
                    MovementMinutes, FocusHours, SpendAmount, SpendCategory, IsNoSpend, MindfulMinutes,
                    PeaceOfMindScore, FeelingTag, ReflectionNote, CreatedAt
                ) VALUES (
                    @Id, @UserId, @Dt, @Mood, @Energy, @Focus, @Stress, @Sleep,
                    @Move, @FocusHrs, @Spend, @SpendCat, @NoSpend, @Mindful,
                    @Peace, @Tag, @Note, @CreatedAt
                );";
            using var cmd = new SqliteCommand(sql, conn);
            cmd.Parameters.Add(new SqliteParameter("@Id", id));
            cmd.Parameters.Add(new SqliteParameter("@UserId", userId));
            cmd.Parameters.Add(new SqliteParameter("@Dt", dt));
            cmd.Parameters.Add(new SqliteParameter("@Mood", h.Mood));
            cmd.Parameters.Add(new SqliteParameter("@Energy", h.Energy));
            cmd.Parameters.Add(new SqliteParameter("@Focus", h.Focus));
            cmd.Parameters.Add(new SqliteParameter("@Stress", h.Stress));
            cmd.Parameters.Add(new SqliteParameter("@Sleep", h.Sleep));
            cmd.Parameters.Add(new SqliteParameter("@Move", h.Move));
            cmd.Parameters.Add(new SqliteParameter("@FocusHrs", h.FocusHrs));
            cmd.Parameters.Add(new SqliteParameter("@Spend", h.Spend));
            cmd.Parameters.Add(new SqliteParameter("@SpendCat", h.SpendCat));
            cmd.Parameters.Add(new SqliteParameter("@NoSpend", h.NoSpend));
            cmd.Parameters.Add(new SqliteParameter("@Mindful", h.Mindful));
            cmd.Parameters.Add(new SqliteParameter("@Peace", h.Peace));
            cmd.Parameters.Add(new SqliteParameter("@Tag", h.Tag));
            cmd.Parameters.Add(new SqliteParameter("@Note", h.Note));
            cmd.Parameters.Add(new SqliteParameter("@CreatedAt", dt + "T09:00:00Z"));
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task SeedDemoTasksAsync(SqliteConnection conn, string userId, CancellationToken ct)
    {
        if (await CountForUserAsync(conn, "StudyTasks", userId, ct) > 0) return;

        var tasks = new[]
        {
            ("demo-task-01", "Read chapter 6 and take notes", "Cognitive psychology", "Today", "lilac", 0),
            ("demo-task-02", "Outline research paper", "Semester project", "Tomorrow", "berry", 0),
            ("demo-task-03", "Review practice questions", "Statistics", "Thu, Nov 26", "sky", 0)
        };
        foreach (var (id, t, s, chip, col, done) in tasks)
        {
            using var ins = new SqliteCommand(
                "INSERT OR IGNORE INTO StudyTasks (Id, UserId, Title, Subject, ChipLabel, ChipColor, IsDone, CreatedAt) VALUES (@Id, @UserId, @Title, @Subject, @Chip, @Col, @Done, @Now);",
                conn);
            ins.Parameters.Add(new SqliteParameter("@Id", id));
            ins.Parameters.Add(new SqliteParameter("@UserId", userId));
            ins.Parameters.Add(new SqliteParameter("@Title", t));
            ins.Parameters.Add(new SqliteParameter("@Subject", s));
            ins.Parameters.Add(new SqliteParameter("@Chip", chip));
            ins.Parameters.Add(new SqliteParameter("@Col", col));
            ins.Parameters.Add(new SqliteParameter("@Done", done));
            ins.Parameters.Add(new SqliteParameter("@Now", DateTime.UtcNow.ToString("o")));
            await ins.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task SeedDemoHabitsAsync(SqliteConnection conn, string userId, CancellationToken ct)
    {
        if (await CountForUserAsync(conn, "HabitEntries", userId, ct) > 0) return;

        var habits = new (string Name, int[] Days)[]
        {
            ("Morning reset", new[] { 1, 1, 1, 1, 0, 1, 1 }),
            ("Evening wind-down", new[] { 1, 0, 1, 1, 1, 1, 0 }),
            ("10-minute tidy", new[] { 0, 1, 0, 1, 0, 1, 1 }),
            ("Plan tomorrow", new[] { 0, 0, 1, 0, 1, 1, 0 })
        };
        for (var r = 0; r < habits.Length; r++)
        {
            for (var d = 0; d < 7; d++)
            {
                using var ins = new SqliteCommand(
                    "INSERT OR IGNORE INTO HabitEntries (Id, UserId, HabitName, RowIndex, DayIndex, IsCompleted) VALUES (@Id, @UserId, @Name, @Row, @Day, @Done);",
                    conn);
                ins.Parameters.Add(new SqliteParameter("@Id", $"demo-hab-{r}-{d}"));
                ins.Parameters.Add(new SqliteParameter("@UserId", userId));
                ins.Parameters.Add(new SqliteParameter("@Name", habits[r].Name));
                ins.Parameters.Add(new SqliteParameter("@Row", r));
                ins.Parameters.Add(new SqliteParameter("@Day", d));
                ins.Parameters.Add(new SqliteParameter("@Done", habits[r].Days[d]));
                await ins.ExecuteNonQueryAsync(ct);
            }
        }
    }

    private static async Task SeedDemoGoalsAsync(SqliteConnection conn, string userId, CancellationToken ct)
    {
        if (await CountForUserAsync(conn, "SavingsGoals", userId, ct) > 0) return;

        var goals = new[]
        {
            ("demo-goal-01", "Winter trip", 620.0, 1000.0, "peach"),
            ("demo-goal-02", "Emergency cushion", 960.0, 2000.0, "mint"),
            ("demo-goal-03", "New laptop", 360.0, 1200.0, "lilac")
        };
        foreach (var (id, title, saved, target, color) in goals)
        {
            using var ins = new SqliteCommand(
                "INSERT OR IGNORE INTO SavingsGoals (Id, UserId, Title, SavedAmount, TargetAmount, ColorScheme, CreatedAt) VALUES (@Id, @UserId, @Title, @Saved, @Target, @Color, @Now);",
                conn);
            ins.Parameters.Add(new SqliteParameter("@Id", id));
            ins.Parameters.Add(new SqliteParameter("@UserId", userId));
            ins.Parameters.Add(new SqliteParameter("@Title", title));
            ins.Parameters.Add(new SqliteParameter("@Saved", saved));
            ins.Parameters.Add(new SqliteParameter("@Target", target));
            ins.Parameters.Add(new SqliteParameter("@Color", color));
            ins.Parameters.Add(new SqliteParameter("@Now", DateTime.UtcNow.ToString("o")));
            await ins.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task SeedDemoExperimentsAsync(SqliteConnection conn, string userId, CancellationToken ct)
    {
        if (await CountForUserAsync(conn, "UserExperiments", userId, ct) > 0) return;

        var exps = new[]
        {
            ("demo-exp-01", "A screen-free wind-down", "Put your phone away 30 minutes before bed. Notice how your sleep and next-morning clarity respond.", 5, 7, 4, "green"),
            ("demo-exp-02", "Morning light walk", "Step outside within an hour of waking for 10 minutes of indirect sunlight and gentle movement.", 3, 5, 2, "lilac")
        };
        foreach (var (id, title, desc, curDay, totDays, doneDays, theme) in exps)
        {
            using var ins = new SqliteCommand(
                "INSERT OR IGNORE INTO UserExperiments (Id, UserId, Title, Description, CurrentDay, TotalDays, CompletedDays, ThemeColor, CreatedAt) VALUES (@Id, @UserId, @Title, @Desc, @Cur, @Tot, @Done, @Theme, @Now);",
                conn);
            ins.Parameters.Add(new SqliteParameter("@Id", id));
            ins.Parameters.Add(new SqliteParameter("@UserId", userId));
            ins.Parameters.Add(new SqliteParameter("@Title", title));
            ins.Parameters.Add(new SqliteParameter("@Desc", desc));
            ins.Parameters.Add(new SqliteParameter("@Cur", curDay));
            ins.Parameters.Add(new SqliteParameter("@Tot", totDays));
            ins.Parameters.Add(new SqliteParameter("@Done", doneDays));
            ins.Parameters.Add(new SqliteParameter("@Theme", theme));
            ins.Parameters.Add(new SqliteParameter("@Now", DateTime.UtcNow.ToString("o")));
            await ins.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task SeedDemoChatAsync(SqliteConnection conn, string userId, string fullName, CancellationToken ct)
    {
        if (await CountForUserAsync(conn, "ChatMessages", userId, ct) > 0) return;

        var firstName = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Friend";
        var initialMsgs = new[]
        {
            ("demo-chat-01", "assistant", $"Good morning, {firstName}! You slept <strong>7h 40m</strong> and rated your energy <strong>8/10</strong>, your best morning this week. How are you feeling?", "9:15 AM"),
            ("demo-chat-02", "user", "More rested. I put my phone away by 10 PM and had chamomile tea instead.", "9:18 AM"),
            ("demo-chat-03", "assistant", "That fits your clearest pattern: on screen-free nights, your next-day focus is <strong>+24%</strong> higher. Want to keep the same routine tonight?", "9:20 AM")
        };
        foreach (var (id, sender, text, timeLbl) in initialMsgs)
        {
            using var ins = new SqliteCommand(
                "INSERT OR IGNORE INTO ChatMessages (Id, UserId, Sender, MessageText, TimeLabel, CreatedAt) VALUES (@Id, @UserId, @Sender, @Msg, @Time, @Now);",
                conn);
            ins.Parameters.Add(new SqliteParameter("@Id", id));
            ins.Parameters.Add(new SqliteParameter("@UserId", userId));
            ins.Parameters.Add(new SqliteParameter("@Sender", sender));
            ins.Parameters.Add(new SqliteParameter("@Msg", text));
            ins.Parameters.Add(new SqliteParameter("@Time", timeLbl));
            ins.Parameters.Add(new SqliteParameter("@Now", DateTime.UtcNow.ToString("o")));
            await ins.ExecuteNonQueryAsync(ct);
        }
    }
}
