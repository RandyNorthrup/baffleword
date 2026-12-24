// <copyright file="BossAttackKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What a boss's attack does to the board. Each is one of its world's hazards, played through the mechanics A to C built.
/// </summary>
public enum BossAttackKind
{
    /// <summary>The Mole King steals letters: each from a random plain tile, leaving a hole that can't be traced.</summary>
    StealLetters,

    /// <summary>The Ice Dragon's breath freezes a random column, every plain tile in it, with a number of layers.</summary>
    FreezeColumn,

    /// <summary>The Fire Dragon burns rows (and columns): their plain tiles flame, then turn to Ash.</summary>
    Burn,

    /// <summary>The Thunderbird strikes random plain tiles, charging them as lightning tiles.</summary>
    Strike,

    /// <summary>The Thunderbird floods the board a row higher.</summary>
    Flood,

    /// <summary>The Thunderbird's gust turns every tile of a random row or column to another face of its die.</summary>
    Gust,

    /// <summary>Sphinx uses its bury attack.</summary>
    Bury,

    /// <summary>Sphinx uses its mirage attack.</summary>
    Mirage,

    /// <summary>Gearmaster uses its gear turn attack.</summary>
    GearTurn,

    /// <summary>Gearmaster uses its overdrive attack.</summary>
    Overdrive,

    /// <summary>Wizard uses its curse attack.</summary>
    Curse,

    /// <summary>Wizard uses its web attack.</summary>
    Web,

    /// <summary>Alien UFO uses its beam attack.</summary>
    Beam,

    /// <summary>Alien UFO uses its gravity flip attack.</summary>
    GravityFlip,

    /// <summary>Glitch Virus uses its broadcast attack.</summary>
    Broadcast,

    /// <summary>Glitch Virus uses its scramble attack.</summary>
    Scramble,

    /// <summary>Black Panther uses its pounce attack.</summary>
    Pounce,

    /// <summary>Black Panther uses its thorns attack.</summary>
    Thorns,

    /// <summary>Giant Octopus uses its grab attack.</summary>
    Grab,

    /// <summary>Giant Octopus uses its ink attack.</summary>
    Ink,

    /// <summary>Jester in the Box uses its juggle attack.</summary>
    Juggle,

    /// <summary>Jester in the Box uses its splat attack.</summary>
    Splat,
}
