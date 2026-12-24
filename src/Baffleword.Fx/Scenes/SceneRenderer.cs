// <copyright file="SceneRenderer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

using Baffleword.Fx.Engine;
using SkiaSharp;

/// <summary>
/// Draws a living scene. The painting is cover-cropped around its safe area and composed once per screen size into a
/// picture with its depth of field (the soft copy behind the content area, fading to sharp at the edges), the content
/// tint and the vignette, with a margin for the drift. A still frame is that picture drawn as it is; a drifting frame
/// draws it through a shader that shifts each pixel by its depth, near parts one way and far parts the other. Render
/// thread only. A still frame does not allocate.
/// </summary>
public sealed class SceneRenderer : IDisposable
{
    /// <summary>The SkSL program that shifts the composed picture by depth.</summary>
    public const string DriftShaderSource = """
        uniform shader scene;
        uniform shader depth;
        uniform float2 origin;
        uniform float pixelScale;
        uniform float2 drift;
        half4 main(float2 position) {
            float2 at = origin + position * pixelScale;
            float near = depth.eval(at).r;
            return scene.eval(at + drift * ((near - 0.5) * 2.0));
        }
        """;

    // The content area's corner radius, as a share of its shorter side, and the feather of its soft edge.
    private const float ContentCornerShare = 0.08f;
    private const float FeatherShare = 0.14f;

    // The vignette starts this far from the center (as a share of the half-diagonal) and is full at the corners.
    private const float VignetteStart = 0.55f;

    // The drift margin, as a multiple of the drift amplitude, so a shifted pixel never samples past the picture.
    private const float OverscanShare = 1.25f;

    private static readonly SKSamplingOptions _linear = new(SKFilterMode.Linear, SKMipmapMode.None);
    private static readonly SKSamplingOptions _smooth = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    private readonly SKPaint _blit = new() { BlendMode = SKBlendMode.Src };
    private SKRuntimeEffect? _drift;
    private SKImage? _composite;
    private SKImage? _depthComposite;
    private CompositeKey _key;
    private bool _disposed;

    /// <summary>Gets the number of times the composed picture was (re)built.</summary>
    public int CompositesBuilt { get; private set; }

    /// <summary>Gets the drift margin of the current picture, in device-independent pixels.</summary>
    public float Margin { get; private set; }

    /// <summary>
    /// Gets the drift margin of a layout on a screen: the drift amplitude with some room to spare.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <param name="screenWidth">The screen width in device-independent pixels.</param>
    /// <returns>The margin in device-independent pixels.</returns>
    public static float MarginFor(SceneLayout layout, float screenWidth)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return MathF.Ceiling(Amplitude(layout, screenWidth) * OverscanShare) + 1f;
    }

    /// <summary>
    /// Gets the drift amplitude of a layout on a screen.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <param name="screenWidth">The screen width in device-independent pixels.</param>
    /// <returns>The amplitude in device-independent pixels.</returns>
    public static float Amplitude(SceneLayout layout, float screenWidth)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return Math.Clamp(layout.Parallax, 0f, SceneLayout.MaxParallax) * screenWidth;
    }

    /// <summary>
    /// Gets the part of a scene's master that a still frame shows on a screen, and its scale. The picture is composed
    /// one drift margin larger than the screen on every side and cover-cropped to that size; a frame shows its middle,
    /// one screen in size. So the screen shows a little less of the master than <see cref="SceneFraming.Cover"/> of the
    /// screen alone would, a little larger. Anything laid out in the master's pixels lines up with the painting through
    /// this crop (a drifting frame moves the near and far parts around it, and the middle depth not at all).
    /// </summary>
    /// <param name="layout">How the scene sits on the screen.</param>
    /// <param name="imageWidth">The master's width in pixels.</param>
    /// <param name="imageHeight">The master's height in pixels.</param>
    /// <param name="screenWidth">The screen's width in device-independent pixels.</param>
    /// <param name="screenHeight">The screen's height in device-independent pixels.</param>
    /// <param name="pixelScale">Device pixels per device-independent pixel.</param>
    /// <returns>
    /// The crop: the rectangle of the master the screen shows, device-independent pixels per master pixel, whether
    /// that rectangle holds the whole safe area, and the axis the cover cut for the screen's shape.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">A size or the pixel scale is zero, negative or not finite.</exception>
    public static SceneCrop StillCrop(SceneLayout layout, float imageWidth, float imageHeight, float screenWidth, float screenHeight, float pixelScale)
    {
        ArgumentNullException.ThrowIfNull(layout);
        SceneFraming.RequirePositive(screenWidth, nameof(screenWidth));
        SceneFraming.RequirePositive(screenHeight, nameof(screenHeight));
        SceneFraming.RequirePositive(pixelScale, nameof(pixelScale));
        float margin = MarginFor(layout, screenWidth);
        (int width, int height) = PictureSize(screenWidth, screenHeight, pixelScale, margin);
        SceneCrop picture = SceneFraming.Cover(imageWidth, imageHeight, layout.SafeArea, width, height);
        float scale = picture.Scale / pixelScale;
        var source = new FxRect(
            picture.Source.X + (margin / scale),
            picture.Source.Y + (margin / scale),
            screenWidth / scale,
            screenHeight / scale);
        return picture with
        {
            Source = source,
            Scale = scale,
            SafeAreaVisible = SceneFraming.Shows(source, layout.SafeArea, imageWidth, imageHeight),
        };
    }

    /// <summary>
    /// Gets the content area of a screen: the centered rectangle behind which the scene softens.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <param name="width">The screen width.</param>
    /// <param name="height">The screen height.</param>
    /// <returns>The content area.</returns>
    public static FxRect ContentArea(SceneLayout layout, float width, float height)
    {
        ArgumentNullException.ThrowIfNull(layout);
        float w = width * Math.Clamp(layout.ContentWidth, 0f, 1f);
        float h = height * Math.Clamp(layout.ContentHeight, 0f, 1f);
        return new FxRect((width - w) / 2f, (height - h) / 2f, w, h);
    }

    /// <summary>
    /// Draws one frame of the scene over the whole layer.
    /// </summary>
    /// <param name="canvas">The canvas, in layer (device-independent) coordinates.</param>
    /// <param name="textures">The scene's pictures.</param>
    /// <param name="layout">How the scene sits on the screen.</param>
    /// <param name="tint">The content-area tint.</param>
    /// <param name="context">The frame's render context.</param>
    /// <param name="drift">The drift offset of the nearest parts, in device-independent pixels.</param>
    /// <param name="drifting">Whether to draw through the drift shader; otherwise the still picture.</param>
    public void Draw(SKCanvas canvas, SceneTextures textures, SceneLayout layout, SKColor tint, FxRenderContext context, FxPoint drift, bool drifting)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(textures);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(context);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (context.Width < 1f || context.Height < 1f)
        {
            return;
        }

        EnsureComposite(textures, layout, tint, context);
        float scale = context.PixelScale;
        float margin = Margin * scale;
        var screen = new SKRect(0f, 0f, context.Width, context.Height);
        if (drifting && _depthComposite is not null)
        {
            DrawDrifting(canvas, screen, margin, scale, drift);
            return;
        }

        var source = SKRect.Create(margin, margin, context.Width * scale, context.Height * scale);
        canvas.DrawImage(_composite!, source, screen, _linear, _blit);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ReleaseComposite();
        _drift?.Dispose();
        _blit.Dispose();
    }

    private static SKRect ToSkia(FxRect rect) => SKRect.Create(rect.X, rect.Y, rect.Width, rect.Height);

    // The composed picture's size in device pixels: the screen with the drift margin on every side.
    private static (int Width, int Height) PictureSize(float screenWidth, float screenHeight, float pixelScale, float margin) => (
        Math.Max(1, (int)MathF.Ceiling((screenWidth + (2f * margin)) * pixelScale)),
        Math.Max(1, (int)MathF.Ceiling((screenHeight + (2f * margin)) * pixelScale)));

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1508:Avoid dead conditional code",
        Justification = "SkiaSharp annotates its factories as non-null, but they return null when they cannot allocate.")]
    private static SKImage Snapshot(SKSurface surface) =>
        surface.Snapshot() ?? throw new InvalidOperationException("Could not snapshot the composed scene.");

    private static void Compose(SKCanvas canvas, SceneTextures textures, SceneLayout layout, SKColor tint, int width, int height, float margin)
    {
        SKImage scene = textures.Scene;
        SceneCrop crop = SceneFraming.Cover(scene.Width, scene.Height, layout.SafeArea, width, height);
        var whole = new SKRect(0f, 0f, width, height);
        canvas.Clear(SKColors.Black);
        canvas.DrawImage(scene, ToSkia(crop.Source), whole, _smooth, null);

        // The content area, in picture pixels: the screen's centered content rectangle, past the drift margin.
        FxRect content = ContentArea(layout, width - (2f * margin), height - (2f * margin));
        SKRect area = SKRect.Create(content.X + margin, content.Y + margin, content.Width, content.Height);
        float radius = MathF.Min(area.Width, area.Height) * ContentCornerShare;
        float feather = MathF.Max(1f, MathF.Max(area.Width, area.Height) * FeatherShare);

        float depthOfField = Math.Clamp(layout.DepthOfField, 0f, 1f);
        if (depthOfField > 0f)
        {
            // The soft copy only behind the content: drawn through the content area's rounded rectangle with a feathered
            // edge, so the scene stays sharp toward the screen's edges.
            SKRect softSource = ToSkia(SceneFraming.MapTo(crop, scene.Width, scene.Height, textures.Soft.Width, textures.Soft.Height));
            float sx = whole.Width / softSource.Width;
            float sy = whole.Height / softSource.Height;
            using SKShader soft = textures.Soft.ToShader(
                SKShaderTileMode.Clamp,
                SKShaderTileMode.Clamp,
                _linear,
                SKMatrix.CreateScaleTranslation(sx, sy, -softSource.Left * sx, -softSource.Top * sy));
            using var behind = new SKPaint
            {
                Shader = soft,
                Color = SKColors.White.WithAlpha((byte)MathF.Round(255f * depthOfField)),
                MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, feather / 2f),
                IsAntialias = true,
            };
            canvas.DrawRoundRect(area, radius, radius, behind);
        }

        if (tint.Alpha > 0)
        {
            using var wash = new SKPaint
            {
                Color = tint,
                MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, feather / 2f),
                IsAntialias = true,
            };
            canvas.DrawRoundRect(area, radius, radius, wash);
        }

        float vignette = Math.Clamp(layout.Vignette, 0f, 1f);
        if (vignette > 0f)
        {
            float reach = MathF.Sqrt(((float)width * width) + ((float)height * height)) / 2f;
            using SKShader gradient = SKShader.CreateRadialGradient(
                new SKPoint(width / 2f, height / 2f),
                reach,
                [SKColors.Transparent, SKColors.Transparent, SKColors.Black.WithAlpha((byte)MathF.Round(255f * vignette))],
                [0f, VignetteStart, 1f],
                SKShaderTileMode.Clamp);
            using var shade = new SKPaint { Shader = gradient };
            canvas.DrawRect(whole, shade);
        }
    }

    private static SKImage ComposeDepth(FxRenderContext context, SceneTextures textures, SceneLayout layout, int width, int height)
    {
        SKImage depth = textures.Depth!;
        SceneCrop crop = SceneFraming.Cover(textures.Scene.Width, textures.Scene.Height, layout.SafeArea, width, height);
        SKRect source = ToSkia(SceneFraming.MapTo(crop, textures.Scene.Width, textures.Scene.Height, depth.Width, depth.Height));
        using SKSurface surface = context.CreateOffscreen(width, height);
        surface.Canvas.Clear(SKColors.Gray);
        surface.Canvas.DrawImage(depth, source, new SKRect(0f, 0f, width, height), _linear, null);
        return Snapshot(surface);
    }

    private void EnsureComposite(SceneTextures textures, SceneLayout layout, SKColor tint, FxRenderContext context)
    {
        float margin = MarginFor(layout, context.Width);
        var key = new CompositeKey(textures, layout, tint, context.Width, context.Height, context.PixelScale, context.Gpu);
        if (_composite is not null && key == _key)
        {
            return;
        }

        ReleaseComposite();
        float scale = context.PixelScale;
        (int width, int height) = PictureSize(context.Width, context.Height, scale, margin);
        using (SKSurface surface = context.CreateOffscreen(width, height))
        {
            Compose(surface.Canvas, textures, layout, tint, width, height, margin * scale);
            _composite = Snapshot(surface);
        }

        _depthComposite = textures.Depth is null ? null : ComposeDepth(context, textures, layout, width, height);
        _key = key;
        Margin = margin;
        CompositesBuilt++;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1508:Avoid dead conditional code",
        Justification = "SkiaSharp annotates SKRuntimeEffect.CreateShader as non-null, but it returns null on a compile error.")]
    private void DrawDrifting(SKCanvas canvas, SKRect screen, float margin, float scale, FxPoint drift)
    {
        _drift ??= SKRuntimeEffect.CreateShader(DriftShaderSource, out string? errors)
            ?? throw new InvalidOperationException($"The scene drift shader failed to compile: {errors}");
        using SKShader scene = _composite!.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, _linear);
        using SKShader depth = _depthComposite!.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, _linear);
        using var uniforms = new SKRuntimeEffectUniforms(_drift);
        uniforms["origin"] = new[] { margin, margin };
        uniforms["pixelScale"] = scale;
        uniforms["drift"] = new[] { drift.X * scale, drift.Y * scale };
        using var children = new SKRuntimeEffectChildren(_drift);
        children["scene"] = scene;
        children["depth"] = depth;
        using SKShader shader = _drift.ToShader(uniforms, children);
        using var paint = new SKPaint { Shader = shader, BlendMode = SKBlendMode.Src };
        canvas.DrawRect(screen, paint);
    }

    private void ReleaseComposite()
    {
        _composite?.Dispose();
        _composite = null;
        _depthComposite?.Dispose();
        _depthComposite = null;
        _key = default;
    }

    private readonly record struct CompositeKey(
        SceneTextures? Textures,
        SceneLayout? Layout,
        SKColor Tint,
        float Width,
        float Height,
        float PixelScale,
        GRRecordingContext? Gpu);
}
