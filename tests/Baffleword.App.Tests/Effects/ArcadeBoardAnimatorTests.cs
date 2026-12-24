// <copyright file="ArcadeBoardAnimatorTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Effects;

using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.Core.Arcade;
using Xunit;

/// <summary>
/// The cascade on screen. The burst tiles pop and are gone, the tiles above fall from their old rows and come
/// to rest, the new tiles drop in from above the board (the lowest first) and bounce as they land, a used wildcard shows
/// its letter over the reveal's frames 7 and 8 before it pops, and a Shake wobbles the plain tiles; under reduced motion
/// nothing travels: burst tiles fade away and new ones fade in. The animator poses the tiles on the host's clock.
/// </summary>
public sealed class ArcadeBoardAnimatorTests
{
    private const double Step = 100;

    private static readonly CascadeResult _cascade = new(
        [new TileBurst(5, new TilePosition(2, 1))],
        [new TileMove(1, new TilePosition(1, 1), new TilePosition(2, 1)), new TileMove(9, new TilePosition(0, 1), new TilePosition(1, 1))],
        [new TileDrop(20, new TilePosition(0, 1), 1)],
        0);

    [Fact]
    public void ACascade_PopsTheBurstTiles_FallsTheTilesAbove_AndDropsTheNewOnesIn()
    {
        ImmutableArray<ArcadeTileMotion> plan = ArcadeCascadePlanner.Plan(_cascade, [], [], Step, reducedMotion: false);

        plan.Select(motion => (motion.TileId, motion.Kind)).Should().BeEquivalentTo(
            [(5, ArcadeTileMotionKind.Pop), (1, ArcadeTileMotionKind.Fall), (9, ArcadeTileMotionKind.Fall), (20, ArcadeTileMotionKind.Drop)]);
        ArcadeTileMotion pop = plan.Single(motion => motion.TileId == 5);
        pop.At(0).Should().Be(ArcadeTilePose.Rest);
        pop.At(pop.Duration * ArcadeTileMotion.SwellShare).Scale.Should().BeApproximately(ArcadeTileMotion.SwellScale, 1e-9, "it swells first");
        pop.At(pop.End).Opacity.Should().Be(0, "then it is gone");

        ArcadeTileMotion fall = plan.Single(motion => motion.TileId == 1);
        fall.At(0).OffsetY.Should().Be(-Step, "it starts on its old row, one above");
        fall.At(fall.Delay + (fall.Duration / 2)).OffsetY.Should().BeInRange(-Step, 0);
        fall.At(fall.End).Should().Be(ArcadeTilePose.Rest);

        ArcadeTileMotion drop = plan.Single(motion => motion.TileId == 20);
        drop.At(0).OffsetY.Should().Be(-Step, "a new tile starts above the board");
        Enumerable.Range(0, 101).Select(i => drop.At(drop.Delay + (drop.Duration * i / 100.0)).OffsetY).Min().Should().BeLessThan(-Step / 2);
        Enumerable.Range(83, 17).Select(i => drop.At(drop.Delay + (drop.Duration * i / 100.0)).OffsetY).Min().Should().BeLessThan(0, "it bounces as it lands");
        drop.At(drop.End).Should().Be(ArcadeTilePose.Rest);
    }

    [Fact]
    public void TheNewTilesOfAColumn_LandLowestFirst()
    {
        var cascade = new CascadeResult(
            [new TileBurst(1, new TilePosition(0, 0)), new TileBurst(2, new TilePosition(1, 0))],
            [],
            [new TileDrop(30, new TilePosition(0, 0), 2), new TileDrop(31, new TilePosition(1, 0), 2)],
            0);

        ImmutableArray<ArcadeTileMotion> plan = ArcadeCascadePlanner.Plan(cascade, [], [], Step, reducedMotion: false);

        ArcadeTileMotion top = plan.Single(motion => motion.TileId == 30);
        ArcadeTileMotion lower = plan.Single(motion => motion.TileId == 31);
        lower.Delay.Should().BeLessThan(top.Delay);
        (top.FromOffsetY, lower.FromOffsetY).Should().Be((-2 * Step, -2 * Step), "both start the column's two rows higher");
    }

    [Fact]
    public void AUsedWildcard_ShowsItsLetterOverTheRevealsFrames7And8_ThenPops()
    {
        ImmutableArray<ArcadeTileMotion> plan = ArcadeCascadePlanner.Plan(_cascade, [5], [], Step, reducedMotion: false);
        ArcadeTileMotion reveal = plan.Single(motion => motion.TileId == 5);

        reveal.Kind.Should().Be(ArcadeTileMotionKind.RevealPop);
        reveal.At(0.2).LetterOpacity.Should().Be(0, "the letter is hidden until frame 7");
        reveal.At(0.44).LetterOpacity.Should().BeInRange(0.4, 0.6);
        reveal.At(0.5).Should().Be(ArcadeTilePose.Rest, "frame 8 ends with the letter in");
        reveal.At(reveal.End).Opacity.Should().Be(0, "then it pops");
        reveal.End.Should().BeApproximately(ArcadeCascadePlanner.RevealSeconds, 1e-9);
    }

    [Fact]
    public void UnderReducedMotion_NothingTravels_TilesFadeOutAndIn()
    {
        ImmutableArray<ArcadeTileMotion> plan = ArcadeCascadePlanner.Plan(_cascade, [5], [7], Step, reducedMotion: true);

        plan.Select(motion => (motion.TileId, motion.Kind)).Should().BeEquivalentTo(
            [(5, ArcadeTileMotionKind.FadeOut), (20, ArcadeTileMotionKind.FadeIn), (7, ArcadeTileMotionKind.FadeIn)]);
        plan.Should().AllSatisfy(motion => motion.Duration.Should().Be(ArcadeCascadePlanner.FadeSeconds));
        Enumerable.Range(0, 19).Select(i => i / 100.0).SelectMany(t => plan.Select(motion => motion.At(t)))
            .Should().AllSatisfy(pose => (pose.OffsetX, pose.OffsetY, pose.Scale).Should().Be((0.0, 0.0, 1.0)));
        plan.Single(motion => motion.TileId == 20).At(0.09).Opacity.Should().BeApproximately(0.5, 1e-9);
    }

    [Fact]
    public void AShake_WobblesThePlainTilesInPlace()
    {
        ImmutableArray<ArcadeTileMotion> plan = ArcadeCascadePlanner.Plan(CascadeResult.None, [], [3, 4], Step, reducedMotion: false);

        plan.Should().HaveCount(2).And.AllSatisfy(motion => motion.Kind.Should().Be(ArcadeTileMotionKind.Shake));
        ArcadeTileMotion shake = plan[0];
        Enumerable.Range(0, 37).Select(i => Math.Abs(shake.At(i / 100.0).OffsetX)).Max().Should().BeGreaterThan(1);
        shake.At(shake.End).Should().Be(ArcadeTilePose.Rest);
    }

    [Fact]
    public void TheAnimator_PosesTheTilesOnItsClock_UntilEveryMotionEnds()
    {
        var clock = new ManualTimeProvider();
        var faces = new Dictionary<int, Border> { [1] = Tile(), [5] = Tile(), [9] = Tile(), [20] = Tile() };
        var letters = new Dictionary<int, Border> { [1] = Tile(), [5] = Tile(), [9] = Tile(), [20] = Tile() };
        Action<TimeSpan>? frame = null;
        var animator = new ArcadeBoardAnimator(id => (faces.GetValueOrDefault(id), letters.GetValueOrDefault(id)), callback => frame = callback)
        {
            TimeProvider = clock,
        };

        animator.Play(ArcadeCascadePlanner.Plan(_cascade, [], [], Step, reducedMotion: false));

        Translate(faces[20]).Y.Should().Be(-Step, "the new tile's first pose is set at once, above the board");
        Translate(letters[1]).Y.Should().Be(-Step);
        animator.IsPlaying.Should().BeTrue();
        for (int i = 0; i < 120 && animator.IsPlaying; i++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(16));
            Action<TimeSpan> next = frame!;
            frame = null;
            next(TimeSpan.Zero);
        }

        animator.IsPlaying.Should().BeFalse();
        (Translate(faces[20]).Y, Translate(faces[1]).Y, faces[1].Opacity).Should().Be((0.0, 0.0, 1.0));
        faces[5].Opacity.Should().Be(0, "the burst tile is gone");
        frame.Should().BeNull("nothing moves, so no frame is asked for");
    }

    // A spinner that turns in the tick the board turns slides and flips at once. Its two
    // motions compose: the letter follows the flip (edge-on halfway through it) while the tile is still offset along
    // the slide, rather than the slide's resting scale and letter overwriting the flip's.
    [Fact]
    public void ASpinnerThatSlidesAsItFlips_ShowsTheFlip_ItsLetterFollowingTheFlipWhileTheTileIsStillOffset()
    {
        var clock = new ManualTimeProvider();
        Border face = Tile();
        Border letter = Tile();
        Action<TimeSpan>? frame = null;
        var animator = new ArcadeBoardAnimator(id => id == 7 ? (face, letter) : (null, null), callback => frame = callback)
        {
            TimeProvider = clock,
        };
        ArcadeTileMotion flip = ArcadeCascadePlanner.PlanFlips([7], reducedMotion: false)[0];

        // As the view plays a board turn: the slides, then the spinners' flips.
        animator.Play([
            .. ArcadeCascadePlanner.PlanMoves([new TileMove(7, new TilePosition(0, 0), new TilePosition(0, 3))], Step, reducedMotion: false),
            .. ArcadeCascadePlanner.PlanFlips([7], reducedMotion: false),
        ]);
        clock.Advance(TimeSpan.FromSeconds(flip.Duration / 2));
        frame!(TimeSpan.Zero);

        Translate(face).X.Should().BeLessThan(0, "the tile is still sliding in from its old square, on the left");
        letter.Opacity.Should().BeApproximately(flip.At(flip.Duration / 2).LetterOpacity, 1e-9, "halfway through the flip its letter is edge-on");
        letter.Opacity.Should().BeLessThan(0.05);
        ((TransformGroup)face.RenderTransform!).Children.OfType<ScaleTransform>().Single().ScaleX.Should().BeLessThan(1, "the flip's squeeze shows too");
    }

    private static Border Tile() => new()
    {
        RenderTransform = new TransformGroup { Children = { new ScaleTransform(), new TranslateTransform() } },
    };

    private static TranslateTransform Translate(Visual visual) => ((TransformGroup)visual.RenderTransform!).Children.OfType<TranslateTransform>().Single();
}
