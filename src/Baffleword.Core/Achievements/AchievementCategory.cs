// <copyright file="AchievementCategory.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// The section an achievement is listed under. The Achievements screen shows the sections in this order.
/// </summary>
public enum AchievementCategory
{
    /// <summary>
    /// Lifetime milestones: rounds played and words found.
    /// </summary>
    Milestones,

    /// <summary>
    /// Word-finding feats within a single round.
    /// </summary>
    WordHunting,

    /// <summary>
    /// Score feats within a single round.
    /// </summary>
    Scoring,

    /// <summary>
    /// Big Board and Super Board feats.
    /// </summary>
    Boards,

    /// <summary>
    /// Casual, Custom, Daily, Seeded, Numbers and Cipher play, and board rotation.
    /// </summary>
    Modes,

    /// <summary>
    /// Arcade progression: level runs, Endless, Boss Rush and the Weekly Gauntlet.
    /// </summary>
    Arcade,

    /// <summary>
    /// Arcade worlds and their bosses.
    /// </summary>
    Worlds,

    /// <summary>
    /// Arcade tile mechanics and weather.
    /// </summary>
    Mechanics,

    /// <summary>
    /// Combos, Fever and arcade scoring.
    /// </summary>
    Combo,

    /// <summary>
    /// Spell-words.
    /// </summary>
    Spells,

    /// <summary>
    /// Creature events.
    /// </summary>
    Creatures,

    /// <summary>
    /// Coins, the shop, the Tileopedia and cosmetics.
    /// </summary>
    Economy,

    /// <summary>
    /// Secret achievements, hidden until unlocked.
    /// </summary>
    Secret,

    /// <summary>Math puzzles and Daily Math.</summary>
    Math,
}
