// <copyright file="Migration013PlayerJournal.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Migrations;

using Microsoft.Data.Sqlite;

/// <summary>Stores earned experience, daily quest rewards and witnessed weather.</summary>
public sealed class Migration013PlayerJournal : IMigration
{
    /// <inheritdoc/>
    public int Version => 13;

    /// <inheritdoc/>
    public string Description => "Player experience and daily quests";

    /// <inheritdoc/>
    public void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        const string CreateSql = """
            CREATE TABLE IF NOT EXISTS PlayerActivity(Id TEXT PRIMARY KEY NOT NULL, XP INTEGER NOT NULL CHECK(XP>=0));
            CREATE TABLE IF NOT EXISTS DailyQuests(Day TEXT NOT NULL, Quest TEXT NOT NULL, Count INTEGER NOT NULL DEFAULT 0, Claimed INTEGER NOT NULL DEFAULT 0, PRIMARY KEY(Day,Quest));
            CREATE TABLE IF NOT EXISTS QuestContributions(Activity TEXT NOT NULL, Day TEXT NOT NULL, Quest TEXT NOT NULL, Amount INTEGER NOT NULL, PRIMARY KEY(Activity,Day,Quest));
            CREATE TABLE IF NOT EXISTS CraftedBoardStyles(Style TEXT PRIMARY KEY NOT NULL, Relic TEXT NOT NULL, Cost INTEGER NOT NULL CHECK(Cost>0));
            CREATE TABLE IF NOT EXISTS WitnessedWeather(Kind TEXT PRIMARY KEY NOT NULL);
            INSERT OR IGNORE INTO PlayerActivity SELECT 'legacy:words',10*COALESCE(SUM(CAST(Value AS INTEGER)),0) FROM Statistics WHERE Key='TotalRoundsPlayed';
            INSERT OR IGNORE INTO PlayerActivity SELECT 'legacy:arcade',10*COALESCE(SUM(Plays),0) FROM ArcadeLevels;
            INSERT OR IGNORE INTO PlayerActivity SELECT 'legacy:math',10*COUNT(*) FROM MathRounds WHERE Finished=1;
            """;
        SqliteSchema.Execute(connection, transaction, CreateSql);
    }
}
