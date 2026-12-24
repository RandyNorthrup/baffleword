// <copyright file="GlideTransition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia.Animation;

/// <summary>
/// Carries a coordinate the game's clock moves in steps smoothly from one step to the next, at the display's own rate.
/// A jump longer than <see cref="Reach"/> is a new place, not travel, and lands at once.
/// </summary>
public sealed class GlideTransition : InterpolatingTransitionBase<double>
{
    /// <summary>The longest step that still glides, in the board's units: about one tile.</summary>
    public const double Reach = 120;

    /// <summary>
    /// Gets the coordinate part-way through a step.
    /// </summary>
    /// <param name="progress">How far through the step, 0 to 1.</param>
    /// <param name="from">Where the step began.</param>
    /// <param name="to">Where it ends.</param>
    /// <returns>The coordinate.</returns>
    public static double At(double progress, double from, double to) =>
        double.IsNaN(from) || Math.Abs(to - from) > Reach ? to : from + ((to - from) * progress);

    /// <inheritdoc/>
    protected override double Interpolate(double progress, double from, double to) => At(progress, from, to);
}
