// <copyright file="ScoreTextPainter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Draws floating score labels from a small cache of pre-styled rasters (gradient fill, dark outline, soft shadow,
/// gloss) in the bundled display face. Repeated labels reuse their raster, so steady-state frames never allocate;
/// only a new text costs one rasterization.
/// </summary>
internal sealed class ScoreTextPainter : IDisposable
{
    private const int SlotCount = 16;
    private const float Oversample = 1.25f;
    private const float SurfaceGranularity = 32f;

    private static readonly SKSamplingOptions _sampling = new(SKFilterMode.Linear, SKMipmapMode.None);

    private readonly TextSlot[] _slots = new TextSlot[SlotCount];
    private readonly SKPaint _imagePaint = new() { IsAntialias = true };
    private readonly SKTypeface _typeface;
    private long _frame;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScoreTextPainter"/> class.
    /// </summary>
    /// <param name="typeface">The label face.</param>
    public ScoreTextPainter(SKTypeface typeface)
    {
        _typeface = typeface;
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i] = new TextSlot();
        }
    }

    /// <summary>
    /// Draws every running label.
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="texts">The labels.</param>
    /// <param name="time">The world time to draw.</param>
    /// <param name="context">The render context, used to rasterize on the host backend.</param>
    public void Draw(SKCanvas canvas, ReadOnlySpan<ScoreText> texts, double time, FxRenderContext context)
    {
        _frame++;
        float rasterScale = MathF.Round(Math.Clamp(context.PixelScale * Oversample, 1f, 4f) * 4f) / 4f;
        for (int i = 0; i < texts.Length; i++)
        {
            ref readonly ScoreText text = ref texts[i];
            float alpha = ScoreTextCurves.Alpha(in text, time);
            float scale = ScoreTextCurves.Scale(in text, time);
            if (time < text.Start || alpha <= 0f || scale <= 0.01f)
            {
                continue;
            }

            TextSlot slot = Acquire(in text, rasterScale, context);
            if (slot.Image is null)
            {
                continue;
            }

            float scaleX = scale * text.Squash.ScaleX / rasterScale;
            float scaleY = scale * text.Squash.ScaleY / rasterScale;
            int save = canvas.Save();
            canvas.Translate(text.Origin.X, text.Origin.Y + ScoreTextCurves.OffsetY(in text, time));
            canvas.Scale(scaleX, scaleY);
            _imagePaint.Color = FxColors.WithOpacity(SKColors.White, alpha);
            canvas.DrawImage(slot.Image, -slot.Width / 2f, -slot.Height / 2f, _sampling, _imagePaint);
            canvas.RestoreToCount(save);
        }
    }

    /// <summary>
    /// Drops every raster, for example when the GPU context changes.
    /// </summary>
    public void Invalidate()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i].Reset();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i].Dispose();
        }

        _imagePaint.Dispose();
    }

    private static int Key(float value) => (int)MathF.Round(value * 4f);

    private static int RoundUp(float value) => (int)(MathF.Ceiling(value / SurfaceGranularity) * SurfaceGranularity);

    private static void DrawStyledText(SKCanvas canvas, SKFont font, in ScoreText text, float size, float textWidth)
    {
        float x = -textWidth / 2f;
        float baseline = size * 0.36f;
        using (var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, size * 0.05f))
        using (var shadow = new SKPaint { IsAntialias = true, Color = new SKColor(0, 0, 0, 82), MaskFilter = blur })
        {
            canvas.DrawText(text.Text, x + (size * 0.02f), baseline + (size * 0.06f), font, shadow);
        }

        using (var outline = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = size * 0.16f,
            StrokeJoin = SKStrokeJoin.Round,
            Color = text.Outline,
        })
        {
            canvas.DrawText(text.Text, x, baseline, font, outline);
        }

        SKColor top = FxColors.Lerp(text.Fill, SKColors.White, 0.55f);
        SKColor bottom = FxColors.Scale(text.Fill, 0.82f);
        using (var gradient = SKShader.CreateLinearGradient(
            new SKPoint(0f, -size * 0.5f),
            new SKPoint(0f, size * 0.35f),
            [top, text.Fill, bottom],
            [0f, 0.55f, 1f],
            SKShaderTileMode.Clamp))
        using (var fill = new SKPaint { IsAntialias = true, Shader = gradient })
        {
            canvas.DrawText(text.Text, x, baseline, font, fill);
        }

        using var gloss = new SKPaint { IsAntialias = true, Color = new SKColor(255, 255, 255, 77) };
        int save = canvas.Save();
        canvas.ClipRect(new SKRect(-textWidth, -size, textWidth, -size * 0.08f));
        canvas.DrawText(text.Text, x, baseline, font, gloss);
        canvas.RestoreToCount(save);
    }

    private TextSlot Acquire(in ScoreText text, float rasterScale, FxRenderContext context)
    {
        int fontKey = Key(text.FontSize);
        int scaleKey = Key(rasterScale);
        TextSlot? victim = null;
        for (int i = 0; i < _slots.Length; i++)
        {
            TextSlot slot = _slots[i];
            if (slot.FontKey == fontKey && slot.ScaleKey == scaleKey && slot.Fill == text.Fill
                && string.Equals(slot.Text, text.Text, StringComparison.Ordinal))
            {
                slot.LastUsedFrame = _frame;
                return slot;
            }

            if (slot.LastUsedFrame != _frame && (victim is null || slot.LastUsedFrame < victim.LastUsedFrame))
            {
                victim = slot;
            }
        }

        victim ??= _slots[0];
        Rasterize(victim, in text, rasterScale, context);
        victim.FontKey = fontKey;
        victim.ScaleKey = scaleKey;
        victim.LastUsedFrame = _frame;
        return victim;
    }

    private void Rasterize(TextSlot slot, in ScoreText text, float rasterScale, FxRenderContext context)
    {
        float size = text.FontSize * rasterScale;
        using var font = new SKFont(_typeface, size) { Subpixel = true, Edging = SKFontEdging.Antialias };
        float textWidth = font.MeasureText(text.Text);
        float pad = size * 0.35f;
        int width = RoundUp(textWidth + (2f * pad));
        int height = RoundUp((size * 1.3f) + (2f * pad));
        SKSurface surface = slot.EnsureSurface(width, height, context);
        SKCanvas canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        int save = canvas.Save();
        canvas.Translate(slot.Width / 2f, slot.Height / 2f);
        DrawStyledText(canvas, font, in text, size, textWidth);
        canvas.RestoreToCount(save);
        slot.Image?.Dispose();
        slot.Image = surface.Snapshot();
        slot.Text = text.Text;
        slot.Fill = text.Fill;
    }
}
