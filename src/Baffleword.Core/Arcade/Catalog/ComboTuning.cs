// <copyright file="ComboTuning.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The combo meter's tuning: how many steps it has and what each is worth, what a word that
/// isn't one costs, how long it waits before draining, and the steps where its heat changes.
/// </summary>
public sealed record ComboTuning
{
    /// <summary>Gets the steps of a full meter.</summary>
    public required int MaximumSteps { get; init; }

    /// <summary>Gets what each step adds to the ×1.00 multiplier, in hundredths: 25 is ×0.25.</summary>
    public required int HundredthsPerStep { get; init; }

    /// <summary>Gets the steps a traced word that is not a word costs.</summary>
    public required int InvalidWordPenalty { get; init; }

    /// <summary>Gets how long the meter holds after a valid word before it starts to drain.</summary>
    public required TimeSpan Window { get; init; }

    /// <summary>Gets how often an idle meter loses another step once the window has passed.</summary>
    public required TimeSpan DrainInterval { get; init; }

    /// <summary>Gets the steps from which the meter shows warm.</summary>
    public required int WarmSteps { get; init; }

    /// <summary>Gets the steps from which the meter shows hot (a full meter is white-hot).</summary>
    public required int HotSteps { get; init; }
}
