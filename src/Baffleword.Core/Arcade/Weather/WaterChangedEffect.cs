// <copyright file="WaterChangedEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The flood's water rose or drained: the rows under water from the bottom, before and after.
/// </summary>
/// <param name="RowsBefore">The rows under water before.</param>
/// <param name="RowsAfter">The rows under water after.</param>
/// <param name="Highest">The most rows the water can cover on the board (all but the top row).</param>
public sealed record WaterChangedEffect(int RowsBefore, int RowsAfter, int Highest) : ModifierEventEffect
{
    /// <summary>Gets a value indicating whether the water drained from its highest (High and Dry).</summary>
    public bool DrainedFromTheHighest => RowsBefore == Highest && RowsAfter < RowsBefore;
}
