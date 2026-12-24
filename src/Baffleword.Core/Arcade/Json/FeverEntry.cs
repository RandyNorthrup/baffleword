// <copyright file="FeverEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// Fever's tuning, as written in <c>arcade.json</c>.
/// </summary>
internal sealed record FeverEntry
{
    /// <summary>Gets the score multiplier.</summary>
    public int Multiplier { get; init; }

    /// <summary>Gets the word length that starts Fever.</summary>
    public int WordLength { get; init; }

    /// <summary>Gets how many seconds Fever lasts.</summary>
    public double Seconds { get; init; }
}
