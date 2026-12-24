// <copyright file="FeverTuning.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Fever's tuning: the score multiplier it gives, the word length that starts it (filling the
/// combo meter starts it too) and how long it lasts.
/// </summary>
public sealed record FeverTuning
{
    /// <summary>Gets the score multiplier while Fever lasts.</summary>
    public required int Multiplier { get; init; }

    /// <summary>Gets the word length, in letters, from which a word starts Fever.</summary>
    public required int WordLength { get; init; }

    /// <summary>Gets how long Fever lasts; starting it again while it lasts restarts the time.</summary>
    public required TimeSpan Duration { get; init; }
}
