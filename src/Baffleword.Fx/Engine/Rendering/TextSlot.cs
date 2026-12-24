// <copyright file="TextSlot.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// One cached, pre-styled label raster. Labels are rasterized once and then only scaled and faded: drawing styled
/// text at a new size every frame costs glyph-cache misses and blurred masks, which stalled the GPU in the spike.
/// </summary>
internal sealed class TextSlot : IDisposable
{
    /// <summary>Gets the backing surface, reused while large enough.</summary>
    public SKSurface? Surface { get; private set; }

    /// <summary>Gets or sets the snapshot drawn each frame.</summary>
    public SKImage? Image { get; set; }

    /// <summary>Gets or sets the rasterized text.</summary>
    public string? Text { get; set; }

    /// <summary>Gets or sets the font size key (quarter pixels).</summary>
    public int FontKey { get; set; }

    /// <summary>Gets or sets the raster scale key (quarters).</summary>
    public int ScaleKey { get; set; }

    /// <summary>Gets or sets the fill color the label was rasterized with.</summary>
    public SKColor Fill { get; set; }

    /// <summary>Gets or sets the frame the slot was last drawn in.</summary>
    public long LastUsedFrame { get; set; } = -1;

    /// <summary>Gets the surface width in device pixels.</summary>
    public int Width { get; private set; }

    /// <summary>Gets the surface height in device pixels.</summary>
    public int Height { get; private set; }

    /// <summary>
    /// Makes sure the backing surface is at least the given size, replacing it when too small.
    /// </summary>
    /// <param name="width">The needed width in device pixels.</param>
    /// <param name="height">The needed height in device pixels.</param>
    /// <param name="context">The render context whose backend the surface must use.</param>
    /// <returns>The surface.</returns>
    public SKSurface EnsureSurface(int width, int height, FxRenderContext context)
    {
        if (Surface is not null && Width >= width && Height >= height)
        {
            return Surface;
        }

        Reset();
        Surface = context.CreateOffscreen(width, height);
        Width = width;
        Height = height;
        return Surface;
    }

    /// <summary>
    /// Releases the surface and snapshot, for example when the GPU context changes.
    /// </summary>
    public void Reset()
    {
        Image?.Dispose();
        Image = null;
        Surface?.Dispose();
        Surface = null;
        Width = 0;
        Height = 0;
        Text = null;
        LastUsedFrame = -1;
    }

    /// <inheritdoc/>
    public void Dispose() => Reset();
}
