// <copyright file="Migration004DailyRecords.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>
/// Schema version 4: the Daily records and the Daily streak.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>
/// <c>DailyResults</c> holds one row per Daily attempt, keyed by (<c>DailyDate</c>, <c>GameMode</c>): the ISO date and
/// the board, so the primary key itself refuses a second attempt. Each row keeps the board seed, the outcome
/// (<c>Started</c>, <c>Completed</c> or <c>Quit</c>), the score, words found, the board's word count, the longest word,
/// and when the attempt started and finished (UTC, round-trip format). The index
/// <c>IX_DailyResults_Board_Score</c> ranks a board's attempts.
/// </description></item>
/// <item><description>
/// <c>DailyStreak</c> holds the streak in a single row (<c>Id</c> 1): the current run, the best run and the date of
/// the last completed Daily.
/// </description></item>
/// </list>
/// Both tables are new and start empty, so no existing row changes. Each is created only when missing, so the step is
/// idempotent.
/// </remarks>
public sealed class Migration004DailyRecords : IMigration
{
    private const string CreateResultsSql = """
        CREATE TABLE IF NOT EXISTS DailyResults (
            DailyDate TEXT NOT NULL,
            GameMode TEXT NOT NULL,
            Seed TEXT NOT NULL,
            Outcome TEXT NOT NULL DEFAULT 'Started',
            Score INTEGER NOT NULL DEFAULT 0,
            WordsFound INTEGER NOT NULL DEFAULT 0,
            TotalWords INTEGER NOT NULL DEFAULT 0,
            LongestWord TEXT NOT NULL DEFAULT '',
            StartedAt TEXT NOT NULL,
            FinishedAt TEXT NULL,
            PRIMARY KEY (DailyDate, GameMode)
        )
        """;

    private const string CreateResultsIndexSql = """
        CREATE INDEX IF NOT EXISTS IX_DailyResults_Board_Score
            ON DailyResults(GameMode, Score DESC)
        """;

    private const string CreateStreakSql = """
        CREATE TABLE IF NOT EXISTS DailyStreak (
            Id INTEGER NOT NULL PRIMARY KEY CHECK (Id = 1),
            CurrentStreak INTEGER NOT NULL DEFAULT 0,
            BestStreak INTEGER NOT NULL DEFAULT 0,
            LastCompletedDate TEXT NULL,
            UpdatedAt TEXT NULL
        )
        """;

    /// <inheritdoc/>
    public int Version => 4;

    /// <inheritdoc/>
    public string Description => "Daily records: one attempt per date and board, and the Daily streak";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        SqliteSchema.Execute(connection, transaction, CreateResultsSql);
        SqliteSchema.Execute(connection, transaction, CreateResultsIndexSql);
        SqliteSchema.Execute(connection, transaction, CreateStreakSql);
    }
}
