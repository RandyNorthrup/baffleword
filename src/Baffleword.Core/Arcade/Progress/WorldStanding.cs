// <copyright file="WorldStanding.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Where the player stands in one Arcade world.
/// </summary>
/// <param name="World">The world.</param>
/// <param name="IsReached">
/// Whether the player has reached the world: its stars to unlock are earned (the first world is reached from the
/// start). The title screen shows a reached world's prop.
/// </param>
/// <param name="Stars">The best stars earned on the world's levels, added up.</param>
/// <param name="LevelsCleared">How many of the world's levels have been cleared at least once.</param>
public sealed record WorldStanding(ArcadeWorld World, bool IsReached, int Stars, int LevelsCleared)
{
    /// <summary>Gets a value indicating whether the world can be played now: reached, with levels.</summary>
    public bool IsPlayable => IsReached && World.IsPlayable;

    /// <summary>Gets the most stars the world's levels can give.</summary>
    public int MaximumStars => World.MaximumStars;
}
