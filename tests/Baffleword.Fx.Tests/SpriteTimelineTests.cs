// <copyright file="SpriteTimelineTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// The sprite timeline. The real gold_burst plays its 16 frames at 20 fps and holds the last; the real
/// gold_shimmer plays once and holds its idle frame for 1.5 s, over and over; frames last their own durations; a segment,
/// a range and an intro into a looping segment play as named; an impact comes as its frame starts and a release as its
/// frame ends, and coin_collect's release marker is crossed once; and under reduced motion a loop holds a still frame
/// while a one-shot crossfades from its first frame to its last.
/// </summary>
public sealed class SpriteTimelineTests
{
    private const string Base = """ "image": "a.png", "frame_width": 64, "frame_height": 64, "columns": 4""";

    [Theory]
    [InlineData(0, 0)]
    [InlineData(49, 0)]
    [InlineData(50, 1)]
    [InlineData(375, 7)]
    [InlineData(799, 15)]
    [InlineData(5000, 15)]
    public void GoldBurst_PlaysItsFramesAtItsRate_AndHoldsTheLast(int milliseconds, int frame)
    {
        SpriteTimeline burst = SpriteTimeline.For(ShippedSprites.Manifest(FxSpriteNames.GoldBurst), SpriteClip.Once);

        burst.At(Ms(milliseconds)).Should().Be(SpriteFrame.Of(frame));
        burst.Duration.Should().Be(TimeSpan.FromMilliseconds(800));
        burst.IsFinished(Ms(799)).Should().BeFalse();
        burst.IsFinished(Ms(800)).Should().BeTrue();
    }

    [Fact]
    public void GoldShimmer_PlaysOnce_ThenHoldsItsIdleFrame_OverAndOver()
    {
        SpriteTimeline shimmer = SpriteTimeline.For(ShippedSprites.Manifest(FxSpriteNames.GoldShimmer), SpriteClip.IdleCycle);
        TimeSpan sweep = TimeSpan.FromSeconds(12 / 12.0);

        shimmer.At(TimeSpan.FromMilliseconds(500)).Frame.Should().Be(6);
        shimmer.At(sweep).Frame.Should().Be(11, "frame 12 (counted from 1) is held after the sweep");
        shimmer.At(sweep + TimeSpan.FromMilliseconds(1499)).Frame.Should().Be(11);
        shimmer.At(sweep + TimeSpan.FromMilliseconds(1500)).Frame.Should().Be(0, "the sweep starts over");
        shimmer.Duration.Should().BeCloseTo(sweep + TimeSpan.FromMilliseconds(1500), TimeSpan.FromTicks(10), "twelve frames at 12 fps, then the hold");
        shimmer.IsFinished(TimeSpan.FromHours(1)).Should().BeFalse();
        SpriteClip.For(ShippedSprites.Manifest(FxSpriteNames.GoldShimmer)).Should().Be(SpriteClip.IdleCycle, "it is the sheet's own clip");
    }

    [Fact]
    public void Frames_LastTheirOwnDurations()
    {
        SpriteTimeline timed = SpriteTimeline.For(Parse(""" "frame_count": 4, "fps": 12, "frame_durations_ms": [250, 160, 110, 120] """), SpriteClip.Once);

        timed.At(Ms(249)).Frame.Should().Be(0);
        timed.At(Ms(250)).Frame.Should().Be(1);
        timed.At(Ms(409)).Frame.Should().Be(1);
        timed.At(Ms(410)).Frame.Should().Be(2);
        timed.At(Ms(520)).Frame.Should().Be(3);
        timed.Duration.Should().Be(Ms(640));
    }

    [Fact]
    public void ASegment_ARange_AndAnIntoIntoALoop_PlayAsNamed()
    {
        SpriteSheetManifest inhale = Parse(""" "frame_count": 10, "fps": 10, "segments": { "windup": [1, 5], "hold_loop": [6, 9], "release": [10, 10] } """);
        SpriteTimeline windup = SpriteTimeline.For(inhale, SpriteClip.Play("windup"));
        SpriteTimeline hold = SpriteTimeline.For(inhale, SpriteClip.IntroThenLoop("hold_loop"));
        SpriteTimeline range = SpriteTimeline.For(inhale, SpriteClip.Range(2, 4, reversed: true));

        windup.At(Ms(0)).Frame.Should().Be(0);
        windup.At(Ms(450)).Frame.Should().Be(4);
        windup.At(Ms(9000)).Frame.Should().Be(4, "a segment holds its last frame");
        windup.IsFinished(Ms(500)).Should().BeTrue();

        hold.At(Ms(450)).Frame.Should().Be(4, "the intro is the frames before the loop");
        hold.At(Ms(500)).Frame.Should().Be(5, "then the loop's first frame");
        hold.At(Ms(850)).Frame.Should().Be(8);
        hold.At(Ms(900)).Frame.Should().Be(5, "the loop goes round without the intro");
        hold.IsLooping.Should().BeTrue();

        range.At(Ms(0)).Frame.Should().Be(4);
        range.At(Ms(250)).Frame.Should().Be(2);
        FluentActions.Invoking(() => SpriteTimeline.For(inhale, SpriteClip.Range(8, 10))).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => SpriteTimeline.For(inhale, SpriteClip.Play("roar"))).Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void TheCoinCollect_CrossesItsReleaseMarker_Once()
    {
        SpriteTimeline collect = SpriteTimeline.For(ShippedSprites.Manifest(FxSpriteNames.CoinCollect), SpriteClip.Once);
        TimeSpan release = Ms(7 * 50);

        collect.MarkerTime(SpriteMarkers.Release).Should().Be(release, "the coin is let go as frame 7, its last on the tile, ends: seven frames of 50 ms");
        collect.At(release - Ms(1)).Frame.Should().Be(6, "frame 7 still draws the coin");
        collect.At(release).Frame.Should().Be(7, "from frame 8 on the sheet shows only the sparkle");
        collect.MarkerTime(SpriteMarkers.Impact).Should().BeNull();
        collect.Crossed(null, release - Ms(1)).Should().Be(SpriteMarkers.None);
        collect.Crossed(release - Ms(1), release).Should().Be(SpriteMarkers.Release);
        collect.Crossed(release, release + Ms(400)).Should().Be(SpriteMarkers.None, "a marker is crossed once");
        collect.Crossed(null, Ms(900)).Should().Be(SpriteMarkers.Release);

        // A check a hair before the marker (within a frame boundary's rounding) reaches it, and the next doesn't again.
        TimeSpan hair = release - TimeSpan.FromTicks(5);
        collect.Crossed(release - Ms(1), hair).Should().Be(SpriteMarkers.Release);
        collect.Crossed(hair, release + Ms(16)).Should().Be(SpriteMarkers.None, "the check before already reached it");
    }

    [Fact]
    public void AnImpactComesAsItsFrameStarts_AndAReleaseAsItsFrameEnds()
    {
        SpriteTimeline hit = SpriteTimeline.For(Parse(""" "frame_count": 4, "fps": 10, "impact_frame": 3, "release_frame": 3 """), SpriteClip.Once);
        SpriteTimeline last = SpriteTimeline.For(Parse(""" "frame_count": 4, "fps": 10, "release_frame": 4 """), SpriteClip.Once);

        hit.MarkerTime(SpriteMarkers.Impact).Should().Be(Ms(200), "the hit shows as frame 3 starts");
        hit.MarkerTime(SpriteMarkers.Release).Should().Be(Ms(300), "what frame 3 lets go leaves as it ends");
        hit.Crossed(Ms(199), Ms(200)).Should().Be(SpriteMarkers.Impact);
        hit.Crossed(Ms(200), Ms(299)).Should().Be(SpriteMarkers.None);
        hit.Crossed(Ms(299), Ms(300)).Should().Be(SpriteMarkers.Release);
        last.MarkerTime(SpriteMarkers.Release).Should().Be(Ms(400), "a release on the last frame comes as the clip ends");
        last.Crossed(null, last.Duration).Should().Be(SpriteMarkers.Release);
    }

    [Fact]
    public void AFramesStart_IsWhenTheClipFirstShowsIt()
    {
        SpriteTimeline spin = SpriteTimeline.For(ShippedSprites.Manifest(FxSpriteNames.CoinSpin), SpriteClip.Loop);
        SpriteTimeline windup = SpriteTimeline.For(
            Parse(""" "frame_count": 10, "fps": 10, "segments": { "windup": [1, 5], "hold_loop": [6, 9] } """), SpriteClip.Play("windup"));

        spin.StartOf(0).Should().Be(TimeSpan.Zero);
        spin.StartOf(13).Should().Be(TimeSpan.FromTicks(8_125_000), "frame 14 starts after thirteen frames at 16 fps");
        spin.At(spin.StartOf(13)!.Value).Frame.Should().Be(13);
        windup.StartOf(2).Should().Be(Ms(200));
        windup.StartOf(7).Should().BeNull("the windup never shows the hold loop's frames");
    }

    [Fact]
    public void UnderReducedMotion_ALoopHoldsAStillFrame()
    {
        SpriteTimeline shimmer = SpriteTimeline.For(ShippedSprites.Manifest(FxSpriteNames.GoldShimmer), SpriteClip.IdleCycle, reducedMotion: true);
        SpriteTimeline swirl = SpriteTimeline.For(ShippedSprites.Manifest(FxSpriteNames.WildcardSwirl), SpriteClip.Loop, reducedMotion: true);

        shimmer.At(Ms(0)).Should().Be(SpriteFrame.Of(11), "its idle frame");
        shimmer.At(Ms(777)).Should().Be(SpriteFrame.Of(11));
        swirl.At(Ms(1234)).Should().Be(SpriteFrame.Of(0), "a loop without an idle frame holds its first");
        swirl.Crossed(null, Ms(5000)).Should().Be(SpriteMarkers.None);
    }

    [Fact]
    public void UnderReducedMotion_AOneShotCrossfadesFromItsFirstFrameToItsLast()
    {
        SpriteTimeline reveal = SpriteTimeline.For(ShippedSprites.Manifest(FxSpriteNames.WildcardReveal), SpriteClip.Once, reducedMotion: true);
        SpriteTimeline collect = SpriteTimeline.For(ShippedSprites.Manifest(FxSpriteNames.CoinCollect), SpriteClip.Once, reducedMotion: true);

        reveal.At(Ms(0)).Should().Be(new SpriteFrame(0, 15, 0f));
        reveal.At(Ms(90)).Should().Be(new SpriteFrame(0, 15, 0.5f));
        reveal.At(Ms(180)).Should().Be(SpriteFrame.Of(15));
        reveal.Duration.Should().Be(SpriteTimeline.ReducedMotionCrossfade);
        reveal.IsFinished(Ms(179)).Should().BeFalse();
        reveal.IsFinished(Ms(180)).Should().BeTrue();
        collect.Crossed(null, Ms(179)).Should().Be(SpriteMarkers.None);
        collect.Crossed(Ms(179), Ms(180)).Should().Be(SpriteMarkers.Release, "markers come as the crossfade ends");
    }

    [Fact]
    public void AFasterClip_ShowsEachFrameForItsShareOfTheTime_AndUnderReducedMotionStillHoldsStill()
    {
        // A bomb's fuse burns faster in its last seconds: its loop plays at twice its speed. Reduced motion holds a loop on
        // one frame at any speed.
        SpriteSheetManifest fuse = Parse(""" "frame_count": 4, "fps": 10, "loop": true """);
        SpriteTimeline steady = SpriteTimeline.For(fuse, SpriteClip.Loop);
        SpriteTimeline fast = SpriteTimeline.For(fuse, SpriteClip.Loop.Faster(2));
        SpriteTimeline still = SpriteTimeline.For(fuse, SpriteClip.Loop.Faster(2), reducedMotion: true);

        steady.At(Ms(50)).Frame.Should().Be(0);
        fast.At(Ms(50)).Frame.Should().Be(1, "twice as fast, each frame shows for half its time");
        fast.At(Ms(199)).Frame.Should().Be(3);
        fast.At(Ms(200)).Frame.Should().Be(0, "the loop goes round in half the time");
        (steady.Duration, fast.Duration).Should().Be((Ms(400), Ms(200)));
        still.At(Ms(0)).Should().Be(SpriteFrame.Of(0));
        still.At(Ms(150)).Should().Be(SpriteFrame.Of(0), "under reduced motion the loop holds one frame, at any speed");
        SpriteClip.Loop.Faster(1).Should().Be(SpriteClip.Loop, "the sheet's own speed is the clip's own");
        FluentActions.Invoking(() => SpriteClip.Loop.Faster(0)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AStillSheet_ShowsItsFirstFrame_AndNeverFinishes()
    {
        SpriteTimeline atlas = SpriteTimeline.For(Parse(""" "frame_count": 8, "fps": 0 """), SpriteClip.Once);

        atlas.IsStill.Should().BeTrue();
        atlas.At(Ms(1000)).Should().Be(SpriteFrame.Of(0));
        atlas.IsFinished(TimeSpan.FromHours(1)).Should().BeFalse();
    }

    private static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private static SpriteSheetManifest Parse(string fields) => SpriteSheetManifest.Parse("{" + Base + "," + fields + "}");
}
