// <copyright file="TrailSample.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>Draws the wardrobe sample with the same path, nodes and material as a live word.</summary>
public static class TrailSample
{
    /// <summary>Draws a settled trace into the supplied rectangle.</summary>
    /// <param name="canvas">Preview surface.</param>
    /// <param name="width">Surface width.</param>
    /// <param name="height">Surface height.</param>
    /// <param name="colors">The selected trace.</param>
    public static void Draw(SKCanvas canvas, float width, float height, FxTrailColors? colors)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var trail = new PathTrail();
        trail.SetPath(ClassicPresets.PathTrail.Trail!, [new FxPoint(width * 0.13f, height * 0.72f), new FxPoint(width * 0.38f, height * 0.30f), new FxPoint(width * 0.62f, height * 0.66f), new FxPoint(width * 0.87f, height * 0.28f)], height * 0.48f, 0);
        using var painter = new TrailPainter();
        painter.Draw(canvas, trail, 0.5, new FxRenderPolicy(FxQuality.High, false), colors);
    }
}
