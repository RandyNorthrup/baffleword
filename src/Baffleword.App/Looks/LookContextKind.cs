// <copyright file="LookContextKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// Where the player is, as far as the look is concerned.
/// </summary>
public enum LookContextKind
{
    /// <summary>The menus, the title and the themed rooms: the menu look.</summary>
    Menus,

    /// <summary>A round (and its results) of a play style: the scape chosen for that style.</summary>
    Round,

    /// <summary>An Arcade level: its world's look.</summary>
    ArcadeWorld,
}
