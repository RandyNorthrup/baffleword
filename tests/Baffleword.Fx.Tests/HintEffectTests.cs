// <copyright file="HintEffectTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// M3 hint effects: the glow pulse breathes over a hinted tile in the select-pop style and fades; the ghost trail draws
/// itself tile by tile, holds and fades on its own, never touching the selection trail. Reduced motion holds the glow
/// steady and shows the whole trail at once.
/// </summary>
public sealed class HintEffectTests
{
    private const int StepsPerSecond = 60;

    [Fact]
    public void HintPulse_PlaysTheSelectPop_AndAGlowThatBreathesThenFades()
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: FxQualityMode.High);

        engine.Apply(new HintPulseCommand(FxTestScene.Tile(5)));
        engine.Step();
        List<float> glow = [];
        for (int step = 0; step < 2 * StepsPerSecond; step++)
        {
            glow.Add(engine.CurrentHintGlow);
            engine.Step();
        }

        engine.ParticlesSpawned.Should().BeGreaterThan(0, "the select-pop sparks and the hint twinkles play");
        glow[0].Should().BeGreaterThan(0.7f, "the pulse starts bright");
        glow.Take(StepsPerSecond).Min().Should().BeLessThan(glow[0] - 0.2f, "the glow breathes");
        CountBreaths(glow).Should().BeGreaterThanOrEqualTo(2, "it pulses more than once");
        glow[^1].Should().Be(0f, "the glow has faded after its 1.6 s");
    }

    [Fact]
    public void HintPulse_UnderReducedMotion_HoldsSteady_AndOnlyFades()
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: FxQualityMode.High, reducedMotion: true);

        engine.Apply(new HintPulseCommand(FxTestScene.Tile(5)));
        List<float> glow = [];
        for (int step = 0; step < StepsPerSecond; step++)
        {
            engine.Step();
            glow.Add(engine.CurrentHintGlow);
        }

        glow.Should().BeInDescendingOrder("without motion the glow never brightens again, it only fades");
        glow[0].Should().BeGreaterThan(0.5f);
        engine.CurrentFlashAlpha.Should().Be(0f);
    }

    [Fact]
    public void HintTrail_RevealsTileByTile_HoldsThenFadesOnItsOwn_WithoutTouchingTheSelectionTrail()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        FxTrailSpec spec = ClassicPresets.HintTrail.Trail!;
        int[] path = [0, 1, 2, 6, 5];

        engine.Apply(new HintTrailCommand([.. path.Select(i => FxTestScene.Tile(i).Center)], FxTestScene.TileSize));
        List<int> shown = [];
        int stepsToFull = 0;
        for (int step = 0; step < 4 * StepsPerSecond && !engine.IsIdle; step++)
        {
            engine.Step();
            shown.Add(engine.GhostTrailPointCount);
            if (stepsToFull == 0 && engine.GhostTrailPointCount == path.Length)
            {
                stepsToFull = step + 1;
            }

            engine.TrailPointCount.Should().Be(0, "a hint never draws on the selection trail");
        }

        shown[0].Should().Be(1, "the trail starts on the hinted word's first tile");
        shown.Where(count => count > 0).Should().BeInAscendingOrder("it only ever grows while it reveals");
        stepsToFull.Should().BeCloseTo((int)((path.Length - 1) * spec.RevealStepSeconds * StepsPerSecond), 2);
        engine.IsIdle.Should().BeTrue("the ghost trail fades and clears itself");
        shown.Count.Should().BeGreaterThan(stepsToFull + (int)(spec.HoldSeconds * StepsPerSecond), "it holds once complete before fading");
    }

    [Fact]
    public void HintTrail_UnderReducedMotion_ShowsTheWholePathAtOnce()
    {
        using FxEngine engine = FxTestScene.CreateEngine(reducedMotion: true);

        engine.Apply(new HintTrailCommand([FxTestScene.Tile(0).Center, FxTestScene.Tile(1).Center, FxTestScene.Tile(2).Center], FxTestScene.TileSize));
        engine.Step();

        engine.GhostTrailPointCount.Should().Be(3);
    }

    [Fact]
    public void HintTrail_Draws_AndASelectionTrailCanRunBesideIt()
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: FxQualityMode.High);
        using SKSurface surface = FxTestScene.CreateSurface();

        engine.Apply(new HintTrailCommand([FxTestScene.Tile(0).Center, FxTestScene.Tile(5).Center], FxTestScene.TileSize));
        engine.Apply(new PathUpdatedCommand([FxTestScene.Tile(10).Center, FxTestScene.Tile(11).Center], FxTestScene.TileSize));
        for (int step = 0; step < 20; step++)
        {
            engine.Step();
        }

        surface.Canvas.Clear(SKColors.Transparent);
        engine.Render(surface.Canvas, FxTestScene.RasterContext());

        engine.GhostTrailPointCount.Should().Be(2);
        engine.TrailPointCount.Should().Be(2);
        FxTestScene.VisiblePixels(surface).Should().BeGreaterThan(500);
    }

    [Fact]
    public void ClearEffects_StopsTheHintEffects()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        engine.Apply(new HintPulseCommand(FxTestScene.Tile(3)));
        engine.Apply(new HintTrailCommand([FxTestScene.Tile(0).Center, FxTestScene.Tile(1).Center], FxTestScene.TileSize));
        engine.Step();

        engine.Apply(ClearEffectsCommand.Instance);

        engine.GhostTrailPointCount.Should().Be(0);
        engine.CurrentHintGlow.Should().Be(0f);
    }

    [Fact]
    public void FxService_ResolvesHintTilesThroughTheBoardLayout()
    {
        var service = new RecordingFxService();
        service.SetBoardLayout(FxTestScene.Board);

        service.HintPulse(5);
        service.HintPulse(99);
        service.HintTrail([0, 1, 99, 5]);
        service.HintTrail(Array.Empty<int>());

        service.CommandsOf<HintPulseCommand>().Should().ContainSingle().Which.Tile.Should().Be(FxTestScene.Tile(5));
        service.CommandsOf<HintTrailCommand>().Should().ContainSingle()
            .Which.Points.Should().Equal(FxTestScene.Tile(0).Center, FxTestScene.Tile(1).Center, FxTestScene.Tile(5).Center);
        new HintPulseCommand(FxTestScene.Tile(0)).IsEffect.Should().BeTrue();
        new HintTrailCommand([], 1f).IsEffect.Should().BeTrue();
    }

    private static int CountBreaths(List<float> glow)
    {
        int breaths = 0;
        for (int i = 1; i < glow.Count - 1; i++)
        {
            if (glow[i] > glow[i - 1] && glow[i] >= glow[i + 1])
            {
                breaths++;
            }
        }

        return breaths;
    }
}
