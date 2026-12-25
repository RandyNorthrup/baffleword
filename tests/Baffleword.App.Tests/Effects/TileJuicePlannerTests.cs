// <copyright file="TileJuicePlannerTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Effects;

using System.Collections.Immutable;
using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// The motion of the real board tiles: accepted words hop in a staggered wave, rejected words shake their heads in
/// step with the engine's red outline, and reduced motion moves nothing at all.
/// </summary>
public sealed class TileJuicePlannerTests
{
    private const float TileSize = 72f;

    private static readonly FxBoardLayout _layout = FxBoardLayout.Grid(8f, 8f, 4, 4, TileSize, 8f);

    [Fact]
    public void AcceptedWord_HopsEveryTile_InWordOrder_WithTheBurstStagger()
    {
        ImmutableArray<TileJuice> plan = TileJuicePlanner.Plan(Accepted(5, 1, 2, 3), _layout, reducedMotion: false);

        plan.Select(j => j.TileIndex).Should().Equal(5, 1, 2, 3);
        plan.Should().OnlyContain(j => j.Kind == TileJuiceKind.Pop);
        double stagger = ClassicPresets.WordBurst.Overlay.Stagger;
        plan.Select(j => j.Delay.TotalSeconds).Should().Equal(
            new[] { 0, stagger, 2 * stagger, 3 * stagger },
            (a, b) => Math.Abs(a - b) < 1e-9);
        plan.Should().OnlyContain(j => RestsAtBothEnds(j.Keyframes));
        plan.Should().OnlyContain(j => j.Keyframes.All(k => Math.Abs(k.OffsetX) < 1e-12), "a hop only scales");
    }

    [Fact]
    public void AcceptedWord_LongerWords_HopHigher()
    {
        static double Peak(int length) => TileJuicePlanner.Plan(Accepted([.. Enumerable.Range(0, length)]), _layout, reducedMotion: false)[0]
            .Keyframes.Max(k => k.ScaleY);

        Peak(8).Should().BeGreaterThan(Peak(3));
        Peak(3).Should().BeGreaterThan(1.0);
    }

    [Fact]
    public void RejectedWord_ShakesEveryTile_WithTheEnginesWiggleCurve()
    {
        ImmutableArray<TileJuice> plan = TileJuicePlanner.Plan(Rejected(12, 13, 14), _layout, reducedMotion: false);

        plan.Select(j => j.TileIndex).Should().Equal(12, 13, 14);
        FxOverlaySpec spec = ClassicPresets.InvalidShake.Overlay;
        foreach (TileJuice juice in plan)
        {
            juice.Kind.Should().Be(TileJuiceKind.HeadShake);
            juice.Delay.Should().Be(TimeSpan.Zero, "the whole word shakes at once, like its outline");
            juice.Duration.TotalSeconds.Should().BeApproximately(spec.Duration, 1e-6);
            juice.Keyframes.Should().HaveCount(TileJuicePlanner.HeadShakeSamples + 1);
            RestsAtBothEnds(juice.Keyframes).Should().BeTrue();
            double peak = juice.Keyframes.Max(k => Math.Abs(k.OffsetX));
            peak.Should().BeGreaterThan(0.5 * spec.Amplitude * TileSize).And.BeLessThanOrEqualTo(spec.Amplitude * TileSize);
        }
    }

    [Fact]
    public void HeadShake_MatchesTheEngineOutline_AtEveryPointInTime()
    {
        // The engine draws the red outline offset by its wiggle; the real tile must be at the same offset.
        FxRect tile = _layout.Tiles[6];
        using var engine = new FxEngine(new FxEngineOptions { WarmupOnFirstFrame = false });
        engine.Apply(new WordRejectedCommand([tile]));
        double amplitude = ClassicPresets.InvalidShake.Overlay.Amplitude * TileSize;
        for (int step = 1; step <= 24; step++)
        {
            engine.Step();
            double progress = step * FxClock.FixedDelta / ClassicPresets.InvalidShake.Overlay.Duration;
            double expected = Math.Abs(TileJuicePlanner.HeadShakeOffset(progress, amplitude));
            engine.CurrentWiggle.Should().BeApproximately((float)expected, 0.05f, $"step {step}");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReducedMotion_MovesNothing(bool accepted)
    {
        FxCommand command = accepted ? Accepted(0, 1, 2, 3, 7, 6, 5) : Rejected(0, 1, 2);

        TileJuicePlanner.Plan(command, _layout, reducedMotion: true).Should().BeEmpty();
        TileJuicePlanner.Plan(command, _layout, reducedMotion: false).Should().NotBeEmpty("control: the same word moves tiles with motion on");
    }

    [Fact]
    public void OtherCommands_AndUnknownTiles_MoveNothing()
    {
        TileJuicePlanner.Plan(new TileSelectedCommand(_layout.Tiles[0]), _layout, reducedMotion: false).Should().BeEmpty();
        TileJuicePlanner.Plan(Rejected(0), FxBoardLayout.Empty, reducedMotion: false).Should().BeEmpty();
        TileJuicePlanner.Plan(new WordRejectedCommand([new FxRect(900f, 900f, TileSize, TileSize)]), _layout, reducedMotion: false).Should().BeEmpty();
    }

    [Fact]
    public void Sample_RestsOutsideTheMotion_AndHitsEveryKeyframe()
    {
        TileJuice hop = TileJuicePlanner.Plan(Accepted(0, 1, 2, 3, 7, 6, 5), _layout, reducedMotion: false)[2];
        var rest = new TileJuiceKeyframe(0, 1, 1, 0);

        TileJuicePlanner.Sample(hop, TimeSpan.Zero).Should().Be(rest, "the third tile waits for its stagger");
        TileJuicePlanner.Sample(hop, hop.Delay + hop.Duration + TimeSpan.FromMilliseconds(5)).Should().Be(rest with { Cue = 1 });
        foreach (TileJuiceKeyframe keyframe in hop.Keyframes.Skip(1).SkipLast(1))
        {
            TileJuiceKeyframe sampled = TileJuicePlanner.Sample(hop, hop.Delay + (hop.Duration * keyframe.Cue));
            sampled.ScaleX.Should().BeApproximately(keyframe.ScaleX, 1e-9);
            sampled.ScaleY.Should().BeApproximately(keyframe.ScaleY, 1e-9);
        }
    }

    [Fact]
    public void Sample_HopEasesBetweenKeyframes_AndShakeFollowsTheEngineCurve()
    {
        TileJuice hop = TileJuicePlanner.Plan(Accepted(0, 1, 2), _layout, reducedMotion: false)[0];
        TileJuiceKeyframe a = hop.Keyframes[0];
        TileJuiceKeyframe b = hop.Keyframes[1];
        TimeSpan quarter = hop.Duration * (a.Cue + ((b.Cue - a.Cue) * 0.25));
        double eased = TileJuicePlanner.Sample(hop, quarter).ScaleY;
        double linear = a.ScaleY + ((b.ScaleY - a.ScaleY) * 0.25);
        eased.Should().BeGreaterThan(a.ScaleY).And.BeLessThan(linear, "each hop segment starts slowly");

        TileJuice shake = TileJuicePlanner.Plan(Rejected(5), _layout, reducedMotion: false)[0];
        double amplitude = ClassicPresets.InvalidShake.Overlay.Amplitude * TileSize;
        for (int i = 1; i < 20; i++)
        {
            double progress = i / 20.0;
            TileJuicePlanner.Sample(shake, shake.Duration * progress).OffsetX
                .Should().BeApproximately(TileJuicePlanner.HeadShakeOffset(progress, amplitude), 0.35, $"at {progress:P0}");
        }
    }

    [Fact]
    public void RevealedTiles_TurnOver_OneAfterAnother_WithTheRevealRingsStagger()
    {
        ImmutableArray<TileJuice> plan = TileJuicePlanner.Plan(Revealed(6, 2, 9), _layout, reducedMotion: false);

        plan.Select(j => j.TileIndex).Should().Equal(6, 2, 9);
        plan.Should().OnlyContain(j => j.Kind == TileJuiceKind.Reveal);
        double stagger = ClassicPresets.RevealStagger;
        plan.Select(j => j.Delay.TotalSeconds).Should().Equal(new[] { 0, stagger, 2 * stagger }, (a, b) => Math.Abs(a - b) < 1e-6);
        foreach (TileJuice juice in plan)
        {
            juice.Keyframes[0].ScaleX.Should().Be(TileJuicePlanner.RevealStartScale, "a revealed tile starts edge-on");
            juice.Keyframes[^1].Should().Be(new TileJuiceKeyframe(1, 1, 1, 0), "and ends at rest");
            juice.Keyframes.Max(k => k.ScaleX).Should().BeGreaterThan(1.0, "it opens past flat before it settles");
            juice.Keyframes.Should().OnlyContain(k => Math.Abs(k.OffsetX) < 1e-12, "a turn only scales");
        }
    }

    [Fact]
    public void ARevealedTile_HoldsEdgeOnUntilItsTurn_ThenOpens_ThenRests()
    {
        TileJuice third = TileJuicePlanner.Plan(Revealed(0, 1, 2), _layout, reducedMotion: false)[2];

        TileJuicePlanner.Sample(third, TimeSpan.Zero).ScaleX.Should().Be(TileJuicePlanner.RevealStartScale, "it waits edge-on, never showing its letter flat too early");
        TileJuicePlanner.Sample(third, third.Delay - TimeSpan.FromMilliseconds(1)).ScaleX.Should().Be(TileJuicePlanner.RevealStartScale);
        TileJuicePlanner.Sample(third, third.Delay + (third.Duration / 2)).ScaleX.Should().BeGreaterThan(TileJuicePlanner.RevealStartScale);
        TileJuicePlanner.Sample(third, third.Delay + third.Duration + TimeSpan.FromMilliseconds(5)).Should().Be(new TileJuiceKeyframe(1, 1, 1, 0));
    }

    [Fact]
    public void ReducedMotion_TurnsNoRevealedTile()
    {
        TileJuicePlanner.Plan(Revealed(0, 5, 10), _layout, reducedMotion: true).Should().BeEmpty();
        TileJuicePlanner.Plan(Revealed(0, 5, 10), _layout, reducedMotion: false).Should().HaveCount(3, "control: with motion on they turn");
    }

    [Fact]
    public void TryFindTile_MapsARectangleBackToItsIndex()
    {
        for (int i = 0; i < _layout.Tiles.Length; i++)
        {
            TileJuicePlanner.TryFindTile(_layout, _layout.Tiles[i], out int index).Should().BeTrue();
            index.Should().Be(i);
        }

        TileJuicePlanner.TryFindTile(_layout, new FxRect(-500f, 0f, 10f, 10f), out _).Should().BeFalse();
    }

    private static bool RestsAtBothEnds(ImmutableArray<TileJuiceKeyframe> keyframes) =>
        keyframes[0] == new TileJuiceKeyframe(0, 1, 1, 0) && keyframes[^1] == new TileJuiceKeyframe(1, 1, 1, 0);

    private static WordAcceptedCommand Accepted(params int[] tiles) =>
        new([.. tiles.Select(i => _layout.Tiles[i])], tiles.Length, tiles.Length);

    private static WordRejectedCommand Rejected(params int[] tiles) => new([.. tiles.Select(i => _layout.Tiles[i])]);

    private static TilesRevealedCommand Revealed(params int[] tiles) => new([.. tiles.Select(i => _layout.Tiles[i])]);
}
