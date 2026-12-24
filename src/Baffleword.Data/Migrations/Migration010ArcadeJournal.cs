// <copyright file="Migration010ArcadeJournal.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>Preserves discoveries independently of the player's tutorial replay preference.</summary>
public sealed class Migration010ArcadeJournal : IMigration
{
    /// <inheritdoc/>
    public int Version => 10;

    /// <inheritdoc/>
    public string Description => "Arcade journal discoveries";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        const string CreateSql = """
            CREATE TABLE IF NOT EXISTS ArcadeJournal(CardId TEXT PRIMARY KEY NOT NULL);
            INSERT OR IGNORE INTO ArcadeJournal SELECT CardId FROM ArcadeIntroCards;
            CREATE TRIGGER IF NOT EXISTS ArcadeIntroDiscovery AFTER INSERT ON ArcadeIntroCards
            BEGIN
                INSERT OR IGNORE INTO ArcadeJournal(CardId) VALUES (NEW.CardId);
            END
            """;
        SqliteSchema.Execute(connection, transaction, CreateSql);
    }
}
