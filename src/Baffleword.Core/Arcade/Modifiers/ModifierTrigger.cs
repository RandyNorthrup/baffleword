// <copyright file="ModifierTrigger.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Which hook of a tile modifier produced an effect.
/// </summary>
public enum ModifierTrigger
{
    /// <summary>The tile was used in a valid word (<see cref="TileModifier.OnUsed"/>).</summary>
    Used,

    /// <summary>A valid word used a tile next to it (<see cref="TileModifier.OnNeighborUsed"/>).</summary>
    NeighborUsed,

    /// <summary>Play time passed (<see cref="TileModifier.OnTick"/>).</summary>
    Tick,

    /// <summary>An event of the weather changed the board.</summary>
    Weather,

    /// <summary>A boss's attack, or what a word did to the boss (a bonk returning a letter, a flame bonus).</summary>
    Boss,

    /// <summary>A traced spell-word.</summary>
    Spell,
}
