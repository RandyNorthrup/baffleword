// <copyright file="CipherRevealEffectTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// M5 Cipher reveal: the service posts the revealed tiles in reveal order, and the engine pops a ring with twinkles on
/// each, one after another; reduced motion keeps the rings without overshoot or flash and shows fewer twinkles.
/// </summary>
public sealed class CipherRevealEffectTests
{
    [Fact]
    public void TheService_PostsTheRevealedTiles_InRevealOrder_SkippingUnknownOnes()
    {
        var service = new RecordingFxService();
        service.SetBoardLayout(FxTestScene.Board);

        service.TilesRevealed([5, 2, 99, 9]);
        service.TilesRevealed(Array.Empty<int>());

        TilesRevealedCommand command = service.CommandsOf<TilesRevealedCommand>().Should().ContainSingle("an empty reveal posts nothing").Subject;
        command.Tiles.Should().Equal(FxTestScene.Tile(5), FxTestScene.Tile(2), FxTestScene.Tile(9));
        command.Kind.Should().Be(FxCommandKind.TilesRevealed);
        command.IsEffect.Should().BeTrue();
    }

    [Fact]
    public void TheEngine_PopsARingOnEveryRevealedTile_OneAfterAnother()
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: FxQualityMode.High);

        engine.Apply(new TilesRevealedCommand([FxTestScene.Tile(0), FxTestScene.Tile(5), FxTestScene.Tile(10)]));
        engine.Step();

        engine.ActiveEffectCount.Should().Be(3, "one ring per revealed tile");
        engine.ParticlesSpawned.Should().BeGreaterThan(0, "the twinkles play");
        engine.Presets.TryGet(FxPresetIds.CipherReveal, out FxEffectPreset? preset).Should().BeTrue();
        preset!.Overlay.Stagger.Should().Be(ClassicPresets.RevealStagger);
        preset.Overlay.Kind.Should().Be(FxOverlayKind.SelectPop);
        FxPresetBindings.Classic.TilesRevealed.Should().Be(FxPresetIds.CipherReveal);

        for (int step = 0; step < 90; step++)
        {
            engine.Step();
        }

        engine.ActiveEffectCount.Should().Be(0, "the rings have faded after the last one's half second");
    }

    [Fact]
    public void TheReveal_IsVisible_AndUnderReducedMotion_ShowsFewerTwinkles()
    {
        using FxEngine full = FxTestScene.CreateEngine(quality: FxQualityMode.High);
        using FxEngine still = FxTestScene.CreateEngine(quality: FxQualityMode.High, reducedMotion: true);
        var command = new TilesRevealedCommand([FxTestScene.Tile(0), FxTestScene.Tile(1), FxTestScene.Tile(2), FxTestScene.Tile(3)]);

        full.Apply(command);
        still.Apply(command);
        for (int step = 0; step < 12; step++)
        {
            full.Step();
            still.Step();
        }

        still.ParticlesSpawned.Should().BeLessThan(full.ParticlesSpawned, "reduced motion keeps a third of the twinkles");
        still.CurrentFlashAlpha.Should().Be(0f, "reduced motion never flashes");
        using SKSurface surface = FxTestScene.CreateSurface();
        full.Render(surface.Canvas, FxTestScene.RasterContext());
        FxTestScene.VisiblePixels(surface).Should().BeGreaterThan(200, "the rings and twinkles are drawn");
    }
}
