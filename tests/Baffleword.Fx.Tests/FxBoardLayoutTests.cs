// <copyright file="FxBoardLayoutTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests;

using AwesomeAssertions;
using Xunit;

public sealed class FxBoardLayoutTests
{
    private const float Tolerance = 0.01f;

    [Theory]
    [InlineData(0f, 0f, 60f, true)]
    [InlineData(0.005f, 0f, 60f, true)]
    [InlineData(0.5f, 0f, 60f, false)]
    [InlineData(0f, 0.5f, 60f, false)]
    [InlineData(0f, 0f, 60.5f, false)]
    public void ALayoutHasTheSameTiles_OnlyWhileNoTileMovesOrGrows(float x, float y, float tileSize, bool same)
    {
        FxBoardLayout board = FxBoardLayout.Grid(0f, 0f, 4, 4, 60f, 8f);

        board.HasSameTiles(FxBoardLayout.Grid(x, y, 4, 4, tileSize, 8f), Tolerance).Should().Be(same);
    }

    [Fact]
    public void ABiggerBoard_DoesNotHaveTheSameTiles()
    {
        FxBoardLayout board = FxBoardLayout.Grid(0f, 0f, 4, 4, 60f, 8f);

        board.HasSameTiles(FxBoardLayout.Grid(0f, 0f, 5, 5, 60f, 8f), Tolerance).Should().BeFalse();
        board.HasSameTiles(FxBoardLayout.Empty, Tolerance).Should().BeFalse();
        FxBoardLayout.Empty.HasSameTiles(FxBoardLayout.Empty, Tolerance).Should().BeTrue();
    }
}
