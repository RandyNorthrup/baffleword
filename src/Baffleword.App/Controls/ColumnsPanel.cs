// <copyright file="ColumnsPanel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;

/// <summary>
/// Lays its children out in rows of equal columns, as many columns as fit: a wide window shows more of a collection at
/// once instead of a longer list. Every child of a row is as tall as the row's tallest.
/// </summary>
public sealed class ColumnsPanel : Panel
{
    /// <summary>Defines the <see cref="MinColumnWidth"/> property.</summary>
    public static readonly StyledProperty<double> MinColumnWidthProperty =
        AvaloniaProperty.Register<ColumnsPanel, double>(nameof(MinColumnWidth), 340, validate: width => width > 0);

    /// <summary>Defines the <see cref="MaxColumns"/> property.</summary>
    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<ColumnsPanel, int>(nameof(MaxColumns), 3, validate: columns => columns > 0);

    static ColumnsPanel()
    {
        AffectsMeasure<ColumnsPanel>(MinColumnWidthProperty, MaxColumnsProperty);
    }

    /// <summary>Gets or sets the narrowest a column may be.</summary>
    public double MinColumnWidth
    {
        get => GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
    }

    /// <summary>Gets or sets the most columns a row holds.</summary>
    public int MaxColumns
    {
        get => GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    /// <summary>Works out how many columns fit a width.</summary>
    /// <param name="width">The panel's width.</param>
    /// <returns>At least one column, at most <see cref="MaxColumns"/>.</returns>
    public int ColumnsFor(double width) =>
        double.IsFinite(width) ? Math.Clamp((int)(width / MinColumnWidth), 1, MaxColumns) : MaxColumns;

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        int columns = ColumnsFor(availableSize.Width);
        double column = double.IsFinite(availableSize.Width) ? availableSize.Width / columns : MinColumnWidth;
        foreach (Control child in Children)
        {
            child.Measure(new Size(column, double.PositiveInfinity));
        }

        return new Size(column * columns, Rows(columns).Sum());
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        int columns = ColumnsFor(finalSize.Width);
        double column = finalSize.Width / columns;
        double top = 0;
        int index = 0;
        foreach (double height in Rows(columns))
        {
            for (int i = 0; i < columns && index < Children.Count; i++, index++)
            {
                Children[index].Arrange(new Rect(i * column, top, column, height));
            }

            top += height;
        }

        return finalSize;
    }

    // Each row's height: its tallest child's.
    private IEnumerable<double> Rows(int columns) =>
        Children.Chunk(columns).Select(row => row.Max(child => child.DesiredSize.Height));
}
