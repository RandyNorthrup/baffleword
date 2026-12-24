// <copyright file="BossStance.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Where a boss fight stands.
/// </summary>
public enum BossStance
{
    /// <summary>The visible countdown runs toward the next telegraph.</summary>
    Countdown,

    /// <summary>The boss telegraphs its next attack (the Fire Dragon inhales).</summary>
    Telegraph,

    /// <summary>The boss is beaten.</summary>
    Defeated,
}
