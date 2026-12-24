// <copyright file="PlayerJournal.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>The player's lifetime XP and current quests.</summary>
/// <param name="Experience">Earned experience.</param>
/// <param name="Quests">The three daily objectives.</param>
public sealed record PlayerJournal(long Experience, IReadOnlyList<QuestStanding> Quests)
{
    /// <summary>Gets the current player level.</summary>
    public int Level => (int)((1 + Math.Sqrt(1 + (0.08 * Experience))) / 2);

    /// <summary>Gets the start of this level.</summary>
    public long LevelStart => 50L * Level * (Level - 1);

    /// <summary>Gets the next level's XP threshold.</summary>
    public long NextLevel => 50L * Level * (Level + 1);
}
