// <copyright file="ArcadeOverlayTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// The arcade overlay. An engine given the shipped sprite library plays a sheet once over a tile (drawn where
/// the sheet's tile lands, then gone), launches coins as coin_collect's release frame ends (where, as large as and on
/// the spin frame the sheet hands them over, with the tile no longer drawing its coin) and flies them along an arc that
/// stays on the layer to the HUD, with a sparkle at both ends; it plays nothing for a sheet or segment it lacks, a still
/// sheet or a tile skin drawn under a letter, and under reduced motion crossfades the coin on its tile without flying
/// any; the Low tier draws fewer sparkles, and warm-up draws every sheet once. A skin's own one-shot (the Fire Opal's,
/// the Pearl's), drawn under the letter in its art, plays at its tile as the tile bursts. A cut vine's and a gust's
/// leaves fall from the leaf sheet, and the Low tier keeps about 60% of them. A swept sheet (the Torch's flame
/// wall, the Shears' snip) moves its art across from where it starts to where it ends, and under reduced motion plays
/// where it ends; the consumables' presets each throw their particles, fewer at Low.
/// </summary>
public sealed class ArcadeOverlayTests : IDisposable
{
    private const int StepsPerSecond = 60;

    private static readonly FxPoint _counter = new(FxTestScene.CanvasSize - 20f, 20f);

    private readonly SpriteLibrary _sprites = ShippedSprites.Load();

    public void Dispose() => _sprites.Dispose();

    [Fact]
    public void ASheetPlayedOverATile_IsDrawnWhereItsTileLands_ThenIsGone()
    {
        using FxEngine engine = Engine();
        FxRect tile = FxTestScene.Tile(5);
        engine.Apply(new SpritePlayedCommand(FxSpriteNames.GoldBurst, tile, null));
        engine.Step();
        using SKSurface surface = FxTestScene.CreateSurface();
        engine.Render(surface.Canvas, FxTestScene.RasterContext());

        engine.SpriteCount.Should().Be(1);
        _sprites.TryGet(FxSpriteNames.GoldBurst, out SpriteSheet? burst).Should().BeTrue();
        SKRect placed = burst!.PlacementOnTile(new SKRect(tile.X, tile.Y, tile.Right, tile.Bottom));
        InkInside(surface, placed).Should().BeGreaterThan(0, "the burst's first frame is drawn over its tile");
        InkOutside(surface, placed).Should().Be(0, "nothing is drawn away from it");

        Run(engine, StepsPerSecond);
        engine.SpriteCount.Should().Be(0, "the 800 ms one-shot has played through");
        engine.IsIdle.Should().BeTrue();
    }

    [Fact]
    public void ASheetOrSegmentTheLibraryLacks_PlaysNothing()
    {
        using FxEngine engine = Engine();

        engine.Apply(new SpritePlayedCommand("dragon_breath_loop", FxTestScene.Tile(0), null));
        engine.Apply(new SpritePlayedCommand(FxSpriteNames.GoldBurst, FxTestScene.Tile(0), "hit2"));

        engine.SpriteCount.Should().Be(0);
        using FxEngine bare = FxTestScene.CreateEngine();
        bare.Apply(new SpritePlayedCommand(FxSpriteNames.GoldBurst, FxTestScene.Tile(0), null));
        bare.SpriteCount.Should().Be(0, "an engine without a sprite library plays no sheet");
    }

    [Fact]
    public void Coins_PopOffTheirTile_LaunchAtTheReleaseFrame_AndFlyToTheCounter()
    {
        using FxEngine engine = Engine();
        engine.Apply(new CoinsFlownCommand(FxTestScene.Tile(0), _counter, 3));
        _sprites.TryGet(FxSpriteNames.CoinCollect, out SpriteSheet? collect).Should().BeTrue();

        Run(engine, 20);
        engine.FlyingCoinCount.Should().Be(0, "the coin is still popping off its tile until frame 7, its release frame, ends (350 ms)");
        long before = engine.ParticlesSpawned;

        Run(engine, 1);
        engine.FlyingCoinCount.Should().Be(3, "three coins launch as the release frame ends");
        engine.ParticlesSpawned.Should().BeGreaterThan(before, "a sparkle marks where they leave");
        SpriteInstance[] sprites = engine.Sprites.ToArray();
        SpriteInstance onTile = sprites.Single(sprite => !sprite.IsFlight);
        SpriteInstance first = sprites.Where(sprite => sprite.IsFlight).MinBy(sprite => sprite.Start);
        (onTile.Start + onTile.Previous - first.Start).Should().BeApproximately(0, 1e-9, "the first coin's flight is at 0 s");
        onTile.Timeline.At(TimeSpan.FromSeconds(onTile.Previous)).Frame.Should().Be(
            collect!.Manifest.ReleaseFrame, "the tile already shows frame 8, the sparkle without its coin, so the flying coin is the only one drawn");

        Run(engine, StepsPerSecond);
        engine.FlyingCoinCount.Should().Be(0, "every coin has landed");
        engine.ParticlesSpawned.Should().BeGreaterThan(before + 1, "a sparkle marks where they land");
        Run(engine, StepsPerSecond);
        engine.SpriteCount.Should().Be(0);
    }

    [Fact]
    public void TheFirstCoin_TakesOverFromTheCollectSheet_WhereAndAsItIsReleased()
    {
        using FxEngine engine = Engine();
        FxRect tile = FxTestScene.Tile(0);
        engine.Apply(new CoinsFlownCommand(tile, _counter, 1));
        Run(engine, 21);

        _sprites.TryGet(FxSpriteNames.CoinCollect, out SpriteSheet? collect).Should().BeTrue();
        SKRect placed = collect!.PlacementOnTile(new SKRect(tile.X, tile.Y, tile.Right, tile.Bottom));
        float scale = placed.Width / collect.Manifest.FrameWidth;
        SpriteInstance coin = engine.Sprites.ToArray().Single(sprite => sprite.IsFlight);
        coin.From.X.Should().BeApproximately(placed.Left + (128f * scale), 0.01f, "the coin leaves from the collect sheet's coin");
        coin.From.Y.Should().BeApproximately(placed.Top + ((140f - 50f) * scale), 0.01f, "50 art pixels above its rest spot, where it has popped to");
        coin.Scale.Should().Be(1.25f, "at the size it has grown to");
        coin.ClipOffset.Should().BeApproximately(13 / 16.0, 1e-6, "spinning on from coin_spin_loop's frame 14");
    }

    [Fact]
    public void AFlyingCoin_ArcsAboveTheStraightLine_FromItsTileToTheCounter()
    {
        var flight = new SpriteInstance
        {
            From = new SKPoint(40f, 300f),
            Target = new SKPoint(340f, 20f),
            Control = SpritePool.ArcControl(new SKPoint(40f, 300f), new SKPoint(340f, 20f)),
        };

        SpritePool.FlightPoint(in flight, 0f).Should().Be(flight.From);
        SpritePool.FlightPoint(in flight, 1f).Should().Be(flight.Target);
        SKPoint middle = SpritePool.FlightPoint(in flight, 0.5f);
        middle.X.Should().BeApproximately(190f, 0.01f);
        middle.Y.Should().BeLessThan(160f, "the arc rises above the line's midpoint");
        Enumerable.Range(0, 101).Select(step => SpritePool.FlightPoint(in flight, step / 100f).Y).Min()
            .Should().BeGreaterThanOrEqualTo(-0.01f, "a counter near the top never sends the coins off the layer");
    }

    [Fact]
    public void AStillSheet_IsNeverPlayedAsAOneShot()
    {
        SpriteSheetManifest manifest = SpriteSheetManifest.Parse(
            """{ "name": "badge", "image": "badge.png", "frame_width": 8, "frame_height": 8, "frame_count": 1, "columns": 1, "fps": 0 }""");
        using var bitmap = new SKBitmap(8, 8);
        using var library = new SpriteLibrary(new Dictionary<string, SpriteSheet> { ["badge"] = new(SKImage.FromBitmap(bitmap), manifest) });
        using var engine = new FxEngine(new FxEngineOptions { Presets = ArcadePresets.CreateLibrary(), Sprites = library, WarmupOnFirstFrame = false });

        engine.Apply(new SpritePlayedCommand("badge", FxTestScene.Tile(0), null));

        engine.SpriteCount.Should().Be(0, "an icon never finishes, so it would hold its slot and keep the layer awake for ever");
        engine.IsIdle.Should().BeTrue();
    }

    [Fact]
    public void ATileSkinDrawnUnderALetter_IsNeverPlayedAboveTheTiles()
    {
        using FxEngine engine = Engine();
        _sprites.TryGet(FxSpriteNames.GoldShimmer, out SpriteSheet? shimmer).Should().BeTrue();
        shimmer!.Manifest.IsUnderLetter.Should().BeTrue();

        engine.Apply(new SpritePlayedCommand(FxSpriteNames.GoldShimmer, FxTestScene.Tile(0), null));

        engine.SpriteCount.Should().Be(0, "gold_shimmer belongs under a Gold tile's letter, in the tile's own skin");
        engine.IsIdle.Should().BeTrue();
    }

    [Theory]
    [InlineData("opal_use")]
    [InlineData("pearl_use")]
    public void ASkinsOwnOneShot_DrawnUnderTheLetterInItsArt_PlaysAtItsTileAsItBursts(string sheet)
    {
        using FxEngine engine = Engine();
        _sprites.TryGet(sheet, out SpriteSheet? use).Should().BeTrue();
        use!.Manifest.IsUnderLetter.Should().BeTrue();
        use.Manifest.IsLooping.Should().BeFalse();

        engine.Apply(new SpritePlayedCommand(sheet, FxTestScene.Tile(0), null));

        engine.SpriteCount.Should().Be(1, "the Fire Opal's shatter and the Pearl's opening play as their tile bursts");
    }

    [Fact]
    public void UnderReducedMotion_TheCoinCrossfadesOnItsTile_AndNoCoinFlies()
    {
        using FxEngine engine = Engine(reducedMotion: true);
        engine.Apply(new CoinsFlownCommand(FxTestScene.Tile(0), _counter, 3));

        Run(engine, 6);
        engine.SpriteCount.Should().Be(1);
        engine.FlyingCoinCount.Should().Be(0);

        Run(engine, 12);
        engine.SpriteCount.Should().Be(0, "the 180 ms crossfade has ended");
        engine.FlyingCoinCount.Should().Be(0);
        engine.ParticlesSpawned.Should().Be(0, "no coin left, so nothing sparkled");
    }

    [Fact]
    public void TheLowTier_SparklesWithFewerParticles()
    {
        using FxEngine high = Engine(quality: FxQualityMode.High);
        using FxEngine low = Engine(quality: FxQualityMode.Low);
        foreach (FxEngine engine in new[] { high, low })
        {
            engine.Apply(new CoinsFlownCommand(FxTestScene.Tile(0), _counter, 1));
            Run(engine, 2 * StepsPerSecond);
        }

        low.ParticlesSpawned.Should().BeGreaterThan(0).And.BeLessThan(high.ParticlesSpawned);
    }

    [Theory]
    [InlineData(FxPresetIds.VineLeaves)]
    [InlineData(FxPresetIds.GustLeaves)]
    public void TheLeaves_FallFromTheLeafSheet_AndTheLowTierKeepsAbout60PercentOfThem(string preset)
    {
        byte[] encoded = File.ReadAllBytes(Path.Combine(ShippedSprites.ParticlesFolder, "leaf_particles.png"));
        using FxParticleSheet leaves = FxParticleSheet.Decode(encoded, 3, 3);
        using FxEngine high = Engine(quality: FxQualityMode.High, particles: leaves);
        using FxEngine low = Engine(quality: FxQualityMode.Low, particles: leaves);
        foreach (FxEngine engine in new[] { high, low })
        {
            for (int i = 0; i < 10; i++)
            {
                engine.Apply(new PresetPlayedCommand(preset, FxTestScene.Tile(i)));
            }
        }

        using SKSurface surface = FxTestScene.CreateSurface();
        high.Step();
        high.Render(surface.Canvas, FxTestScene.RasterContext());

        (leaves.FrameCount, leaves.FrameWidth, leaves.FrameHeight).Should().Be((9, 96, 96), "nine leaves, 96 px each");
        (low.ParticlesSpawned / (double)high.ParticlesSpawned).Should().BeInRange(0.5, 0.7, "Low keeps about 60% of the tiles' particles");
        FxTestScene.VisiblePixels(surface).Should().BeGreaterThan(0, "the leaves draw");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASweptSheet_MovesItsArtFromWhereItStartsToWhereItEnds_AndUnderReducedMotionStaysWhereItEnds(bool reducedMotion)
    {
        // The Torch's flame wall and the Shears' snip cross the board this way; clock_bonus stands in for them here.
        using FxEngine engine = Engine(reducedMotion: reducedMotion);
        FxRect start = FxTestScene.Tile(0);
        FxRect finish = FxTestScene.Tile(3);
        _sprites.TryGet("clock_bonus", out SpriteSheet? sheet).Should().BeTrue();
        SKRect placedAtFinish = sheet!.PlacementOnTile(new SKRect(finish.X, finish.Y, finish.Right, finish.Bottom));
        SKRect placedAtStart = sheet.PlacementOnTile(new SKRect(start.X, start.Y, start.Right, start.Bottom));

        engine.Apply(new SpritePlayedCommand("clock_bonus", start, null) { SweptTo = finish });
        engine.Step();
        using SKSurface first = FxTestScene.CreateSurface();
        engine.Render(first.Canvas, FxTestScene.RasterContext());
        SpriteInstance playing = engine.Sprites[0];
        double length = playing.Timeline.Duration.TotalSeconds;
        SKRect halfway = SpritePainter.SweptTile(in playing, length / 2);

        if (reducedMotion)
        {
            playing.IsSweep.Should().BeFalse("under reduced motion nothing moves");
            InkInside(first, placedAtFinish).Should().BeGreaterThan(0, "it plays where it ends");
            InkInside(first, placedAtStart).Should().Be(0);
        }
        else
        {
            InkInside(first, placedAtStart).Should().BeGreaterThan(0, "it starts where it was played");
            halfway.MidX.Should().BeApproximately((start.X + finish.X + start.Width) / 2f, 0.5f, "halfway through its clip it is halfway across");
            SpritePainter.SweptTile(in playing, length).Should().Be(new SKRect(finish.X, finish.Y, finish.Right, finish.Bottom));
        }
    }

    [Fact]
    public void TheConsumablesPresets_EachThrowParticles_AndTheLowTierKeepsFewer()
    {
        using FxEngine high = new(new FxEngineOptions { Presets = Library(ConsumablePresets.All), Quality = FxQualityMode.High, WarmupOnFirstFrame = false, AllowShadersOnRaster = true });
        using FxEngine low = new(new FxEngineOptions { Presets = Library(ConsumablePresets.All), Quality = FxQualityMode.Low, WarmupOnFirstFrame = false, AllowShadersOnRaster = true });
        string[] ids = [FxPresetIds.TimeRipple, FxPresetIds.FrostCrust, FxPresetIds.ClockBurst, FxPresetIds.DiceTumble, FxPresetIds.SwapSparks, FxPresetIds.FadeWisps];

        foreach (string id in ids)
        {
            long before = high.ParticlesSpawned;
            for (int i = 0; i < 4; i++)
            {
                high.Apply(new PresetPlayedCommand(id, FxTestScene.Tile(i)));
                low.Apply(new PresetPlayedCommand(id, FxTestScene.Tile(i)));
            }

            Run(high, 30);
            Run(low, 30);
            (high.ParticlesSpawned - before).Should().BeGreaterThan(0, id);
        }

        ConsumablePresets.All.Select(preset => preset.Id).Should().Equal(ids);
        low.ParticlesSpawned.Should().BeLessThan(high.ParticlesSpawned, "Low keeps fewer");
    }

    [Fact]
    public void WarmUp_DrawsEverySheetOnce_WithoutTouchingTheWorld()
    {
        using FxEngine engine = Engine();

        FxWarmupReport report = engine.Warmup(FxTestScene.RasterContext());

        report.PresetIds.Should().Equal(FxPresetIds.CoinSparkle, FxPresetIds.BombBlast, FxPresetIds.BossImpact, FxPresetIds.VineLeaves, FxPresetIds.GustLeaves);
        report.SpriteSheets.Should().Equal(_sprites.LoadedNames().Order(StringComparer.Ordinal), "every sheet is uploaded and drawn once");
        engine.SpriteCount.Should().Be(0);
        engine.IsIdle.Should().BeTrue();
    }

    private static void Run(FxEngine engine, int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            engine.Step();
        }
    }

    private static int InkInside(SKSurface surface, SKRect rect) => Ink(surface, rect, inside: true);

    private static int InkOutside(SKSurface surface, SKRect rect) => Ink(surface, rect, inside: false);

    private static int Ink(SKSurface surface, SKRect rect, bool inside)
    {
        using SKPixmap pixmap = surface.PeekPixels();
        int count = 0;
        SKRect grown = SKRect.Inflate(rect, 2f, 2f);
        for (int y = 0; y < pixmap.Height; y++)
        {
            for (int x = 0; x < pixmap.Width; x++)
            {
                if (pixmap.GetPixelColor(x, y).Alpha != 0 && grown.Contains(x + 0.5f, y + 0.5f) == inside)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static FxPresetLibrary Library(IEnumerable<FxEffectPreset> presets)
    {
        var library = new FxPresetLibrary();
        foreach (FxEffectPreset preset in presets)
        {
            library.Register(preset);
        }

        return library;
    }

    private FxEngine Engine(bool reducedMotion = false, FxQualityMode quality = FxQualityMode.Low, FxParticleSheet? particles = null) => new(new FxEngineOptions
    {
        Presets = ArcadePresets.CreateLibrary(),
        Sprites = _sprites,
        ParticleSheet = particles,
        Quality = quality,
        ReducedMotion = reducedMotion,
        WarmupOnFirstFrame = false,
        AllowShadersOnRaster = true,
    });
}
