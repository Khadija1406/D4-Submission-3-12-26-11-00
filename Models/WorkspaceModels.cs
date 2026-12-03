using PulseMvc.Models.Attributes;

namespace PulseMvc.Models;

[DbTable("UserProfiles")]
public class UserProfile
{
    [DbKey]
    public string UserId { get; set; } = string.Empty;
    public string Birthday { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public string CurrentFeeling { get; set; } = string.Empty;
    public int MorningCheckIn { get; set; } = 1;
    public int EveningWindDown { get; set; } = 1;
    public int WeeklySummary { get; set; } = 1;
    public int ConnectPatterns { get; set; } = 1;
    public int StreakDay5Done { get; set; } = 0;
    public string UpdatedAt { get; set; } = DateTime.UtcNow.ToString("o");
}

[DbTable("DailyCheckIns")]
public class DailyCheckIn
{
    [DbKey]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string UserId { get; set; } = string.Empty;
    public string CheckInDate { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd");
    public double MoodScore { get; set; }
    public double EnergyScore { get; set; }
    public double FocusScore { get; set; }
    public double StressScore { get; set; }
    public double SleepHours { get; set; }
    public int MovementMinutes { get; set; }
    public double FocusHours { get; set; }
    public double SpendAmount { get; set; }
    public string SpendCategory { get; set; } = "Essentials";
    public int IsNoSpend { get; set; }
    public int MindfulMinutes { get; set; }
    public double PeaceOfMindScore { get; set; }
    public string FeelingTag { get; set; } = string.Empty;
    public string ReflectionNote { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");
}

[DbTable("SavingsGoals")]
public class SavingsGoal
{
    [DbKey]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string UserId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public double SavedAmount { get; set; }
    public double TargetAmount { get; set; }
    public string ColorScheme { get; set; } = "mint";
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");
}

[DbTable("UserExperiments")]
public class UserExperiment
{
    [DbKey]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string UserId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CurrentDay { get; set; } = 1;
    public int TotalDays { get; set; } = 7;
    public int CompletedDays { get; set; } = 0;
    public string ThemeColor { get; set; } = "green";
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");
}

[DbTable("StudyTasks")]
public class StudyTask
{
    [DbKey]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string UserId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string ChipLabel { get; set; } = "Anytime";
    public string ChipColor { get; set; } = "mint";
    public int IsDone { get; set; } = 0;
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");
}

[DbTable("HabitEntries")]
public class HabitEntry
{
    [DbKey]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string UserId { get; set; } = string.Empty;
    public string HabitName { get; set; } = string.Empty;
    public int RowIndex { get; set; }
    public int DayIndex { get; set; }
    public int IsCompleted { get; set; }
}

[DbTable("ChatMessages")]
public class ChatMessage
{
    [DbKey]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string UserId { get; set; } = string.Empty;
    public string Sender { get; set; } = "assistant";
    public string MessageText { get; set; } = string.Empty;
    public string TimeLabel { get; set; } = "Just now";
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");
}

[DbTable("PulseNotifications")]
public class PulseNotification
{
    [DbKey]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string UserId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string NotificationType { get; set; } = "info";
    public int IsRead { get; set; } = 0;
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");
}
