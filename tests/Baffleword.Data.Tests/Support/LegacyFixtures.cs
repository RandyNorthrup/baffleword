// <copyright file="LegacyFixtures.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests.Support;

/// <summary>
/// Databases as earlier Baffleword releases left them, built in the test from the schema those
/// releases shipped. Neither release set <c>user_version</c>, so both report version 0.
/// </summary>
internal static class LegacyFixtures
{
    /// <summary>
    /// The schema SQL of v1.5.7, verbatim from <c>BafflewordDatabase.InitializeAsync</c> at tag <c>v1.5.7</c>.
    /// The code kept creating exactly this schema until schema versioning replaced it in M2.
    /// </summary>
    public const string V157Schema = """
        CREATE TABLE IF NOT EXISTS HighScores (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Score INTEGER NOT NULL,
            WordsFound INTEGER NOT NULL,
            LongestWord TEXT NOT NULL DEFAULT '',
            CompletionPercentage REAL NOT NULL DEFAULT 0,
            TimerDurationSeconds INTEGER NOT NULL,
            GameMode TEXT NOT NULL DEFAULT 'Standard',
            AchievedAt TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Achievements (
            Id INTEGER PRIMARY KEY,
            Name TEXT NOT NULL,
            Description TEXT NOT NULL,
            IsUnlocked INTEGER NOT NULL DEFAULT 0,
            UnlockedAt TEXT
        );

        CREATE TABLE IF NOT EXISTS Settings (
            Key TEXT PRIMARY KEY,
            Value TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Statistics (
            Key TEXT PRIMARY KEY,
            Value TEXT NOT NULL
        );

        CREATE INDEX IF NOT EXISTS IX_HighScores_Score
            ON HighScores(GameMode, Score DESC);
        """;

    /// <summary>
    /// Rows a v1.5.7 player would have: scores on every board, locked and unlocked achievements,
    /// settings and lifetime statistics.
    /// </summary>
    public const string V157Rows = """
        INSERT INTO HighScores (Id, Score, WordsFound, LongestWord, CompletionPercentage, TimerDurationSeconds, GameMode, AchievedAt) VALUES
            (1, 412, 38, 'QUIXOTIC', 0.21, 180, 'Standard', '2026-05-30T19:44:41.0000000Z'),
            (2, 288, 27, 'JOCKEYS', 0.1825, 180, 'Standard', '2026-05-31T08:12:03.5000000Z'),
            (3, 95, 12, 'TRAIN', 0.07, 120, 'Standard', '2026-06-01T21:00:00.1234567Z'),
            (4, 640, 51, 'STRANGLE', 0.15, 240, 'BigBoard', '2026-06-02T10:30:00.0000000Z'),
            (5, 1020, 77, 'INTERLOPERS', 0.11, 300, 'SuperBoard', '2026-06-03T18:45:12.0000000Z');

        INSERT INTO Achievements (Id, Name, Description, IsUnlocked, UnlockedAt) VALUES
            (1, 'First Words', 'Complete your first round', 1, '2026-05-30T19:44:41.0000000Z'),
            (4, 'Centurion', 'Score 100+ points in a single round', 1, '2026-05-30T19:44:41.0000000Z'),
            (13, 'Marathon', 'Play 100 rounds', 0, NULL);

        INSERT INTO Settings (Key, Value) VALUES
            ('Theme', 'Dark'),
            ('GameMode', 'BigBoard'),
            ('MusicVolume', '0.4');

        INSERT INTO Statistics (Key, Value) VALUES
            ('TotalRoundsPlayed', '42'),
            ('TotalScore', '9876'),
            ('LongestWordEver', 'INTERLOPERS');
        """;

    /// <summary>
    /// The schema SQL of v1.0.2 (the last release before board sizes), verbatim from
    /// <c>BoggleDatabase.InitializeAsync</c> at tag <c>v1.0.2</c>: no <c>GameMode</c> column, and
    /// <c>IX_HighScores_Score</c> indexes the timer duration.
    /// </summary>
    public const string V102Schema = """
        CREATE TABLE IF NOT EXISTS HighScores (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Score INTEGER NOT NULL,
            WordsFound INTEGER NOT NULL,
            LongestWord TEXT NOT NULL DEFAULT '',
            CompletionPercentage REAL NOT NULL DEFAULT 0,
            TimerDurationSeconds INTEGER NOT NULL,
            AchievedAt TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Achievements (
            Id INTEGER PRIMARY KEY,
            Name TEXT NOT NULL,
            Description TEXT NOT NULL,
            IsUnlocked INTEGER NOT NULL DEFAULT 0,
            UnlockedAt TEXT
        );

        CREATE TABLE IF NOT EXISTS Settings (
            Key TEXT PRIMARY KEY,
            Value TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Statistics (
            Key TEXT PRIMARY KEY,
            Value TEXT NOT NULL
        );

        CREATE INDEX IF NOT EXISTS IX_HighScores_Score
            ON HighScores(TimerDurationSeconds, Score DESC);
        """;

    /// <summary>
    /// Scores and an achievement from a v1.0.2 player.
    /// </summary>
    public const string V102Rows = """
        INSERT INTO HighScores (Id, Score, WordsFound, LongestWord, CompletionPercentage, TimerDurationSeconds, AchievedAt) VALUES
            (1, 150, 19, 'PLANETS', 0.12, 180, '2025-12-01T20:00:00.0000000Z'),
            (2, 210, 24, 'STARLIGHT', 0.16, 180, '2025-12-02T20:00:00.0000000Z');

        INSERT INTO Achievements (Id, Name, Description, IsUnlocked, UnlockedAt) VALUES
            (1, 'First Words', 'Complete your first round', 1, '2025-12-01T20:00:00.0000000Z');

        INSERT INTO Settings (Key, Value) VALUES
            ('Theme', 'Light');
        """;

    /// <summary>
    /// Selects every pre-version-2 column of every table, in a stable order, for before/after comparisons.
    /// </summary>
    public static readonly IReadOnlyList<string> V157DataQueries =
    [
        "SELECT Id, Score, WordsFound, LongestWord, CompletionPercentage, TimerDurationSeconds, GameMode, AchievedAt FROM HighScores ORDER BY Id",
        "SELECT Id, Name, Description, IsUnlocked, UnlockedAt FROM Achievements ORDER BY Id",
        "SELECT Key, Value FROM Settings ORDER BY Key",
        "SELECT Key, Value FROM Statistics ORDER BY Key",
    ];
}
