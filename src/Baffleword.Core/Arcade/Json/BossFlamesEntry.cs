// <copyright file="BossFlamesEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// A boss's burned tiles' flames, as the catalog writes them.
/// </summary>
internal sealed record BossFlamesEntry
{
    /// <summary>Gets how long a tile flames, in seconds.</summary>
    public double Seconds { get; init; }

    /// <summary>Gets the points for each flaming tile a word uses.</summary>
    public int Bonus { get; init; }
}
