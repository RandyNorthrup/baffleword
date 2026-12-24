// <copyright file="ConsumableEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// One consumable, as written in <c>arcade.json</c>. The effect is a string here, so an unknown one becomes a readable
/// validation problem instead of a parse failure.
/// </summary>
internal sealed record ConsumableEntry
{
    /// <summary>Gets the id.</summary>
    public string? Id { get; init; }

    /// <summary>Gets the display name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the effect's name.</summary>
    public string? Effect { get; init; }

    /// <summary>Gets how long the effect lasts, or the time it adds, in seconds.</summary>
    public double Seconds { get; init; }

    /// <summary>Gets the shop price in coins.</summary>
    public int Price { get; init; }

    /// <summary>Gets the icon's asset name.</summary>
    public string? Icon { get; init; }

    /// <summary>Gets the one-line description.</summary>
    public string? Description { get; init; }
}
