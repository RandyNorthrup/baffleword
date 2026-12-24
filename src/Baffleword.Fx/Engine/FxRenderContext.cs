// <copyright file="FxRenderContext.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// What the host tells the engine about the canvas it renders into: the GPU context (if any), the layer size in
/// device-independent pixels and the device pixel scale. Valid only for the frame it was created for.
/// </summary>
public sealed class FxRenderContext
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FxRenderContext"/> class.
    /// </summary>
    /// <param name="gpu">The GPU context of the host canvas, or <see langword="null"/> for a raster canvas.</param>
    /// <param name="width">The layer width in device-independent pixels.</param>
    /// <param name="height">The layer height in device-independent pixels.</param>
    /// <param name="pixelScale">Device pixels per device-independent pixel.</param>
    public FxRenderContext(GRRecordingContext? gpu, float width, float height, float pixelScale = 1f)
    {
        Gpu = gpu;
        Width = Math.Max(0f, width);
        Height = Math.Max(0f, height);
        PixelScale = pixelScale > 0f ? pixelScale : 1f;
    }

    /// <summary>Gets the GPU context of the host canvas, or <see langword="null"/> for a raster canvas.</summary>
    public GRRecordingContext? Gpu { get; }

    /// <summary>Gets a value indicating whether the host canvas is GPU-backed.</summary>
    public bool HasGpu => Gpu is not null;

    /// <summary>Gets the layer width in device-independent pixels.</summary>
    public float Width { get; }

    /// <summary>Gets the layer height in device-independent pixels.</summary>
    public float Height { get; }

    /// <summary>Gets the device pixels per device-independent pixel.</summary>
    public float PixelScale { get; }

    /// <summary>
    /// Creates an offscreen surface on the same backend as the host canvas (a GPU texture when possible).
    /// </summary>
    /// <param name="width">The width in device pixels.</param>
    /// <param name="height">The height in device pixels.</param>
    /// <returns>A new surface owned by the caller.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1508:Avoid dead conditional code",
        Justification = "SkiaSharp annotates SKSurface.Create as non-null, but it returns null when the backend cannot allocate.")]
    public SKSurface CreateOffscreen(int width, int height)
    {
        var info = new SKImageInfo(Math.Max(1, width), Math.Max(1, height), SKColorType.Rgba8888, SKAlphaType.Premul);
        if (Gpu is not null)
        {
            SKSurface? gpuSurface = SKSurface.Create(Gpu, false, info);
            if (gpuSurface is not null)
            {
                return gpuSurface;
            }
        }

        return SKSurface.Create(info) ?? throw new InvalidOperationException("Could not create an offscreen surface.");
    }
}
