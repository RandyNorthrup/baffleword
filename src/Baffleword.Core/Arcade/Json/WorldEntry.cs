// <copyright file="WorldEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The JSON shape of one world.
/// </summary>
internal sealed record WorldEntry
{
    /// <summary>Gets the stable id.</summary>
    public string? Id { get; init; }

    /// <summary>Gets the display name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the look id: the name in the look-id form, such as <c>verdant-meadow</c>.</summary>
    public string? LookId { get; init; }

    /// <summary>Gets the place in the world order, from 1.</summary>
    public int Order { get; init; }

    /// <summary>Gets the color, <c>#RRGGBB</c>.</summary>
    public string? Color { get; init; }

    /// <summary>Gets the total stars that unlock the world.</summary>
    public int StarsToUnlock { get; init; }

    /// <summary>Gets the levels; absent while the world's levels have not shipped.</summary>
    public IReadOnlyList<LevelEntry>? Levels { get; init; }
}
