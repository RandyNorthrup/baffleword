// <copyright file="AchievementStateStoreTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The achievement service on a real SQLite file through <see cref="AchievementStateStore"/>: a
/// v1.5.7 player's unlocks migrate to keys with their dates, and counters persist across sessions.
/// </summary>
public sealed class AchievementStateStoreTests : IDisposable
{
    private readonly TempDatabase _file = new();

    public void Dispose()
    {
        _file.Dispose();
    }

    [Fact]
    public async Task V157Player_UnlocksMigrateToKeys_AndTheRoundCountSeedsProgress()
    {
        _file.Execute(LegacyFixtures.V157Schema);
        _file.Execute(LegacyFixtures.V157Rows);

        using BafflewordDatabase database = _file.CreateDatabase();
        await database.InitializeAsync();
        AchievementService sut = CreateService(database);

        await sut.LoadAsync();

        using (SqliteConnection connection = _file.Open())
        {
            Sql.Rows(connection, "SELECT Id, Key, IsUnlocked, UnlockedAt FROM Achievements ORDER BY Id").Should().Equal(
                "Id=1|Key=core.first-words|IsUnlocked=1|UnlockedAt=2026-05-30T19:44:41.0000000Z",
                "Id=4|Key=core.centurion|IsUnlocked=1|UnlockedAt=2026-05-30T19:44:41.0000000Z",
                "Id=13|Key=core.marathon|IsUnlocked=0|UnlockedAt=NULL");
            Sql.Rows(connection, "SELECT Id, Counter FROM AchievementProgress ORDER BY Id")
                .Should().Equal("Id=core.rounds-played|Counter=42", "Id=core.words-found|Counter=0");
        }

        Achievement firstWords = sut.GetAllAchievements().Single(a => a.Id == 1);
        firstWords.IsUnlocked.Should().BeTrue();
        firstWords.UnlockedAt.Should().Be(new DateTime(2026, 5, 30, 19, 44, 41, DateTimeKind.Utc));
        sut.GetProgress(sut.GetAllAchievements().Single(a => a.Key == "core.marathon")).Should().Be(new AchievementProgress(42, 100));
    }

    [Fact]
    public async Task CountersAndUnlocks_SurviveARestart()
    {
        using BafflewordDatabase database = _file.CreateDatabase();
        await database.InitializeAsync();

        AchievementService first = CreateService(database, FeatureAvailability.All);
        first.CheckAchievements(Round(), new GameStatistics { TotalRoundsPlayed = 10, TotalWordsFound = 120 })
            .Select(a => a.Key).Should().Contain(["core.first-words", "core.dedicated"]);
        first.RecordEvent("bombs.defused", 9).Should().BeEmpty();
        await first.FlushAsync();

        AchievementService second = CreateService(database, FeatureAvailability.All);
        await second.LoadAsync();
        second.RecordEvent("bombs.defused").Select(a => a.Key).Should().Equal("bombs.squad.bronze");
        second.CheckAchievements(Round(), new GameStatistics { TotalRoundsPlayed = 11, TotalWordsFound = 121 })
            .Select(a => a.Key).Should().NotContain(["core.first-words", "core.dedicated"]);
        await second.FlushAsync();

        using SqliteConnection connection = _file.Open();
        Sql.Rows(connection, "SELECT Id, Counter FROM AchievementProgress ORDER BY Id").Should().Equal(
            "Id=bombs.defused|Counter=10",
            "Id=core.rounds-played|Counter=11",
            "Id=core.words-found|Counter=121");
        Sql.Rows(connection, "SELECT COUNT(*) AS Count FROM Achievements WHERE Key IS NULL").Should().Equal("Count=0");
    }

    private static AchievementService CreateService(BafflewordDatabase database, IFeatureAvailability? features = null) =>
        new(
            NullLogger<AchievementService>.Instance,
            new AchievementStateStore(database),
            features,
            new StatisticsService(new StatisticsRepository(database), NullLogger<StatisticsService>.Instance));

    private static GameRound Round()
    {
        BoardCell[][] cells = [.. Enumerable.Range(0, 4).Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell("A", r, c)).ToArray())];
        var round = new GameRound(new GameBoard(cells), TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 1, TimeSpan.FromSeconds(30)));
        return round;
    }
}
