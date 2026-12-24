// <copyright file="Migration005ArcadeProgress.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>
/// Schema version 5: the Arcade's progress.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>
/// <c>ArcadeLevels</c> holds one row per Level Run level played, keyed by (<c>WorldId</c>, <c>Level</c>): the best
/// stars (0 to 3, checked by the table) and best score, how many plays and clears, when it was first cleared and when it
/// was last saved (UTC, round-trip format). The total stars the rows add up to unlock the worlds.
/// </description></item>
/// <item><description>
/// <c>ArcadeRuns</c> holds one row per finished run: its mode (<c>LevelRun</c> or <c>Endless</c>, checked by the
/// table), world, seed, outcome, score, levels cleared, last level, words, longest word, best combo (hundredths), the
/// Fevers started and the letters used (what the run-wide achievements are judged on), play time in seconds and when it
/// started and finished. The index <c>IX_ArcadeRuns_Mode_Score</c> ranks a mode's runs.
/// </description></item>
/// </list>
/// Both tables are new and start empty, so no existing row changes. Each is created only when missing, so the step is
/// idempotent.
/// </remarks>
public sealed class Migration005ArcadeProgress : IMigration
{
    private const string CreateLevelsSql = """
        CREATE TABLE IF NOT EXISTS ArcadeLevels (
            WorldId TEXT NOT NULL,
            Level INTEGER NOT NULL CHECK (Level >= 1),
            BestStars INTEGER NOT NULL DEFAULT 0 CHECK (BestStars BETWEEN 0 AND 3),
            BestScore INTEGER NOT NULL DEFAULT 0 CHECK (BestScore >= 0),
            Plays INTEGER NOT NULL DEFAULT 0,
            Clears INTEGER NOT NULL DEFAULT 0,
            FirstClearedAt TEXT NULL,
            UpdatedAt TEXT NOT NULL,
            PRIMARY KEY (WorldId, Level)
        )
        """;

    private const string CreateRunsSql = """
        CREATE TABLE IF NOT EXISTS ArcadeRuns (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Mode TEXT NOT NULL CHECK (Mode IN ('LevelRun', 'Endless')),
            WorldId TEXT NULL,
            Seed TEXT NOT NULL,
            Outcome TEXT NOT NULL,
            Score INTEGER NOT NULL DEFAULT 0,
            LevelsCleared INTEGER NOT NULL DEFAULT 0,
            LastLevel INTEGER NOT NULL DEFAULT 0,
            WordsFound INTEGER NOT NULL DEFAULT 0,
            LongestWord TEXT NOT NULL DEFAULT '',
            BestComboHundredths INTEGER NOT NULL DEFAULT 100,
            Fevers INTEGER NOT NULL DEFAULT 0,
            LettersUsed TEXT NOT NULL DEFAULT '',
            PlaySeconds REAL NOT NULL DEFAULT 0,
            StartedAt TEXT NOT NULL,
            FinishedAt TEXT NOT NULL
        )
        """;

    private const string CreateRunsIndexSql = """
        CREATE INDEX IF NOT EXISTS IX_ArcadeRuns_Mode_Score
            ON ArcadeRuns(Mode, Score DESC)
        """;

    /// <inheritdoc/>
    public int Version => 5;

    /// <inheritdoc/>
    public string Description => "Arcade progress: each Level Run level's best result, and every finished run";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        SqliteSchema.Execute(connection, transaction, CreateLevelsSql);
        SqliteSchema.Execute(connection, transaction, CreateRunsSql);
        SqliteSchema.Execute(connection, transaction, CreateRunsIndexSql);
    }
}
