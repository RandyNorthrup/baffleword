// <copyright file="SpriteSheetTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// Sprite-sheet manifests in the art pipeline's format, frame timing (loop and one-shot) and drawing.
/// </summary>
public sealed class SpriteSheetTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "baffleword-fx-tests", Guid.NewGuid().ToString("N"));

    public SpriteSheetTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void PilotManifest_IceShatter_ParsesEveryField()
    {
        SpriteSheetManifest manifest = ReadPilot("ice_shatter");

        manifest.Name.Should().Be("ice_shatter");
        manifest.Image.Should().Be("ice_shatter_sheet.png");
        manifest.FrameWidth.Should().Be(288);
        manifest.FrameHeight.Should().Be(288);
        manifest.FrameCount.Should().Be(16);
        manifest.Columns.Should().Be(4);
        manifest.Rows.Should().Be(4);
        manifest.Fps.Should().Be(18f);
        manifest.IsLooping.Should().BeFalse();
        manifest.AnchorPoint.Should().Be(new SKPoint(144f, 144f));
        manifest.Anchor!.Kind.Should().Be("tile_center");
        manifest.TileSizePx.Should().Be(192f);
        manifest.TileRect.Should().Equal(48f, 48f, 192f, 192f);
        manifest.SuggestedDurationMs.Should().Be(889f);
    }

    [Fact]
    public void PilotManifests_CoinLoops_AndVineIsReversible()
    {
        ReadPilot("coin_sparkle").IsLooping.Should().BeTrue();
        ReadPilot("vine_overgrow").IsReversible.Should().BeTrue();
    }

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.5 / 18.0, 0)]
    [InlineData(1.0 / 18.0, 1)]
    [InlineData(7.5 / 18.0, 7)]
    [InlineData(15.0 / 18.0, 15)]
    [InlineData(10.0, 15)]
    [InlineData(-1.0, 0)]
    public void OneShot_AdvancesAtTheManifestRate_AndHoldsTheLastFrame(double seconds, int expected)
    {
        SpriteTimeline timeline = SpriteTimeline.For(ReadPilot("ice_shatter"), SpriteClip.Once);

        timeline.At(At(seconds)).Frame.Should().Be(expected);
    }

    [Fact]
    public void OneShot_FinishesAfterEveryFrameHasShown()
    {
        SpriteTimeline timeline = SpriteTimeline.For(ReadPilot("ice_shatter"), SpriteClip.Once);

        timeline.IsFinished(At(15.5 / 18.0)).Should().BeFalse();
        timeline.IsFinished(At(16.0 / 18.0)).Should().BeTrue();
        timeline.Duration.TotalMilliseconds.Should().BeApproximately(888.9, 0.1);
    }

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(7.0 / 12.0, 7)]
    [InlineData(8.0 / 12.0, 0)]
    [InlineData(9.0 / 12.0, 1)]
    [InlineData(100.0 / 12.0, 4)]
    public void Loop_WrapsAround(double seconds, int expected)
    {
        SpriteTimeline timeline = SpriteTimeline.For(ReadPilot("coin_sparkle"), SpriteClip.Loop);

        timeline.At(At(seconds)).Frame.Should().Be(expected);
        timeline.IsFinished(At(seconds)).Should().BeFalse();
    }

    [Fact]
    public void Clip_PlaysAFrameRange_ForwardOrReversed()
    {
        // ice_shatter notes: "play frames 4-16 to shatter" (zero-based 3..15).
        SpriteTimeline shatter = SpriteTimeline.For(ReadPilot("ice_shatter"), SpriteClip.Range(3, 15));
        SpriteTimeline reversed = SpriteTimeline.For(ReadPilot("vine_overgrow"), SpriteClip.Once with { IsReversed = true });

        shatter.At(TimeSpan.Zero).Frame.Should().Be(3);
        shatter.At(At(12.0 / 18.0)).Frame.Should().Be(15);
        shatter.At(At(5.0)).Frame.Should().Be(15);
        shatter.Duration.TotalMilliseconds.Should().BeApproximately(13 * 1000.0 / 18, 0.1);
        reversed.At(TimeSpan.Zero).Frame.Should().Be(reversed.FirstFrame);
        reversed.FirstFrame.Should().Be(ReadPilot("vine_overgrow").FrameCount - 1);
        reversed.LastFrame.Should().Be(0);
    }

    [Theory]
    [InlineData("""{ "frame_width": 8, "frame_height": 8, "frame_count": 4, "columns": 2, "fps": 10 }""")]
    [InlineData("""{ "image": "a.png", "frame_width": 0, "frame_height": 8, "frame_count": 4, "columns": 2, "fps": 10 }""")]
    [InlineData("""{ "image": "a.png", "frame_width": 8, "frame_height": 8, "frame_count": 4, "columns": 2, "fps": -1 }""")]
    [InlineData("""{ "image": "a.png", "frame_width": 8, "frame_height": 8, "frame_count": 5, "columns": 2, "rows": 2, "fps": 10 }""")]
    [InlineData("""{ "image": "a.png", "frame_width": 8, "frame_height": 8, "frame_count": 4, "columns": 2, "fps": 10, "order": "column-major" }""")]
    [InlineData("""{ "image": "a.png", "frame_width": 8, "frame_height": 8, "frame_count": 4, "columns": 2, "fps": 10, "tile_rect": [1, 2] }""")]
    [InlineData("not json")]
    public void InvalidManifests_AreRejected(string json) =>
        FluentActions.Invoking(() => SpriteSheetManifest.Parse(json)).Should().Throw<InvalidDataException>();

    [Fact]
    public void Load_DrawsTheRequestedFrame_AnchoredAndScaledToTheTile()
    {
        string manifestPath = WriteSheet("grid", columns: 4, rows: 2, frameSize: 16);
        using SpriteSheet sheet = SpriteSheet.Load(manifestPath);
        using SKSurface surface = FxTestScene.CreateSurface(64);

        for (int frame = 0; frame < 8; frame++)
        {
            surface.Canvas.Clear(SKColors.Transparent);
            sheet.Draw(surface.Canvas, frame, new SKPoint(32f, 32f), tileSize: 32f);
            using SKPixmap pixmap = surface.PeekPixels();

            pixmap.GetPixelColor(32, 32).Should().Be(FrameColor(frame), $"frame {frame} is drawn at the target");
        }

        // tile_size_px 16 drawn at a 32 px tile doubles the 16 px frame around the center anchor.
        sheet.Placement(new SKPoint(32f, 32f), 32f).Should().Be(new SKRect(16f, 16f, 48f, 48f));
        sheet.FrameRect(5).Should().Be(new SKRect(16f, 16f, 32f, 32f));
    }

    [Fact]
    public void DrawRegion_DrawsPartOfAFrame_IntoItsDestination_AndATrimmedFramesMarginsAsNothing()
    {
        // The Anchor's chain border is cut from its one frame into corners, chain lengths and its anchor: each piece is a
        // region of the frame, in frame pixels, drawn into its own destination.
        string manifestPath = WriteSheet("grid", columns: 4, rows: 2, frameSize: 16);
        using SpriteSheet sheet = SpriteSheet.Load(manifestPath);
        using SKSurface surface = FxTestScene.CreateSurface(64);
        surface.Canvas.Clear(SKColors.Transparent);

        sheet.DrawRegion(surface.Canvas, 5, new SKRect(0f, 0f, 8f, 16f), new SKRect(10f, 10f, 26f, 42f));
        using SKPixmap pixmap = surface.PeekPixels();

        pixmap.GetPixelColor(18, 26).Should().Be(FrameColor(5), "the left half of frame 5, drawn twice its size");
        pixmap.GetPixelColor(30, 26).Alpha.Should().Be(0, "nothing past the destination");

        using SpriteSheet hold = SpriteSheet.Load(Path.Combine(ShippedSprites.SheetsFolder, "anchor_chain_hold_loop", "anchor_chain_hold_loop.json"));
        SKRect box = hold.FrameBox(0);
        using SKSurface whole = FxTestScene.CreateSurface(672);
        using SKSurface pieces = FxTestScene.CreateSurface(672);
        whole.Canvas.Clear(SKColors.Transparent);
        pieces.Canvas.Clear(SKColors.Transparent);
        hold.Draw(whole.Canvas, SpriteFrame.Of(0), new SKRect(0f, 0f, 672f, 672f));
        hold.DrawRegion(pieces.Canvas, 0, new SKRect(0f, 0f, 336f, 672f), new SKRect(0f, 0f, 336f, 672f));
        hold.DrawRegion(pieces.Canvas, 0, new SKRect(336f, 0f, 672f, 672f), new SKRect(336f, 0f, 672f, 672f));
        using SKPixmap a = whole.PeekPixels();
        using SKPixmap b = pieces.PeekPixels();

        box.Left.Should().BeGreaterThan(0f, "control: the frame is trimmed");
        b.GetPixelSpan().ToArray().Should().Equal(a.GetPixelSpan().ToArray(), "two halves of a trimmed frame draw it as the whole does");
    }

    [Fact]
    public void DrawnBox_IsWhatATrimmedSheetsFramesCoverTogether_AndAGridSheetsWholeFrame()
    {
        using SpriteSheet grid = SpriteSheet.Load(WriteSheet("grid", columns: 4, rows: 2, frameSize: 16));
        using SpriteSheet sloth = SpriteSheet.Load(Path.Combine(ShippedSprites.SheetsFolder, "sloth_crawl_loop", "sloth_crawl_loop.json"));

        grid.DrawnBox.Should().Be(new SKRect(0f, 0f, 16f, 16f));
        sloth.DrawnBox.Top.Should().BeGreaterThan(sloth.Manifest.FrameHeight / 2f, "control: the sloth hangs low in its frame");
        Enumerable.Range(0, sloth.Manifest.FrameCount).Select(sloth.FrameBox).Where(box => !box.IsEmpty)
            .Should().OnlyContain(box => sloth.DrawnBox.Contains(box));
    }

    [Fact]
    public void Load_RejectsImagesOutsideTheManifestFolder()
    {
        string manifestPath = Path.Combine(_folder, "escape.json");
        File.WriteAllText(manifestPath, """{ "image": "../outside.png", "frame_width": 8, "frame_height": 8, "frame_count": 1, "columns": 1, "fps": 10 }""");

        FluentActions.Invoking(() => SpriteSheet.Load(manifestPath)).Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void Load_RefusesAnImageNameThatIsNoFileName_AsInvalidData()
    {
        string manifestPath = Path.Combine(_folder, "garbled.json");
        File.WriteAllText(manifestPath, """{ "image": "sheet\u0000.png", "frame_width": 8, "frame_height": 8, "frame_count": 1, "columns": 1, "fps": 10 }""");

        FluentActions.Invoking(() => SpriteSheet.Load(manifestPath)).Should().Throw<InvalidDataException>()
            .WithMessage("*is not a usable file name*", "the library leaves such a sheet out rather than failing to load at all");
    }

    [Fact]
    public void ADisposedSheet_DrawsNothing_AndDoesNotThrow()
    {
        string manifestPath = WriteSheet("gone", columns: 2, rows: 1, frameSize: 16);
        using SpriteSheet sheet = SpriteSheet.Load(manifestPath);
        using SKSurface surface = FxTestScene.CreateSurface(64);
        surface.Canvas.Clear(SKColors.Transparent);
        sheet.Dispose();

        sheet.Draw(surface.Canvas, SpriteFrame.Of(0), new SKRect(0f, 0f, 64f, 64f));
        sheet.Draw(surface.Canvas, 1, new SKPoint(32f, 32f), tileSize: 32f);
        sheet.PrepareFor(null);
        sheet.Dispose();

        sheet.IsDisposed.Should().BeTrue();
        using SKPixmap pixmap = surface.PeekPixels();
        pixmap.GetPixelColor(32, 32).Alpha.Should().Be(0, "a sheet freed as the game closes draws nothing on the render thread");
    }

    [Theory]
    [InlineData(1f, 80f, false)]
    [InlineData(2f, 40f, false)]
    [InlineData(1f, 40f, true)]
    [InlineData(2f, 20f, true)]
    public void AFrameDrawnAtItsSizeOrLarger_IsSampledWithoutMipmaps_ASmallerOneFromItsNearestMipmap(float deviceScale, float size, bool minified)
    {
        // A frame is sampled bilinearly: from the mipmap nearest its size on screen when it is drawn smaller than its
        // pixels (the canvas's scale counts), from its own pixels otherwise. Blending two mipmaps (trilinear) changes next
        // to nothing a player can see and costs several times as much on the software renderer: a storm's 912 px band of
        // clouds took about 7.5 ms a frame with it, 1.3 ms without, and a skin drawn at a tile's size 0.36 ms, 0.04 ms.
        SpriteSheetManifest manifest = SpriteSheetManifest.Parse(
            """{ "image": "noise.png", "frame_width": 64, "frame_height": 64, "frame_count": 1, "columns": 1, "fps": 10 }""");
        using SKImage image = Noise(64);
        using var sheet = new SpriteSheet(image, manifest);
        var destination = new SKRect(3f, 5f, 3f + size, 5f + size);
        SKMipmapMode expectedMode = minified ? SKMipmapMode.Nearest : SKMipmapMode.None;

        byte[] drawn = Render(deviceScale, canvas => sheet.Draw(canvas, SpriteFrame.Of(0), destination));
        byte[] expected = Render(deviceScale, canvas => canvas.DrawImage(image, new SKRect(0f, 0f, 64f, 64f), destination, new SKSamplingOptions(SKFilterMode.Linear, expectedMode)));
        byte[] trilinear = Render(deviceScale, canvas => canvas.DrawImage(image, new SKRect(0f, 0f, 64f, 64f), destination, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)));

        expected.Should().NotEqual(trilinear, "control: trilinear sampling draws this noise differently");
        drawn.Should().Equal(expected, minified ? "a frame drawn smaller than its pixels is sampled from its nearest mipmap" : "a frame drawn at its size or larger is sampled from its own pixels");
    }

    [Theory]
    [InlineData(false, false, SKMipmapMode.None)]
    [InlineData(true, false, SKMipmapMode.None)]
    [InlineData(false, true, SKMipmapMode.Nearest)]
    [InlineData(true, true, SKMipmapMode.Linear)]
    public void TheSampling_IsChosenByThePath_AndByTheFramesSizeOnScreen(bool onGpu, bool minified, SKMipmapMode mipmaps)
    {
        // A frame drawn at its size or larger never needs mipmaps; a smaller one blends two on a
        // GPU texture, where that costs next to nothing and never pops between levels as a frame scales, and takes the
        // nearest one on the software renderer, where blending costs several times as much.
        SKSamplingOptions sampling = SpriteSheet.SamplingFor(onGpu, minified);

        (sampling.Filter, sampling.Mipmap).Should().Be((SKFilterMode.Linear, mipmaps), "the sampling suits the path and the frame's size on screen");
    }

    [Theory]
    [InlineData(32, 32)]
    [InlineData(64, 33)]
    [InlineData(80, 32)]
    public void Constructor_RejectsAnImageThatIsNotItsGrid(int width, int height)
    {
        SpriteSheetManifest manifest = SpriteSheetManifest.Parse(
            """{ "image": "a.png", "frame_width": 16, "frame_height": 16, "frame_count": 8, "columns": 4, "fps": 10 }""");
        using var bitmap = new SKBitmap(width, height);
        SKImage image = SKImage.FromBitmap(bitmap);

        FluentActions.Invoking(() => new SpriteSheet(image, manifest)).Should().Throw<InvalidDataException>().WithMessage("*its frame grid is 64x32*");
        image.Dispose();
    }

    private static TimeSpan At(double seconds) => TimeSpan.FromSeconds(seconds);

    // A square of hashed noise, so any two samplings draw it differently.
    private static SKImage Noise(int size)
    {
        using var bitmap = new SKBitmap(size, size, SKColorType.Rgba8888, SKAlphaType.Premul);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                uint hash = unchecked(((uint)x * 2654435761u) ^ ((uint)y * 2246822519u));
                bitmap.SetPixel(x, y, new SKColor((byte)hash, (byte)(hash >> 8), (byte)(hash >> 16), 255));
            }
        }

        return SKImage.FromBitmap(bitmap);
    }

    // Draws on a 192 px surface scaled by the device's scale, and returns its pixels.
    private static byte[] Render(float deviceScale, Action<SKCanvas> draw)
    {
        using SKSurface surface = FxTestScene.CreateSurface(192);
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.Scale(deviceScale);
        draw(surface.Canvas);
        using SKPixmap pixmap = surface.PeekPixels();
        return pixmap.GetPixelSpan().ToArray();
    }

    private static SpriteSheetManifest ReadPilot(string name) =>
        SpriteSheetManifest.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "Sprites", name + ".json")));

    private static SKColor FrameColor(int frame) => new((byte)(30 * (frame + 1)), (byte)(255 - (25 * frame)), (byte)(frame % 2 == 0 ? 40 : 200), 255);

    private string WriteSheet(string name, int columns, int rows, int frameSize)
    {
        using var bitmap = new SKBitmap(columns * frameSize, rows * frameSize, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint())
        {
            for (int frame = 0; frame < columns * rows; frame++)
            {
                paint.Color = FrameColor(frame);
                canvas.DrawRect((frame % columns) * frameSize, (frame / columns) * frameSize, frameSize, frameSize, paint);
            }
        }

        using (SKData png = bitmap.Encode(SKEncodedImageFormat.Png, 100))
        using (FileStream file = File.Create(Path.Combine(_folder, name + ".png")))
        {
            png.SaveTo(file);
        }

        string manifestPath = Path.Combine(_folder, name + ".json");
        string json = $$"""
            {
              "name": "{{name}}", "image": "{{name}}.png", "frame_width": {{frameSize}}, "frame_height": {{frameSize}},
              "frame_count": {{columns * rows}}, "columns": {{columns}}, "rows": {{rows}}, "order": "row-major",
              "fps": 12, "loop": true, "tile_size_px": {{frameSize}}
            }
            """;
        File.WriteAllText(manifestPath, json);
        return manifestPath;
    }
}
