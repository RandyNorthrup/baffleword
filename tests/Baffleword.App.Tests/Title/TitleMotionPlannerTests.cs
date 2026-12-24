// <copyright file="TitleMotionPlannerTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Title;

using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.Title;
using Xunit;

/// <summary>
/// A prop's hint is a small, damped motion that starts and ends exactly at rest; under reduced motion nothing
/// moves and a glow fades in and out instead.
/// </summary>
public sealed class TitleMotionPlannerTests
{
    public static TheoryData<TitleMotion> Motions => new(Enum.GetValues<TitleMotion>());

    [Theory]
    [MemberData(nameof(Motions))]
    public void EveryMotion_StartsAndEndsAtRest_AndMovesInBetween(TitleMotion motion)
    {
        TimeSpan duration = TitleMotionPlanner.Duration(motion, reducedMotion: false);

        duration.Should().BeGreaterThan(TimeSpan.FromSeconds(0.5)).And.BeLessThanOrEqualTo(TimeSpan.FromSeconds(2));
        TitleMotionPlanner.Sample(motion, TimeSpan.Zero, reducedMotion: false).Should().Be(TitleKeyframe.Rest);
        TitleMotionPlanner.Sample(motion, duration, reducedMotion: false).Should().Be(TitleKeyframe.Rest);
        TitleMotionPlanner.Sample(motion, duration + TimeSpan.FromSeconds(1), reducedMotion: false).Should().Be(TitleKeyframe.Rest);

        List<TitleKeyframe> frames = [.. Frames(motion, duration, reducedMotion: false)];
        frames.Should().Contain(frame => frame.Moves, $"{motion} moves the prop");
        frames.Should().OnlyContain(frame => frame.Glow <= 0, "the glow is for reduced motion only");
    }

    [Theory]
    [MemberData(nameof(Motions))]
    public void EveryMotion_StaysSmall_AndSettlesSmoothlyToRest(TitleMotion motion)
    {
        TimeSpan duration = TitleMotionPlanner.Duration(motion, reducedMotion: false);

        foreach (TitleKeyframe frame in Frames(motion, duration, reducedMotion: false))
        {
            Math.Abs(frame.Angle).Should().BeLessThanOrEqualTo(7, "a nudge, not a spin");
            Math.Abs(frame.OffsetX).Should().BeLessThanOrEqualTo(0.06);
            Math.Abs(frame.OffsetY).Should().BeLessThanOrEqualTo(0.15);
            frame.ScaleX.Should().BeInRange(0.9, 1.1);
            frame.ScaleY.Should().BeInRange(0.9, 1.1);
        }

        TitleKeyframe last = TitleMotionPlanner.Sample(motion, duration - TimeSpan.FromMilliseconds(5), reducedMotion: false);
        Math.Abs(last.Angle).Should().BeLessThan(0.2, "it fades to rest instead of snapping");
        Math.Abs(last.OffsetX).Should().BeLessThan(0.002);
        Math.Abs(last.OffsetY).Should().BeLessThan(0.002);
    }

    [Theory]
    [MemberData(nameof(Motions))]
    public void UnderReducedMotion_NothingMoves_AndAGlowFadesInAndOut(TitleMotion motion)
    {
        TimeSpan duration = TitleMotionPlanner.Duration(motion, reducedMotion: true);

        List<TitleKeyframe> frames = [.. Frames(motion, duration, reducedMotion: true)];

        frames.Should().OnlyContain(frame => !frame.Moves);
        frames.Max(frame => frame.Glow).Should().BeGreaterThan(0.95);
        TitleMotionPlanner.Sample(motion, TimeSpan.Zero, reducedMotion: true).Glow.Should().Be(0);
        TitleMotionPlanner.Sample(motion, duration, reducedMotion: true).Should().Be(TitleKeyframe.Rest);
    }

    [Fact]
    public void TheMotions_DifferAsTheirWorldsDo()
    {
        TimeSpan moment = TimeSpan.FromSeconds(0.2);

        TitleMotionPlanner.Sample(TitleMotion.Sway, moment, false).Angle.Should().NotBe(0, "flowers sway");
        TitleMotionPlanner.Sample(TitleMotion.Shake, TimeSpan.FromSeconds(0.05), false).OffsetX.Should().BeGreaterThan(0, "a snow globe is shaken");
        TitleMotionPlanner.Sample(TitleMotion.Hop, moment, false).OffsetY.Should().BeLessThan(0, "a hop goes up");
        TitleMotionPlanner.Sample(TitleMotion.Pulse, TimeSpan.FromSeconds(0.25), false).ScaleX.Should().BeGreaterThan(1.04, "a pulse swells");
    }

    private static IEnumerable<TitleKeyframe> Frames(TitleMotion motion, TimeSpan duration, bool reducedMotion)
    {
        for (double t = 0; t <= duration.TotalSeconds; t += 1 / 120.0)
        {
            yield return TitleMotionPlanner.Sample(motion, TimeSpan.FromSeconds(t), reducedMotion);
        }
    }
}
