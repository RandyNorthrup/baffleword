// <copyright file="ConsumableDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// One consumable the shop sells and the bank keeps, read from the catalog's <c>economy</c> section.
/// </summary>
public sealed record ConsumableDefinition
{
    /// <summary>Gets the id, such as <c>slow-mo</c>; the key the bank and the loadout keep it by.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the display name, such as "Slow-mo".</summary>
    public required string Name { get; init; }

    /// <summary>Gets what it does.</summary>
    public required ConsumableKind Kind { get; init; }

    /// <summary>Gets how long its effect lasts, or the time it adds; zero for Shake and Hint.</summary>
    public TimeSpan Duration { get; init; }

    /// <summary>Gets the shop price in coins.</summary>
    public required int Price { get; init; }

    /// <summary>Gets the icon's asset name (under <c>Assets/Arcade/Icons</c>).</summary>
    public required string Icon { get; init; }

    /// <summary>Gets the one-line description the shop and the slots show.</summary>
    public required string Description { get; init; }
}
