// <copyright file="BossAttackEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// A boss's attack as the catalog writes it.
/// </summary>
internal sealed record BossAttackEntry
{
    /// <summary>Gets the attack's kind, such as <c>steal-letters</c>.</summary>
    public string? Kind { get; init; }

    /// <summary>Gets how many letters it steals or tiles it strikes (one when left out).</summary>
    public int Count { get; init; }

    /// <summary>Gets how many layers of ice it freezes.</summary>
    public int Layers { get; init; }

    /// <summary>Gets how many rows it burns.</summary>
    public int Rows { get; init; }

    /// <summary>Gets how many columns it burns.</summary>
    public int Columns { get; init; }
}
