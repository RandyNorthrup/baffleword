// <copyright file="BoardDesign.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

/// <summary>
/// A board as it was designed: the edge of its stage (the tiles and their gaps), the tray's frames around it (both
/// sides together), a tile's edge and a letter's size, all in layout units at a board scale of 1.
/// </summary>
/// <param name="Edge">The stage's designed edge.</param>
/// <param name="Chrome">The tray's frames on both sides together, which stay at their own size.</param>
/// <param name="TileSize">A tile's designed edge.</param>
/// <param name="LetterSize">A letter's designed size.</param>
public readonly record struct BoardDesign(double Edge, double Chrome, double TileSize, double LetterSize);
