// <copyright file="ArcadeChallengeTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;
using Xunit;

public sealed class ArcadeChallengeTests
{
    [Fact]
    public void WeeklyCourseKeepsItsSeedUntilMondayIncludingAcrossTheNewYear()
    {
        ArcadeChallenge a = ArcadeChallenge.Weekly(ArcadeCatalog.Default, new DateOnly(2026, 12, 28));
        ArcadeChallenge b = ArcadeChallenge.Weekly(ArcadeCatalog.Default, new DateOnly(2027, 1, 3));
        ArcadeChallenge c = ArcadeChallenge.Weekly(ArcadeCatalog.Default, new DateOnly(2027, 1, 4));
        a.Seed.Should().Be(b.Seed);
        a.World.Levels.Should().BeEquivalentTo(b.World.Levels);
        a.World.Id.Should().Be("weekly-2026-12-28");
        c.Seed.Should().NotBe(a.Seed);
        a.World.Levels.Select(l => l.Number).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void BossRushIncludesOnlyPreviouslyClearedWorlds()
    {
        var seed = new BoardSeed(42);
        WorldProgress fresh = WorldProgress.AllReached(ArcadeCatalog.Default.Worlds);
        ArcadeChallenge.Rush(fresh, seed).Should().BeNull();
        var cleared = new WorldProgress([.. fresh.Worlds.Select((w, i) => w with { LevelsCleared = i < 2 ? 11 : 0 })]);
        ArcadeChallenge? rush = ArcadeChallenge.Rush(cleared, seed);
        rush.Should().NotBeNull();
        rush!.World.Levels.Select(l => l.Boss!.Id).Should().Equal("mole-king", "ice-dragon");
        rush.Scenes.Select(world => world.Id).Should().Equal("meadow", "glacier");
    }
}
