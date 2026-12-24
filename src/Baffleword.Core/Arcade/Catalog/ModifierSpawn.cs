// <copyright file="ModifierSpawn.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// How often a tile modifier appears on a level's new tiles: each tile dealt or dropped in gets the modifier with
/// <paramref name="Chance"/>, while fewer than <paramref name="Maximum"/> tiles on the board carry it.
/// </summary>
/// <param name="ModifierId">The modifier's id in the <see cref="ModifierCatalog"/>.</param>
/// <param name="Chance">The chance per new tile, above 0 and at most 1.</param>
/// <param name="Maximum">The most tiles on the board that may carry the modifier at once; at least 1.</param>
/// <param name="Charges">
/// The count a spawned modifier starts with (a frozen tile's layers); 0 for the modifier's own
/// <see cref="TileModifier.InitialState"/>.
/// </param>
public sealed record ModifierSpawn(string ModifierId, double Chance, int Maximum, int Charges = 0);
