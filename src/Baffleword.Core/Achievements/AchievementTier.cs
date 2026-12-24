// <copyright file="AchievementTier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// The frame tier of an achievement. Single achievements have no tier; each tier of a tiered set is
/// its own achievement with its own target, and the tiers of a set unlock in this order.
/// </summary>
public enum AchievementTier
{
    /// <summary>
    /// A single achievement with the standard silver-rim frame.
    /// </summary>
    None,

    /// <summary>
    /// The first tier: a plain bronze rim.
    /// </summary>
    Bronze,

    /// <summary>
    /// The second tier: a silver rim with two gems.
    /// </summary>
    Silver,

    /// <summary>
    /// The third tier: a gold rim with four gems and a laurel.
    /// </summary>
    Gold,

    /// <summary>
    /// The fourth tier: a platinum rim with wings, a crown and a prismatic glow.
    /// </summary>
    Platinum,
}
