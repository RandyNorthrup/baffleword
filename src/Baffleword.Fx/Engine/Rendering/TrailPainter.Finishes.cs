// <copyright file="TrailPainter.Finishes.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <content>Reusable shape details for the earned trace materials.</content>
internal sealed partial class TrailPainter
{
    private static readonly SKColor[] _prismBeads = [new(255, 128, 149), new(255, 211, 100), new(119, 242, 195), new(119, 208, 253), new(215, 163, 255)];

    private void DrawFinish(SKCanvas canvas, FxTrailColors colors, float unit, double time, float opacity)
    {
        _measure.SetPath(_path, false);
        float length = _measure.Length;
        float spacing = Math.Max(unit * 0.63f, length / 18);
        if (spacing <= 0)
        {
            return;
        }

        _stroke.MaskFilter = null;
        _stroke.StrokeWidth = Math.Max(1, unit * 0.025f);
        _stroke.Color = FxColors.Fade(colors.Core, opacity);
        int index = 0;
        for (float at = spacing * 0.5f; at < length; at += spacing, index++)
        {
            if (!_measure.GetPosition(at, out SKPoint point))
            {
                continue;
            }

            float r = unit * 0.10f;
            float direction = index % 2 == 0 ? -1 : 1;
            switch (colors.Finish)
            {
                case TrailFinish.Frost:
                    for (int spoke = 0; spoke < 3; spoke++)
                    {
                        float angle = MathF.PI * spoke / 3;
                        float x = MathF.Cos(angle) * r;
                        float y = MathF.Sin(angle) * r;
                        canvas.DrawLine(point.X - x, point.Y - y, point.X + x, point.Y + y, _stroke);
                    }

                    break;
                case TrailFinish.Embers:
                    float rise = (float)(((time * 0.8) + (index * 0.37)) % 1);
                    var tip = new SKPoint(point.X + (direction * r * rise), point.Y - (r * (0.6f + rise)));
                    Dot(canvas, tip, r * (0.5f - (0.3f * rise)), FxColors.Fade(colors.Body, opacity * (1 - (0.5f * rise))));
                    break;
                case TrailFinish.Storm:
                    float bend = point.Y + (r * direction);
                    canvas.DrawLine(point.X, point.Y, point.X + (r * 0.5f), bend, _stroke);
                    canvas.DrawLine(point.X + (r * 0.5f), bend, point.X + (r * 1.4f), bend - (r * direction * 0.45f), _stroke);
                    break;
                case TrailFinish.Starlight:
                    canvas.DrawLine(point.X - r, point.Y, point.X + r, point.Y, _stroke);
                    canvas.DrawLine(point.X, point.Y - (1.4f * r), point.X, point.Y + (1.4f * r), _stroke);
                    Dot(canvas, point, r * 0.34f, _stroke.Color);
                    break;
                case TrailFinish.Prism:
                    Dot(canvas, point, r * 0.77f, FxColors.Fade(_prismBeads[index % _prismBeads.Length], opacity));
                    Dot(canvas, new SKPoint(point.X - (r * 0.18f), point.Y - (r * 0.23f)), r * 0.21f, _stroke.Color);
                    break;
                case TrailFinish.Scales:
                    canvas.DrawLine(point.X - r, point.Y - (r * 0.5f), point.X, point.Y + r, _stroke);
                    canvas.DrawLine(point.X, point.Y + r, point.X + r, point.Y - (r * 0.5f), _stroke);
                    break;
                case TrailFinish.Silk:
                    canvas.DrawLine(point.X - (r * 1.6f), point.Y - r, point.X + (r * 1.6f), point.Y + r, _stroke);
                    canvas.DrawLine(point.X - (r * 1.6f), point.Y + r, point.X + (r * 1.6f), point.Y - r, _stroke);
                    Dot(canvas, point, r * 0.3f, _stroke.Color);
                    break;
                case TrailFinish.Leaves:
                    _fill.Color = FxColors.Fade(colors.Body, opacity);
                    canvas.DrawOval(point.X + (direction * r), point.Y - (r * 0.6f), r, r * 0.58f, _fill);
                    canvas.DrawLine(point.X, point.Y, point.X + (direction * 1.7f * r), point.Y - r, _stroke);
                    break;
                case TrailFinish.Claws:
                    for (int claw = -1; claw <= 1; claw++)
                    {
                        float offset = claw * r * 0.48f;
                        canvas.DrawLine(point.X + offset - (r * 0.45f), point.Y + r, point.X + offset + (r * 0.5f), point.Y - r, _stroke);
                    }

                    break;
            }
        }
    }
}
