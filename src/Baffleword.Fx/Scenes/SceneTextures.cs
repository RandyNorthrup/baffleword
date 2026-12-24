// <copyright file="SceneTextures.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

using Baffleword.Fx.Engine;
using SkiaSharp;

/// <summary>
/// The decoded pictures of one scene: the painting, a soft (blurred, reduced) copy for the depth of field, the
/// optional depth map and the optional particle sheet its ambient particles are drawn from. Reference-counted, because
/// the UI thread hands them to the render thread: the images are freed when the last holder lets go, on whichever
/// thread that is, and never while a frame still draws them.
/// </summary>
public sealed class SceneTextures
{
    /// <summary>The soft copy is this many times smaller than the painting on each side.</summary>
    public const int SoftReduction = 4;

    // The blur of the soft copy, in its own (reduced) pixels.
    private const float SoftBlurSigma = 6f;

    private int _references = 1;
    private int _freed;

    private SceneTextures(SKImage scene, SKImage soft, SKImage? depth, FxParticleSheet? particleSheet)
    {
        Scene = scene;
        Soft = soft;
        Depth = depth;
        ParticleSheet = particleSheet;
    }

    /// <summary>Gets the painting.</summary>
    public SKImage Scene { get; }

    /// <summary>Gets the soft copy, <see cref="SoftReduction"/> times smaller and blurred.</summary>
    public SKImage Soft { get; }

    /// <summary>Gets the depth map (white is near), or <see langword="null"/>.</summary>
    public SKImage? Depth { get; }

    /// <summary>Gets the sheet the scene's ambient particles are drawn from, or <see langword="null"/>.</summary>
    public FxParticleSheet? ParticleSheet { get; }

    /// <summary>Gets a value indicating whether the images have been freed.</summary>
    public bool IsFreed => Volatile.Read(ref _freed) != 0;

    /// <summary>Gets the number of holders.</summary>
    public int References => Volatile.Read(ref _references);

    /// <summary>
    /// Decodes a scene from its encoded files and prepares the soft copy. The caller holds the one reference.
    /// </summary>
    /// <param name="scene">The painting's encoded bytes (PNG or another format Skia reads).</param>
    /// <param name="depth">The depth map's encoded bytes, or <see langword="null"/>.</param>
    /// <param name="particleSheet">The particle sheet's encoded bytes and grid, or <see langword="null"/>.</param>
    /// <returns>The textures.</returns>
    /// <exception cref="InvalidDataException">An image does not decode, or the sheet doesn't divide into its grid.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1508:Avoid dead conditional code",
        Justification = "SkiaSharp annotates its decoders as non-null, but they return null for data they cannot read.")]
    public static SceneTextures Decode(byte[] scene, byte[]? depth, ParticleSheetSource? particleSheet = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        SKImage painting = DecodeToRaster(SKImage.FromEncodedData(scene)) ?? throw new InvalidDataException("The scene image does not decode.");
        SKImage? depthMap = null;
        FxParticleSheet? sheet = null;
        try
        {
            if (depth is not null)
            {
                depthMap = DecodeToRaster(SKImage.FromEncodedData(depth)) ?? throw new InvalidDataException("The scene's depth map does not decode.");
            }

            if (particleSheet is not null)
            {
                sheet = FxParticleSheet.Decode(particleSheet.Encoded, particleSheet.Columns, particleSheet.Rows);
            }

            return new SceneTextures(painting, CreateSoft(painting), depthMap, sheet);
        }
        catch
        {
            painting.Dispose();
            depthMap?.Dispose();
            sheet?.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Decodes into a raster image. The encoded image is held (and freed) here: left as a temporary, the garbage
    /// collector could finalize its wrapper, and free the native image, while Skia is still decoding it.
    /// </summary>
    /// <param name="encoded">The encoded picture, freed here; <see langword="null"/> when its data could not be read.</param>
    /// <returns>The raster image, or <see langword="null"/> when the bytes don't decode.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1508:Avoid dead conditional code",
        Justification = "SkiaSharp annotates its decoders as non-null, but they return null for data they cannot read.")]
    internal static SKImage? DecodeToRaster(SKImage? encoded)
    {
        if (encoded is null)
        {
            return null;
        }

        SKImage? raster = null;
        try
        {
            raster = encoded.ToRasterImage(ensurePixelData: true);
            return raster;
        }
        finally
        {
            if (!ReferenceEquals(raster, encoded))
            {
                encoded.Dispose();
            }
        }
    }

    /// <summary>
    /// Adds a holder.
    /// </summary>
    /// <returns>This instance.</returns>
    /// <exception cref="ObjectDisposedException">The images have already been freed.</exception>
    internal SceneTextures Retain()
    {
        int seen = Volatile.Read(ref _references);
        while (true)
        {
            ObjectDisposedException.ThrowIf(seen <= 0, this);
            int previous = Interlocked.CompareExchange(ref _references, seen + 1, seen);
            if (previous == seen)
            {
                return this;
            }

            seen = previous;
        }
    }

    /// <summary>
    /// Removes a holder; the last one frees the images.
    /// </summary>
    internal void Release()
    {
        if (Interlocked.Decrement(ref _references) == 0 && Interlocked.Exchange(ref _freed, 1) == 0)
        {
            Scene.Dispose();
            Soft.Dispose();
            Depth?.Dispose();
            ParticleSheet?.Dispose();
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1508:Avoid dead conditional code",
        Justification = "SkiaSharp annotates SKSurface.Create as non-null, but it returns null when it cannot allocate.")]
    private static SKImage CreateSoft(SKImage painting)
    {
        int width = Math.Max(1, painting.Width / SoftReduction);
        int height = Math.Max(1, painting.Height / SoftReduction);
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using SKSurface surface = SKSurface.Create(info) ?? throw new InvalidOperationException("Could not allocate the soft scene.");
        using var blur = SKImageFilter.CreateBlur(SoftBlurSigma, SoftBlurSigma, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { ImageFilter = blur };
        SKCanvas canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.DrawImage(painting, new SKRect(0, 0, painting.Width, painting.Height), new SKRect(0, 0, width, height), new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
        return surface.Snapshot();
    }
}
