// <copyright file="BoardRotationMotionTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Effects;

using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// The board turn's motion: the layout moves each tile to its new cell at once, and the offset swings it there from its
/// old cell along a circle around the board's center, ending at zero.
/// </summary>
public sealed class BoardRotationMotionTests
{
    private const double Cell = 50;

    [Theory]
    [InlineData(4, 1)]
    [InlineData(4, 2)]
    [InlineData(4, 3)]
    [InlineData(5, 1)]
    [InlineData(6, 1)]
    public void AtTheStartOfATurn_EveryTileIsDrawnInItsOldCell(int size, int targetTurns)
    {
        for (int row = 0; row < size; row++)
        {
            for (int column = 0; column < size; column++)
            {
                (int oldRow, int oldColumn) = BoardRotation.ToDisplay(row, column, size, size, targetTurns - 1);
                (int newRow, int newColumn) = BoardRotation.ToDisplay(row, column, size, size, targetTurns);

                (double x, double y) = BoardRotationMotion.Offset(row, column, size, size, Cell, (targetTurns - 1) * 90.0, targetTurns * 90.0);

                x.Should().BeApproximately((oldColumn - newColumn) * Cell, 1e-9);
                y.Should().BeApproximately((oldRow - newRow) * Cell, 1e-9);
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(270)]
    public void AtTheTarget_NoTileIsOffset(double degrees)
    {
        (double x, double y) = BoardRotationMotion.Offset(1, 2, 4, 4, Cell, degrees, degrees);

        x.Should().Be(0);
        y.Should().Be(0);
    }

    [Fact]
    public void HalfwayThroughATurn_TilesSwingAroundTheCentre_KeepingTheirDistanceFromIt()
    {
        // Tile (0, 0) of a 4 x 4 board: 1.5 cells left of and above the center.
        double radius = Math.Sqrt(2) * 1.5 * Cell;
        (double offsetX, double offsetY) = BoardRotationMotion.Offset(0, 0, 4, 4, Cell, 45, 90);

        // Its final cell (after one turn) is (0, 3): 1.5 cells right of and above the center.
        double drawnX = (1.5 * Cell) + offsetX;
        double drawnY = (-1.5 * Cell) + offsetY;

        Math.Sqrt((drawnX * drawnX) + (drawnY * drawnY)).Should().BeApproximately(radius, 1e-9, "the tile moves on a circle, not a straight line");
        drawnX.Should().BeApproximately(0, 1e-9, "at 45 degrees the corner tile is straight above the center");
        drawnY.Should().BeLessThan(0);
    }

    [Fact]
    public void Ease_StartsFast_AndSettlesWithoutOvershoot()
    {
        BoardRotationMotion.Ease(0).Should().Be(0);
        BoardRotationMotion.Ease(1).Should().Be(1);
        BoardRotationMotion.Ease(0.5).Should().BeGreaterThan(0.5);
        Enumerable.Range(0, 101).Select(i => BoardRotationMotion.Ease(i / 100.0)).Should().BeInAscendingOrder().And.OnlyContain(v => v <= 1);
    }
}
