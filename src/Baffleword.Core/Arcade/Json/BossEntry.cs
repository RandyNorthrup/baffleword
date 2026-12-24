// <copyright file="BossEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// A boss as the catalog writes it (<see cref="BossDefinition"/>).
/// </summary>
internal sealed record BossEntry
{
    /// <summary>Gets the boss's id.</summary>
    public string? Id { get; init; }

    /// <summary>Gets the boss's name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the id of its world.</summary>
    public string? World { get; init; }

    /// <summary>Gets its HP.</summary>
    public int Hp { get; init; }

    /// <summary>Gets its telegraph, in seconds.</summary>
    public double Telegraph { get; init; }

    /// <summary>Gets its two phases.</summary>
    public IReadOnlyList<BossPhaseEntry>? Phases { get; init; }

    /// <summary>Gets the bonus damage of a bonk.</summary>
    public int BonkDamage { get; init; }

    /// <summary>Gets what interrupts its telegraph, if anything does.</summary>
    public BossInterruptEntry? Interrupt { get; init; }

    /// <summary>Gets its burned tiles' flames, if it burns any.</summary>
    public BossFlamesEntry? Flames { get; init; }
}
