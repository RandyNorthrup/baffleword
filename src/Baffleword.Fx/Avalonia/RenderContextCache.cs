// <copyright file="RenderContextCache.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

using Baffleword.Fx.Engine;
using global::Avalonia;
using SkiaSharp;

/// <summary>Keeps a visual's render context between frames, so a frame that changes nothing allocates nothing.</summary>
internal sealed class RenderContextCache
{
    private const float SizeTolerance = 0.01f;
    private FxRenderContext? _context;

    /// <summary>Tells whether two lengths are the same for drawing.</summary>
    /// <param name="a">One length.</param>
    /// <param name="b">The other.</param>
    /// <returns><see langword="true"/> when they differ by less than a hundredth.</returns>
    public static bool Near(float a, float b) => MathF.Abs(a - b) < SizeTolerance;

    /// <summary>Gets the context for a frame: the last one while the canvas stays the same, else a new one.</summary>
    /// <param name="gpu">The canvas's GPU context, or <see langword="null"/> when the CPU draws.</param>
    /// <param name="size">The visual's size.</param>
    /// <param name="canvas">The canvas, for its display scale.</param>
    /// <returns>The context.</returns>
    public FxRenderContext For(GRRecordingContext? gpu, Vector size, SKCanvas canvas)
    {
        float width = (float)size.X;
        float height = (float)size.Y;
        float pixelScale = PixelScaleOf(canvas);
        FxRenderContext? current = _context;
        if (current is null || !ReferenceEquals(current.Gpu, gpu) || !Near(current.Width, width)
            || !Near(current.Height, height) || !Near(current.PixelScale, pixelScale))
        {
            current = new FxRenderContext(gpu, width, height, pixelScale);
            _context = current;
        }

        return current;
    }

    /// <summary>Forgets the context, when its GPU context goes away.</summary>
    public void Clear() => _context = null;

    private static float PixelScaleOf(SKCanvas canvas)
    {
        SKMatrix matrix = canvas.TotalMatrix;
        float scale = MathF.Sqrt((matrix.ScaleX * matrix.ScaleX) + (matrix.SkewY * matrix.SkewY));
        return scale > 0f ? scale : 1f;
    }
}
