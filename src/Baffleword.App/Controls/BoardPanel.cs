// <copyright file="BoardPanel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Baffleword.Core.Models;

/// <summary>
/// Lays the board's tiles out in a uniform grid, turned clockwise by <see cref="QuarterTurns"/>. Children are the tiles
/// in logical row-major order; each is arranged in the cell it is shown in once the board is turned
/// (<see cref="BoardRotation.ToDisplay"/>), so hit testing and the effect layers' tile rectangles follow the rotation.
/// Only positions change: the letters stay upright, and the logical row and column every rule uses never change.
/// </summary>
/// <remarks>
/// Measuring matches <see cref="Avalonia.Controls.Primitives.UniformGrid"/>: every cell is as large as the largest
/// child. The motion between two arrangements is played by the board view on top of this layout.
/// </remarks>
public sealed class BoardPanel : Panel
{
    /// <summary>
    /// Identifies the <see cref="Rows"/> property.
    /// </summary>
    public static readonly StyledProperty<int> RowsProperty =
        AvaloniaProperty.Register<BoardPanel, int>(nameof(Rows), defaultValue: 4, validate: value => value > 0);

    /// <summary>
    /// Identifies the <see cref="Columns"/> property.
    /// </summary>
    public static readonly StyledProperty<int> ColumnsProperty =
        AvaloniaProperty.Register<BoardPanel, int>(nameof(Columns), defaultValue: 4, validate: value => value > 0);

    /// <summary>
    /// Identifies the <see cref="QuarterTurns"/> property.
    /// </summary>
    public static readonly StyledProperty<int> QuarterTurnsProperty =
        AvaloniaProperty.Register<BoardPanel, int>(nameof(QuarterTurns));

    static BoardPanel()
    {
        AffectsMeasure<BoardPanel>(RowsProperty, ColumnsProperty, QuarterTurnsProperty);
    }

    /// <summary>
    /// Gets or sets the board's logical rows.
    /// </summary>
    public int Rows
    {
        get => GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    /// <summary>
    /// Gets or sets the board's logical columns.
    /// </summary>
    public int Columns
    {
        get => GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    /// <summary>
    /// Gets or sets the clockwise quarter turns the board is shown with; any value works (5 is 1).
    /// </summary>
    public int QuarterTurns
    {
        get => GetValue(QuarterTurnsProperty);
        set => SetValue(QuarterTurnsProperty, value);
    }

    /// <summary>
    /// Gets the shown rows and columns: an odd number of turns swaps them.
    /// </summary>
    public (int Rows, int Columns) DisplaySize => BoardRotation.DisplaySize(Rows, Columns, QuarterTurns);

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        (int rows, int columns) = DisplaySize;
        var cell = new Size(availableSize.Width / columns, availableSize.Height / rows);
        double width = 0;
        double height = 0;
        foreach (Control child in Children)
        {
            child.Measure(cell);
            width = Math.Max(width, child.DesiredSize.Width);
            height = Math.Max(height, child.DesiredSize.Height);
        }

        return new Size(width * columns, height * rows);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        (int rows, int columns) = DisplaySize;
        double cellWidth = finalSize.Width / columns;
        double cellHeight = finalSize.Height / rows;
        int tiles = Rows * Columns;
        for (int index = 0; index < Children.Count; index++)
        {
            Control child = Children[index];
            if (index >= tiles)
            {
                child.Arrange(default);
                continue;
            }

            (int row, int column) = BoardRotation.ToDisplay(index / Columns, index % Columns, Rows, Columns, QuarterTurns);
            child.Arrange(new Rect(column * cellWidth, row * cellHeight, cellWidth, cellHeight));
        }

        return finalSize;
    }
}
