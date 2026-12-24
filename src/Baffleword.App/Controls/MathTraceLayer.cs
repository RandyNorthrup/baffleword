// <copyright file="MathTraceLayer.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Baffleword.App.ViewModels;

/// <summary>Connects selected math tiles in path order while leaving every tile glyph unobstructed.</summary>
public sealed class MathTraceLayer : Control
{
    private static readonly Pen _edge = new(Brushes.SaddleBrown, 7, lineCap: PenLineCap.Round);
    private static readonly Pen _core = new(Brushes.Gold, 4, lineCap: PenLineCap.Round);

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Render(context);
        if (DataContext is not MathGameViewModel game || game.Path.Count < 2)
        {
            return;
        }

        double width = Bounds.Width / game.Columns;
        double height = Bounds.Height / game.Columns;
        for (int i = 1; i < game.Path.Count; i++)
        {
            Point from = Centre(game.Path[i - 1]);
            Point to = Centre(game.Path[i]);
            Vector delta = to - from;
            Point start = from + (delta * 0.30);
            Point end = from + (delta * 0.70);
            context.DrawLine(_edge, start, end);
            context.DrawLine(_core, start, end);
        }

        Point Centre(MathTileViewModel tile) => new((tile.Cell.Column + 0.5) * width, (tile.Cell.Row + 0.5) * height);
    }
}
