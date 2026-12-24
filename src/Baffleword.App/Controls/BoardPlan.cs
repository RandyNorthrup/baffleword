// <copyright file="BoardPlan.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

/// <summary>
/// Where a round screen puts its board and lists, in layout units: the board scale, the tray's outer edge, the side
/// column's width, the found-words list's height and the boss stage's height.
/// </summary>
/// <param name="IsLandscape">Whether the found words sit beside the board (a landscape layout) or under it.</param>
/// <param name="Scale">The board scale the stage is drawn at.</param>
/// <param name="TrayEdge">The tray's outer edge: the scaled stage and the tray's frames.</param>
/// <param name="SideWidth">The side column's width (0 when nothing sits beside the board on the list's side).</param>
/// <param name="ListHeight">The found-words list's height: the board column's in landscape, its own row's in portrait.</param>
/// <param name="BossHeight">The boss stage's height above an Arcade board (0 without a boss).</param>
public readonly record struct BoardPlan(bool IsLandscape, double Scale, double TrayEdge, double SideWidth, double ListHeight, double BossHeight);
