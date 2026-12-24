// <copyright file="SceneRendererTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using System.Globalization;
using AwesomeAssertions;
using Baffleword.Fx.Engine;
using Baffleword.Fx.Scenes;
using SkiaSharp;
using Xunit;

/// <summary>
/// Drawing a scene: the picture is composed once per screen size (crop, depth of field behind the content, tint and
/// vignette) and then blitted; a still frame shows each point of the painting where <see cref="SceneRenderer.StillCrop"/>
/// puts it, at any pixel scale; the drift moves the picture by its depth map, so the near parts shift and the parts at
/// the middle depth stay put.
/// </summary>
public sealed class SceneRendererTests
{
    private const int Width = 300;
    private const int Height = 200;
    private const int MasterWidth = 1536;
    private const int MasterHeight = 1024;

    // Half a mark's side, in master pixels, and how far (in screen pixels) a drawn mark may sit from its point.
    private const int MarkHalf = 6;
    private const float MarkTolerance = 0.5f;

    private static readonly SceneLayout _plain = SceneLayout.Default with { DepthOfField = 0f, Vignette = 0f, Parallax = SceneLayout.MaxParallax };

    // Points of the master, marked on it: its middle and points toward its corners and edges that every tested screen
    // still shows, where a frame that is a little off shows most.
    private static readonly SKPoint[] _marks =
    [
        new(240, 200), new(768, 200), new(1296, 200),
        new(240, 512), new(768, 512), new(1296, 512),
        new(240, 824), new(768, 824), new(1296, 824),
    ];

    private static readonly byte[] _marked = Marked();

    [Theory]
    [InlineData(1200, 800, 1f)]
    [InlineData(1280, 720, 1f)]
    [InlineData(1440, 900, 1f)]
    [InlineData(1280, 800, 1f)]
    [InlineData(1024, 768, 1.25f)]
    [InlineData(1280, 800, 1.5f)]
    [InlineData(960, 540, 2f)]
    public void AStillFrame_DrawsEachPointOfThePainting_WhereItsStillCropPutsIt(int width, int height, float pixelScale)
    {
        // The tabletop's frame (its safe area and drift), without the soft focus and vignette, so the marks stay crisp.
        SceneLayout layout = SceneLayout.Default with { DepthOfField = 0f, Vignette = 0f };
        SceneCrop crop = SceneRenderer.StillCrop(layout, MasterWidth, MasterHeight, width, height, pixelScale);
        using SKBitmap frame = RenderMarked(layout, width, height, pixelScale);

        List<string> misplaced = [];
        foreach (SKPoint mark in _marks)
        {
            var expected = new SKPoint((mark.X - crop.Source.X) * crop.Scale, (mark.Y - crop.Source.Y) * crop.Scale);
            SKPoint? drawn = MarkAt(frame, expected, pixelScale);
            if (drawn is not { } at || MathF.Abs(at.X - expected.X) > MarkTolerance || MathF.Abs(at.Y - expected.Y) > MarkTolerance)
            {
                misplaced.Add(string.Create(CultureInfo.InvariantCulture, $"({mark.X}, {mark.Y}) belongs at ({expected.X:F2}, {expected.Y:F2}) and is drawn {(drawn is { } point ? $"at ({point.X:F2}, {point.Y:F2})" : "nowhere near")}"));
            }
        }

        misplaced.Should().BeEmpty();
    }

    [Fact]
    public void TheStillCrop_SaysWhetherTheScreenShowsTheWholeSafeArea()
    {
        SceneRenderer.StillCrop(SceneLayout.Default, MasterWidth, MasterHeight, 1200, 800, 1f).SafeAreaVisible.Should().BeTrue();
        SceneRenderer.StillCrop(SceneLayout.Default, MasterWidth, MasterHeight, 2560, 1080, 1f).SafeAreaVisible
            .Should().BeFalse("an ultrawide screen cuts the safe area's top and bottom");
    }

    [Theory]
    [InlineData(0f, 800f, 1f)]
    [InlineData(1280f, float.NaN, 1f)]
    [InlineData(1280f, 800f, 0f)]
    [InlineData(1280f, 800f, float.PositiveInfinity)]
    public void TheStillCrop_RefusesAScreenWithoutASize_OrAPixelScale(float width, float height, float pixelScale)
    {
        Action act = () => SceneRenderer.StillCrop(SceneLayout.Default, MasterWidth, MasterHeight, width, height, pixelScale);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ThePicture_IsComposedOncePerScreenSize_ThenOnlyBlitted()
    {
        SceneTextures textures = SceneTextures.Decode(Checkerboard(), null);
        using var renderer = new SceneRenderer();
        using SKSurface surface = Surface(Width, Height);
        var context = new FxRenderContext(null, Width, Height, 1f);
        try
        {
            for (int frame = 0; frame < 10; frame++)
            {
                renderer.Draw(surface.Canvas, textures, SceneLayout.Default, SKColors.Transparent, context, default, drifting: false);
            }

            renderer.CompositesBuilt.Should().Be(1);
            using SKSurface wider = Surface(Width + 40, Height);
            renderer.Draw(wider.Canvas, textures, SceneLayout.Default, SKColors.Transparent, new FxRenderContext(null, Width + 40, Height, 1f), default, drifting: false);
            renderer.CompositesBuilt.Should().Be(2, "a new size composes the picture again");
        }
        finally
        {
            textures.Release();
        }
    }

    [Fact]
    public void TheVignette_DarkensTheCorners_AndLeavesTheMiddle()
    {
        using SKBitmap frame = Render(SceneLayout.Default with { DepthOfField = 0f, Vignette = 0.6f }, Solid(SKColors.White), null, default, drifting: false);

        frame.GetPixel(Width / 2, Height / 2).Red.Should().BeGreaterThan(250);
        frame.GetPixel(2, 2).Red.Should().BeLessThan(180);
    }

    [Fact]
    public void TheDepthOfField_SoftensTheSceneBehindTheContent_ButNotAtTheEdges()
    {
        using SKBitmap frame = Render(SceneLayout.Default with { DepthOfField = 1f, Vignette = 0f, ContentWidth = 0.5f, ContentHeight = 0.5f }, Checkerboard(), null, default, drifting: false);

        double middle = Spread(frame, new SKRectI((Width / 2) - 15, (Height / 2) - 15, (Width / 2) + 15, (Height / 2) + 15));
        double edge = Spread(frame, new SKRectI(4, 4, 34, 34));

        edge.Should().BeGreaterThan(100, "control: the checkerboard is sharp away from the content");
        middle.Should().BeLessThan(edge / 4, "behind the content the picture is the soft copy");
    }

    [Fact]
    public void TheDrift_ShiftsTheNearParts_AndLeavesTheMiddleDepthStill()
    {
        // Near (white) on the left half, the middle depth (gray) on the right.
        byte[] depth = Halves(SKColors.White, new SKColor(128, 128, 128));
        using SKBitmap still = Render(_plain, Checkerboard(), depth, default, drifting: false);
        using SKBitmap drifted = Render(_plain, Checkerboard(), depth, new FxPoint(4f, 0f), drifting: true);

        int nearChanged = Changed(still, drifted, new SKRectI(20, 20, (Width / 2) - 20, Height - 20));
        int middleChanged = Changed(still, drifted, new SKRectI((Width / 2) + 20, 20, Width - 20, Height - 20));

        nearChanged.Should().BeGreaterThan(1000, "the near half moves with the drift");
        middleChanged.Should().BeLessThan(20, "the middle depth stays where it is");
    }

    [Fact]
    public void WithoutADepthMap_TheSceneNeverDrifts()
    {
        using SKBitmap still = Render(_plain, Checkerboard(), null, default, drifting: false);
        using SKBitmap asked = Render(_plain, Checkerboard(), null, new FxPoint(6f, 3f), drifting: true);

        Changed(still, asked, new SKRectI(0, 0, Width, Height)).Should().Be(0);
    }

    private static SKBitmap Render(SceneLayout layout, byte[] scene, byte[]? depth, FxPoint drift, bool drifting)
    {
        SceneTextures textures = SceneTextures.Decode(scene, depth);
        try
        {
            using var renderer = new SceneRenderer();
            using SKSurface surface = Surface(Width, Height);
            renderer.Draw(surface.Canvas, textures, layout, SKColors.Transparent, new FxRenderContext(null, Width, Height, 1f), drift, drifting);
            var bitmap = new SKBitmap(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
            surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
            return bitmap;
        }
        finally
        {
            textures.Release();
        }
    }

    // A still frame of the marked master on a screen, in device pixels.
    private static SKBitmap RenderMarked(SceneLayout layout, int width, int height, float pixelScale)
    {
        SceneTextures textures = SceneTextures.Decode(_marked, null);
        try
        {
            using var renderer = new SceneRenderer();
            int deviceWidth = (int)MathF.Ceiling(width * pixelScale);
            int deviceHeight = (int)MathF.Ceiling(height * pixelScale);
            using SKSurface surface = Surface(deviceWidth, deviceHeight);
            surface.Canvas.Scale(pixelScale);
            renderer.Draw(surface.Canvas, textures, layout, SKColors.Transparent, new FxRenderContext(null, width, height, pixelScale), default, drifting: false);
            var bitmap = new SKBitmap(deviceWidth, deviceHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
            surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
            return bitmap;
        }
        finally
        {
            textures.Release();
        }
    }

    // The center, in screen (device-independent) pixels, of the mark drawn near a point, each device pixel weighted by
    // how magenta it is; null when no mark is drawn near there.
    private static SKPoint? MarkAt(SKBitmap frame, SKPoint near, float pixelScale)
    {
        const float Reach = 24f;
        const double Least = 255 * 20;
        int left = Math.Max(0, (int)MathF.Floor((near.X - Reach) * pixelScale));
        int top = Math.Max(0, (int)MathF.Floor((near.Y - Reach) * pixelScale));
        int right = Math.Min(frame.Width, (int)MathF.Ceiling((near.X + Reach) * pixelScale));
        int bottom = Math.Min(frame.Height, (int)MathF.Ceiling((near.Y + Reach) * pixelScale));
        double total = 0;
        double x = 0;
        double y = 0;
        for (int row = top; row < bottom; row++)
        {
            for (int column = left; column < right; column++)
            {
                SKColor pixel = frame.GetPixel(column, row);
                int weight = Math.Min(pixel.Red, pixel.Blue) - pixel.Green;
                if (weight > 0)
                {
                    total += weight;
                    x += weight * (column + 0.5);
                    y += weight * (row + 0.5);
                }
            }
        }

        return total < Least ? null : new SKPoint((float)(x / total / pixelScale), (float)(y / total / pixelScale));
    }

    // A 1536 x 1024 gray master with a small magenta square centered on each marked point.
    private static byte[] Marked()
    {
        using var bitmap = new SKBitmap(MasterWidth, MasterHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(96, 96, 96));
            using var magenta = new SKPaint { Color = new SKColor(255, 0, 255) };
            foreach (SKPoint mark in _marks)
            {
                canvas.DrawRect(mark.X - MarkHalf, mark.Y - MarkHalf, 2 * MarkHalf, 2 * MarkHalf, magenta);
            }
        }

        return Encode(bitmap);
    }

    private static SKSurface Surface(int width, int height) =>
        SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));

    private static byte[] Solid(SKColor color) => SceneTexturesTests.Png(Width, Height, color);

    private static byte[] Checkerboard()
    {
        using var bitmap = new SKBitmap(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                bitmap.SetPixel(x, y, ((x / 3) + (y / 3)) % 2 == 0 ? SKColors.Black : SKColors.White);
            }
        }

        return Encode(bitmap);
    }

    private static byte[] Halves(SKColor left, SKColor right)
    {
        using var bitmap = new SKBitmap(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                bitmap.SetPixel(x, y, x < Width / 2 ? left : right);
            }
        }

        return Encode(bitmap);
    }

    private static byte[] Encode(SKBitmap bitmap)
    {
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static int Changed(SKBitmap a, SKBitmap b, SKRectI area)
    {
        int changed = 0;
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                SKColor p = a.GetPixel(x, y);
                SKColor q = b.GetPixel(x, y);
                changed += Math.Abs(p.Red - q.Red) + Math.Abs(p.Green - q.Green) + Math.Abs(p.Blue - q.Blue) > 24 ? 1 : 0;
            }
        }

        return changed;
    }

    // The spread between the darkest and the lightest red value in an area.
    private static double Spread(SKBitmap bitmap, SKRectI area)
    {
        int low = 255;
        int high = 0;
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                int red = bitmap.GetPixel(x, y).Red;
                low = Math.Min(low, red);
                high = Math.Max(high, red);
            }
        }

        return high - low;
    }
}
