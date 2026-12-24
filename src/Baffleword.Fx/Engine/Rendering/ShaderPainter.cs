// <copyright file="ShaderPainter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Draws the named shader effects over rectangles through the shader cache; opacity is applied through the paint
/// alpha, so fading never creates new shaders. Missing effects are skipped.
/// </summary>
internal sealed class ShaderPainter : IDisposable
{
    private const float GlowMarginSpreads = 3f;

    private readonly FxShaderLibrary _library;
    private readonly FxShaderCache _cache = new();
    private readonly SKPaint _paint = new() { IsAntialias = false };

    /// <summary>
    /// Initializes a new instance of the <see cref="ShaderPainter"/> class.
    /// </summary>
    /// <param name="library">The registered effects.</param>
    public ShaderPainter(FxShaderLibrary library)
    {
        _library = library;
    }

    /// <summary>Gets the number of cached shader instances.</summary>
    public int CachedShaders => _cache.Count;

    /// <summary>
    /// Draws a soft glow around a rounded rectangle.
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="rect">The rectangle.</param>
    /// <param name="cornerRadius">The corner radius.</param>
    /// <param name="spread">The falloff distance.</param>
    /// <param name="color">The glow color.</param>
    /// <param name="opacity">The opacity in [0, 1].</param>
    public void Glow(SKCanvas canvas, SKRect rect, float cornerRadius, float spread, SKColor color, float opacity)
    {
        var parameters = new FxShaderParameters(rect.Width, rect.Height, cornerRadius, 0f, spread, color);
        Draw(canvas, FxShaderNames.Glow, rect, in parameters, opacity);
    }

    /// <summary>
    /// Draws a shimmer sweep clipped to a rounded rectangle.
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="rect">The rectangle.</param>
    /// <param name="cornerRadius">The corner radius.</param>
    /// <param name="progress">The sweep progress in [0, 1].</param>
    /// <param name="color">The band color.</param>
    /// <param name="opacity">The opacity in [0, 1].</param>
    public void Shimmer(SKCanvas canvas, SKRect rect, float cornerRadius, float progress, SKColor color, float opacity)
    {
        var parameters = new FxShaderParameters(rect.Width, rect.Height, cornerRadius, progress, 0f, color);
        Draw(canvas, FxShaderNames.Shimmer, rect, in parameters, opacity);
    }

    /// <summary>
    /// Disposes every cached shader instance.
    /// </summary>
    public void ClearCache() => _cache.Clear();

    /// <inheritdoc/>
    public void Dispose()
    {
        _cache.Dispose();
        _paint.Dispose();
    }

    private void Draw(SKCanvas canvas, string effectName, SKRect rect, in FxShaderParameters parameters, float opacity)
    {
        if (opacity <= 0f || rect.Width < 1f || rect.Height < 1f || !_library.TryGet(effectName, out IFxShaderEffect? effect))
        {
            return;
        }

        FxShaderParameters quantized = parameters.Quantized();
        _paint.Shader = _cache.Get(effect, in quantized);
        _paint.Color = FxColors.WithOpacity(SKColors.White, opacity);
        float margin = quantized.Spread * GlowMarginSpreads;
        int save = canvas.Save();
        canvas.Translate(rect.Left, rect.Top);
        canvas.DrawRect(-margin, -margin, quantized.Width + (2f * margin), quantized.Height + (2f * margin), _paint);
        canvas.RestoreToCount(save);
        _paint.Shader = null;
    }
}
