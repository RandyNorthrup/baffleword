// <copyright file="Migration009MathRounds.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>Stores local math results and reserves one ranked Daily Math attempt per date.</summary>
public sealed class Migration009MathRounds : IMigration
{
    /// <inheritdoc/>
    public int Version => 9;

    /// <inheritdoc/>
    public string Description => "Local math scores, statistics and daily attempts";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        const string CreateSql = """
            CREATE TABLE IF NOT EXISTS MathRounds (
                Id TEXT PRIMARY KEY NOT NULL, Mode TEXT NOT NULL, Style TEXT NOT NULL, BoardCode TEXT NOT NULL,
                Size INTEGER NOT NULL, PlayedOn TEXT, DailyDate TEXT UNIQUE, Score INTEGER NOT NULL DEFAULT 0, GoalsFound INTEGER NOT NULL DEFAULT 0,
                Goals INTEGER NOT NULL DEFAULT 0, Longest INTEGER NOT NULL DEFAULT 0,
                Finished INTEGER NOT NULL DEFAULT 0, DailyCompleted INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS IX_MathRounds_Mode_Style_Score ON MathRounds(Mode, Size, Style, Score DESC)
            """;
        SqliteSchema.Execute(connection, transaction, CreateSql);
    }
}
