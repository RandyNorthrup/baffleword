// <copyright file="ArcadeWorld.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// One Arcade world: its stable id, name, look id and place in the world order, the total stars
/// that unlock it, and its Level Run levels. A world whose levels have not shipped yet has none.
/// </summary>
public sealed record ArcadeWorld
{
    /// <summary>Gets the stable id, such as <c>meadow</c>; achievement keys and saved progress use it.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the display name, such as "Verdant Meadow".</summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the world's look id, its name in the look-id form, such as <c>verdant-meadow</c>: the look its levels show,
    /// and its spot on the title screen, whose world progress asks by this id. <see cref="Id"/> stays the short id the
    /// achievement counters and saved progress use.
    /// </summary>
    public required string LookId { get; init; }

    /// <summary>Gets the world's place in the world order, from 1.</summary>
    public required int Order { get; init; }

    /// <summary>Gets the world's color (its badge enamel), as <c>#RRGGBB</c>.</summary>
    public required string Color { get; init; }

    /// <summary>Gets the total stars, earned anywhere in the Level Run, that unlock the world; 0 for the first.</summary>
    public required int StarsToUnlock { get; init; }

    /// <summary>Gets the world's levels in order; empty while its levels have not shipped.</summary>
    public IReadOnlyList<ArcadeLevelDefinition> Levels { get; init; } = [];

    /// <summary>Gets a value indicating whether the world has levels to play.</summary>
    public bool IsPlayable => Levels.Count > 0;

    /// <summary>Gets the most stars the world's levels can give.</summary>
    public int MaximumStars => Levels.Count * ArcadeLevelDefinition.MaximumStars;
}
