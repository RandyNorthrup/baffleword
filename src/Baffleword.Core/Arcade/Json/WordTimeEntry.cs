// <copyright file="WordTimeEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The JSON shape of the time one word length adds in Endless.
/// </summary>
internal sealed record WordTimeEntry
{
    /// <summary>Gets the shortest word length the entry covers.</summary>
    public int Length { get; init; }

    /// <summary>Gets the seconds a word of that length adds.</summary>
    public double Seconds { get; init; }
}
