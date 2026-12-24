// <copyright file="LookContext.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Baffleword.Core.Setup;

/// <summary>
/// Where the player is, which decides the look: the menus show the menu look, a round shows the scape chosen for its
/// play style, and an Arcade level shows its world.
/// </summary>
public readonly record struct LookContext
{
    private LookContext(LookContextKind kind, ScapeFamily family, string? worldId)
    {
        Kind = kind;
        Family = family;
        WorldId = worldId;
    }

    /// <summary>Gets the menus context.</summary>
    public static LookContext Menus => new(LookContextKind.Menus, default, null);

    /// <summary>Gets the kind of context.</summary>
    public LookContextKind Kind { get; }

    /// <summary>Gets the scape family of a round context.</summary>
    public ScapeFamily Family { get; }

    /// <summary>Gets the world of an Arcade context.</summary>
    public string? WorldId { get; }

    /// <summary>
    /// Gets the context of a round of a play style (and its results).
    /// </summary>
    /// <param name="style">The round's play style.</param>
    /// <returns>The context.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The style is Arcade: use <see cref="ArcadeWorld"/>.</exception>
    public static LookContext Round(PlayStyle style) => new(LookContextKind.Round, ScapeFamilies.Of(style), null);

    /// <summary>
    /// Gets the context of an Arcade level in a world.
    /// </summary>
    /// <param name="worldId">The world's look id.</param>
    /// <returns>The context.</returns>
    public static LookContext ArcadeWorld(string worldId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(worldId);
        return new LookContext(LookContextKind.ArcadeWorld, default, worldId);
    }
}
