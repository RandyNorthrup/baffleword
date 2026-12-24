// <copyright file="SheetParticleTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using System.Collections.Immutable;
using AwesomeAssertions;
using Baffleword.Fx.Avalonia;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// A look's own particles. Each layer draws only its frames from the look's sheet, in the sheet's own
/// colors, moved by its motion; a flap or a tumble alternates its two frames; Low keeps about 60% of them, and reduced
/// motion shows a still scene with none.
/// </summary>
public sealed class SheetParticleTests
{
    // A large area, so the emission rate averages out: 16 megapixels.
    private static readonly FxRect _area = new(0f, 0f, 4000f, 4000f);

    private static readonly FxRect _whole = new(0f, 0f, 1f, 1f);

    // The sheet's eight frames, each one solid color, in reading order.
    private static readonly SKColor[] _frames =
    [
        SKColors.Red, SKColors.Lime, SKColors.Blue, SKColors.Yellow, SKColors.Magenta, SKColors.Cyan, SKColors.White, SKColors.Orange,
    ];

    [Fact]
    public void ALayer_SpawnsOnlyItsOwnFrames_AndEveryLayerOfALookRuns()
    {
        using FxParticleSheet sheet = Sheet();
        using FxEngine engine = Create(sheet, FxQualityMode.High);

        engine.Apply(Ambient(
            SheetAmbient.Layer("test/1-fall", FxParticleMotion.Fall, [new FxSheetSprite(2), new FxSheetSprite(4)], 2f, new FxRange(0.01f, 0.02f), _whole),
            SheetAmbient.Layer("test/2-twinkle", FxParticleMotion.Twinkle, [new FxSheetSprite(7)], 2f, new FxRange(0.01f, 0.02f), _whole)));

        engine.AmbientLayers.Should().HaveCount(2);
        engine.ParticleCount.Should().BeGreaterThan(50, "the scene opens already alive");
        engine.Particles.ToArray().Select(particle => (int)particle.SheetFrame).Distinct().Should().BeEquivalentTo([3, 5, 8], "a particle counts its sheet frame from 1");
    }

    [Fact]
    public void AFlapOrATumble_AlternatesItsTwoFrames_AndASingleFrameStays()
    {
        using FxParticleSheet sheet = Sheet();
        using FxEngine engine = Create(sheet, FxQualityMode.High);
        engine.Apply(Ambient(SheetAmbient.Layer("test/1-flutter", FxParticleMotion.Flutter, [new FxSheetSprite(4, 5)], 2f, new FxRange(0.03f, 0.05f), _whole)));
        Particle flap = engine.Particles[0];
        var still = new Particle { SheetFrame = 3, AlternateRate = 6f };

        flap.SheetAlternate.Should().Be(6);
        flap.AlternateRate.Should().BePositive();
        int[] frames = [.. Enumerable.Range(0, 24).Select(step => ParticleRenderer.SheetFrameOf(in flap, step / (4f * flap.AlternateRate)))];
        frames.Should().OnlyContain(frame => frame == 4 || frame == 5).And.Contain(4).And.Contain(5);
        Enumerable.Range(0, 24).Select(step => ParticleRenderer.SheetFrameOf(in still, step * 0.1f)).Should().OnlyContain(frame => frame == 2);
    }

    [Fact]
    public void TheParticles_AreDrawnInTheSheetsOwnColours()
    {
        using FxParticleSheet sheet = Sheet();
        using FxEngine engine = Create(sheet, FxQualityMode.High);
        using SKSurface surface = FxTestScene.CreateSurface();
        engine.Apply(Ambient(SheetAmbient.Layer("test/1-drift", FxParticleMotion.Drift, [new FxSheetSprite(2)], 40f, new FxRange(0.1f, 0.15f), _whole)) with
        {
            Area = new FxRect(0f, 0f, FxTestScene.CanvasSize, FxTestScene.CanvasSize),
        });

        engine.Render(surface.Canvas, FxTestScene.RasterContext());

        using SKPixmap pixmap = surface.PeekPixels();
        ReadOnlySpan<byte> pixels = pixmap.GetPixelSpan();
        int drawn = 0;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i + 3] > 32)
            {
                drawn++;
                pixels[i + 2].Should().BeGreaterThan((byte)(pixels[i] + 32), "frame 3 is blue, and nothing else is drawn");
                pixels[i + 2].Should().BeGreaterThan((byte)(pixels[i + 1] + 32));
            }
        }

        drawn.Should().BeGreaterThan(100);
    }

    [Fact]
    public void LowQuality_KeepsAboutSixtyPercentOfHighsSheetParticles()
    {
        using FxParticleSheet sheet = Sheet();
        using FxEngine high = Create(sheet, FxQualityMode.High);
        using FxEngine low = Create(sheet, FxQualityMode.Low);
        SetAmbientCommand ambient = Ambient(SheetAmbient.Layer("test/1-fall", FxParticleMotion.Fall, [new FxSheetSprite(1), new FxSheetSprite(2)], 4f, new FxRange(0.01f, 0.02f), _whole));

        high.Apply(ambient);
        low.Apply(ambient);
        Run(high, seconds: 10);
        Run(low, seconds: 10);

        high.ParticleCount.Should().BeGreaterThan(200);
        ((double)low.ParticleCount / high.ParticleCount).Should().BeApproximately(FxRenderPolicy.LowTierParticleFraction, 0.1);
    }

    [Fact]
    public void AnAutoScene_OnAGpuCanvas_OpensAsFullAsHigh()
    {
        using FxParticleSheet sheet = Sheet();
        using FxEngine high = Create(sheet, FxQualityMode.High);
        using FxEngine auto = Create(sheet, FxQualityMode.Auto);
        SetAmbientCommand ambient = Ambient(SheetAmbient.Layer("test/1-fall", FxParticleMotion.Fall, [new FxSheetSprite(1), new FxSheetSprite(2)], 4f, new FxRange(0.01f, 0.02f), _whole));

        high.Apply(ambient);
        SceneVisualHandler.StartAmbient(auto, ambient, hasGpu: true);

        high.ParticleCount.Should().BeGreaterThan(200, "the scene opens already alive");
        ((double)auto.ParticleCount / high.ParticleCount).Should().BeApproximately(1.0, 0.1, "Auto on a GPU canvas prewarms at High, the tier it then draws at");
    }

    [Fact]
    public void ReducedMotion_ShowsAStillSceneWithNoSheetParticles()
    {
        using FxParticleSheet sheet = Sheet();
        using FxEngine engine = Create(sheet, FxQualityMode.High, reducedMotion: true);

        engine.Apply(Ambient(SheetAmbient.Layer("test/1-rise", FxParticleMotion.Rise, [new FxSheetSprite(4)], 4f, new FxRange(0.01f, 0.02f), _whole)));
        Run(engine, seconds: 5);

        engine.ParticleCount.Should().Be(0);
        engine.IsIdle.Should().BeTrue();
    }

    [Theory]
    [InlineData(FxParticleMotion.Fall, 90f)]
    [InlineData(FxParticleMotion.Rise, -90f)]
    [InlineData(FxParticleMotion.Rain, 100f)]
    public void EachMotion_HeadsItsOwnWay_AndALayersAngleOverridesIt(FxParticleMotion motion, float heading)
    {
        FxAmbientSpec own = SheetAmbient.Layer("test/own", motion, [new FxSheetSprite(1)], 1f, new FxRange(0.01f, 0.02f), _whole);
        FxAmbientSpec turned = SheetAmbient.Layer("test/turned", motion, [new FxSheetSprite(1)], 1f, new FxRange(0.01f, 0.02f), _whole, angle: 128f);

        ((own.Particles.Direction.Min + own.Particles.Direction.Max) / 2f).Should().BeApproximately(heading, 0.5f);
        ((turned.Particles.Direction.Min + turned.Particles.Direction.Max) / 2f).Should().BeApproximately(128f, 0.5f);
        own.Particles.SheetSprites.Should().Equal(new FxSheetSprite(1));
    }

    [Fact]
    public void ALayerOutsideItsLimits_IsRefused()
    {
        ImmutableArray<FxSheetSprite> frames = [new FxSheetSprite(1)];

        FluentActions.Invoking(() => SheetAmbient.Layer("test/none", FxParticleMotion.Fall, [], 1f, new FxRange(0.01f, 0.02f), _whole)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => SheetAmbient.Layer("test/rate", FxParticleMotion.Fall, frames, SheetAmbient.MaxRate + 1f, new FxRange(0.01f, 0.02f), _whole)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => SheetAmbient.Layer("test/size", FxParticleMotion.Fall, frames, 1f, new FxRange(0.01f, SheetAmbient.MaxSize + 0.1f), _whole)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ASheet_DividesIntoItsFrames_AndTheAtlasHoldsEveryOne()
    {
        using FxParticleSheet sheet = Sheet();
        using ParticleAtlas atlas = ParticleAtlas.Create(sheet);

        (sheet.FrameCount, sheet.FrameWidth, sheet.FrameHeight).Should().Be((8, 16, 16));
        sheet.FrameRect(5).Should().Be(SKRectI.Create(16, 16, 16, 16));
        atlas.SheetFrameCount.Should().Be(8);
        Enumerable.Range(0, 8).Select(frame => atlas.Sheet(frame).Source).Should().OnlyHaveUniqueItems();
        FluentActions.Invoking(() => FxParticleSheet.Decode(Png(30, 16), 4, 2)).Should().Throw<InvalidDataException>().WithMessage("*does not divide into 4 x 2 frames*");
    }

    private static SetAmbientCommand Ambient(params FxAmbientSpec[] layers) => new(null, _area) { Layers = [.. layers] };

    private static FxEngine Create(FxParticleSheet sheet, FxQualityMode quality, bool reducedMotion = false) => new(new FxEngineOptions
    {
        Presets = AmbientPresets.CreateLibrary(),
        Quality = quality,
        ReducedMotion = reducedMotion,
        ParticleCapacity = 4096,
        WarmupOnFirstFrame = false,
        ParticleSheet = sheet,
    });

    // A 4 x 2 sheet of 16 px frames, each one solid color.
    private static FxParticleSheet Sheet()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(64, 32, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            for (int frame = 0; frame < _frames.Length; frame++)
            {
                using var paint = new SKPaint { Color = _frames[frame] };
                canvas.DrawRect(SKRect.Create(((frame % 4) * 16) + 2, ((frame / 4) * 16) + 2, 12, 12), paint);
            }
        }

        using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return FxParticleSheet.Decode(data.ToArray(), 4, 2);
    }

    private static byte[] Png(int width, int height)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        bitmap.Erase(SKColors.White);
        using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static void Run(FxEngine engine, double seconds)
    {
        for (int i = 0; i < (int)(seconds / FxClock.FixedDelta); i++)
        {
            engine.Step();
        }
    }
}
