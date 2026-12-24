// <copyright file="WeatherKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A board event, or weather, that a level's or an Endless wave's schedule brings.
/// </summary>
public enum WeatherKind
{
    /// <summary>For a while, Coins spawn on many new tiles.</summary>
    GoldenHour,

    /// <summary>For a while, a plain tile freezes every few seconds.</summary>
    Blizzard,

    /// <summary>Lava bombs land on plain tiles, turning each to lava.</summary>
    Eruption,

    /// <summary>Lightning strikes plain tiles, turning each to a lightning tile.</summary>
    Thunderstorm,

    /// <summary>A row or column is marked, then each of its tiles turns to another face of its die.</summary>
    WindGust,

    /// <summary>The water rises a row at a time from the bottom.</summary>
    Flood,

    /// <summary>The board turns a quarter turn clockwise after a warning (a board event; Anchor keeps it off).</summary>
    BoardTurn,

    /// <summary>In Shifting Sands, wind-borne sand buries letters. Use a neighboring word to uncover them.</summary>
    Sandstorm,

    /// <summary>In Clockwork Foundry, the clock drains faster. Gears rotate four tiles and conveyors shift rows.</summary>
    Overclock,

    /// <summary>In Arcane Library, cursed letters hide beneath a veil. Use them from memory or uncover them with a four-letter word next to them.</summary>
    Eclipse,

    /// <summary>In Starfall Void, meteors leave dark wells. A five-letter word beside a black hole seals it.</summary>
    MeteorShower,

    /// <summary>In Neon Arcade, glitch tiles retune. Watch the TV for its live channel, then trace through it.</summary>
    PowerSurge,

    /// <summary>In Emerald Jungle, the river rises. Long words lower the water while river tiles push a column downstream.</summary>
    Monsoon,

    /// <summary>In Undersea / Atlantis, a current shifts a column. Spot a bubble before it floats higher.</summary>
    Riptide,

    /// <summary>In Amusement Park, sparks reveal a golden ticket. The smoke briefly covers nearby letters.</summary>
    Fireworks,

    /// <summary>Shifts adjacent dice in pairs. Anchor the board or spell BRACE.</summary>
    Earthquake,

    /// <summary>Rotates a three-by-three patch. An Anchor or CALM holds the dice.</summary>
    Tornado,

    /// <summary>Melts ice and drains time fifty percent faster. Spell COOL to end the heat.</summary>
    Heatwave,

    /// <summary>Words score double for ten seconds under the northern lights.</summary>
    Aurora,

    /// <summary>The next accepted word earns triple points.</summary>
    Rainbow,
}
