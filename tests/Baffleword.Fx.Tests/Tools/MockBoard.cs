// <copyright file="MockBoard.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests.Tools;

using Baffleword.Fx.Engine;
using SkiaSharp;

/// <summary>
/// Paints a stand-in for the game board (card, tiles, letters) in the app's light or dark palette, so stills and
/// benchmarks show effects in context.
/// </summary>
internal static class MockBoard
{
    private const string Letters = "STARPEOKLAMIQNUE";

    public static void Draw(SKCanvas canvas, bool dark, IReadOnlySet<int> selected)
    {
        canvas.Clear(dark ? FxColors.Hex(0x1A1F26) : FxColors.Hex(0xF7F9FC));
        using var card = new SKPaint { IsAntialias = true, Color = dark ? FxColors.Hex(0x232A33) : SKColors.White };
        using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 8f);
        using var shadow = new SKPaint
        {
            IsAntialias = true,
            Color = new SKColor(0, 0, 0, dark ? (byte)90 : (byte)24),
            MaskFilter = blur,
        };
        var cardRect = new SKRect(28f, 28f, 334f, 334f);
        canvas.DrawRoundRect(new SKRect(28f, 32f, 334f, 338f), 12f, 12f, shadow);
        canvas.DrawRoundRect(cardRect, 12f, 12f, card);

        using var tile = new SKPaint { IsAntialias = true };
        using var border = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2f };
        using var letter = new SKPaint { IsAntialias = true };
        using var font = new SKFont(FxFonts.Display, FxTestScene.TileSize * 0.5f);
        for (int i = 0; i < FxTestScene.Board.Tiles.Length; i++)
        {
            FxRect r = FxTestScene.Board.Tiles[i];
            var rect = new SKRect(r.X, r.Y, r.Right, r.Bottom);
            bool isSelected = selected.Contains(i);
            tile.Color = isSelected ? ClassicPalette.Blue : TileColor(dark);
            border.Color = isSelected ? ClassicPalette.Blue : BorderColor(dark);
            letter.Color = isSelected ? SKColors.White : LetterColor(dark);
            canvas.DrawRoundRect(rect, 8f, 8f, tile);
            canvas.DrawRoundRect(rect, 8f, 8f, border);
            string text = Letters[i].ToString();
            float width = font.MeasureText(text);
            canvas.DrawText(text, rect.MidX - (width / 2f), rect.MidY + (font.Size * 0.36f), font, letter);
        }
    }

    private static SKColor TileColor(bool dark) => dark ? FxColors.Hex(0x2E3845) : SKColors.White;

    private static SKColor BorderColor(bool dark) => dark ? FxColors.Hex(0x3D4551) : FxColors.Hex(0xB8D8F0);

    private static SKColor LetterColor(bool dark) => dark ? FxColors.Hex(0xE6EBF2) : FxColors.Hex(0x3D4551);
}
