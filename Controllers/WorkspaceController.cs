using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using PulseMvc.Hubs;
using PulseMvc.Models;
using PulseMvc.Models.ViewModels;
using PulseMvc.Repositories.Interfaces;
using PulseMvc.Services;

namespace PulseMvc.Controllers;

[Authorize]
public class WorkspaceController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IGenericRepository<UserProfile> _profileRepo;
    private readonly IGenericRepository<DailyCheckIn> _checkInRepo;
    private readonly IGenericRepository<StudyTask> _taskRepo;
    private readonly IGenericRepository<HabitEntry> _habitRepo;
    private readonly IGenericRepository<SavingsGoal> _goalRepo;
    private readonly IGenericRepository<UserExperiment> _experimentRepo;
    private readonly IGenericRepository<ChatMessage> _chatRepo;
    private readonly IGenericRepository<PulseNotification> _notificationRepo;
    private readonly IProblemRepository _problemRepo;
    private readonly IDemoDataSeeder _demoSeeder;
    private readonly IPulseCacheService _cache;
    private readonly IHubContext<PulseNotificationHub> _hubContext;

    public WorkspaceController(
        UserManager<ApplicationUser> userManager,
        IGenericRepository<UserProfile> profileRepo,
        IGenericRepository<DailyCheckIn> checkInRepo,
        IGenericRepository<StudyTask> taskRepo,
        IGenericRepository<HabitEntry> habitRepo,
        IGenericRepository<SavingsGoal> goalRepo,
        IGenericRepository<UserExperiment> experimentRepo,
        IGenericRepository<ChatMessage> chatRepo,
        IGenericRepository<PulseNotification> notificationRepo,
        IProblemRepository problemRepo,
        IDemoDataSeeder demoSeeder,
        IPulseCacheService cache,
        IHubContext<PulseNotificationHub> hubContext)
    {
        _userManager = userManager;
        _profileRepo = profileRepo;
        _checkInRepo = checkInRepo;
        _taskRepo = taskRepo;
        _habitRepo = habitRepo;
        _goalRepo = goalRepo;
        _experimentRepo = experimentRepo;
        _chatRepo = chatRepo;
        _notificationRepo = notificationRepo;
        _problemRepo = problemRepo;
        _demoSeeder = demoSeeder;
        _cache = cache;
        _hubContext = hubContext;
    }

    private string? GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);

    private async Task PushNotificationAsync(string userId, string title, string message, string type = "info")
    {
        var notif = new PulseNotification
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            UserId = userId,
            Title = title,
            Message = message,
            NotificationType = type,
            IsRead = 0,
            CreatedAt = DateTime.UtcNow.ToString("o")
        };
        await _notificationRepo.InsertAsync(notif);

        await _hubContext.Clients.Group($"user_{userId}").SendAsync("ReceiveNotification", new
        {
            id = notif.Id,
            title = notif.Title,
            message = notif.Message,
            type = notif.NotificationType,
            timestamp = notif.CreatedAt
        });
    }

    [HttpGet]
    public async Task<IActionResult> State()
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var state = await _cache.GetOrCreateUserCacheAsync(userId, "workspace", async () =>
        {
            var user = await _userManager.FindByIdAsync(userId);
            var profile = (await _profileRepo.FindAsync("UserId = @UserId", new Dictionary<string, object?> { { "@UserId", userId } })).FirstOrDefault()
                          ?? new UserProfile { UserId = userId };
            var checkIns = (await _checkInRepo.GetByUserIdAsync(userId)).OrderBy(c => c.CheckInDate).ToList();
            var tasks = (await _taskRepo.GetByUserIdAsync(userId)).ToList();
            var habits = (await _habitRepo.GetByUserIdAsync(userId)).OrderBy(h => h.RowIndex).ThenBy(h => h.DayIndex).ToList();
            var goals = (await _goalRepo.GetByUserIdAsync(userId)).ToList();
            var experiments = (await _experimentRepo.GetByUserIdAsync(userId)).ToList();
            var chat = (await _chatRepo.GetByUserIdAsync(userId)).OrderBy(c => c.CreatedAt).ToList();
            var reports = (await _problemRepo.GetAllAsync(userId)).ToList();

            var recentCutoff = DateTime.UtcNow.Date.AddDays(-6).ToString("yyyy-MM-dd");
            var weekCheckIns = checkIns.Where(c => string.CompareOrdinal(c.CheckInDate, recentCutoff) >= 0).ToList();
            var priorCheckIns = checkIns.Where(c => string.CompareOrdinal(c.CheckInDate, recentCutoff) < 0).ToList();

            var hasActivity = checkIns.Count > 0 || reports.Count > 0 || tasks.Count > 0 ||
                              habits.Count > 0 || goals.Count > 0 || experiments.Count > 0 || chat.Count > 0;

            var distinctDomains = reports.Select(r => r.Domain).Where(d => !string.IsNullOrWhiteSpace(d)).Distinct().Count();
            var recurringPatterns = reports.Count(r => r.Occ.Count >= 3);

            double avgEnergy = weekCheckIns.Count > 0
                ? Math.Round(weekCheckIns.Average(c => c.EnergyScore), 1)
                : (reports.Count > 0 ? Math.Round(reports.Average(r => r.Score), 1) : 0);

            string energyTrend = "No check-ins yet";
            if (weekCheckIns.Count > 0 && priorCheckIns.Count > 0)
            {
                var diff = Math.Round(avgEnergy - priorCheckIns.Average(c => c.EnergyScore), 1);
                energyTrend = diff >= 0 ? $"↑ {diff:F1} from last week" : $"↓ {Math.Abs(diff):F1} from last week";
            }
            else if (weekCheckIns.Count > 0)
            {
                energyTrend = $"Based on {weekCheckIns.Count} check-in(s)";
            }
            else if (reports.Count > 0)
            {
                energyTrend = $"From {reports.Count} saved report(s)";
            }

            var metrics = new
            {
                checkInsThisWeek = weekCheckIns.Count > 0 ? Math.Min(7, weekCheckIns.Count) : Math.Min(7, reports.Count),
                weeklyTarget = 7,
                averageEnergy = $"{avgEnergy:F1} / 10",
                energyTrend,
                newPatternsCount = reports.Count > 0 ? Math.Max(recurringPatterns, distinctDomains) : 0,
                patternsSub = reports.Count > 0
                    ? (distinctDomains == 1 ? "Across 1 part of your life" : $"Across {distinctDomains} parts of your life")
                    : "Appears as you log reports",
                activeExperimentsCount = experiments.Count,
                experimentsSub = experiments.Count > 0 ? "One small step at a time" : "Start when you feel ready",
                avgSleepHours = weekCheckIns.Count > 0 ? Math.Round(weekCheckIns.Average(c => c.SleepHours), 2) : 0,
                totalMovementMinutes = weekCheckIns.Sum(c => c.MovementMinutes),
                healthReportCount = reports.Count(r => r.Domain == "health") + weekCheckIns.Count,
                avgMood = weekCheckIns.Count > 0 ? Math.Round(weekCheckIns.Average(c => c.MoodScore), 1) : 0,
                avgStress = weekCheckIns.Count > 0 ? Math.Round(weekCheckIns.Average(c => c.StressScore), 1) : 0,
                mindfulMinutes = weekCheckIns.Sum(c => c.MindfulMinutes),
                noSpendDays = weekCheckIns.Count(c => c.IsNoSpend == 1),
                mindfulPurchasePct = weekCheckIns.Count > 0 ? Math.Round(weekCheckIns.Count(c => c.SpendAmount <= 40) * 100.0 / weekCheckIns.Count) : 0,
                avgPeaceScore = weekCheckIns.Count > 0 ? Math.Round(weekCheckIns.Average(c => c.PeaceOfMindScore), 1) : 0,
                totalFocusHours = Math.Round(weekCheckIns.Sum(c => c.FocusHours), 1),
                avgFocusScore = weekCheckIns.Count > 0 ? Math.Round(weekCheckIns.Average(c => c.FocusScore), 1) : 0,
                completedTasks = tasks.Count(t => t.IsDone == 1),
                totalTasks = tasks.Count,
                completedHabits = habits.Count(h => h.IsCompleted == 1),
                totalHabits = habits.Count
            };

            return new
            {
                user = new
                {
                    id = userId,
                    name = !string.IsNullOrWhiteSpace(user?.FullName) ? user.FullName : "Friend",
                    email = user?.Email ?? string.Empty,
                    isDemo = _demoSeeder.IsDemoEmail(user?.Email)
                },
                hasActivity,
                profile,
                checkIns,
                tasks,
                habits,
                goals,
                experiments,
                chat,
                reports,
                metrics
            };
        });

        var sessionFeeling = HttpContext.Session.GetString("Pulse.CurrentFeeling");
        return Json(new
        {
            state,
            session = new
            {
                currentFeeling = sessionFeeling,
                lastLogin = HttpContext.Session.GetString("Pulse.LastLogin"),
                reportsAddedThisSession = HttpContext.Session.GetInt32("Pulse.ReportsAddedCount") ?? 0
            }
        });
    }

    [HttpPost]
    public async Task<IActionResult> Feeling([FromBody] FeelingRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request?.Feeling)) return BadRequest();

        var feeling = request.Feeling.Trim();
        var profile = await _profileRepo.GetByIdAsync(userId) ?? new UserProfile { UserId = userId };
        profile.CurrentFeeling = feeling;
        profile.UpdatedAt = DateTime.UtcNow.ToString("o");

        var existingProfile = await _profileRepo.GetByIdAsync(userId);
        if (existingProfile == null) await _profileRepo.InsertAsync(profile);
        else await _profileRepo.UpdateAsync(profile);

        // Also record/update today's DailyCheckIn for this user so their dashboard charts immediately reflect real logged activity
        var todayStr = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var existingCheckIn = (await _checkInRepo.FindAsync(
            "UserId = @UserId AND CheckInDate = @Dt",
            new Dictionary<string, object?> { { "@UserId", userId }, { "@Dt", todayStr } })).FirstOrDefault();

        var (moodVal, energyVal, stressVal) = feeling.ToLowerInvariant() switch
        {
            "great" => (9.0, 8.6, 2.8),
            "good" => (8.0, 7.8, 3.6),
            "okay" => (6.5, 6.4, 4.8),
            "off" => (5.2, 5.4, 5.6),
            "low" => (4.2, 4.5, 6.4),
            _ => (7.0, 7.0, 4.5)
        };

        if (existingCheckIn == null)
        {
            await _checkInRepo.InsertAsync(new DailyCheckIn
            {
                Id = Guid.NewGuid().ToString("N")[..12],
                UserId = userId,
                CheckInDate = todayStr,
                MoodScore = moodVal,
                EnergyScore = energyVal,
                FocusScore = energyVal - 0.3,
                StressScore = stressVal,
                SleepHours = 7.0,
                MovementMinutes = 0,
                FocusHours = 0,
                SpendAmount = 0,
                SpendCategory = "Essentials",
                IsNoSpend = 1,
                MindfulMinutes = 5,
                PeaceOfMindScore = moodVal,
                FeelingTag = feeling,
                ReflectionNote = $"Daily check-in logged as {feeling}.",
                CreatedAt = DateTime.UtcNow.ToString("o")
            });
        }
        else
        {
            existingCheckIn.MoodScore = moodVal;
            existingCheckIn.EnergyScore = energyVal;
            existingCheckIn.StressScore = stressVal;
            existingCheckIn.FeelingTag = feeling;
            await _checkInRepo.UpdateAsync(existingCheckIn);
        }

        HttpContext.Session.SetString("Pulse.CurrentFeeling", profile.CurrentFeeling);
        _cache.InvalidateUserCache(userId);

        await PushNotificationAsync(userId, "Daily Check-in", $"Logged feeling: {profile.CurrentFeeling} ✨", "feeling");
        return Json(new { success = true, feeling = profile.CurrentFeeling });
    }

    [HttpPost]
    public async Task<IActionResult> LogCheckIn([FromBody] LogCheckInRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (request == null) return BadRequest();

        var todayStr = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var existing = (await _checkInRepo.FindAsync(
            "UserId = @UserId AND CheckInDate = @Dt",
            new Dictionary<string, object?> { { "@UserId", userId }, { "@Dt", todayStr } })).FirstOrDefault();

        var checkIn = existing ?? new DailyCheckIn
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            UserId = userId,
            CheckInDate = todayStr,
            CreatedAt = DateTime.UtcNow.ToString("o")
        };

        if (request.MoodScore.HasValue) checkIn.MoodScore = Math.Clamp(request.MoodScore.Value, 1, 10);
        if (request.EnergyScore.HasValue) checkIn.EnergyScore = Math.Clamp(request.EnergyScore.Value, 1, 10);
        if (request.FocusScore.HasValue) checkIn.FocusScore = Math.Clamp(request.FocusScore.Value, 1, 10);
        if (request.StressScore.HasValue) checkIn.StressScore = Math.Clamp(request.StressScore.Value, 1, 10);
        if (request.SleepHours.HasValue) checkIn.SleepHours = Math.Clamp(request.SleepHours.Value, 0, 24);
        if (request.MovementMinutes.HasValue) checkIn.MovementMinutes = Math.Max(0, request.MovementMinutes.Value);
        if (request.FocusHours.HasValue) checkIn.FocusHours = Math.Clamp(request.FocusHours.Value, 0, 24);
        if (request.SpendAmount.HasValue)
        {
            checkIn.SpendAmount = Math.Max(0, request.SpendAmount.Value);
            checkIn.IsNoSpend = checkIn.SpendAmount == 0 ? 1 : 0;
        }
        if (!string.IsNullOrWhiteSpace(request.SpendCategory)) checkIn.SpendCategory = request.SpendCategory.Trim();
        if (request.MindfulMinutes.HasValue) checkIn.MindfulMinutes = Math.Max(0, request.MindfulMinutes.Value);
        if (!string.IsNullOrWhiteSpace(request.FeelingTag)) checkIn.FeelingTag = request.FeelingTag.Trim();
        if (!string.IsNullOrWhiteSpace(request.ReflectionNote)) checkIn.ReflectionNote = request.ReflectionNote.Trim();
        if (checkIn.PeaceOfMindScore <= 0 && checkIn.MoodScore > 0) checkIn.PeaceOfMindScore = checkIn.MoodScore;

        if (existing == null) await _checkInRepo.InsertAsync(checkIn);
        else await _checkInRepo.UpdateAsync(checkIn);

        _cache.InvalidateUserCache(userId);
        await PushNotificationAsync(userId, "Check-in recorded", "Today's check-in metrics saved to your history ✨", "checkin");
        return Json(new { success = true, checkIn });
    }

    [HttpPost]
    public async Task<IActionResult> Streak([FromBody] StreakRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var profile = await _profileRepo.GetByIdAsync(userId) ?? new UserProfile { UserId = userId };
        profile.StreakDay5Done = request.Done ? 1 : 0;
        profile.UpdatedAt = DateTime.UtcNow.ToString("o");

        if ((await _profileRepo.GetByIdAsync(userId)) == null) await _profileRepo.InsertAsync(profile);
        else await _profileRepo.UpdateAsync(profile);

        _cache.InvalidateUserCache(userId);
        if (request.Done)
        {
            await PushNotificationAsync(userId, "Experiment check-in", "Habit checked in for tonight! 🌙", "habit");
        }

        return Json(new { success = true, done = request.Done });
    }

    [HttpPost]
    public async Task<IActionResult> AddHabit([FromBody] AddHabitRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request?.HabitName)) return BadRequest(new { success = false, message = "Habit name is required." });

        var existing = (await _habitRepo.GetByUserIdAsync(userId)).ToList();
        var nextRow = existing.Count > 0 ? existing.Max(h => h.RowIndex) + 1 : 0;
        var habitName = request.HabitName.Trim();

        for (var d = 0; d < 7; d++)
        {
            await _habitRepo.InsertAsync(new HabitEntry
            {
                Id = Guid.NewGuid().ToString("N")[..8],
                UserId = userId,
                HabitName = habitName,
                RowIndex = nextRow,
                DayIndex = d,
                IsCompleted = 0
            });
        }

        _cache.InvalidateUserCache(userId);
        await PushNotificationAsync(userId, "Habit added", $"Added \"{habitName}\" to your weekly anchor grid.", "habit");
        return Json(new { success = true });
    }

    [HttpPost]
    public async Task<IActionResult> ToggleHabit([FromBody] ToggleHabitRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var entry = (await _habitRepo.FindAsync(
            "UserId = @UserId AND RowIndex = @Row AND DayIndex = @Day",
            new Dictionary<string, object?> { { "@UserId", userId }, { "@Row", request.RowIndex }, { "@Day", request.DayIndex } }
        )).FirstOrDefault();

        if (entry == null)
        {
            return NotFound(new { success = false, message = "Habit entry not found." });
        }
        if (!string.Equals(entry.UserId, userId, StringComparison.Ordinal))
        {
            return Forbid();
        }

        entry.IsCompleted = request.IsCompleted ? 1 : 0;
        await _habitRepo.UpdateAsync(entry);
        _cache.InvalidateUserCache(userId);

        return Json(new { success = true });
    }

    [HttpPost]
    public async Task<IActionResult> AddTask([FromBody] AddTaskRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request?.Title)) return BadRequest();

        var task = new StudyTask
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            UserId = userId,
            Title = request.Title.Trim(),
            Subject = string.IsNullOrWhiteSpace(request.Subject) ? "Added just now" : request.Subject.Trim(),
            ChipLabel = string.IsNullOrWhiteSpace(request.ChipLabel) ? "Anytime" : request.ChipLabel.Trim(),
            ChipColor = string.IsNullOrWhiteSpace(request.ChipColor) ? "mint" : request.ChipColor.Trim(),
            IsDone = 0,
            CreatedAt = DateTime.UtcNow.ToString("o")
        };

        await _taskRepo.InsertAsync(task);
        _cache.InvalidateUserCache(userId);

        await PushNotificationAsync(userId, "Study plan updated", $"Added task: \"{task.Title}\"", "task");
        return Json(new { success = true, task });
    }

    [HttpPost]
    public async Task<IActionResult> ToggleTask([FromBody] ToggleTaskRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request?.Id)) return BadRequest();

        var task = await _taskRepo.GetByIdAsync(request.Id);
        if (task == null) return NotFound();
        if (!string.Equals(task.UserId, userId, StringComparison.Ordinal)) return Forbid();

        task.IsDone = request.IsDone ? 1 : 0;
        await _taskRepo.UpdateAsync(task);
        _cache.InvalidateUserCache(userId);
        return Json(new { success = true });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteTask([FromBody] DeleteTaskRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request?.Id)) return BadRequest();

        var task = await _taskRepo.GetByIdAsync(request.Id);
        if (task == null) return NotFound();
        if (!string.Equals(task.UserId, userId, StringComparison.Ordinal)) return Forbid();

        await _taskRepo.DeleteForUserAsync(request.Id, userId);
        _cache.InvalidateUserCache(userId);
        return Json(new { success = true });
    }

    [HttpPost]
    public async Task<IActionResult> AddGoal([FromBody] AddGoalRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request?.Title) || request.TargetAmount <= 0) return BadRequest();

        var goal = new SavingsGoal
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            UserId = userId,
            Title = request.Title.Trim(),
            SavedAmount = Math.Max(0, request.SavedAmount),
            TargetAmount = request.TargetAmount,
            ColorScheme = string.IsNullOrWhiteSpace(request.ColorScheme) ? "mint" : request.ColorScheme.Trim(),
            CreatedAt = DateTime.UtcNow.ToString("o")
        };
        await _goalRepo.InsertAsync(goal);
        _cache.InvalidateUserCache(userId);
        return Json(new { success = true, goal });
    }

    [HttpPost]
    public async Task<IActionResult> AddExperiment([FromBody] AddExperimentRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request?.Title)) return BadRequest();

        var exp = new UserExperiment
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            UserId = userId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? "",
            CurrentDay = 1,
            TotalDays = Math.Clamp(request.TotalDays, 3, 30),
            CompletedDays = 0,
            ThemeColor = string.IsNullOrWhiteSpace(request.ThemeColor) ? "green" : request.ThemeColor.Trim(),
            CreatedAt = DateTime.UtcNow.ToString("o")
        };
        await _experimentRepo.InsertAsync(exp);
        _cache.InvalidateUserCache(userId);
        return Json(new { success = true, experiment = exp });
    }

    [HttpPost]
    public async Task<IActionResult> StepExperiment([FromBody] StepExperimentRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request?.Id)) return BadRequest();

        var exp = await _experimentRepo.GetByIdAsync(request.Id);
        if (exp == null) return NotFound();
        if (!string.Equals(exp.UserId, userId, StringComparison.Ordinal)) return Forbid();

        if (request.Done)
        {
            exp.CompletedDays = Math.Min(exp.TotalDays, exp.CompletedDays + 1);
            exp.CurrentDay = Math.Min(exp.TotalDays, exp.CompletedDays + 1);
        }
        await _experimentRepo.UpdateAsync(exp);
        _cache.InvalidateUserCache(userId);
        return Json(new { success = true, experiment = exp });
    }

    [HttpPost]
    public async Task<IActionResult> UpdateProfile([FromBody] ProfileUpdateRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var newEmail = request.Email.Trim();
            if (!string.Equals(newEmail, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                var duplicate = await _userManager.FindByEmailAsync(newEmail);
                if (duplicate != null && !string.Equals(duplicate.Id, user.Id, StringComparison.Ordinal))
                {
                    return Conflict(new { success = false, message = "That email address is already registered to another account." });
                }
                user.Email = newEmail;
                user.NormalizedEmail = newEmail.ToUpperInvariant();
                user.UserName = newEmail;
                user.NormalizedUserName = newEmail.ToUpperInvariant();
            }
        }
        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            user.FullName = request.Name.Trim();
        }
        await _userManager.UpdateAsync(user);

        var profile = await _profileRepo.GetByIdAsync(userId) ?? new UserProfile { UserId = userId };
        profile.Birthday = request.Birthday?.Trim() ?? "";
        profile.Location = request.Location?.Trim() ?? "";
        profile.Bio = request.Bio?.Trim() ?? "";
        profile.UpdatedAt = DateTime.UtcNow.ToString("o");

        if ((await _profileRepo.GetByIdAsync(userId)) == null) await _profileRepo.InsertAsync(profile);
        else await _profileRepo.UpdateAsync(profile);

        HttpContext.Session.SetString("Pulse.UserName", user.FullName);
        HttpContext.Session.SetString("Pulse.UserEmail", user.Email ?? "");
        _cache.InvalidateUserCache(userId);

        await PushNotificationAsync(userId, "Profile saved", "Your profile changes are saved ✓", "profile");

        return Json(new
        {
            success = true,
            user = new { id = user.Id, name = user.FullName, email = user.Email },
            profile
        });
    }

    [HttpPost]
    public async Task<IActionResult> UpdatePreferences([FromBody] PreferencesUpdateRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var profile = await _profileRepo.GetByIdAsync(userId) ?? new UserProfile { UserId = userId };
        profile.MorningCheckIn = request.MorningCheckIn ? 1 : 0;
        profile.EveningWindDown = request.EveningWindDown ? 1 : 0;
        profile.WeeklySummary = request.WeeklySummary ? 1 : 0;
        profile.ConnectPatterns = request.ConnectPatterns ? 1 : 0;
        profile.UpdatedAt = DateTime.UtcNow.ToString("o");

        if ((await _profileRepo.GetByIdAsync(userId)) == null) await _profileRepo.InsertAsync(profile);
        else await _profileRepo.UpdateAsync(profile);

        _cache.InvalidateUserCache(userId);
        return Json(new { success = true });
    }

    [HttpGet]
    public async Task<IActionResult> ExportData()
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var reports = await _problemRepo.GetAllAsync(userId);
        var checkIns = await _checkInRepo.GetByUserIdAsync(userId);
        var tasks = await _taskRepo.GetByUserIdAsync(userId);
        var json = JsonSerializer.Serialize(new { reports, checkIns, tasks }, new JsonSerializerOptions { WriteIndented = true });
        return File(Encoding.UTF8.GetBytes(json), "application/json", "pulse-workspace-backup.json");
    }

    [HttpPost]
    public async Task<IActionResult> Chat([FromBody] CompanionChatRequest request)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request?.Message)) return BadRequest();

        var user = await _userManager.FindByIdAsync(userId);
        var fullName = !string.IsNullOrWhiteSpace(user?.FullName) ? user.FullName : "Friend";
        var firstName = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Friend";
        var timeStr = DateTime.Now.ToString("h:mm tt");

        var userMsg = new ChatMessage
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            UserId = userId,
            Sender = "user",
            MessageText = request.Message.Trim(),
            TimeLabel = timeStr,
            CreatedAt = DateTime.UtcNow.ToString("o")
        };
        await _chatRepo.InsertAsync(userMsg);

        var reports = (await _problemRepo.GetAllAsync(userId)).ToList();
        var checkIns = (await _checkInRepo.GetByUserIdAsync(userId)).ToList();
        var lower = request.Message.ToLowerInvariant();
        string reply;
        if (reports.Count == 0 && checkIns.Count == 0 && lower.Contains("pattern"))
        {
            reply = $"Your workspace is brand new, {firstName} 🐾. Once you log a few daily check-ins or reports, I'll trace your sleep, mood, and focus connections here!";
        }
        else if (lower.Contains("pattern"))
        {
            reply = $"Looking across your {reports.Count} saved report(s) and {checkIns.Count} check-in(s), {firstName} 🐾: your clearest signal comes from comparing rest days with focus blocks. Keep logging to refine it!";
        }
        else if (lower.Contains("wind-down") || lower.Contains("tonight"))
        {
            reply = $"Tonight's gentle wind-down plan for {firstName} 🌙: 1. Dim overhead lights by 9:30 PM. 2. Phone on charger across the room. 3. Warm tea or 5 pages of a light book. Ready to try?";
        }
        else if (lower.Contains("pause") || lower.Contains("breath"))
        {
            reply = "Let's take a slow breath together right now. Inhale gently for 4 seconds... hold for 2... and let it out softly for 4. Feel your shoulders drop? 🐾";
        }
        else
        {
            reply = $"I hear you, {firstName}! 🐾 You currently have {reports.Count} tracked report(s) and {checkIns.Count} check-in(s) in your private workspace. Every small step counts.";
        }

        var botMsg = new ChatMessage
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            UserId = userId,
            Sender = "assistant",
            MessageText = reply,
            TimeLabel = DateTime.Now.ToString("h:mm tt"),
            CreatedAt = DateTime.UtcNow.AddMilliseconds(50).ToString("o")
        };
        await _chatRepo.InsertAsync(botMsg);

        HttpContext.Session.SetString("Pulse.LastChatPrompt", userMsg.MessageText);
        _cache.InvalidateUserCache(userId);

        return Json(new { success = true, reply, time = botMsg.TimeLabel });
    }

    [HttpPost]
    public async Task<IActionResult> ClearChat()
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var existing = await _chatRepo.GetByUserIdAsync(userId);
        foreach (var msg in existing)
        {
            await _chatRepo.DeleteForUserAsync(msg.Id, userId);
        }

        var fresh = new ChatMessage
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            UserId = userId,
            Sender = "assistant",
            MessageText = "Fresh start! What's on your mind today?",
            TimeLabel = "Just now",
            CreatedAt = DateTime.UtcNow.ToString("o")
        };
        await _chatRepo.InsertAsync(fresh);
        _cache.InvalidateUserCache(userId);

        return Json(new { success = true, message = fresh });
    }
}
