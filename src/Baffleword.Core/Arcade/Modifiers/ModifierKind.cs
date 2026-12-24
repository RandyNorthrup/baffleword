// <copyright file="ModifierKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Whether a tile modifier helps or hinders the player.
/// </summary>
public enum ModifierKind
{
    /// <summary>A bonus tile, such as Gold (word ×2) or the Wildcard.</summary>
    Bonus,

    /// <summary>A hazard tile, such as Frozen, Overgrown vines or a Bomb.</summary>
    Hazard,
}
