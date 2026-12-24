// <copyright file="FxRange.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

/// <summary>
/// A closed range of values sampled uniformly by emitters.
/// </summary>
/// <param name="Min">The lower bound.</param>
/// <param name="Max">The upper bound.</param>
public readonly record struct FxRange(float Min, float Max)
{
    /// <summary>Gets the range [0, 0].</summary>
    public static FxRange Zero => default;

    /// <summary>
    /// Creates a range that always yields one value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The degenerate range.</returns>
    public static FxRange Of(float value) => new(value, value);

    /// <summary>
    /// Draws a value from the range.
    /// </summary>
    /// <param name="random">The random source.</param>
    /// <returns>A value in [Min, Max].</returns>
    public float Sample(FxRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return random.Range(Min, Max);
    }
}
