// <copyright file="Migration002SetupGroundwork.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>
/// Schema version 2: groundwork for keying results by game setup and for data-driven achievements.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>
/// <c>HighScores</c> gains <c>PlayStyle</c> (default <c>'Tournament'</c>), <c>Variants</c> (default
/// <c>''</c>, meaning no variants) and a nullable <c>Seed</c>, plus the index
/// <c>IX_HighScores_Setup_Score</c> on (GameMode, PlayStyle, Variants, Score DESC). Every existing
/// score was a Tournament score with no variants and no seed, so the defaults describe them exactly.
/// </description></item>
/// <item><description>
/// A new <c>AchievementProgress</c> table stores one counter per achievement or event key.
/// </description></item>
/// <item><description>
/// <c>Achievements</c> gains a nullable <c>Key</c> for the string IDs that replace numeric IDs.
/// </description></item>
/// </list>
/// Each change is skipped when it is already present, so the step is idempotent.
/// </remarks>
public sealed class Migration002SetupGroundwork : IMigration
{
    private const string HighScoresTable = "HighScores";
    private const string AchievementsTable = "Achievements";

    private const string AddPlayStyleSql = "ALTER TABLE HighScores ADD COLUMN PlayStyle TEXT NOT NULL DEFAULT 'Tournament'";

    private const string AddVariantsSql = "ALTER TABLE HighScores ADD COLUMN Variants TEXT NOT NULL DEFAULT ''";

    private const string AddSeedSql = "ALTER TABLE HighScores ADD COLUMN Seed TEXT NULL";

    private const string CreateSetupIndexSql = """
        CREATE INDEX IF NOT EXISTS IX_HighScores_Setup_Score
            ON HighScores(GameMode, PlayStyle, Variants, Score DESC)
        """;

    private const string CreateProgressTableSql = """
        CREATE TABLE IF NOT EXISTS AchievementProgress (
            Id TEXT NOT NULL PRIMARY KEY,
            Counter INTEGER NOT NULL DEFAULT 0,
            UpdatedAt TEXT
        )
        """;

    private const string AddAchievementKeySql = "ALTER TABLE Achievements ADD COLUMN Key TEXT";

    /// <inheritdoc/>
    public int Version => 2;

    /// <inheritdoc/>
    public string Description => "Setup groundwork: high-score play style, variants and seed; achievement progress and keys";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        AddColumnIfMissing(connection, transaction, HighScoresTable, "PlayStyle", AddPlayStyleSql);
        AddColumnIfMissing(connection, transaction, HighScoresTable, "Variants", AddVariantsSql);
        AddColumnIfMissing(connection, transaction, HighScoresTable, "Seed", AddSeedSql);
        SqliteSchema.Execute(connection, transaction, CreateSetupIndexSql);

        SqliteSchema.Execute(connection, transaction, CreateProgressTableSql);
        AddColumnIfMissing(connection, transaction, AchievementsTable, "Key", AddAchievementKeySql);
    }

    private static void AddColumnIfMissing(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        string column,
        string addColumnSql)
    {
        if (!SqliteSchema.ColumnExists(connection, transaction, table, column))
        {
            SqliteSchema.Execute(connection, transaction, addColumnSql);
        }
    }
}
