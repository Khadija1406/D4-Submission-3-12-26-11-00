-- =============================================================================
-- PulseMvc Canonical Database Schema (SQLite)
-- All user-owned tables reference AspNetUsers(Id) via UserId with CASCADE.
-- =============================================================================
PRAGMA foreign_keys = ON;

-- 1. Identity & Authorization Tables
CREATE TABLE IF NOT EXISTS AspNetUsers (
    Id TEXT PRIMARY KEY,
    UserName TEXT NULL,
    NormalizedUserName TEXT NULL,
    Email TEXT NULL,
    NormalizedEmail TEXT NULL,
    EmailConfirmed INTEGER NOT NULL DEFAULT 0,
    PasswordHash TEXT NULL,
    SecurityStamp TEXT NULL,
    ConcurrencyStamp TEXT NULL,
    PhoneNumber TEXT NULL,
    PhoneNumberConfirmed INTEGER NOT NULL DEFAULT 0,
    TwoFactorEnabled INTEGER NOT NULL DEFAULT 0,
    LockoutEnd TEXT NULL,
    LockoutEnabled INTEGER NOT NULL DEFAULT 0,
    AccessFailedCount INTEGER NOT NULL DEFAULT 0,
    FullName TEXT NOT NULL DEFAULT '',
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    AvatarUrl TEXT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS IX_AspNetUsers_NormalizedUserName ON AspNetUsers (NormalizedUserName);
CREATE UNIQUE INDEX IF NOT EXISTS IX_AspNetUsers_NormalizedEmail ON AspNetUsers (NormalizedEmail);

CREATE TABLE IF NOT EXISTS AspNetRoles (
    Id TEXT PRIMARY KEY,
    Name TEXT NULL,
    NormalizedName TEXT NULL,
    ConcurrencyStamp TEXT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS IX_AspNetRoles_NormalizedName ON AspNetRoles (NormalizedName);

CREATE TABLE IF NOT EXISTS AspNetUserRoles (
    UserId TEXT NOT NULL,
    RoleId TEXT NOT NULL,
    PRIMARY KEY (UserId, RoleId),
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE,
    FOREIGN KEY (RoleId) REFERENCES AspNetRoles (Id) ON DELETE CASCADE
);

-- 2. User Preferences & Settings
CREATE TABLE IF NOT EXISTS UserProfiles (
    UserId TEXT PRIMARY KEY,
    Birthday TEXT NOT NULL DEFAULT '',
    Location TEXT NOT NULL DEFAULT '',
    Bio TEXT NOT NULL DEFAULT '',
    CurrentFeeling TEXT NOT NULL DEFAULT '',
    MorningCheckIn INTEGER NOT NULL DEFAULT 1,
    EveningWindDown INTEGER NOT NULL DEFAULT 1,
    WeeklySummary INTEGER NOT NULL DEFAULT 1,
    ConnectPatterns INTEGER NOT NULL DEFAULT 1,
    StreakDay5Done INTEGER NOT NULL DEFAULT 0,
    UpdatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE
);

-- 3. Reports / Problems & Recurrences
CREATE TABLE IF NOT EXISTS Problems (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL,
    Title TEXT NOT NULL,
    Description TEXT NOT NULL,
    Category TEXT NOT NULL DEFAULT 'health',
    Domain TEXT NOT NULL DEFAULT 'health',
    Feeling TEXT NOT NULL DEFAULT 'Reflective',
    Score REAL NOT NULL DEFAULT 7.5,
    TimeLabel TEXT NOT NULL DEFAULT 'Today',
    Tag TEXT NOT NULL DEFAULT '',
    Status TEXT NOT NULL DEFAULT 'active',
    Impact TEXT NOT NULL DEFAULT 'Medium',
    CreatedAt TEXT NOT NULL DEFAULT (date('now')),
    UpdatedAt TEXT NOT NULL DEFAULT (date('now')),
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_Problems_UserId ON Problems (UserId);
CREATE INDEX IF NOT EXISTS IX_Problems_UserId_Domain ON Problems (UserId, Domain);
CREATE INDEX IF NOT EXISTS IX_Problems_Status ON Problems (Status);

CREATE TABLE IF NOT EXISTS ProblemOccurrences (
    Id TEXT PRIMARY KEY,
    ProblemId TEXT NOT NULL,
    OccurrenceDate TEXT NOT NULL,
    Note TEXT NOT NULL DEFAULT '',
    FOREIGN KEY (ProblemId) REFERENCES Problems (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_ProblemOccurrences_ProblemId ON ProblemOccurrences (ProblemId);

CREATE TABLE IF NOT EXISTS ProblemTriedSolutions (
    Id TEXT PRIMARY KEY,
    ProblemId TEXT NOT NULL,
    SolutionKey TEXT NOT NULL,
    Status TEXT NOT NULL DEFAULT 'partial',
    Note TEXT NOT NULL DEFAULT '',
    FOREIGN KEY (ProblemId) REFERENCES Problems (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_ProblemTriedSolutions_ProblemId ON ProblemTriedSolutions (ProblemId);

-- 4. User Historical Metrics (Charts, Graphs, Moods, Sleep, Movement, Focus, Finance)
CREATE TABLE IF NOT EXISTS DailyCheckIns (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL,
    CheckInDate TEXT NOT NULL,          -- YYYY-MM-DD
    MoodScore REAL NOT NULL DEFAULT 0,
    EnergyScore REAL NOT NULL DEFAULT 0,
    FocusScore REAL NOT NULL DEFAULT 0,
    StressScore REAL NOT NULL DEFAULT 0,
    SleepHours REAL NOT NULL DEFAULT 0,
    MovementMinutes INTEGER NOT NULL DEFAULT 0,
    FocusHours REAL NOT NULL DEFAULT 0,
    SpendAmount REAL NOT NULL DEFAULT 0,
    SpendCategory TEXT NOT NULL DEFAULT 'Essentials',
    IsNoSpend INTEGER NOT NULL DEFAULT 0,
    MindfulMinutes INTEGER NOT NULL DEFAULT 0,
    PeaceOfMindScore REAL NOT NULL DEFAULT 0,
    FeelingTag TEXT NOT NULL DEFAULT '',
    ReflectionNote TEXT NOT NULL DEFAULT '',
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS IX_DailyCheckIns_UserId_Date ON DailyCheckIns (UserId, CheckInDate);
CREATE INDEX IF NOT EXISTS IX_DailyCheckIns_UserId ON DailyCheckIns (UserId);

-- 5. User Study Tasks & Everyday Habits
CREATE TABLE IF NOT EXISTS StudyTasks (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL,
    Title TEXT NOT NULL,
    Subject TEXT NOT NULL DEFAULT '',
    ChipLabel TEXT NOT NULL DEFAULT 'Anytime',
    ChipColor TEXT NOT NULL DEFAULT 'mint',
    IsDone INTEGER NOT NULL DEFAULT 0,
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_StudyTasks_UserId ON StudyTasks (UserId);

CREATE TABLE IF NOT EXISTS HabitEntries (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL,
    HabitName TEXT NOT NULL,
    RowIndex INTEGER NOT NULL,
    DayIndex INTEGER NOT NULL,
    IsCompleted INTEGER NOT NULL DEFAULT 0,
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS IX_HabitEntries_User_Row_Day ON HabitEntries (UserId, RowIndex, DayIndex);
CREATE INDEX IF NOT EXISTS IX_HabitEntries_UserId ON HabitEntries (UserId);

-- 6. User Finance Savings Goals
CREATE TABLE IF NOT EXISTS SavingsGoals (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL,
    Title TEXT NOT NULL,
    SavedAmount REAL NOT NULL DEFAULT 0,
    TargetAmount REAL NOT NULL DEFAULT 100,
    ColorScheme TEXT NOT NULL DEFAULT 'mint',
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_SavingsGoals_UserId ON SavingsGoals (UserId);

-- 7. User Personal Experiments
CREATE TABLE IF NOT EXISTS UserExperiments (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL,
    Title TEXT NOT NULL,
    Description TEXT NOT NULL DEFAULT '',
    CurrentDay INTEGER NOT NULL DEFAULT 1,
    TotalDays INTEGER NOT NULL DEFAULT 7,
    CompletedDays INTEGER NOT NULL DEFAULT 0,
    ThemeColor TEXT NOT NULL DEFAULT 'green',
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_UserExperiments_UserId ON UserExperiments (UserId);

-- 8. AI Companion History & Real-Time Notifications
CREATE TABLE IF NOT EXISTS ChatMessages (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL,
    Sender TEXT NOT NULL,
    MessageText TEXT NOT NULL,
    TimeLabel TEXT NOT NULL DEFAULT 'Just now',
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_ChatMessages_UserId ON ChatMessages (UserId);

CREATE TABLE IF NOT EXISTS PulseNotifications (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL,
    Title TEXT NOT NULL,
    Message TEXT NOT NULL,
    NotificationType TEXT NOT NULL DEFAULT 'info',
    IsRead INTEGER NOT NULL DEFAULT 0,
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_PulseNotifications_UserId ON PulseNotifications (UserId);

CREATE TABLE IF NOT EXISTS __MigrationsHistory (
    MigrationId TEXT PRIMARY KEY,
    AppliedAt TEXT NOT NULL
);
