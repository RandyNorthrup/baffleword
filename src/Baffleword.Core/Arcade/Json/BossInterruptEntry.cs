// <copyright file="BossInterruptEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// What interrupts a boss's telegraph, as the catalog writes it.
/// </summary>
internal sealed record BossInterruptEntry
{
    /// <summary>Gets the shortest interrupting word.</summary>
    public int Letters { get; init; }

    /// <summary>Gets the bonus damage it deals.</summary>
    public int Damage { get; init; }
}
