// <copyright file="Migration011ArcadeChallenges.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>Extends the saved run modes while retaining original row ids, scores, seeds and dates.</summary>
public sealed class Migration011ArcadeChallenges : IMigration
{
    /// <inheritdoc/>
    public int Version => 11;

    /// <inheritdoc/>
    public string Description => "Boss Rush and Weekly Gauntlet run history";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        const string CreateSql = """
            CREATE TABLE ArcadeRunsNext (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Mode TEXT NOT NULL CHECK (Mode IN ('LevelRun', 'Endless', 'BossRush', 'WeeklyGauntlet')),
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
            );
            INSERT INTO ArcadeRunsNext(Id, Mode, WorldId, Seed, Outcome, Score, LevelsCleared, LastLevel, WordsFound, LongestWord, BestComboHundredths, Fevers, LettersUsed, PlaySeconds, StartedAt, FinishedAt)
            SELECT Id, Mode, WorldId, Seed, Outcome, Score, LevelsCleared, LastLevel, WordsFound, LongestWord, BestComboHundredths, Fevers, LettersUsed, PlaySeconds, StartedAt, FinishedAt FROM ArcadeRuns;
            DROP TABLE ArcadeRuns;
            ALTER TABLE ArcadeRunsNext RENAME TO ArcadeRuns;
            CREATE INDEX IX_ArcadeRuns_Mode_Score ON ArcadeRuns(Mode, Score DESC);
            CREATE INDEX IX_ArcadeRuns_Challenge_Score ON ArcadeRuns(Mode, WorldId, Score DESC);
            """;
        SqliteSchema.Execute(connection, transaction, CreateSql);
    }
}
