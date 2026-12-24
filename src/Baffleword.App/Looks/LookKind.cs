// <copyright file="LookKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// What a look dresses: the menus and themed rooms, an Arcade world, or a scape a play style can pick.
/// </summary>
public enum LookKind
{
    /// <summary>The menus, the title and the themed rooms (the game-night tabletop).</summary>
    Menu,

    /// <summary>An Arcade world: its scene, board, HUD and dialogs.</summary>
    World,

    /// <summary>An environment for Tournament, Casual (and Custom) or Daily (and Practice) rounds.</summary>
    Scape,
}
