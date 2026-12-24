// <copyright file="TileDrop.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A new tile a cascade dropped in from above the board.
/// </summary>
/// <param name="TileId">The new tile's id.</param>
/// <param name="To">The square it landed on.</param>
/// <param name="Rows">How far above its square it starts, in rows: negative when reverse gravity brings it up from below.</param>
public sealed record TileDrop(int TileId, TilePosition To, int Rows);
