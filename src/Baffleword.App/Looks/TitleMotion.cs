// <copyright file="TitleMotion.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// How a title prop moves when it is clicked, as a hint of its world (see <see cref="Title.TitleMotionPlanner"/>).
/// </summary>
public enum TitleMotion
{
    /// <summary>Sways from its base like flowers in a breeze.</summary>
    Sway,

    /// <summary>Is shaken side to side, like a snow globe.</summary>
    Shake,

    /// <summary>Rumbles in quick small jolts and swells a little, like a waking volcano.</summary>
    Rumble,

    /// <summary>Rocks slowly from side to side, like a ship on a swell.</summary>
    Rock,

    /// <summary>Ticks round in small steps, like a clock's hand.</summary>
    Tick,

    /// <summary>Swells and settles twice.</summary>
    Pulse,

    /// <summary>Hops up and lands with a squash.</summary>
    Hop,
}
