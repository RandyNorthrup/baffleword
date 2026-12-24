// <copyright file="Migration003StatisticsBySetup.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>
/// Schema version 3: lifetime statistics are kept per game setup, so unranked Casual and Custom rounds never
/// change Tournament figures.
/// </summary>
/// <remarks>
/// <para>
/// <c>Statistics</c> gains <c>PlayStyle</c> (default <c>'Tournament'</c>), <c>GameMode</c> (default <c>''</c>, a board
/// that was not recorded) and <c>Variants</c> (default <c>''</c>, no variants), and its key becomes
/// (PlayStyle, GameMode, Variants, Key). SQLite cannot change a primary key in place, so the table is rebuilt: every
/// existing row is copied with those defaults (all earlier statistics were Tournament play with no variants, and their
/// board was never stored), the old table is dropped and the new one takes its name.
/// </para>
/// <para>
/// The step is skipped when <c>Statistics</c> already has <c>PlayStyle</c>, so it is idempotent.
/// </para>
/// </remarks>
public sealed class Migration003StatisticsBySetup : IMigration
{
    private const string StatisticsTable = "Statistics";

    private const string CreateTableSql = """
        CREATE TABLE Statistics_BySetup (
            PlayStyle TEXT NOT NULL DEFAULT 'Tournament',
            GameMode TEXT NOT NULL DEFAULT '',
            Variants TEXT NOT NULL DEFAULT '',
            Key TEXT NOT NULL,
            Value TEXT NOT NULL,
            PRIMARY KEY (PlayStyle, GameMode, Variants, Key)
        )
        """;

    private const string CopyRowsSql = """
        INSERT INTO Statistics_BySetup (PlayStyle, GameMode, Variants, Key, Value)
            SELECT 'Tournament', '', '', Key, Value FROM Statistics
        """;

    private const string DropOldTableSql = "DROP TABLE Statistics";

    private const string RenameTableSql = "ALTER TABLE Statistics_BySetup RENAME TO Statistics";

    /// <inheritdoc/>
    public int Version => 3;

    /// <inheritdoc/>
    public string Description => "Statistics by setup: play style, board and variants for every lifetime statistic";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        if (SqliteSchema.ColumnExists(connection, transaction, StatisticsTable, "PlayStyle"))
        {
            return;
        }

        SqliteSchema.Execute(connection, transaction, CreateTableSql);
        SqliteSchema.Execute(connection, transaction, CopyRowsSql);
        SqliteSchema.Execute(connection, transaction, DropOldTableSql);
        SqliteSchema.Execute(connection, transaction, RenameTableSql);
    }
}
