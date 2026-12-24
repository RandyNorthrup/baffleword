// <copyright file="ArcadeMode.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The two Arcade modes M6 ships. The names are stored with saved runs, so a member must never be
/// renamed.
/// </summary>
public enum ArcadeMode
{
    /// <summary>A world's levels in order, each with a target score; missing a target ends the run.</summary>
    LevelRun,

    /// <summary>One living board whose timer valid words feed; the run ends when the time runs out.</summary>
    Endless,

    /// <summary>Previously cleared bosses fought in sequence.</summary>
    BossRush,

    /// <summary>The same seeded course for every player in one ISO week.</summary>
    WeeklyGauntlet,
}
