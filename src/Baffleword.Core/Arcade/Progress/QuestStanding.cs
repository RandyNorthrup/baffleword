// <copyright file="QuestStanding.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Progress and reward state for a daily quest.</summary>
/// <param name="Quest">The objective.</param>
/// <param name="Count">Credited progress.</param>
/// <param name="Claimed">Whether the bank has received its reward.</param>
public sealed record QuestStanding(DailyQuest Quest, int Count, bool Claimed)
{
    /// <summary>Gets a value indicating whether the reward can be taken.</summary>
    public bool Ready => !Claimed && Count >= Quest.Target;
}
