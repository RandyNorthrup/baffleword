// <copyright file="ArcadeAchievementMigrationTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests.Migrations;

using AwesomeAssertions;
using Baffleword.Core.Services;
using Baffleword.Data.Migrations;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public sealed class ArcadeAchievementMigrationTests
{
    [Fact]
    public async Task UpgradeRestoresCountersAndUnlocksOnceAcrossRestarts()
    {
        using var file = new TempDatabase();
        using (BafflewordDatabase previous = file.CreateDatabase([.. SchemaMigrations.Create(NullLogger.Instance).Take(7)]))
        {
            await previous.InitializeAsync();
        }

        file.Execute("""
            WITH RECURSIVE numbers(n) AS (VALUES(1) UNION ALL SELECT n + 1 FROM numbers WHERE n < 11)
            INSERT INTO ArcadeLevels(WorldId, Level, BestStars, Plays, Clears, UpdatedAt)
            SELECT 'meadow', n, 3, 2, 2, '2026-01-01' FROM numbers;
            INSERT INTO ArcadeLevels(WorldId, Level, BestStars, Plays, Clears, UpdatedAt)
            VALUES ('glacier', 2, 0, 1, 0, '2026-01-01');
            INSERT INTO ArcadeRuns(Mode, Seed, Outcome, Score, BestComboHundredths, Fevers, LettersUsed, PlaySeconds, StartedAt, FinishedAt)
            VALUES ('Endless', '42', 'TimeUp', 120000, 250, 5, 'ZXQJ', 310, '2026-01-01', '2026-01-01');
            """);
        for (int start = 0; start < 2; start++)
        {
            using BafflewordDatabase database = file.CreateDatabase();
            await database.InitializeAsync();
            var service = new AchievementService(NullLogger<AchievementService>.Instance, new AchievementStateStore(database));
            await service.LoadAsync();
            service.GetCounterValue("arcade.levels-cleared").Should().Be(22);
            service.GetCounterValue("arcade.highest-level").Should().Be(13);
            service.GetCounterValue("combo.best-multiplier-tenths").Should().Be(25);
            service.GetCounterValue("fever.five-fever-runs").Should().Be(1);
            service.GetCounterValue("score.rare-letter-runs").Should().Be(1);
            service.GetCounterValue("endless.best-score").Should().Be(120000);
            service.GetCounterValue("endless.best-survival-minutes").Should().Be(5);
            service.GetAllAchievements().Single(a => a.Key == "meadow.mastery").IsUnlocked.Should().BeTrue();
            service.GetAllAchievements().Single(a => a.Key == "glacier.mastery").IsUnlocked.Should().BeFalse();
        }
    }
}
