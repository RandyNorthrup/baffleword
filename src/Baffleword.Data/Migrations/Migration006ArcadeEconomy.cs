// <copyright file="Migration006ArcadeEconomy.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>
/// Schema step 6: the Arcade's economy. <c>ArcadeWallet</c> is a single row holding the coins (never below zero), the
/// totals earned and spent, the last loadout and the last save; <c>ArcadeBank</c> holds one row per consumable with its
/// count. Both are created only when missing, so the step is safe to run again, and nothing earlier is touched.
/// </summary>
public sealed class Migration006ArcadeEconomy : IMigration
{
    private const string CreateWalletSql = """
        CREATE TABLE IF NOT EXISTS ArcadeWallet (
            Id INTEGER PRIMARY KEY CHECK (Id = 1),
            Coins INTEGER NOT NULL DEFAULT 0 CHECK (Coins >= 0),
            TotalEarned INTEGER NOT NULL DEFAULT 0 CHECK (TotalEarned >= 0),
            TotalSpent INTEGER NOT NULL DEFAULT 0 CHECK (TotalSpent >= 0),
            Loadout TEXT NOT NULL DEFAULT '',
            UpdatedAt TEXT NOT NULL
        )
        """;

    private const string CreateBankSql = """
        CREATE TABLE IF NOT EXISTS ArcadeBank (
            ConsumableId TEXT NOT NULL PRIMARY KEY,
            Count INTEGER NOT NULL CHECK (Count >= 0)
        )
        """;

    /// <inheritdoc/>
    public int Version => 6;

    /// <inheritdoc/>
    public string Description => "Arcade economy: the coin wallet and the consumable bank";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        SqliteSchema.Execute(connection, transaction, CreateWalletSql);
        SqliteSchema.Execute(connection, transaction, CreateBankSql);
    }
}
