// <copyright file="Migration008ArcadeAchievements.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>Restores achievement progress from Arcade levels and runs saved before Arcade unlocks were enabled.</summary>
public sealed class Migration008ArcadeAchievements : IMigration
{
    // Keep the M7 level numbering frozen even as later releases extend the catalog.
    private const string Backfill = """
        WITH Worlds(WorldId, LevelOffset) AS (
            VALUES ('meadow', 0), ('glacier', 11), ('caldera', 22), ('storm', 33)
        ),
        Levels AS (
            SELECT l.*, w.LevelOffset FROM ArcadeLevels l JOIN Worlds w USING (WorldId)
            WHERE l.Level BETWEEN 1 AND 11 AND l.Plays > 0
        ),
        Recovered(Id, Value) AS (
            SELECT 'arcade.levels-cleared', SUM(Clears) FROM Levels
            UNION ALL SELECT 'arcade.highest-level', MAX(LevelOffset + Level) FROM Levels
            UNION ALL SELECT 'combo.best-multiplier-tenths', MAX(BestComboHundredths) / 10 FROM ArcadeRuns
            UNION ALL SELECT 'fever.five-fever-runs', COUNT(*) FROM ArcadeRuns WHERE Fevers >= 5
            UNION ALL SELECT 'score.rare-letter-runs', COUNT(*) FROM ArcadeRuns
                WHERE LettersUsed LIKE '%J%' AND LettersUsed LIKE '%Q%' AND LettersUsed LIKE '%X%' AND LettersUsed LIKE '%Z%'
            UNION ALL SELECT 'endless.best-survival-minutes', CAST(MAX(PlaySeconds) / 60 AS INTEGER) FROM ArcadeRuns WHERE Mode = 'Endless'
            UNION ALL SELECT 'endless.best-score', MAX(Score) FROM ArcadeRuns WHERE Mode = 'Endless'
            UNION ALL SELECT WorldId || '.mastered', 1 FROM Levels GROUP BY WorldId HAVING COUNT(*) = 11 AND MIN(BestStars) = 3
        )
        INSERT INTO AchievementProgress (Id, Counter, UpdatedAt)
        SELECT Id, Value, strftime('%Y-%m-%dT%H:%M:%f0000Z', 'now') FROM Recovered WHERE Value > 0
        ON CONFLICT(Id) DO UPDATE SET Counter = excluded.Counter, UpdatedAt = excluded.UpdatedAt
        WHERE excluded.Counter > AchievementProgress.Counter;
        """;

    /// <inheritdoc/>
    public int Version => 8;

    /// <inheritdoc/>
    public string Description => "Restore earned Arcade and Endless achievement progress";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);
        SqliteSchema.Execute(connection, transaction, Backfill);
    }
}
