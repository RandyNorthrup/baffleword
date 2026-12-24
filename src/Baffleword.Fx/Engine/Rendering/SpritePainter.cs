// <copyright file="SpritePainter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Draws the world's playing sprite sheets from the sprite library: a one-shot with its art's tile on the tile it
/// plays over, and a flying coin at its point on the arc, eased in and out, sized from its tile and its release scale,
/// shrinking toward the counter it lands in, its clip carrying on from the frame it was released on. Instances that
/// haven't started (a coin waiting its turn) and sheets the library lacks draw nothing.
/// </summary>
internal static class SpritePainter
{
    /// <summary>
    /// The tiles across a flying coin's art tile is drawn as it leaves when its collect sheet gives no release scale
    /// (the coin itself is half of its art's tile).
    /// </summary>
    public const float FlightScale = 1.25f;

    /// <summary>The share of its starting size a flying coin has shrunk to as it lands.</summary>
    public const float ArrivalScale = 0.4f;

    /// <summary>
    /// Draws the sprites.
    /// </summary>
    /// <param name="canvas">The target canvas, in layer coordinates.</param>
    /// <param name="sprites">The playing instances, in start order.</param>
    /// <param name="library">The sheets, or <see langword="null"/> for none.</param>
    /// <param name="time">The world time to draw.</param>
    /// <param name="gpu">The GPU context the sheets draw through, or <see langword="null"/> for raster.</param>
    public static void Draw(SKCanvas canvas, ReadOnlySpan<SpriteInstance> sprites, SpriteLibrary? library, double time, GRRecordingContext? gpu)
    {
        if (library is null)
        {
            return;
        }

        foreach (ref readonly SpriteInstance item in sprites)
        {
            double elapsed = time - item.Start;
            if (elapsed < 0 || !library.TryGet(item.Sheet, out SpriteSheet? sheet))
            {
                continue;
            }

            sheet.PrepareFor(gpu);
            if (item.IsFlight)
            {
                SpriteFrame spin = item.Timeline.At(TimeSpan.FromSeconds(elapsed + item.ClipOffset));
                float progress = Ease.InOutCubic(Ease.Clamp01((float)(elapsed / item.Duration)));
                float size = item.Unit * item.Scale * Ease.Lerp(1f, ArrivalScale, progress);
                sheet.Draw(canvas, spin, sheet.Placement(SpritePool.FlightPoint(in item, progress), size));
            }
            else
            {
                SpriteFrame frame = item.Timeline.At(TimeSpan.FromSeconds(elapsed));
                sheet.Draw(canvas, frame, sheet.PlacementOnTile(item.IsSweep ? SweptTile(in item, elapsed) : item.Tile));
            }
        }
    }

    /// <summary>
    /// Gets where a swept sprite's art is now: evenly between where it started and where it ends, over its clip.
    /// </summary>
    /// <param name="item">The sprite.</param>
    /// <param name="elapsed">Its play time, in seconds.</param>
    /// <returns>The rectangle its art is placed on.</returns>
    internal static SKRect SweptTile(in SpriteInstance item, double elapsed)
    {
        double length = item.Timeline.Duration.TotalSeconds;
        float progress = length > 0 ? Ease.Clamp01((float)(elapsed / length)) : 1f;
        return new SKRect(
            Ease.Lerp(item.Tile.Left, item.SweptTo.Left, progress),
            Ease.Lerp(item.Tile.Top, item.SweptTo.Top, progress),
            Ease.Lerp(item.Tile.Right, item.SweptTo.Right, progress),
            Ease.Lerp(item.Tile.Bottom, item.SweptTo.Bottom, progress));
    }
}
