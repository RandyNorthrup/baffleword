// <copyright file="ConsumableUseStatus.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// How using a consumable in play ended.
/// </summary>
public enum ConsumableUseStatus
{
    /// <summary>Its effect applied.</summary>
    Used,

    /// <summary>The session is over, so nothing applied.</summary>
    SessionOver,

    /// <summary>A Hint found no word left on the board, so nothing applied.</summary>
    NothingToHint,

    /// <summary>+15 s found the clock at its maximum (Endless), so nothing applied.</summary>
    ClockFull,

    /// <summary>
    /// The same effect is already on: Slow-mo while a slow is on (one waiting out a freeze too), or Clock Freeze while
    /// the clock is frozen. Nothing applied.
    /// </summary>
    AlreadyRunning,

    /// <summary>A Hint found the last Hint still lit (no word found and no Shake since), so nothing applied.</summary>
    HintStillLit,

    /// <summary>Torch found no ice, Shears no vines, Defuse no bombs or Pump no water, so nothing applied.</summary>
    NothingToClear,

    /// <summary>A targeted consumable had no tile it could take.</summary>
    NothingToPick,

    /// <summary>A targeted consumable's picks are needed: the player picks its tiles, then it is used with them.</summary>
    NeedsTargets,

    /// <summary>A tile picked can no longer be taken (the board changed while the player picked).</summary>
    TargetGone,

    /// <summary>The consumable isn't used in play (the Extra Life is spent on the failed screen).</summary>
    NotInPlay,
}
