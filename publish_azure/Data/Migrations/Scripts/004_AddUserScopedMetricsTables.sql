-- 004_AddUserScopedMetricsTables.sql
-- Adds per-user historical check-in, savings goal, and experiment tables
-- while preserving all valid existing user records and tightening constraints.

CREATE TABLE IF NOT EXISTS DailyCheckIns (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL,
    CheckInDate TEXT NOT NULL,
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

-- Remove unreferenced legacy placeholder problems that have no matching AspNetUsers row
DELETE FROM ProblemOccurrences WHERE ProblemId IN (
    SELECT Id FROM Problems WHERE UserId NOT IN (SELECT Id FROM AspNetUsers)
);
DELETE FROM ProblemTriedSolutions WHERE ProblemId IN (
    SELECT Id FROM Problems WHERE UserId NOT IN (SELECT Id FROM AspNetUsers)
);
DELETE FROM Problems WHERE UserId NOT IN (SELECT Id FROM AspNetUsers);

CREATE INDEX IF NOT EXISTS IX_Problems_UserId_Domain ON Problems (UserId, Domain);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HabitEntries_User_Row_Day ON HabitEntries (UserId, RowIndex, DayIndex);
