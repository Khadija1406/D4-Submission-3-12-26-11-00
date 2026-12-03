-- 003_AddWorkspaceTables.sql
CREATE TABLE IF NOT EXISTS UserProfiles (
    UserId TEXT PRIMARY KEY,
    Birthday TEXT NOT NULL DEFAULT '',
    Location TEXT NOT NULL DEFAULT '',
    Bio TEXT NOT NULL DEFAULT '',
    CurrentFeeling TEXT NOT NULL DEFAULT 'Good',
    MorningCheckIn INTEGER NOT NULL DEFAULT 1,
    EveningWindDown INTEGER NOT NULL DEFAULT 1,
    WeeklySummary INTEGER NOT NULL DEFAULT 1,
    ConnectPatterns INTEGER NOT NULL DEFAULT 1,
    StreakDay5Done INTEGER NOT NULL DEFAULT 0,
    UpdatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    FOREIGN KEY (UserId) REFERENCES AspNetUsers (Id) ON DELETE CASCADE
);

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

CREATE INDEX IF NOT EXISTS IX_HabitEntries_UserId ON HabitEntries (UserId);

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
