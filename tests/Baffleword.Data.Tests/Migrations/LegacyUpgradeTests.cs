// <copyright file="LegacyUpgradeTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests.Migrations;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Data.Migrations;
using Baffleword.Data.Models;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Player databases from earlier releases upgrade in place with no data loss.
/// </summary>
public sealed class LegacyUpgradeTests : IDisposable
{
    private readonly TempDatabase _file = new();

    public void Dispose()
    {
        _file.Dispose();
    }

    [Fact]
    public async Task V157Database_UpgradesWithEveryRowPreservedAndTheDefaultsApplied()
    {
        _file.Execute(LegacyFixtures.V157Schema);
        _file.Execute(LegacyFixtures.V157Rows);
        _file.UserVersion().Should().Be(0, "v1.5.7 never set user_version");
        IReadOnlyList<string> before = ReadV157Data();
        before.Should().HaveCount(14);

        using (BafflewordDatabase database = _file.CreateDatabase())
        {
            await database.InitializeAsync();
        }

        using SqliteConnection connection = _file.Open();
        foreach ((long id, string? playStyle, string? variants, string? seed) in ReadSetupColumns(connection))
        {
            playStyle.Should().Be("Tournament", "existing score {0} takes the PlayStyle default", id);
            variants.Should().Be(string.Empty, "existing score {0} takes the Variants default", id);
            seed.Should().BeNull("existing score {0} was not seeded", id);
        }

        Sql.UserVersion(connection).Should().Be(SchemaMigrations.LatestVersion);
        ReadV157Data().Should().Equal(before, "the upgrade keeps every row and every value");
        Sql.Rows(connection, "SELECT Id, Key FROM Achievements ORDER BY Id")
            .Should().Equal("Id=1|Key=NULL", "Id=4|Key=NULL", "Id=13|Key=NULL");
        Sql.Rows(connection, "SELECT COUNT(*) AS Count FROM AchievementProgress").Should().Equal("Count=0");
    }

    [Fact]
    public async Task V157Database_AfterTheUpgrade_ExistingRepositoryCallsReturnTheOldData()
    {
        _file.Execute(LegacyFixtures.V157Schema);
        _file.Execute(LegacyFixtures.V157Rows);
        using BafflewordDatabase database = _file.CreateDatabase();
        await database.InitializeAsync();
        var highScores = new HighScoreRepository(database, NullLogger<HighScoreRepository>.Instance);
        var achievements = new AchievementRepository(database);
        var settings = new SettingsRepository(database, NullLogger<SettingsRepository>.Instance);
        var statistics = new StatisticsRepository(database);

        IReadOnlyList<HighScoreEntry> standard = await highScores.GetTopAsync("Standard", 10);
        IReadOnlyList<HighScoreRecord> tournamentBig = await highScores.GetTopAsync(HighScoreKey.Tournament(GameMode.BigBoard), 10);
        IReadOnlyList<Achievement> unlocks = await achievements.GetAllAsync();

        standard.Select(entry => entry.Score).Should().Equal(412, 288, 95);
        standard[0].LongestWord.Should().Be("QUIXOTIC");
        standard[2].AchievedAt.Should().Be(new DateTime(2026, 6, 1, 21, 0, 0, DateTimeKind.Utc).AddTicks(1_234_567));
        (await highScores.GetMinimumTopScoreAsync("Standard", 3)).Should().Be(95);
        tournamentBig.Should().ContainSingle().Which.Entry.Score.Should().Be(640);
        unlocks.Select(a => (a.Id, a.IsUnlocked)).Should().Equal((1, true), (4, true), (13, false));
        (await settings.GetAsync("GameMode")).Should().Be("BigBoard");
        (await statistics.GetAsync(StatisticsScope.Legacy))["TotalScore"].Should().Be("9876");
    }

    [Fact]
    public async Task V157Database_StatisticsUpgradeToTheTournamentScope_WithEveryRowPreserved()
    {
        // Schema version 3 keys statistics by setup. Every v1.5.7 row was Tournament play with no variants and an
        // unrecorded board, so each one moves to that scope with its key and value unchanged.
        _file.Execute(LegacyFixtures.V157Schema);
        _file.Execute(LegacyFixtures.V157Rows);
        IReadOnlyList<string> before;
        using (SqliteConnection connection = _file.Open())
        {
            before = Sql.Rows(connection, "SELECT Key, Value FROM Statistics ORDER BY Key");
        }

        using BafflewordDatabase database = _file.CreateDatabase();
        await database.InitializeAsync();

        using SqliteConnection upgraded = _file.Open();
        Sql.UserVersion(upgraded).Should().Be(SchemaMigrations.LatestVersion);
        Sql.ColumnNames(upgraded, "Statistics").Should().Equal("PlayStyle", "GameMode", "Variants", "Key", "Value");
        Sql.Rows(upgraded, "SELECT Key, Value FROM Statistics ORDER BY Key").Should().Equal(before, "every statistics row is kept");
        Sql.Rows(upgraded, "SELECT PlayStyle, GameMode, Variants, COUNT(*) AS Count FROM Statistics GROUP BY PlayStyle, GameMode, Variants")
            .Should().Equal("PlayStyle=Tournament|GameMode=|Variants=|Count=3");

        var service = new StatisticsService(new StatisticsRepository(database), NullLogger<StatisticsService>.Instance);
        GameStatistics tournament = await service.GetStatisticsAsync(PlayStyle.Tournament, board: null);
        tournament.TotalRoundsPlayed.Should().Be(42, "the upgraded rows count as Tournament");
        tournament.TotalScore.Should().Be(9876);
        tournament.LongestWordEver.Should().Be("INTERLOPERS");
        (await service.GetStatisticsAsync(PlayStyle.Casual, board: null)).TotalRoundsPlayed.Should().Be(0);
    }

    [Fact]
    public async Task V157Database_AfterTheUpgrade_AnUnrankedRoundLeavesTheTournamentStatisticsAlone()
    {
        _file.Execute(LegacyFixtures.V157Schema);
        _file.Execute(LegacyFixtures.V157Rows);
        using BafflewordDatabase database = _file.CreateDatabase();
        await database.InitializeAsync();
        var service = new StatisticsService(new StatisticsRepository(database), NullLogger<StatisticsService>.Instance);
        var casual = new GameRound(TwoByTwo(), GameSetup.Casual(GameMode.Standard));
        casual.AddWordResult(new WordResult("STAR", WordStatus.Valid, 1));
        casual.State = GameRoundState.Ended;

        await service.UpdateStatisticsAsync(casual);

        GameStatistics tournament = await service.GetStatisticsAsync(PlayStyle.Tournament, board: null);
        tournament.TotalRoundsPlayed.Should().Be(42);
        tournament.TotalScore.Should().Be(9876);
        (await service.GetStatisticsAsync(PlayStyle.Casual, board: null)).TotalRoundsPlayed.Should().Be(1);
        (await service.GetStatisticsAsync()).TotalRoundsPlayed.Should().Be(43, "every style together still counts the Casual round");
    }

    [Fact]
    public async Task PreV15Database_WithoutGameMode_UpgradesWithEveryRowPreserved()
    {
        _file.Execute(LegacyFixtures.V102Schema);
        _file.Execute(LegacyFixtures.V102Rows);
        IReadOnlyList<string> scoresBefore;
        using (SqliteConnection connection = _file.Open())
        {
            Sql.ColumnNames(connection, "HighScores").Should().NotContain("GameMode");
            scoresBefore = Sql.Rows(
                connection,
                "SELECT Id, Score, WordsFound, LongestWord, CompletionPercentage, TimerDurationSeconds, AchievedAt FROM HighScores ORDER BY Id");
        }

        using (BafflewordDatabase database = _file.CreateDatabase())
        {
            await database.InitializeAsync();
        }

        using SqliteConnection upgraded = _file.Open();
        Sql.UserVersion(upgraded).Should().Be(SchemaMigrations.LatestVersion);
        Sql.Rows(
                upgraded,
                "SELECT Id, Score, WordsFound, LongestWord, CompletionPercentage, TimerDurationSeconds, AchievedAt FROM HighScores ORDER BY Id")
            .Should().Equal(scoresBefore);
        Sql.Rows(upgraded, "SELECT Id, GameMode, PlayStyle, Variants, Seed FROM HighScores ORDER BY Id").Should().Equal(
            "Id=1|GameMode=Standard|PlayStyle=Tournament|Variants=|Seed=NULL",
            "Id=2|GameMode=Standard|PlayStyle=Tournament|Variants=|Seed=NULL");
        Sql.IndexColumns(upgraded, "IX_HighScores_Score").Should().Equal(["GameMode", "Score DESC"], "the old timer-duration index is rebuilt");
        Sql.Rows(upgraded, "SELECT Key, Value FROM Settings").Should().Equal("Key=Theme|Value=Light");
    }

    private static GameBoard TwoByTwo() => new(
    [
        [new BoardCell("S", 0, 0), new BoardCell("T", 0, 1)],
        [new BoardCell("R", 1, 0), new BoardCell("A", 1, 1)],
    ]);

    private static List<(long Id, string? PlayStyle, string? Variants, string? Seed)> ReadSetupColumns(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT Id, PlayStyle, Variants, Seed FROM HighScores ORDER BY Id";

        var rows = new List<(long Id, string? PlayStyle, string? Variants, string? Seed)>();
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add((
                reader.GetInt64(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        rows.Should().HaveCount(5, "the fixture has five scores");
        return rows;
    }

    private List<string> ReadV157Data()
    {
        using SqliteConnection connection = _file.Open();
        return [.. LegacyFixtures.V157DataQueries.SelectMany(query => Sql.Rows(connection, query))];
    }
}
