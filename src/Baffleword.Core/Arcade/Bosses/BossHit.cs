// <copyright file="BossHit.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What a valid word did to the boss.
/// </summary>
/// <param name="Damage">The damage dealt, bonks and an interrupt included.</param>
/// <param name="Bonks">The holes the word was next to, each a bonk that returned its letter (the Mole King).</param>
/// <param name="Interrupted">Whether the word interrupted the telegraph (the Fire Dragon's inhale), so no attack came.</param>
/// <param name="EnteredPhaseTwo">Whether the word took the boss below half its HP, into phase 2.</param>
/// <param name="Defeated">Whether the word beat the boss.</param>
/// <param name="HpLeft">The boss's HP after the word.</param>
public sealed record BossHit(int Damage, int Bonks, bool Interrupted, bool EnteredPhaseTwo, bool Defeated, int HpLeft)
{
    /// <summary>Gets a value indicating whether the player spotted the Panther before its pounce.</summary>
    public bool Spotted { get; init; }
}
