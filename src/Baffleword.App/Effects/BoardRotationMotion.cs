// <copyright file="BoardRotationMotion.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

/// <summary>
/// The motion of a tile while the board turns: its center swings around the board's center on a circle, while the tile
/// itself (and its letter) stays upright. The board's layout puts each tile in its final cell at once; this computes
/// the offset from that cell to where the tile is drawn at an in-between angle. Pure and deterministic.
/// </summary>
public static class BoardRotationMotion
{
    /// <summary>
    /// Gets the offset of a tile from its final cell when the board is drawn at <paramref name="visualDegrees"/> on its
    /// way to <paramref name="targetDegrees"/>. Both angles are clockwise from the unturned board; at the target the
    /// offset is zero.
    /// </summary>
    /// <param name="row">The tile's logical row.</param>
    /// <param name="column">The tile's logical column.</param>
    /// <param name="rows">The board's logical rows.</param>
    /// <param name="columns">The board's logical columns.</param>
    /// <param name="cellSize">The edge length of one cell; the board's cells are square.</param>
    /// <param name="visualDegrees">The angle the board is drawn at.</param>
    /// <param name="targetDegrees">The angle the board's layout is at.</param>
    /// <returns>The horizontal and vertical offset, in the same units as <paramref name="cellSize"/>.</returns>
    public static (double X, double Y) Offset(
        int row,
        int column,
        int rows,
        int columns,
        double cellSize,
        double visualDegrees,
        double targetDegrees)
    {
        // The tile's center relative to the board's center, on the unturned board.
        double x = (column + 0.5 - (columns / 2.0)) * cellSize;
        double y = (row + 0.5 - (rows / 2.0)) * cellSize;
        (double drawnX, double drawnY) = Rotate(x, y, visualDegrees);
        (double finalX, double finalY) = Rotate(x, y, targetDegrees);
        return (drawnX - finalX, drawnY - finalY);
    }

    /// <summary>
    /// Eases the turn: a fast start that settles gently, without overshoot so tiles never cross their cells.
    /// </summary>
    /// <param name="progress">The linear progress, from 0 to 1.</param>
    /// <returns>The eased progress, from 0 to 1.</returns>
    public static double Ease(double progress)
    {
        double t = Math.Clamp(progress, 0.0, 1.0);
        double inverse = 1.0 - t;
        return 1.0 - (inverse * inverse * inverse);
    }

    /// <summary>
    /// Rotates a point clockwise on screen (y grows downwards) about the origin.
    /// </summary>
    /// <param name="x">The horizontal coordinate.</param>
    /// <param name="y">The vertical coordinate.</param>
    /// <param name="degrees">The clockwise angle.</param>
    /// <returns>The rotated point.</returns>
    public static (double X, double Y) Rotate(double x, double y, double degrees)
    {
        double radians = degrees * Math.PI / 180.0;
        double cos = Math.Cos(radians);
        double sin = Math.Sin(radians);
        return ((x * cos) - (y * sin), (x * sin) + (y * cos));
    }
}
