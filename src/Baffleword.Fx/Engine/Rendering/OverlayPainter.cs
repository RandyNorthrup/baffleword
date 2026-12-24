// <copyright file="OverlayPainter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Draws the procedural overlays: select pops, accept flashes, reject head-shakes, achievement glows and hint glows.
/// On the Low tier the shader glows and sweeps are replaced by plain strokes. Allocation-free.
/// </summary>
internal sealed class OverlayPainter : IDisposable
{
    private const float CornerPerUnit = 0.16f;
    private const float StrokePerUnit = 0.06f;
    private const float HintStrokePerUnit = 0.065f;
    private const float HintTintOpacity = 0.28f;

    private readonly ShaderPainter _shaders;
    private readonly SKPaint _stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke };
    private readonly SKPaint _fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };

    /// <summary>
    /// Initializes a new instance of the <see cref="OverlayPainter"/> class.
    /// </summary>
    /// <param name="shaders">The shader painter for glows and sweeps.</param>
    public OverlayPainter(ShaderPainter shaders)
    {
        _shaders = shaders;
    }

    /// <summary>
    /// Draws every running overlay.
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="overlays">The overlays.</param>
    /// <param name="time">The world time to draw.</param>
    /// <param name="policy">The render policy.</param>
    public void Draw(SKCanvas canvas, ReadOnlySpan<TileOverlay> overlays, double time, FxRenderPolicy policy)
    {
        for (int i = 0; i < overlays.Length; i++)
        {
            ref readonly TileOverlay overlay = ref overlays[i];
            float t = OverlayCurves.Progress(in overlay, time);
            if (t < 0f)
            {
                continue;
            }

            switch (overlay.Kind)
            {
                case FxOverlayKind.SelectPop:
                    DrawSelectPop(canvas, in overlay, t, time, policy);
                    break;
                case FxOverlayKind.AcceptFlash:
                    DrawAccept(canvas, in overlay, t, time, policy);
                    break;
                case FxOverlayKind.RejectWiggle:
                    DrawReject(canvas, in overlay, t, time);
                    break;
                case FxOverlayKind.AchievementGlow:
                    DrawAchievement(canvas, in overlay, t, policy);
                    break;
                case FxOverlayKind.HintGlow:
                    DrawHintGlow(canvas, in overlay, time, policy);
                    break;
                default:
                    break;
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _stroke.Dispose();
        _fill.Dispose();
    }

    private static SKRect Inflate(SKRect rect, float amount) =>
        new(rect.Left - amount, rect.Top - amount, rect.Right + amount, rect.Bottom + amount);

    private void DrawSelectPop(SKCanvas canvas, in TileOverlay overlay, float t, double time, FxRenderPolicy policy)
    {
        float unit = overlay.Unit;
        float grow = Ease.Apply(overlay.Curve, Ease.Clamp01(t / 0.6f));
        float fade = 1f - Ease.InQuad(t);
        float inflate = (unit * 0.03f) + (overlay.Amplitude * grow);
        SKRect ring = Inflate(overlay.Rect, inflate);
        float radius = (unit * CornerPerUnit) + inflate;
        if (policy.UsesShaders)
        {
            _shaders.Glow(canvas, ring, radius, unit * 0.18f, overlay.Color, 0.9f * fade);
        }

        FillFlash(canvas, in overlay, time);
        Outline(canvas, ring, radius, unit * Ease.Lerp(0.07f, 0.025f, t), FxColors.Fade(overlay.Color, fade));
    }

    private void DrawAccept(SKCanvas canvas, in TileOverlay overlay, float t, double time, FxRenderPolicy policy)
    {
        float unit = overlay.Unit;
        float radius = unit * CornerPerUnit;
        FillFlash(canvas, in overlay, time);
        if (overlay.AllowsSweep && policy.UsesShaders)
        {
            _shaders.Shimmer(canvas, overlay.Rect, radius, t, overlay.Accent, 0.85f);
        }

        float fade = 1f - Ease.InQuad(t);
        float inflate = (unit * 0.02f) + (overlay.Amplitude * Ease.Apply(overlay.Curve, Ease.Clamp01(t / 0.5f)));
        SKRect ring = Inflate(overlay.Rect, inflate);
        if (policy.UsesShaders)
        {
            _shaders.Glow(canvas, ring, radius + inflate, unit * 0.2f, overlay.Color, 0.75f * fade);
        }

        Outline(canvas, ring, radius + inflate, unit * StrokePerUnit, FxColors.Fade(overlay.Color, fade));
    }

    private void DrawReject(SKCanvas canvas, in TileOverlay overlay, float t, double time)
    {
        float unit = overlay.Unit;
        float radius = unit * CornerPerUnit;
        int save = canvas.Save();
        canvas.Translate(OverlayCurves.WiggleOffset(in overlay, time), 0f);
        FillFlash(canvas, in overlay, time);
        Outline(canvas, overlay.Rect, radius, unit * StrokePerUnit, FxColors.Fade(overlay.Color, 1f - Ease.InQuad(t)));
        canvas.RestoreToCount(save);
    }

    private void DrawAchievement(SKCanvas canvas, in TileOverlay overlay, float t, FxRenderPolicy policy)
    {
        float r = overlay.Amplitude * (0.6f + (0.4f * Ease.OutCubic(t)));
        float fade = 1f - Ease.OutQuad(t);
        var disc = new SKRect(overlay.Rect.MidX - r, overlay.Rect.MidY - r, overlay.Rect.MidX + r, overlay.Rect.MidY + r);
        if (policy.UsesShaders)
        {
            _shaders.Glow(canvas, disc, r, overlay.Unit * 0.5f, overlay.Color, 0.6f * fade);
            if (overlay.AllowsSweep)
            {
                _shaders.Shimmer(canvas, disc, r, t, overlay.Accent, 0.45f * fade);
            }

            return;
        }

        Outline(canvas, disc, r, overlay.Unit * 0.05f, FxColors.Fade(overlay.Color, 0.6f * fade));
    }

    private void DrawHintGlow(SKCanvas canvas, in TileOverlay overlay, double time, FxRenderPolicy policy)
    {
        float strength = OverlayCurves.HintGlowStrength(in overlay, time);
        if (strength <= 0f)
        {
            return;
        }

        float unit = overlay.Unit;
        float radius = unit * CornerPerUnit;

        // The ring swells with each breath; without motion it stays put just outside the tile.
        float inflate = (unit * 0.04f) + (overlay.AllowsMotion ? overlay.Amplitude * strength : 0f);
        SKRect ring = Inflate(overlay.Rect, inflate);
        _fill.Color = FxColors.Fade(overlay.Accent, HintTintOpacity * strength);
        canvas.DrawRoundRect(overlay.Rect, radius, radius, _fill);
        if (policy.UsesShaders)
        {
            _shaders.Glow(canvas, ring, radius + inflate, unit * 0.22f, overlay.Color, 0.85f * strength);
        }

        Outline(canvas, ring, radius + inflate, unit * HintStrokePerUnit, FxColors.Fade(overlay.Color, strength));
    }

    private void FillFlash(SKCanvas canvas, in TileOverlay overlay, double time)
    {
        float flash = OverlayCurves.FlashAlpha(in overlay, time);
        if (flash <= 0f)
        {
            return;
        }

        float radius = overlay.Unit * CornerPerUnit;
        _fill.Color = FxColors.Fade(overlay.FlashColor, flash);
        canvas.DrawRoundRect(overlay.Rect, radius, radius, _fill);
    }

    private void Outline(SKCanvas canvas, SKRect rect, float radius, float width, SKColor color)
    {
        if (color.Alpha == 0)
        {
            return;
        }

        _stroke.StrokeWidth = width;
        _stroke.Color = color;
        canvas.DrawRoundRect(rect, radius, radius, _stroke);
    }
}
