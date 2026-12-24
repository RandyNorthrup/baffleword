// <copyright file="TileBurst.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A tile a cascade took off the board because a word used it.
/// </summary>
/// <param name="TileId">The tile's id.</param>
/// <param name="Position">The square it was on.</param>
public sealed record TileBurst(int TileId, TilePosition Position);
