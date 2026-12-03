namespace PulseMvc.Models.ViewModels;

public class SidebarViewModel
{
    public bool IsAuthenticated { get; set; }
    public string DisplayName { get; set; } = "Friend";
    public string Email { get; set; } = string.Empty;
    public string Initials { get; set; } = "F";
    public string WorkspaceLabel { get; set; } = "Personal workspace";
}

public class TopbarViewModel
{
    public string BreadcrumbRoot { get; set; } = "My workspace";
    public string CurrentCrumb { get; set; } = "Overview";
    public string DateRangeLabel { get; set; } = string.Empty;
}

public class MetricCardsViewModel
{
    public int CheckInsThisWeek { get; set; } = 0;
    public int WeeklyTarget { get; set; } = 7;
    public string AverageEnergy { get; set; } = "0.0 / 10";
    public string EnergyTrend { get; set; } = "No check-ins yet";
    public int NewPatternsCount { get; set; } = 0;
    public string PatternsSub { get; set; } = "Appears as you log reports";
    public int ActiveExperimentsCount { get; set; } = 0;
    public string ExperimentsSub { get; set; } = "Start when you feel ready";
}

public class FeelingRequest
{
    public string Feeling { get; set; } = "Good";
}

public class StreakRequest
{
    public bool Done { get; set; }
}

public class AddTaskRequest
{
    public string Title { get; set; } = string.Empty;
    public string Subject { get; set; } = "Added just now";
    public string ChipLabel { get; set; } = "Anytime";
    public string ChipColor { get; set; } = "mint";
}

public class ToggleTaskRequest
{
    public string Id { get; set; } = string.Empty;
    public bool IsDone { get; set; }
}

public class DeleteTaskRequest
{
    public string Id { get; set; } = string.Empty;
}

public class ToggleHabitRequest
{
    public int RowIndex { get; set; }
    public int DayIndex { get; set; }
    public bool IsCompleted { get; set; }
}

public class AddHabitRequest
{
    public string HabitName { get; set; } = string.Empty;
}

public class LogCheckInRequest
{
    public double? MoodScore { get; set; }
    public double? EnergyScore { get; set; }
    public double? FocusScore { get; set; }
    public double? StressScore { get; set; }
    public double? SleepHours { get; set; }
    public int? MovementMinutes { get; set; }
    public double? FocusHours { get; set; }
    public double? SpendAmount { get; set; }
    public string? SpendCategory { get; set; }
    public int? MindfulMinutes { get; set; }
    public string? FeelingTag { get; set; }
    public string? ReflectionNote { get; set; }
}

public class AddGoalRequest
{
    public string Title { get; set; } = string.Empty;
    public double SavedAmount { get; set; }
    public double TargetAmount { get; set; } = 500;
    public string ColorScheme { get; set; } = "mint";
}

public class AddExperimentRequest
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int TotalDays { get; set; } = 7;
    public string ThemeColor { get; set; } = "green";
}

public class StepExperimentRequest
{
    public string Id { get; set; } = string.Empty;
    public bool Done { get; set; } = true;
}

public class ProfileUpdateRequest
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Birthday { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
}

public class PreferencesUpdateRequest
{
    public bool MorningCheckIn { get; set; } = true;
    public bool EveningWindDown { get; set; } = true;
    public bool WeeklySummary { get; set; } = true;
    public bool ConnectPatterns { get; set; } = true;
}

public class CompanionChatRequest
{
    public string Message { get; set; } = string.Empty;
}
