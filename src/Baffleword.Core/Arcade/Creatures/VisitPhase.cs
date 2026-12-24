// <copyright file="VisitPhase.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Visible steps of a roaming encounter.</summary>
public enum VisitPhase
{
    /// <summary>No creature is on the board.</summary>
    Away,

    /// <summary>The creature and its target are announced before any hazard.</summary>
    Approach,

    /// <summary>The counterplay window is open.</summary>
    Active,

    /// <summary>The attack or helpful board effect just landed.</summary>
    Strike,

    /// <summary>A successful interrupt or shield prevents the strike.</summary>
    Staggered,

    /// <summary>The creature leaves and gives back covered squares.</summary>
    Leaving,
}
