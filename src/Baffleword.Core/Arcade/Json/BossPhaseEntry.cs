// <copyright file="BossPhaseEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// A boss's phase as the catalog writes it.
/// </summary>
internal sealed record BossPhaseEntry
{
    /// <summary>Gets the countdown, in seconds.</summary>
    public double Countdown { get; init; }

    /// <summary>Gets the attacks each countdown brings (one when left out).</summary>
    public int PerCountdown { get; init; }

    /// <summary>Gets the attacks, in turn.</summary>
    public IReadOnlyList<BossAttackEntry>? Attacks { get; init; }
}
