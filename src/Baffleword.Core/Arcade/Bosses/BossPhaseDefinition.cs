// <copyright file="BossPhaseDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A phase of a boss fight: its visible countdown between attacks, and its attacks, taken in turn.
/// </summary>
/// <param name="Countdown">The time from one attack (or the fight's start) to the next telegraph.</param>
/// <param name="AttacksPerCountdown">How many attacks each countdown brings (the Thunderbird's phase 2 brings two).</param>
/// <param name="Attacks">The attacks, taken in turn, round and round.</param>
public sealed record BossPhaseDefinition(TimeSpan Countdown, int AttacksPerCountdown, IReadOnlyList<BossAttack> Attacks);
