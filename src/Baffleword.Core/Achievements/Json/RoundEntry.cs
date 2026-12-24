// <copyright file="RoundEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements.Json;

/// <summary>
/// The JSON shape of a per-round condition.
/// </summary>
internal sealed record RoundEntry
{
    /// <summary>Gets the <see cref="RoundCheck"/> name.</summary>
    public string? Check { get; init; }

    /// <summary>Gets the threshold.</summary>
    public int Minimum { get; init; }

    /// <summary>Gets the play-time window in seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>Gets the board name, or <see langword="null"/> for any board.</summary>
    public string? Board { get; init; }

    /// <summary>Gets the play style name, or <see langword="null"/> for any style.</summary>
    public string? Style { get; init; }
}
