// <copyright file="Migration012ArcadeRelics.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>Creates the creature loot ledger and credits existing saves for their earned dice and trails.</summary>
public sealed class Migration012ArcadeRelics : IMigration
{
    /// <inheritdoc/>
    public int Version => 12;

    /// <inheritdoc/>
    public string Description => "Arcade collection and earned board styles";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        const string CreateSql = """
            CREATE TABLE IF NOT EXISTS ArcadeRelicDrops(
                Id TEXT PRIMARY KEY NOT NULL,
                Relic TEXT NOT NULL CHECK (length(Relic) > 0),
                Amount INTEGER NOT NULL CHECK (Amount > 0)
            );
            WITH Styles(StarsNeeded) AS (
                VALUES (18), (18), (36), (36), (54), (90), (108), (126), (144), (180), (198)
            ), Earned(Value) AS (
                SELECT COUNT(*) FROM Styles WHERE StarsNeeded <= (SELECT COALESCE(SUM(BestStars),0) FROM ArcadeLevels)
            )
            INSERT INTO AchievementProgress(Id, Counter, UpdatedAt)
            SELECT 'cosmetics.unlocked', Value, strftime('%Y-%m-%dT%H:%M:%f0000Z', 'now') FROM Earned WHERE Value > 0
            ON CONFLICT(Id) DO UPDATE SET Counter = MAX(AchievementProgress.Counter, excluded.Counter), UpdatedAt = excluded.UpdatedAt;
            """;
        SqliteSchema.Execute(connection, transaction, CreateSql);
    }
}
