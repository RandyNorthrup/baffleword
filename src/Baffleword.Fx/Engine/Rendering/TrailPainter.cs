// <copyright file="TrailPainter.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Draws a glow trail as a wide ribbon: a dark under-stroke, a blurred glow, the body and a bright core, a glowing orb
/// on every traced tile (a soft halo, a dark ring, the body and a bright center), a larger orb at the head and light
/// pulses traveling along the path. The path, measure, paints and blur are reused, so drawing never allocates once
/// the blur for the current tile size exists.
/// </summary>
internal sealed partial class TrailPainter : IDisposable
{
    private const float BlurPerUnit = 0.12f;
    private const float HeadScale = 1.25f;
    private const float NodeCoreScale = 0.45f;
    private const float NodeHaloScale = 1.7f;
    private const float NodeRingPerUnit = 0.03f;
    private const float PulseRadiusPerUnit = 0.07f;

    private readonly SKPath _path = new();
    private readonly SKPathMeasure _measure = new();
    private readonly SKPaint _stroke = new()
    {
        IsAntialias = true,
        Style = SKPaintStyle.Stroke,
        StrokeCap = SKStrokeCap.Round,
        StrokeJoin = SKStrokeJoin.Round,
    };

    private readonly SKPaint _fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    private SKMaskFilter? _blur;
    private float _blurSigma;

    /// <summary>
    /// Draws the trail.
    /// </summary>
    /// <param name="canvas">The target canvas.</param>
    /// <param name="trail">The trail state.</param>
    /// <param name="time">The world time to draw.</param>
    /// <param name="policy">The render policy.</param>
    /// <param name="colors">A look's colors for the trail, or <see langword="null"/> for its preset's.</param>
    public void Draw(SKCanvas canvas, PathTrail trail, double time, FxRenderPolicy policy, FxTrailColors? colors = null)
    {
        FxTrailSpec? spec = trail.Spec;
        float opacity = trail.Opacity(time);
        if (spec is null || trail.Count == 0 || opacity <= 0f)
        {
            return;
        }

        float unit = trail.Unit;
        float tint = trail.TintAmount(time);
        SKColor outline = FxColors.Fade(colors?.Outline ?? spec.OutlineColor, opacity);
        SKColor body = FxColors.Fade(Tint(colors?.Body ?? spec.BodyColor, trail.ReleaseTint, tint), opacity);
        SKColor glow = FxColors.Fade(Tint(colors?.Glow ?? spec.GlowColor, trail.ReleaseTint, tint), opacity);
        SKColor core = FxColors.Fade(colors?.Core ?? spec.CoreColor, opacity);
        SKPoint head = trail.Head(time);
        float node = spec.NodeRadius * unit;
        float sigma = policy.UsesBlur ? unit * BlurPerUnit : 0f;
        if (trail.Count > 1)
        {
            // Dark under-stroke first: light strokes alone have no contrast over white or selected (blue) tiles.
            BuildPath(trail.Points, head);
            Stroke(canvas, spec.OutlineWidth * unit, outline);
            StrokeGlow(canvas, spec.GlowWidth * unit, glow, sigma);
            Stroke(canvas, spec.BodyWidth * unit, body);
            Stroke(canvas, spec.CoreWidth * unit, core);
            if (colors is { Finish: not TrailFinish.World } finish)
            {
                DrawFinish(canvas, finish, unit, policy.AllowsSweeps ? time : 0, opacity);
            }

            if (policy.AllowsSweeps)
            {
                DrawPulses(canvas, spec, unit, time, core);
            }
        }

        var orb = new OrbColors(outline, glow, body, core);
        ReadOnlySpan<SKPoint> points = trail.Points;
        for (int i = 0; i < points.Length - 1; i++)
        {
            Orb(canvas, points[i], node, unit, sigma, orb);
        }

        Orb(canvas, head, node * HeadScale, unit, sigma, orb);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _blur?.Dispose();
        _measure.Dispose();
        _path.Dispose();
        _stroke.Dispose();
        _fill.Dispose();
    }

    private static SKColor Tint(SKColor color, SKColor tint, float amount) =>
        tint.Alpha == 0 || amount <= 0f ? color : FxColors.Lerp(color, tint.WithAlpha(color.Alpha), amount);

    private void BuildPath(ReadOnlySpan<SKPoint> points, SKPoint head)
    {
        _path.Rewind();
        _path.MoveTo(points[0]);
        for (int i = 1; i < points.Length - 1; i++)
        {
            _path.LineTo(points[i]);
        }

        _path.LineTo(head);
    }

    private void StrokeGlow(SKCanvas canvas, float width, SKColor color, float sigma)
    {
        EnsureBlur(sigma);
        _stroke.MaskFilter = sigma > 0f ? _blur : null;
        Stroke(canvas, width, color);
        _stroke.MaskFilter = null;
    }

    private void Stroke(SKCanvas canvas, float width, SKColor color)
    {
        _stroke.StrokeWidth = width;
        _stroke.Color = color;
        canvas.DrawPath(_path, _stroke);
    }

    private void DrawPulses(SKCanvas canvas, FxTrailSpec spec, float unit, double time, SKColor color)
    {
        _measure.SetPath(_path, false);
        float length = _measure.Length;
        if (length < 1f || spec.PulseCount <= 0)
        {
            return;
        }

        float travelled = (float)(time * spec.PulseSpeed * unit);
        float spacing = length / spec.PulseCount;
        for (int k = 0; k < spec.PulseCount; k++)
        {
            float distance = (travelled + (k * spacing)) % length;
            if (_measure.GetPosition(distance, out SKPoint position))
            {
                Dot(canvas, position, unit * PulseRadiusPerUnit, color);
            }
        }
    }

    private void Dot(SKCanvas canvas, SKPoint center, float radius, SKColor color)
    {
        _fill.Color = color;
        canvas.DrawCircle(center, radius, _fill);
    }

    // A glowing node: a soft halo (blurred where the policy allows), a dark ring that keeps it clear of light tiles, the
    // body and a bright center.
    private void Orb(SKCanvas canvas, SKPoint center, float radius, float unit, float sigma, in OrbColors colors)
    {
        EnsureBlur(sigma);
        _fill.MaskFilter = sigma > 0f ? _blur : null;
        Dot(canvas, center, radius * NodeHaloScale, colors.Glow);
        _fill.MaskFilter = null;
        Dot(canvas, center, radius + (unit * NodeRingPerUnit), colors.Outline);
        Dot(canvas, center, radius, colors.Body);
        Dot(canvas, center, radius * NodeCoreScale, colors.Core);
    }

    private void EnsureBlur(float sigma)
    {
        if (sigma > 0f && MathF.Abs(sigma - _blurSigma) > 0.25f)
        {
            _blur?.Dispose();
            _blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma);
            _blurSigma = sigma;
        }
    }

    private readonly record struct OrbColors(SKColor Outline, SKColor Glow, SKColor Body, SKColor Core);
}
