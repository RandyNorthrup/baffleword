// <copyright file="SpawnEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The JSON shape of one modifier spawn.
/// </summary>
internal sealed record SpawnEntry
{
    /// <summary>Gets the modifier id.</summary>
    public string? Modifier { get; init; }

    /// <summary>Gets the chance per new tile.</summary>
    public double Chance { get; init; }

    /// <summary>Gets the most tiles that may carry it at once.</summary>
    public int Maximum { get; init; }

    /// <summary>Gets the count a spawned modifier starts with (a frozen tile's layers); 0 for its own.</summary>
    public int Charges { get; init; }
}
