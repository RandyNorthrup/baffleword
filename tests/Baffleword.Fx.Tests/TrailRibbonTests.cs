// <copyright file="TrailRibbonTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Baffleword.Fx.Engine;
using SkiaSharp;
using Xunit;

/// <summary>
/// The word trail is a wide glowing ribbon (its body at least 0.3 of a tile and its glow at least 0.75),
/// with a glowing node on every traced tile and a larger one at the head, drawn in the showing look's trail colors, or
/// in the classic colors where the look sets none. Measured on the pixels of a rendered trail.
/// </summary>
public sealed class TrailRibbonTests
{
    // One tile is 100 px, so a share of a tile reads directly as pixels.
    private const float Unit = 100f;
    private const int Size = 400;
    private const float Row = 200f;

    private static readonly SKPoint[] _tiles = [new(50f, Row), new(200f, Row), new(350f, Row)];

    [Fact]
    public void TheRibbon_IsWide_ItsBodyAThirdOfATile_AndItsGlowThreeQuarters()
    {
        // Glow green, body and core red, no outline: the ribbon's layers can be told apart by color.
        using SKBitmap trail = Render(new FxTrailColors(SKColors.Transparent, SKColors.Lime, SKColors.Red, SKColors.Red));
        int column = (int)((_tiles[0].X + _tiles[1].X) / 2f);

        int body = Enumerable.Range(0, Size).Count(y => IsRed(trail.GetPixel(column, y)));
        int glow = Enumerable.Range(0, Size).Count(y => trail.GetPixel(column, y).Alpha > 128);

        body.Should().BeGreaterThanOrEqualTo((int)(0.3f * Unit) - 1, "the body is at least 0.3 of a tile wide");
        glow.Should().BeGreaterThanOrEqualTo((int)(0.75f * Unit), "the glow is at least 0.75 of a tile wide");
    }

    [Fact]
    public void EveryTracedTile_GetsANode_WithADarkRing_AndTheHeadALargerOne()
    {
        // A black outline and a white core: on the path's center line a node's dark ring interrupts the white core.
        using SKBitmap trail = Render(new FxTrailColors(SKColors.Black, SKColors.Transparent, SKColors.Gray, SKColors.White));

        foreach (SKPoint tile in _tiles.Take(2))
        {
            Luminance(trail.GetPixel((int)(tile.X + (0.175f * Unit)), (int)Row)).Should().BeLessThan(60, $"the tile at {tile.X} has a ringed node");
        }

        Luminance(trail.GetPixel((int)((_tiles[0].X + _tiles[1].X) / 2f), (int)Row)).Should().BeGreaterThan(200, "between nodes the line shows its bright core");
        Luminance(trail.GetPixel((int)(_tiles[2].X - (0.175f * Unit)), (int)Row)).Should().BeGreaterThan(100, "the head's node is larger, so its ring lies further out");
        Luminance(trail.GetPixel((int)(_tiles[2].X - (0.22f * Unit)), (int)Row)).Should().BeLessThan(60, "the head's ring");
    }

    [Fact]
    public void TheTrail_TakesTheLooksColours_OrKeepsItsOwn()
    {
        using SKBitmap classic = Render(null);
        using SKBitmap looks = Render(new FxTrailColors(SKColors.Black, SKColors.Transparent, SKColors.Magenta, SKColors.White));
        int column = (int)((_tiles[0].X + _tiles[1].X) / 2f);
        int y = (int)(Row + (0.1f * Unit));

        SKColor own = classic.GetPixel(column, y);
        SKColor look = looks.GetPixel(column, y);

        look.Should().Be(SKColors.Magenta, "the body is drawn in the look's TrailBody color");
        own.Should().NotBe(SKColors.Magenta);
        (own.Blue > own.Red).Should().BeTrue("the classic trail's body is pale blue");
    }

    [Fact]
    public void TheEngine_KeepsTheLatestTrailColours_AndClearsThem()
    {
        using FxEngine engine = FxTestScene.CreateEngine();
        var colours = new FxTrailColors(SKColors.Black, SKColors.Gold, SKColors.LightCyan, SKColors.White);

        engine.Apply(new SetTrailColorsCommand(colours));
        engine.TrailColors.Should().Be(colours);
        engine.Apply(new SetTrailColorsCommand(null));
        engine.TrailColors.Should().BeNull();
    }

    private static bool IsRed(SKColor color) => color.Red > 200 && color.Green < 60 && color.Blue < 60;

    private static int Luminance(SKColor color) => ((color.Red * 2126) + (color.Green * 7152) + (color.Blue * 722)) / 10000;

    // The trail over three tiles in a row, its head settled on the last, drawn at Low (no blur), on a black canvas.
    private static SKBitmap Render(FxTrailColors? colors)
    {
        using var engine = new FxEngine(new FxEngineOptions { Quality = FxQualityMode.Low, WarmupOnFirstFrame = false });
        if (colors is { } given)
        {
            engine.Apply(new SetTrailColorsCommand(given));
        }

        engine.Apply(new PathUpdatedCommand([.. _tiles.Select(tile => new FxPoint(tile.X, tile.Y))], Unit));
        for (int i = 0; i < 30; i++)
        {
            engine.Step();
        }

        using var surface = SKSurface.Create(new SKImageInfo(Size, Size, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Black.WithAlpha(0));
        engine.Render(surface.Canvas, new FxRenderContext(null, Size, Size, 1f));
        var bitmap = new SKBitmap(new SKImageInfo(Size, Size, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0).Should().BeTrue();
        return bitmap;
    }
}
