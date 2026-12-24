// <copyright file="ConsumableKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What a consumable does when it is used. The catalog
/// adds the rest.
/// </summary>
public enum ConsumableKind
{
    /// <summary>The clock drains at the slowed rate for the consumable's time.</summary>
    SlowMo,

    /// <summary>The clock stops for the consumable's time.</summary>
    ClockFreeze,

    /// <summary>The consumable's time is added to the clock (Endless keeps its maximum).</summary>
    AddTime,

    /// <summary>Every tile without a modifier is rolled again on the session's re-roll stream.</summary>
    Shake,

    /// <summary>The path of the best word not found yet is shown.</summary>
    Hint,

    /// <summary>Torch: every frozen tile melts at once and keeps its letter.</summary>
    MeltIce,

    /// <summary>Shears: every vine is cut at once, each tile keeping its letter.</summary>
    CutVines,

    /// <summary>Disarms every bomb (Defuse).</summary>
    DefuseBombs,

    /// <summary>Drains all the flood's water (Pump).</summary>
    DrainWater,

    /// <summary>Keeps board turns and wind gusts off the board for its duration (Anchor).</summary>
    Anchor,

    /// <summary>Makes one plain tile a wildcard (Wild; targeted).</summary>
    Wild,

    /// <summary>Swaps two tiles (Swap; targeted).</summary>
    Swap,

    /// <summary>Smashes one Ash or frozen tile, which leaves with the cascade (Hammer; targeted).</summary>
    Hammer,

    /// <summary>The next Thunderstorm strikes only the tiles picked (Lightning Rod; targeted).</summary>
    LightningRod,

    /// <summary>Reveals obscured letters until the stage ends.</summary>
    Lantern,

    /// <summary>Brings all Retro TVs to their LIVE channel.</summary>
    Remote,

    /// <summary>Blocks one dragon breath.</summary>
    Shield,

    /// <summary>Stabilizes the board against an announced earthquake.</summary>
    Brace,

    /// <summary>Clears a sandstorm and lifts loose sand or fog.</summary>
    Vacuum,

    /// <summary>
    /// The Continue's Extra Life: a bank item, not a loadout consumable. The failed screen spends it to resume the
    /// level with the consumable's time added; it can't be used in play.
    /// </summary>
    ExtraLife,
}
