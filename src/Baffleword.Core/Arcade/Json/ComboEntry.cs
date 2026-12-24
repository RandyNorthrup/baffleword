// <copyright file="ComboEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The combo meter's tuning, as written in <c>arcade.json</c>.
/// </summary>
internal sealed record ComboEntry
{
    /// <summary>Gets the steps of a full meter.</summary>
    public int MaximumSteps { get; init; }

    /// <summary>Gets what each step adds, in hundredths of the multiplier.</summary>
    public int StepHundredths { get; init; }

    /// <summary>Gets the steps a word that isn't one costs.</summary>
    public int InvalidWordSteps { get; init; }

    /// <summary>Gets the seconds the meter holds after a valid word.</summary>
    public double WindowSeconds { get; init; }

    /// <summary>Gets the seconds between the steps an idle meter loses.</summary>
    public double DrainSeconds { get; init; }

    /// <summary>Gets the steps from which the meter is warm.</summary>
    public int WarmSteps { get; init; }

    /// <summary>Gets the steps from which the meter is hot.</summary>
    public int HotSteps { get; init; }
}
