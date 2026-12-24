// <copyright file="FlashLimitTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using Xunit;

/// <summary>
/// Photosensitivity, WCAG 2.3.1: the engine's flash scheduler grants at most three flashes in any second
/// and none under reduced motion. A preset play with flash layers asks once and, refused, plays without them; a sheet
/// that flashes (its manifest names a calm segment, as the bomb blast, lightning strike and Fire Opal do) asks as it
/// starts and, refused, plays its calm segment, the flash frames left out.
/// </summary>
public sealed class FlashLimitTests : IDisposable
{
    private const int StepsPerSecond = 60;

    private readonly SpriteLibrary _sprites = ShippedSprites.Load();

    public void Dispose() => _sprites.Dispose();

    [Fact]
    public void TheScheduler_GrantsThreeFlashesInAnySecond_AndNoFourth()
    {
        var flashes = new FlashLimiter();
        double[] times = [0.0, 0.1, 0.2, 0.3, 0.99, 1.0, 1.05, 1.1, 1.2, 1.25];

        bool[] granted = [.. times.Select(flashes.TryFlash)];

        granted.Should().Equal(true, true, true, false, false, true, false, true, true, false);
        (flashes.Granted, flashes.Refused).Should().Be((6L, 4L));
    }

    [Fact]
    public void WithFlashesOff_TheSchedulerGrantsNone()
    {
        var flashes = new FlashLimiter { IsEnabled = false };

        flashes.TryFlash(0).Should().BeFalse();
        flashes.TryFlash(5).Should().BeFalse();
        flashes.Granted.Should().Be(0);
    }

    [Theory]
    [InlineData("bomb_explosion")]
    [InlineData("lightning_strike")]
    [InlineData("opal_use")]
    public void AFlashingSheetPlayedFourTimesInASecond_FlashesThreeTimes_AndPlaysItsCalmSegmentOnce(string sheet)
    {
        using FxEngine engine = Engine(reducedMotion: false);
        var played = new List<int>();

        for (int i = 0; i < 4; i++)
        {
            int before = engine.SpriteCount;
            engine.Apply(new SpritePlayedCommand(sheet, FxTestScene.Tile(i), null));
            played.Add(engine.SpriteCount - before);
            Run(engine, StepsPerSecond / 5);
        }

        (engine.Flashes.Granted, engine.Flashes.Refused).Should().Be((3L, 1L));
        played.Should().Equal([1, 1, 1, 1], "the fourth still plays, without its flash");
        _sprites.TryGet(sheet, out SpriteSheet? flashing).Should().BeTrue();
        flashing!.Manifest.Segments.Should().ContainKey(FlashLimiter.CalmSegment);
    }

    [Fact]
    public void AFlashingSheetUnderReducedMotion_NeverFlashes()
    {
        using FxEngine engine = Engine(reducedMotion: true);

        for (int i = 0; i < 4; i++)
        {
            engine.Apply(new SpritePlayedCommand("bomb_explosion", FxTestScene.Tile(i), null));
            engine.Apply(new PresetPlayedCommand(FxPresetIds.BombBlast, FxTestScene.Tile(i)));
            Run(engine, StepsPerSecond / 5);
        }

        engine.Flashes.Granted.Should().Be(0, "a crossfading sheet doesn't flash");
        engine.CurrentShake.IsZero.Should().BeTrue();
        engine.FlashParticlesSpawned.Should().Be(0);
    }

    [Fact]
    public void APresetsFlashLayers_FlashThreeTimesInASecond_HoweverManyTimesItPlays()
    {
        using FxEngine once = FxTestScene.CreateEngine(quality: FxQualityMode.High);
        once.Apply(new WordAcceptedCommand([FxTestScene.Tile(0), FxTestScene.Tile(1), FxTestScene.Tile(2)], 3, 100));
        long onePlay = once.FlashParticlesSpawned;
        using FxEngine many = FxTestScene.CreateEngine(quality: FxQualityMode.High);

        for (int i = 0; i < 6; i++)
        {
            many.Apply(new WordAcceptedCommand([FxTestScene.Tile(0), FxTestScene.Tile(1), FxTestScene.Tile(2)], 3, 100));
            Run(many, StepsPerSecond / 8);
        }

        onePlay.Should().BeGreaterThan(0, "a word's burst has a flash layer");
        many.FlashParticlesSpawned.Should().Be(3 * onePlay, "six words in 0.75 s flash three times");
        many.Flashes.Refused.Should().Be(3);
    }

    [Fact]
    public void TheBombBlast_Shakes_HitStops_AndThrowsItsShockwave_WithNoFlashOfItsOwn()
    {
        using FxEngine engine = Engine(reducedMotion: false);
        float slowest = 1f;
        float hardest = 0f;

        engine.Apply(new PresetPlayedCommand(FxPresetIds.BombBlast, FxTestScene.Tile(5)));
        for (int i = 0; i < StepsPerSecond / 4; i++)
        {
            engine.Step();
            slowest = Math.Min(slowest, engine.CurrentTimeScale);
            hardest = Math.Max(hardest, Math.Abs(engine.CurrentShake.OffsetX) + Math.Abs(engine.CurrentShake.OffsetY));
        }

        hardest.Should().BeGreaterThan(0f);
        slowest.Should().BeLessThan(1f);
        engine.ParticlesSpawned.Should().BeGreaterThan(0);
        engine.Flashes.Granted.Should().Be(0, "the blast's flash is its sheet's");
    }

    private static void Run(FxEngine engine, int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            engine.Step();
        }
    }

    private FxEngine Engine(bool reducedMotion) => new(new FxEngineOptions
    {
        Presets = ArcadePresets.CreateLibrary(),
        Sprites = _sprites,
        Quality = FxQualityMode.High,
        ReducedMotion = reducedMotion,
        WarmupOnFirstFrame = false,
        AllowShadersOnRaster = true,
    });
}
