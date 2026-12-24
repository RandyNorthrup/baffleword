// <copyright file="PresetTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using System.Collections.Immutable;
using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

public sealed class PresetTests
{
    [Fact]
    public void ClassicLibrary_RegistersTheNineClassicPresets_InOrder()
    {
        FxPresetLibrary library = ClassicPresets.CreateLibrary();

        library.All.Select(p => p.Id).Should().Equal(
            FxPresetIds.TileSelect,
            FxPresetIds.PathTrail,
            FxPresetIds.WordBurst,
            FxPresetIds.InvalidShake,
            FxPresetIds.ScoreFloat,
            FxPresetIds.AchievementSparkle,
            FxPresetIds.HintPulse,
            FxPresetIds.HintTrail,
            FxPresetIds.CipherReveal);
        library.TryGet(FxPresetIds.WordBurst, out FxEffectPreset? burst).Should().BeTrue();
        burst!.Emitters.Select(e => e.Name).Should().Contain(["burst-sparks", "burst-confetti"]);
    }

    [Fact]
    public void Register_ReplacesAPresetWithTheSameId_InPlace()
    {
        FxPresetLibrary library = ClassicPresets.CreateLibrary();
        FxEffectPreset louder = ClassicPresets.InvalidShake with { Shake = 0.9f };

        library.Register(louder);

        library.All.Should().HaveCount(9);
        library.All[3].Should().BeSameAs(louder);
    }

    [Theory]
    [InlineData(2, 0f)]
    [InlineData(3, 0f)]
    [InlineData(4, 0.2f)]
    [InlineData(6, 0.6f)]
    [InlineData(8, 1f)]
    [InlineData(12, 1f)]
    public void IntensityForWordLength_MapsThreeToEightLetters(int length, float expected) =>
        FxEngine.IntensityForWordLength(length).Should().BeApproximately(expected, 1e-6f);

    [Fact]
    public void WordBurst_GrowsWithWordLength_AndAddsConfettiFromFourLetters()
    {
        ImmutableArray<FxRect> tiles = [FxTestScene.Tile(0), FxTestScene.Tile(1), FxTestScene.Tile(2)];

        long three = SpawnedFor(new WordAcceptedCommand(tiles, 3, 10));
        long four = SpawnedFor(new WordAcceptedCommand(tiles, 4, 20));
        long eight = SpawnedFor(new WordAcceptedCommand(tiles, 8, 90));

        four.Should().BeGreaterThan(three + 5, "confetti starts at four letters");
        eight.Should().BeGreaterThan(four + 30, "intensity scales sparks, stars and confetti");
    }

    [Fact]
    public void LongWords_TriggerHitStop_ShortWordsDoNot()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        engine.Apply(new WordAcceptedCommand([FxTestScene.Tile(0)], 4, 10));
        engine.Step();
        engine.CurrentTimeScale.Should().Be(1f);

        engine.Apply(new WordAcceptedCommand([FxTestScene.Tile(0)], 7, 70));
        engine.Step();
        engine.CurrentTimeScale.Should().BeLessThan(1f);
    }

    [Fact]
    public void PathTrail_FollowsThePath_AndFadesAfterRelease()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        engine.Apply(new PathUpdatedCommand([FxTestScene.Tile(0).Center, FxTestScene.Tile(1).Center], FxTestScene.TileSize));
        for (int i = 0; i < 30; i++)
        {
            engine.Step();
        }

        engine.ActiveEffectCount.Should().Be(1, "the trail is active");
        engine.ParticleCount.Should().BeGreaterThan(0, "the trail head emits motes");

        engine.Apply(new PathUpdatedCommand([], FxTestScene.TileSize));
        for (int i = 0; i < 90; i++)
        {
            engine.Step();
        }

        engine.ActiveEffectCount.Should().Be(0);
        engine.IsIdle.Should().BeTrue();
    }

    [Theory]
    [InlineData(FxQualityMode.Low, false)]
    [InlineData(FxQualityMode.High, false)]
    [InlineData(FxQualityMode.High, true)]
    public void EveryClassicPreset_RendersVisiblePixels(FxQualityMode quality, bool reducedMotion)
    {
        foreach (FxCommand command in OneCommandPerPreset())
        {
            using FxEngine engine = FxTestScene.CreateEngine(quality: quality, reducedMotion: reducedMotion);
            using SKSurface surface = FxTestScene.CreateSurface();
            engine.Apply(command);
            for (int i = 0; i < 10; i++)
            {
                engine.Step();
            }

            engine.Render(surface.Canvas, FxTestScene.RasterContext());

            FxTestScene.VisiblePixels(surface).Should().BeGreaterThan(50, $"{command.Kind} must draw something");
        }
    }

    // A word that ends in the top row pops its score there: over the board's top edge it would leave the screen.
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(14, false)]
    public void AScorePoppedOnATile_IsNeverDrawnAboveTheBoard(int tile, bool reducedMotion)
    {
        var service = new RecordingFxService();
        service.SetBoardLayout(FxTestScene.Board);
        service.ScorePopped(tile, "+1,160");
        using FxEngine engine = FxTestScene.CreateEngine(reducedMotion: reducedMotion);
        using SKSurface surface = FxTestScene.CreateSurface();
        engine.Apply(service.CommandsOf<ScorePoppedCommand>().Single());
        int highest = int.MaxValue;
        while (engine.ActiveEffectCount > 0)
        {
            engine.Step();
            surface.Canvas.Clear(SKColors.Transparent);
            engine.Render(surface.Canvas, FxTestScene.RasterContext());
            highest = Math.Min(highest, HighestOutlineRow(surface));
        }

        highest.Should().BeLessThan(FxTestScene.CanvasSize, "the label is drawn");
        highest.Should().BeGreaterThanOrEqualTo((int)FxTestScene.Board.Top, "the whole label stays below the board's top edge");
    }

    [Fact]
    public void ClearEffects_StopsEverything()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        foreach (FxCommand command in OneCommandPerPreset())
        {
            engine.Apply(command);
        }

        engine.Apply(ClearEffectsCommand.Instance);

        engine.ParticleCount.Should().Be(0);
        engine.ActiveEffectCount.Should().Be(0);
        engine.CurrentShake.IsZero.Should().BeTrue();
        engine.IsIdle.Should().BeTrue();
    }

    // The first row with a pixel of a score label's dark outline; its gold twinkles may fly anywhere.
    private static int HighestOutlineRow(SKSurface surface)
    {
        using SKPixmap pixmap = surface.PeekPixels();
        ReadOnlySpan<byte> pixels = pixmap.GetPixelSpan();
        SKColor outline = ClassicPalette.Slate;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i + 3] > 200 && Math.Abs(pixels[i] - outline.Red) < 24 && Math.Abs(pixels[i + 1] - outline.Green) < 24 && Math.Abs(pixels[i + 2] - outline.Blue) < 24)
            {
                return i / pixmap.RowBytes;
            }
        }

        return int.MaxValue;
    }

    private static IEnumerable<FxCommand> OneCommandPerPreset()
    {
        yield return new TileSelectedCommand(FxTestScene.Tile(5));
        yield return new PathUpdatedCommand([FxTestScene.Tile(0).Center, FxTestScene.Tile(1).Center, FxTestScene.Tile(5).Center], FxTestScene.TileSize);
        yield return new WordAcceptedCommand([FxTestScene.Tile(0), FxTestScene.Tile(1)], 6, 60);
        yield return new WordRejectedCommand([FxTestScene.Tile(2), FxTestScene.Tile(3)]);
        yield return new ScorePoppedCommand(FxTestScene.Tile(9).Center, FxTestScene.ScoreText, FxTestScene.TileSize);
        yield return new AchievementSparkleCommand(new FxPoint(180f, 180f), FxTestScene.TileSize);
    }

    private static long SpawnedFor(FxCommand command)
    {
        using FxEngine engine = FxTestScene.CreateEngine(quality: FxQualityMode.High);
        engine.Apply(command);
        return engine.ParticlesSpawned;
    }
}
