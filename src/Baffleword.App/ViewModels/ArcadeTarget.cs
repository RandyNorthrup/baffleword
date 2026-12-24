// <copyright file="ArcadeTarget.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Baffleword.Core.Arcade;

/// <summary>
/// A tile a targeted consumable can take: which tile, and the square it stands on now. A pick follows its tile, so a
/// board that moves while the player aims (a board turn, a cascade) never hands the pick to the tile that moved in.
/// </summary>
/// <param name="TileId">The tile's id.</param>
/// <param name="Square">The square it stands on now.</param>
public readonly record struct ArcadeTarget(int TileId, TilePosition Square);
