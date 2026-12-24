// <copyright file="ArcadeTimerTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>
/// The arcade clock drains by its drain rate, half as fast while slowed (the catalog's tuning) and not at all
/// while frozen (effects run on real play time, and a slow waits out a freeze), time added stays from zero to the
/// clock's maximum, and the play time it counts stops when it runs out.
/// </summary>
public sealed class ArcadeTimerTests
{
    [Fact]
    public void TheClock_DrainsByRealPlayTime_TimesItsDrainRate()
    {
        var timer = new ArcadeTimer(TimeSpan.FromSeconds(60));

        timer.Advance(TimeSpan.FromSeconds(10));
        timer.Remaining.Should().Be(TimeSpan.FromSeconds(50));

        timer.DrainRate = 1.5;
        timer.Advance(TimeSpan.FromSeconds(10)).Should().Be(TimeSpan.FromSeconds(15));
        timer.Remaining.Should().Be(TimeSpan.FromSeconds(35));
        timer.Elapsed.Should().Be(TimeSpan.FromSeconds(20));
        timer.IsOut.Should().BeFalse();

        timer.Advance(TimeSpan.FromSeconds(60)).Should().Be(TimeSpan.FromSeconds(35), "the clock never goes below zero");
        timer.IsOut.Should().BeTrue();
        timer.Elapsed.Should().Be(TimeSpan.FromSeconds(20) + TimeSpan.FromTicks(233_333_334), "the 35 s left lasted 23.3 s at 1.5 times, rounded up to the tick");
    }

    [Fact]
    public void AClockThatRunsOut_StopsCountingPlayTime_ThroughAFreezeAndASlow()
    {
        var timer = new ArcadeTimer(TimeSpan.FromSeconds(10));
        timer.Freeze(TimeSpan.FromSeconds(2));
        timer.Slow(TimeSpan.FromSeconds(4));

        // 2 s frozen with the slow waiting, 4 s slowed (2 s drained), then the 8 s left at full speed: out 14 s in.
        timer.Advance(TimeSpan.FromMinutes(1)).Should().Be(TimeSpan.FromSeconds(10));

        timer.Elapsed.Should().Be(TimeSpan.FromSeconds(14));
        timer.Advance(TimeSpan.FromSeconds(5)).Should().Be(TimeSpan.Zero, "an empty clock drains nothing more");
        timer.Elapsed.Should().Be(TimeSpan.FromSeconds(14));
    }

    [Fact]
    public void AClockThatRunsOutWhileSlowed_CountsTheSlowedTime()
    {
        var timer = new ArcadeTimer(TimeSpan.FromSeconds(3));
        timer.Slow(TimeSpan.FromSeconds(15));

        timer.Advance(TimeSpan.FromSeconds(10));

        timer.Elapsed.Should().Be(TimeSpan.FromSeconds(6), "3 s at half speed last 6 s");
    }

    [Fact]
    public void TheSlowedRate_IsTheCatalogsTuning_UnlessTheClockIsGivenItsOwn()
    {
        new ArcadeTimer(TimeSpan.FromSeconds(60)).SlowedRate.Should().Be(ArcadeCatalog.Default.Tuning.SlowedClockRate).And.Be(0.5);
        var quarter = new ArcadeTimer(TimeSpan.FromSeconds(60), slowedRate: 0.25);
        quarter.Slow(TimeSpan.FromSeconds(8));

        quarter.Advance(TimeSpan.FromSeconds(8)).Should().Be(TimeSpan.FromSeconds(2));
        FluentActions.Invoking(() => new ArcadeTimer(TimeSpan.FromSeconds(60), slowedRate: 1.0)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ArcadeTimer(TimeSpan.FromSeconds(60), slowedRate: 0)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Slowed_TheClockDrainsAtHalfSpeed_ForTheSlowsRealTime()
    {
        var timer = new ArcadeTimer(TimeSpan.FromSeconds(60));
        timer.Slow(TimeSpan.FromSeconds(15));

        timer.IsSlowed.Should().BeTrue();
        timer.Advance(TimeSpan.FromSeconds(20)).Should().Be(TimeSpan.FromSeconds((15 * 0.5) + 5));
        timer.IsSlowed.Should().BeFalse();
        timer.SlowRemaining.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Frozen_TheClockStops_AndASlowWaitsOutTheFreeze()
    {
        var timer = new ArcadeTimer(TimeSpan.FromSeconds(60));
        timer.Slow(TimeSpan.FromSeconds(15));
        timer.Freeze(TimeSpan.FromSeconds(10));

        timer.IsFrozen.Should().BeTrue();
        timer.IsSlowed.Should().BeFalse("a frozen clock isn't slowed");

        timer.Advance(TimeSpan.FromSeconds(4)).Should().Be(TimeSpan.Zero);
        (timer.FreezeRemaining, timer.SlowRemaining).Should().Be((TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(15)), "the slow's time doesn't run while frozen");

        // The 6 s of the freeze left, then 14 s of the slow at half speed.
        timer.Advance(TimeSpan.FromSeconds(20)).Should().Be(TimeSpan.FromSeconds(14 * 0.5));
        timer.IsFrozen.Should().BeFalse();
        timer.IsSlowed.Should().BeTrue();
        timer.SlowRemaining.Should().Be(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void AnEffectAgain_KeepsTheLongerTime()
    {
        var timer = new ArcadeTimer(TimeSpan.FromSeconds(60));
        timer.Freeze(TimeSpan.FromSeconds(10));
        timer.Advance(TimeSpan.FromSeconds(4));

        timer.Freeze(TimeSpan.FromSeconds(3));
        timer.FreezeRemaining.Should().Be(TimeSpan.FromSeconds(6));
        timer.Freeze(TimeSpan.FromSeconds(10));
        timer.FreezeRemaining.Should().Be(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void AddedTime_StaysFromZeroToTheMaximum()
    {
        var timer = new ArcadeTimer(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(90));

        timer.Add(TimeSpan.FromSeconds(20)).Should().Be(TimeSpan.FromSeconds(20));
        timer.Add(TimeSpan.FromSeconds(20)).Should().Be(TimeSpan.FromSeconds(10), "the clock holds 90 s at most");
        timer.Remaining.Should().Be(TimeSpan.FromSeconds(90));
        timer.Add(TimeSpan.FromSeconds(-100)).Should().Be(TimeSpan.FromSeconds(-90), "taking time never goes below zero");
        timer.IsOut.Should().BeTrue();
    }

    [Fact]
    public void BadClocks_AreRefused()
    {
        FluentActions.Invoking(() => new ArcadeTimer(TimeSpan.Zero)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ArcadeTimer(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(30))).Should().Throw<ArgumentOutOfRangeException>();
        var timer = new ArcadeTimer(TimeSpan.FromSeconds(60));
        FluentActions.Invoking(() => timer.DrainRate = -1).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => timer.Advance(TimeSpan.FromSeconds(-1))).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => timer.Slow(TimeSpan.Zero)).Should().Throw<ArgumentOutOfRangeException>();
    }
}
