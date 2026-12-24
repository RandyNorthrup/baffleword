// <copyright file="ClockAndJuiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using Xunit;

public sealed class ClockAndJuiceTests
{
    [Fact]
    public void Clock_ConsumesExactFixedSteps_AndCarriesTheRemainder()
    {
        var clock = new FxClock();

        clock.Accumulate(1.0 / 60.0).Should().Be(1);
        clock.Accumulate(0.5 / 60.0).Should().Be(0);
        clock.Alpha.Should().BeApproximately(0.5f, 1e-4f);
        clock.Accumulate(0.5 / 60.0).Should().Be(1);
        clock.Accumulate(3.0 / 60.0).Should().Be(3);
    }

    [Fact]
    public void Clock_DropsBacklogBeyondTheCatchUpLimit()
    {
        var clock = new FxClock();

        clock.Accumulate(2.0).Should().Be(FxClock.MaxStepsPerFrame);
        clock.Accumulate(0).Should().Be(0);
        clock.Accumulate(double.NaN).Should().Be(0);
        clock.Alpha.Should().Be(0f);
    }

    [Fact]
    public void Clock_TimeScale_SlowsWorldTime_ButNotTheStepCount()
    {
        var clock = new FxClock { TimeScale = 0.5f };

        for (int i = 0; i < 60; i++)
        {
            clock.CompleteStep(1f);
        }

        clock.StepCount.Should().Be(60);
        clock.WorldTime.Should().BeApproximately(0.5, 1e-5);
        FluentActions.Invoking(() => clock.TimeScale = -1f).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void HitStop_HoldsThenEasesBackToRealTime()
    {
        var hitStop = new HitStop();
        hitStop.Trigger(0.05f, 0.1f, 0.1f);

        hitStop.Step(FxClock.FixedDelta).Should().Be(0.1f);
        hitStop.IsActive.Should().BeTrue();
        for (int i = 0; i < 12; i++)
        {
            hitStop.Step(FxClock.FixedDelta);
        }

        hitStop.Step(FxClock.FixedDelta).Should().Be(1f);
        hitStop.IsActive.Should().BeFalse();
    }

    [Fact]
    public void HitStop_WhenDisabled_NeverChangesTime()
    {
        var hitStop = new HitStop { IsEnabled = false };
        hitStop.Trigger(1f, 0.1f, 1f);

        hitStop.Step(FxClock.FixedDelta).Should().Be(1f);
        hitStop.IsActive.Should().BeFalse();
    }

    [Fact]
    public void ScreenShake_GrowsWithTraumaSquared_AndDecays()
    {
        var shake = new ScreenShake { MaxOffset = 10f };
        shake.AddTrauma(0.5f);
        float weak = Peak(shake);
        shake.Reset();
        shake.AddTrauma(1f);
        float strong = Peak(shake);

        strong.Should().BeGreaterThan(weak * 3f, "offset scales with trauma squared");
        shake.Update(0.25f);
        shake.Trauma.Should().BeApproximately(1f - (0.25f * shake.DecayPerSecond), 1e-5f);
        shake.Update(10f);
        shake.Sample(0.3).IsZero.Should().BeTrue();
    }

    [Fact]
    public void ScreenShake_WhenDisabled_IgnoresTrauma()
    {
        var shake = new ScreenShake { IsEnabled = false };
        shake.AddTrauma(1f);

        shake.Trauma.Should().Be(0f);
        shake.Sample(0.25).IsZero.Should().BeTrue();
    }

    [Fact]
    public void SquashStretch_PreservesVolume_AndSettles()
    {
        var squash = default(SquashStretch);
        squash.Kick(4f);
        squash.Step(0.03f);

        squash.ScaleX.Should().BeGreaterThan(1f);
        (squash.ScaleX * squash.ScaleY).Should().BeApproximately(1f, 1e-5f);
        for (int i = 0; i < 120; i++)
        {
            squash.Step(FxClock.FixedDelta);
        }

        squash.IsSettled.Should().BeTrue();
    }

    [Fact]
    public void Random_IsSeededAndInRange()
    {
        var a = new FxRandom(5u);
        var b = new FxRandom(5u);
        var zero = new FxRandom(0u);

        Enumerable.Range(0, 100).Select(_ => a.NextBits()).Should().Equal(Enumerable.Range(0, 100).Select(_ => b.NextBits()));
        zero.State.Should().NotBe(0u, "a zero seed would lock xorshift at zero");
        for (int i = 0; i < 1000; i++)
        {
            a.NextUnit().Should().BeInRange(0f, 1f);
            a.Range(2f, 3f).Should().BeInRange(2f, 3f);
            a.NextIndex(7).Should().BeInRange(0, 6);
        }
    }

    private static float Peak(ScreenShake shake)
    {
        float peak = 0f;
        for (int i = 0; i < 200; i++)
        {
            ShakeSample sample = shake.Sample(i / 200.0);
            peak = Math.Max(peak, Math.Max(Math.Abs(sample.OffsetX), Math.Abs(sample.OffsetY)));
        }

        return peak;
    }
}
