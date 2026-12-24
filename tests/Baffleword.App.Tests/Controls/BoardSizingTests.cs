// <copyright file="BoardSizingTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Controls;

using Avalonia;
using AwesomeAssertions;
using Baffleword.App.Controls;
using Xunit;

/// <summary>
/// The round's board is fitted to the space its layout gives it, capped at 150 px a tile and never so small
/// that a letter falls under 14 px; landscape rounds put the found words beside the board, portrait ones under it; the
/// Arcade keeps 30% of its height for a boss stage when the level has a boss.
/// </summary>
public sealed class BoardSizingTests
{
    private const double Rail = 158;
    private const double NoSidePanel = 0;
    private const double Trace = 72;

    // The classic 4 x 4 board as designed: a 328 px stage of 72 px tiles with 24 px letters, in a tray whose two frames
    // add 19 px a side.
    private static readonly BoardDesign _classic4 = new(Edge: 328, Chrome: 38, TileSize: 72, LetterSize: 24);
    private static readonly BoardDesign _classic6 = new(Edge: 336, Chrome: 38, TileSize: 46, LetterSize: 16);
    private static readonly BoardDesign _arcade4 = new(Edge: 376, Chrome: 38, TileSize: 88, LetterSize: 46);

    [Fact]
    public void AtTheSteamDeckSize_TheBoardTakesTheHeightLeft_AndTheListSitsBeside()
    {
        // 1280 x 800 less the HUD and the margins.
        var area = new Size(1252, 694);

        BoardPlan plan = BoardSizing.ForClassic(area, _classic4, Rail, NoSidePanel, Trace);

        plan.IsLandscape.Should().BeTrue();
        plan.TrayEdge.Should().BeApproximately(694 - Trace, 1e-9, "the height under the HUD, less the trace line, is the limit");
        plan.Scale.Should().BeApproximately((694 - Trace - 38) / 328, 1e-9);
        (_classic4.TileSize * plan.Scale).Should().BeGreaterThan(120, "a 4 x 4 tile grows from its 72 px to about 128");
        plan.SideWidth.Should().BeInRange(220, 360);
        (Rail + plan.TrayEdge + BoardSizing.Gap + plan.SideWidth).Should().BeLessThanOrEqualTo(area.Width, "the three columns fit");
        plan.ListHeight.Should().BeApproximately(plan.TrayEdge + Trace, 1e-9, "the list runs the board column's height");
    }

    [Theory]
    [InlineData(1892, 972)]
    [InlineData(4000, 3000)]
    public void InABigLayout_ATileStopsAt150Pixels(double width, double height)
    {
        BoardPlan plan = BoardSizing.ForClassic(new Size(width, height), _classic4, Rail, NoSidePanel, Trace);

        (_classic4.TileSize * plan.Scale).Should().BeApproximately(BoardSizing.MaxTileSize, 1e-9);
        plan.TrayEdge.Should().BeApproximately((328 * BoardSizing.MaxTileSize / 72) + 38, 1e-9);
    }

    [Fact]
    public void InTheSmallestWindow_ASuperBoardLetterStaysAt14PixelsOrMore()
    {
        BoardPlan plan = BoardSizing.ForClassic(new Size(772, 300), _classic6, Rail, NoSidePanel, Trace);

        (_classic6.LetterSize * plan.Scale).Should().BeGreaterThanOrEqualTo(BoardSizing.MinimumLetterSize - 1e-9);
    }

    [Fact]
    public void At800By600_TheBoardIsNoSmallerThanDesigned()
    {
        // 800 x 600 less the HUD and margins, with Casual's hint row and its 196 px Words-left card.
        BoardPlan plan = BoardSizing.ForClassic(new Size(772, 502), _classic4, Rail, 196, Trace + 52);

        plan.IsLandscape.Should().BeTrue();
        plan.Scale.Should().BeGreaterThanOrEqualTo(1);
        plan.SideWidth.Should().BeGreaterThanOrEqualTo(196, "the Words-left card fits the side column");
        (Rail + plan.TrayEdge + BoardSizing.Gap + plan.SideWidth).Should().BeLessThanOrEqualTo(772);
    }

    [Theory]
    [InlineData(1200, 1000, false)]
    [InlineData(1201, 1000, true)]
    [InlineData(800, 900, false)]
    public void Landscape_IsWiderThan1Point2TimesTheHeight(double width, double height, bool landscape) =>
        BoardSizing.ForClassic(new Size(width, height), _classic4, Rail, NoSidePanel, Trace).IsLandscape.Should().Be(landscape);

    [Fact]
    public void InAPortraitLayout_TheListSitsUnder_AndTheBoardTakesTheRest()
    {
        var area = new Size(772, 820);

        BoardPlan plan = BoardSizing.ForClassic(area, _classic4, Rail, NoSidePanel, Trace);

        plan.IsLandscape.Should().BeFalse();
        plan.ListHeight.Should().BeApproximately(0.3 * 820, 1e-9);
        plan.SideWidth.Should().Be(0, "nothing sits beside the board without a side panel");
        (plan.TrayEdge + Trace + BoardSizing.Gap + plan.ListHeight).Should().BeLessThanOrEqualTo(area.Height + 1e-9);
        plan.TrayEdge.Should().BeLessThanOrEqualTo(area.Width - Rail);
    }

    [Fact]
    public void AnArcadeLevelWithABoss_KeepsAThirdOfItsHeightAboveTheBoard_AndFitsTheBoardUnder()
    {
        var area = new Size(1252, 688);
        BoardPlan plain = BoardSizing.ForArcade(area, _arcade4, left: 162, right: 232, below: 54, hasBoss: false);

        BoardPlan boss = BoardSizing.ForArcade(area, _arcade4, left: 162, right: 232, below: 54, hasBoss: true);

        plain.BossHeight.Should().Be(0);
        boss.BossHeight.Should().BeApproximately(BoardSizing.BossStageShare * 688, 1e-9);
        boss.Scale.Should().BeLessThan(plain.Scale);
        (boss.BossHeight + boss.TrayEdge + 54).Should().BeLessThanOrEqualTo(688 + 1e-9, "the board is sized from what is left");
    }

    [Fact]
    public void AShortArcadeLayout_MakesRoomForFeedbackAndReadableTilesBeforeTheBoss()
    {
        var area = new Size(772, 430);
        const double Feedback = 130;

        BoardPlan plan = BoardSizing.ForArcade(area, _arcade4, left: 204, right: 204, below: Feedback, hasBoss: true);

        plan.BossHeight.Should().BeInRange(1, (area.Height * BoardSizing.BossStageShare) - 1);
        (plan.BossHeight + plan.TrayEdge + Feedback).Should().BeApproximately(area.Height, 1e-9);
        (_arcade4.LetterSize * plan.Scale).Should().BeGreaterThanOrEqualTo(BoardSizing.MinimumLetterSize);
    }

    [Fact]
    public void AnArcadeBoard_IsCappedAt150PixelATile()
    {
        BoardPlan plan = BoardSizing.ForArcade(new Size(1892, 960), _arcade4, left: 162, right: 232, below: 54, hasBoss: false);

        (_arcade4.TileSize * plan.Scale).Should().BeApproximately(BoardSizing.MaxTileSize, 1e-9);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(double.PositiveInfinity, 700)]
    public void AnUnmeasuredLayout_DrawsTheBoardAsDesigned(double width, double height) =>
        BoardSizing.ForClassic(new Size(width, height), _classic4, Rail, NoSidePanel, Trace).Scale.Should().Be(1);
}
