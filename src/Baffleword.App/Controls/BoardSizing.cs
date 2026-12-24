// <copyright file="BoardSizing.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;

/// <summary>
/// Fits a round's board to its screen. The board keeps its designed proportions and is drawn at one board
/// scale: the largest the space beside and under it allows, capped at <see cref="MaxTileSize"/> a tile, and never so small
/// that a letter falls under <see cref="MinimumLetterSize"/> (or the board under half its size). A classic round on a
/// landscape layout (wider than <see cref="LandscapeRatio"/> times its height) puts the found words in a column beside the
/// board, on portrait ones in a row under it; an Arcade level with a boss keeps <see cref="BossStageShare"/> of its height
/// for the boss stage above the board, limited by the space the readable board and feedback need.
/// </summary>
public static class BoardSizing
{
    /// <summary>The largest tile, in layout units before the UI scale.</summary>
    public const double MaxTileSize = 150;

    /// <summary>The smallest letter a board scale may leave, the readability gates' 14 px.</summary>
    public const double MinimumLetterSize = 14;

    /// <summary>A layout wider than this many times its height is landscape.</summary>
    public const double LandscapeRatio = 1.2;

    /// <summary>The largest share of an Arcade play area's height the boss stage may take.</summary>
    public const double BossStageShare = 0.3;

    /// <summary>The gap between the board column and the found-words list, beside or under it.</summary>
    public const double Gap = 10;

    private const double SmallestScale = 0.5;
    private const double ListShare = 0.26;
    private const double NarrowestList = 220;
    private const double WidestList = 360;
    private const double PortraitListShare = 0.3;
    private const double ShortestList = 140;
    private const double TallestList = 320;

    /// <summary>
    /// Plans a classic round: the tool rail on the board's left, the found words on its right (landscape) or under it
    /// (portrait), with a side panel (Casual's Words left, a Cipher key) on the right in either.
    /// </summary>
    /// <param name="area">The play area under the HUD.</param>
    /// <param name="board">The board as designed.</param>
    /// <param name="rail">The tool rail's width with its gap.</param>
    /// <param name="sidePanel">The side panel's width, or 0 without one.</param>
    /// <param name="below">The fixed height under the board: the trace and feedback line, and the hint row while hints are on.</param>
    /// <returns>The plan.</returns>
    public static BoardPlan ForClassic(Size area, BoardDesign board, double rail, double sidePanel, double below)
    {
        if (!IsMeasured(area))
        {
            return Unmeasured(board);
        }

        bool landscape = area.Width > area.Height * LandscapeRatio;
        if (landscape)
        {
            double side = Math.Max(sidePanel, Math.Clamp(area.Width * ListShare, NarrowestList, WidestList));
            double scale = ScaleFor(area.Width - rail - Gap - side, area.Height - below, board);
            double tray = (board.Edge * scale) + board.Chrome;
            return new BoardPlan(true, scale, tray, side, tray + below, 0);
        }

        double list = Math.Clamp(area.Height * PortraitListShare, ShortestList, TallestList);
        double beside = sidePanel > 0 ? sidePanel + Gap : 0;
        double portraitScale = ScaleFor(area.Width - rail - beside, area.Height - below - Gap - list, board);
        return new BoardPlan(false, portraitScale, (board.Edge * portraitScale) + board.Chrome, sidePanel, list, 0);
    }

    /// <summary>
    /// Plans an Arcade level: the rails on both sides of the board, the feedback under it, and the boss stage above it
    /// when the level has a boss.
    /// </summary>
    /// <param name="area">The play area under the HUD.</param>
    /// <param name="board">The board as designed.</param>
    /// <param name="left">The left rail's width with its gap.</param>
    /// <param name="right">The right rail's width with its gap.</param>
    /// <param name="below">The fixed height under the board (the feedback card).</param>
    /// <param name="hasBoss">Whether the level has a boss on the stage above the board.</param>
    /// <returns>The plan.</returns>
    public static BoardPlan ForArcade(Size area, BoardDesign board, double left, double right, double below, bool hasBoss)
    {
        if (!IsMeasured(area))
        {
            return Unmeasured(board);
        }

        double minimumTray = (board.Edge * MinimumScaleFor(board)) + board.Chrome;
        double stageRoom = Math.Max(0, area.Height - below - minimumTray);
        double boss = hasBoss ? Math.Min(area.Height * BossStageShare, stageRoom) : 0;
        double scale = ScaleFor(area.Width - left - right, area.Height - boss - below, board);
        double tray = (board.Edge * scale) + board.Chrome;
        return new BoardPlan(area.Width > area.Height * LandscapeRatio, scale, tray, right, tray + below, boss);
    }

    /// <summary>
    /// The board scale for a square of the given width and height, between the letter floor and the tile cap.
    /// </summary>
    /// <param name="width">The width the tray may take.</param>
    /// <param name="height">The height the tray may take.</param>
    /// <param name="board">The board as designed.</param>
    /// <returns>The board scale.</returns>
    public static double ScaleFor(double width, double height, BoardDesign board)
    {
        double largest = MaxTileSize / board.TileSize;
        double fit = (Math.Min(width, height) - board.Chrome) / board.Edge;
        return Math.Clamp(fit, MinimumScaleFor(board), largest);
    }

    private static double MinimumScaleFor(BoardDesign board) =>
        Math.Min(MaxTileSize / board.TileSize, Math.Max(SmallestScale, MinimumLetterSize / board.LetterSize));

    private static bool IsMeasured(Size area) =>
        double.IsFinite(area.Width) && double.IsFinite(area.Height) && area.Width > 0 && area.Height > 0;

    private static BoardPlan Unmeasured(BoardDesign board) => new(true, 1, board.Edge + board.Chrome, 0, board.Edge + board.Chrome, 0);
}
