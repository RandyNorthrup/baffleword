// <copyright file="BossActKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// What a boss plays on its stage.
/// </summary>
public enum BossActKind
{
    /// <summary>Its idle loop (the enraged loop in phase 2).</summary>
    Idle,

    /// <summary>Its telegraph: the wind-up, then the held peak until the attack.</summary>
    Telegraph,

    /// <summary>Its attack, once, its impact frame marked.</summary>
    Attack,

    /// <summary>Its hurt, once, as a word lands.</summary>
    Hurt,

    /// <summary>Its enraged transition, then the enraged loop.</summary>
    Enrage,

    /// <summary>Its defeat, once, to an empty last frame.</summary>
    Defeat,
}
