// <copyright file="ArcadeChallengeMigrationTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests.Migrations;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;
using Baffleword.Data.Migrations;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public sealed class ArcadeChallengeMigrationTests
{
    [Fact]
    public async Task UpgradeKeepsPreviousScoresAndTracksOnlyTheSelectedWeek()
    {
        using var file = new TempDatabase();
        using (BafflewordDatabase old = file.CreateDatabase([.. SchemaMigrations.Create(NullLogger.Instance).Take(9)]))
        {
            await old.InitializeAsync();
        }

        file.Execute("""
            INSERT INTO ArcadeIntroCards(CardId, SeenAt) VALUES('gold', '2026-11-01');
            INSERT INTO ArcadeRuns(Mode, Seed, Outcome, Score, StartedAt, FinishedAt)
            VALUES('Endless', '0000000000000', 'TimeUp', 10900, '2026-11-01T12:00:00.0000000Z', '2026-11-01T12:02:00.0000000Z');
            """);
        using BafflewordDatabase db = file.CreateDatabase();
        await db.InitializeAsync();
        var journal = new ArcadeIntroCardRepository(db);
        await journal.MarkSeenAsync("sphinx", DateTime.UtcNow);
        await journal.ResetAsync();
        (await journal.LoadSeenAsync()).Should().BeEmpty();
        (await journal.LoadDiscoveriesAsync()).Should().BeEquivalentTo("gold", "sphinx");
        var repository = new ArcadeProgressRepository(db, NullLogger<ArcadeProgressRepository>.Instance);
        (await repository.GetBestsAsync()).EndlessBestScore.Should().Be(10900);
        var record = new ArcadeRunRecord
        {
            Mode = ArcadeMode.WeeklyGauntlet,
            WorldId = "weekly-2026-11-23",
            Seed = new BoardSeed(1),
            Outcome = ArcadeRunOutcome.WorldCleared,
            Score = 15000,
            StartedAtUtc = DateTime.UtcNow.AddMinutes(-3),
            FinishedAtUtc = DateTime.UtcNow,
        };
        await repository.RecordRunAsync(record);
        await repository.RecordRunAsync(record with { Score = 22000, WorldId = "weekly-2026-11-16" });
        await repository.RecordRunAsync(record with { Score = 12000, Outcome = ArcadeRunOutcome.Quit });
        (await repository.GetWeeklyScoresAsync(record.WorldId)).Select(r => r.Score).Should().Equal(15000);
    }
}
