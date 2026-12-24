// <copyright file="ArcadePhase.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>
/// Where the Arcade game screen is in a run.
/// </summary>
public enum ArcadePhase
{
    /// <summary>The run is being set up.</summary>
    Loading,

    /// <summary>A level, or an Endless run, is being played.</summary>
    Playing,

    /// <summary>A level was cleared; the shop comes next.</summary>
    LevelComplete,

    /// <summary>A level ended below its target, which ends the run.</summary>
    LevelFailed,

    /// <summary>The shop between levels is open.</summary>
    Shop,

    /// <summary>The world's last level was cleared.</summary>
    WorldCleared,

    /// <summary>An Endless run ran out of time.</summary>
    EndlessOver,
}
